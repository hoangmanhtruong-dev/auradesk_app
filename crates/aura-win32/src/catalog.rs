use crate::{AuraWin32Error, Result};
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::collections::{HashMap, HashSet};
use std::path::Path;

pub const REQUIRED_CURSOR_ROLES: &[&str] = &[
    "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No",
    "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand",
];

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CursorRoleInfo {
    pub path: String,
    pub hotspot: [u32; 2],
    #[serde(default = "default_32")]
    pub width: u32,
    #[serde(default = "default_32")]
    pub height: u32,
}

fn default_32() -> u32 {
    32
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct IconItemInfo {
    pub id: String,
    pub path: String,
    pub preview: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AssetItem {
    pub id: String,
    pub kind: String,
    pub name: String,
    #[serde(default)]
    pub version: String,
    pub preview: String,
    #[serde(default)]
    pub tags: Vec<String>,
    #[serde(default)]
    pub author: String,
    #[serde(default)]
    pub source: String,
    #[serde(default)]
    pub license: String,
    #[serde(default)]
    pub attribution: String,
    #[serde(default)]
    pub color: Option<String>,
    #[serde(default)]
    pub group: Option<String>,
    // Wallpaper specific
    #[serde(default)]
    pub path: Option<String>,
    #[serde(default)]
    pub width: Option<u32>,
    #[serde(default)]
    pub height: Option<u32>,
    #[serde(default)]
    pub mode: Option<String>,
    // Cursor specific
    #[serde(default)]
    pub roles: Option<HashMap<String, CursorRoleInfo>>,
    // Icon specific
    #[serde(default)]
    pub icons: Option<Vec<IconItemInfo>>,
    #[serde(default)]
    pub sha256: HashMap<String, String>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CollectionItem {
    pub id: String,
    pub name: String,
    /// Hạng bản quyền bắt buộc: `"free"` hoặc `"pro"`. Catalog cũ không có trường này → suy ra từ tag `cloud`.
    #[serde(default)]
    pub tier: Option<String>,
    #[serde(default)]
    pub subtitle: Option<String>,
    #[serde(default)]
    pub category: Option<String>,
    #[serde(default)]
    pub category_title: Option<String>,
    #[serde(default)]
    pub version: String,
    #[serde(default)]
    pub tags: Vec<String>,
    pub mode: String,
    pub color: String,
    #[serde(default)]
    pub accent: String,
    pub wallpaper: String,
    pub cursor: String,
    #[serde(default)]
    pub icon: String,
    pub preview: String,
    #[serde(default)]
    pub author: String,
    #[serde(default)]
    pub source: String,
    #[serde(default)]
    pub license: String,
    #[serde(default)]
    pub attribution: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CatalogManifest {
    pub schema_version: u32,
    pub version: String,
    pub assets: Vec<AssetItem>,
    pub collections: Vec<CollectionItem>,
}

impl CollectionItem {
    /// Hạng bản quyền cần để áp dụng bộ sưu tập này (`"free"` | `"pro"`).
    pub fn required_tier(&self) -> &'static str {
        match self.tier.as_deref().map(str::trim) {
            Some(t) if t.eq_ignore_ascii_case("pro") => "pro",
            Some(t) if t.eq_ignore_ascii_case("free") => "free",
            // Giá trị lạ đã bị validator từ chối; phòng thủ: coi như Pro (không mở khóa nhầm).
            Some(_) => "pro",
            None if self.tags.iter().any(|t| t.eq_ignore_ascii_case("cloud")) => "pro",
            None => "free",
        }
    }
}

pub struct CatalogValidator;

impl CatalogValidator {
    /// Kiểm tra tính toàn vẹn của catalog:
    /// - Không có ID trùng lặp
    /// - Không có path traversal
    /// - Collection trỏ tới asset hợp lệ
    /// - Cursor pack có đủ 15 roles và hotspot hợp lệ
    /// - Kiểm tra file tồn tại trên đĩa nếu `library_dir` được cung cấp
    pub fn validate(catalog: &CatalogManifest, library_dir: Option<&Path>) -> Result<()> {
        let mut asset_ids = HashSet::new();
        let mut asset_kinds: HashMap<String, String> = HashMap::new();

        // 1. Kiểm tra assets
        for asset in &catalog.assets {
            Self::validate_safe_id(&asset.id, "Asset")?;
            if !asset_ids.insert(asset.id.clone()) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Duplicate asset ID found: {}",
                    asset.id
                )));
            }
            asset_kinds.insert(asset.id.clone(), asset.kind.clone());

            // Validate preview path
            Self::validate_relative_path(&asset.preview)?;

            if let Some(base_dir) = library_dir {
                let full = base_dir.join(&asset.preview);
                if !full.exists() {
                    return Err(AuraWin32Error::CatalogValidation(format!(
                        "Preview file missing on disk: {}",
                        asset.preview
                    )));
                }
                // Verify declared SHA-256 digests when library_dir is present
                for (rel_path, expected_hex) in &asset.sha256 {
                    Self::validate_relative_path(rel_path)?;
                    if !expected_hex.trim().is_empty() {
                        let target = base_dir.join(rel_path);
                        let bytes = std::fs::read(&target).map_err(|e| {
                            AuraWin32Error::CatalogValidation(format!(
                                "Failed to read file for sha256 verification ({}): {}",
                                rel_path, e
                            ))
                        })?;
                        let actual_hex = format!("{:x}", Sha256::digest(&bytes));
                        if !actual_hex.eq_ignore_ascii_case(expected_hex.trim()) {
                            return Err(AuraWin32Error::CatalogValidation(format!(
                                "SHA-256 mismatch for {} in asset {}: expected {}, got {}",
                                rel_path, asset.id, expected_hex, actual_hex
                            )));
                        }
                    }
                }
            }

            match asset.kind.as_str() {
                "color" => {
                    if asset.color.is_none() {
                        return Err(AuraWin32Error::CatalogValidation(format!(
                            "Color asset {} missing 'color' field",
                            asset.id
                        )));
                    }
                }
                "wallpaper" => {
                    let path = asset.path.as_ref().ok_or_else(|| {
                        AuraWin32Error::CatalogValidation(format!(
                            "Wallpaper asset {} missing 'path'",
                            asset.id
                        ))
                    })?;
                    Self::validate_relative_path(path)?;
                    if let Some(base_dir) = library_dir {
                        if !base_dir.join(path).exists() {
                            return Err(AuraWin32Error::CatalogValidation(format!(
                                "Wallpaper file missing: {}",
                                path
                            )));
                        }
                    }
                }
                "cursor" => {
                    let roles = asset.roles.as_ref().ok_or_else(|| {
                        AuraWin32Error::CatalogValidation(format!(
                            "Cursor asset {} missing 'roles'",
                            asset.id
                        ))
                    })?;
                    // Ensure all 15 required roles exist
                    for &required_role in REQUIRED_CURSOR_ROLES {
                        if !roles.contains_key(required_role) {
                            return Err(AuraWin32Error::CatalogValidation(format!(
                                "Cursor asset {} missing required role: {}",
                                asset.id, required_role
                            )));
                        }
                    }
                    // Validate EVERY role present (including any extra roles)
                    for (role_name, role_info) in roles {
                        if !REQUIRED_CURSOR_ROLES.contains(&role_name.as_str()) {
                            return Err(AuraWin32Error::CatalogValidation(format!(
                                "Cursor asset {} contains unrecognized role: {}",
                                asset.id, role_name
                            )));
                        }
                        Self::validate_relative_path(&role_info.path)?;

                        // Hotspot validation
                        if role_info.hotspot[0] >= role_info.width || role_info.hotspot[1] >= role_info.height {
                            return Err(AuraWin32Error::CatalogValidation(format!(
                                "Cursor {} role {} hotspot {:?} exceeds dimensions {}x{}",
                                asset.id, role_name, role_info.hotspot, role_info.width, role_info.height
                            )));
                        }

                        if let Some(base_dir) = library_dir {
                            if !base_dir.join(&role_info.path).exists() {
                                return Err(AuraWin32Error::CatalogValidation(format!(
                                    "Cursor file missing: {}",
                                    role_info.path
                                )));
                            }
                        }
                    }
                }
                "icon" => {
                    let icons = asset.icons.as_ref().ok_or_else(|| {
                        AuraWin32Error::CatalogValidation(format!(
                            "Icon asset {} missing 'icons'",
                            asset.id
                        ))
                    })?;
                    if icons.is_empty() {
                        return Err(AuraWin32Error::CatalogValidation(format!(
                            "Icon asset {} has empty icon list",
                            asset.id
                        )));
                    }
                    for icon in icons {
                        Self::validate_safe_id(&icon.id, "Icon")?;
                        Self::validate_relative_path(&icon.path)?;
                        Self::validate_relative_path(&icon.preview)?;
                        if let Some(base_dir) = library_dir {
                            if !base_dir.join(&icon.path).exists() {
                                return Err(AuraWin32Error::CatalogValidation(format!(
                                    "Icon file missing: {}",
                                    icon.path
                                )));
                            }
                        }
                    }
                }
                _ => {}
            }
        }

        // 2. Kiểm tra collections
        let mut collection_ids = HashSet::new();
        for col in &catalog.collections {
            Self::validate_safe_id(&col.id, "Collection")?;
            if let Some(tier) = col.tier.as_deref() {
                if !matches!(tier.trim().to_ascii_lowercase().as_str(), "free" | "pro") {
                    return Err(AuraWin32Error::CatalogValidation(format!(
                        "Collection {} has invalid tier '{}' (expected free|pro)",
                        col.id, tier
                    )));
                }
            }
            if !collection_ids.insert(col.id.clone()) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Duplicate collection ID found: {}",
                    col.id
                )));
            }
            Self::validate_relative_path(&col.preview)?;

            // Check referenced assets
            if !asset_ids.contains(&col.accent) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Collection {} references unknown accent asset: {}",
                    col.id, col.accent
                )));
            }
            if !asset_ids.contains(&col.wallpaper) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Collection {} references unknown wallpaper asset: {}",
                    col.id, col.wallpaper
                )));
            }
            if !asset_ids.contains(&col.cursor) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Collection {} references unknown cursor asset: {}",
                    col.id, col.cursor
                )));
            }
            if !asset_ids.contains(&col.icon) {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Collection {} references unknown icon asset: {}",
                    col.id, col.icon
                )));
            }
        }

        Ok(())
    }

    /// Đảm bảo ID an toàn, không chứa path traversal hoặc ký tự điều khiển.
    pub fn validate_safe_id(id: &str, label: &str) -> Result<()> {
        let trimmed = id.trim();
        if trimmed.is_empty()
            || trimmed.len() > 128
            || trimmed.contains("..")
            || trimmed.contains(['/', '\\', ':', '\0'])
            || trimmed.chars().any(|c| c.is_control())
        {
            return Err(AuraWin32Error::CatalogValidation(format!(
                "{} ID is invalid or unsafe: {}",
                label, id
            )));
        }
        Ok(())
    }

    /// Đảm bảo đường dẫn là tương đối, an toàn, không chứa path traversal `..` hoặc ký tự tuyệt đối.
    pub fn validate_relative_path(path: &str) -> Result<()> {
        let p = Path::new(path);
        if p.is_absolute() || path.starts_with('/') || path.starts_with('\\') || path.contains(':') {
            return Err(AuraWin32Error::CatalogValidation(format!(
                "Path must be relative without drive prefixes: {}",
                path
            )));
        }
        for component in p.components() {
            if let std::path::Component::ParentDir = component {
                return Err(AuraWin32Error::CatalogValidation(format!(
                    "Path traversal detected in path: {}",
                    path
                )));
            }
        }
        Ok(())
    }
}
