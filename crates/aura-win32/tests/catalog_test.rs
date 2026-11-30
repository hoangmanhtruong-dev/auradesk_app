use aura_win32::catalog::{CatalogManifest, CatalogValidator, AssetItem, CursorRoleInfo};
use std::collections::HashMap;
use std::path::PathBuf;

#[test]
fn test_real_catalog_validation() {
    let repo_root = PathBuf::from(env!("CARGO_MANIFEST_DIR")).parent().unwrap().parent().unwrap().to_path_buf();
    let library_dir = repo_root.join("public").join("library");
    let catalog_path = library_dir.join("catalog.json");

    assert!(catalog_path.exists(), "catalog.json must exist in public/library");

    let content = std::fs::read_to_string(&catalog_path).expect("failed to read catalog.json");
    let catalog: CatalogManifest = serde_json::from_str(&content).expect("failed to parse catalog.json");

    assert_eq!(catalog.schema_version, 1);
    assert_eq!(catalog.collections.len(), 36); // 12 original + 24 cloud themes
    assert_eq!(catalog.assets.len(), 133); // 85 base + 24 cloud wallpapers + 24 cloud colors

    // Full validation including disk existence check
    let res = CatalogValidator::validate(&catalog, Some(&library_dir));
    assert!(res.is_ok(), "Real catalog validation failed: {:?}", res.err());
}

#[test]
fn test_path_traversal_rejection() {
    assert!(CatalogValidator::validate_relative_path("../secret.txt").is_err());
    assert!(CatalogValidator::validate_relative_path("dir/../../secret.txt").is_err());
    assert!(CatalogValidator::validate_relative_path("C:\\windows\\system32").is_err());
    assert!(CatalogValidator::validate_relative_path("/etc/passwd").is_err());
    assert!(CatalogValidator::validate_relative_path("valid/relative/path.png").is_ok());
}

#[test]
fn test_missing_cursor_role_detected() {
    let mut roles = HashMap::new();
    roles.insert("Arrow".to_string(), CursorRoleInfo {
        path: "cursors/arrow.cur".to_string(),
        hotspot: [0, 0],
        width: 32,
        height: 32,
    });
    // Missing other 14 roles

    let catalog = CatalogManifest {
        schema_version: 1,
        version: "1.0.0".to_string(),
        assets: vec![
            AssetItem {
                id: "cursor-test".to_string(),
                kind: "cursor".to_string(),
                name: "Test Cursor".to_string(),
                version: "1.0.0".to_string(),
                preview: "previews/test.png".to_string(),
                tags: vec![],
                author: "Test".to_string(),
                source: "Test".to_string(),
                license: "MIT".to_string(),
                attribution: "".to_string(),
                color: None,
                group: None,
                path: None,
                width: None,
                height: None,
                mode: None,
                roles: Some(roles),
                icons: None,
                sha256: HashMap::new(),
            }
        ],
        collections: vec![],
    };

    let res = CatalogValidator::validate(&catalog, None);
    assert!(res.is_err(), "Validator should reject cursor pack with missing roles");
}

#[test]
fn test_all_cursor_packs_have_15_valid_roles() {
    let repo_root = PathBuf::from(env!("CARGO_MANIFEST_DIR")).parent().unwrap().parent().unwrap().to_path_buf();
    let library_dir = repo_root.join("public").join("library");
    let catalog_path = library_dir.join("catalog.json");
    let content = std::fs::read_to_string(&catalog_path).expect("failed to read catalog.json");
    let catalog: CatalogManifest = serde_json::from_str(&content).expect("failed to parse catalog.json");

    let cursor_assets: Vec<_> = catalog.assets.iter().filter(|a| a.kind == "cursor").collect();
    assert_eq!(cursor_assets.len(), 14, "Expected 14 cursor packs in total (6 base + 8 themed)");

    let expected_themed_ids = [
        "cursor-cartoon-cat",
        "cursor-shiba-coffee",
        "cursor-capybara-chill",
        "cursor-deadline-warrior",
        "cursor-retro-tech",
        "cursor-study-lab",
        "cursor-art-design",
        "crypto-finance",
    ];

    for expected_id in expected_themed_ids {
        let found = cursor_assets.iter().find(|c| c.id == expected_id || c.id == format!("cursor-{}", expected_id));
        assert!(found.is_some(), "Cursor pack {} missing from catalog", expected_id);
        let pack = found.unwrap();
        let roles = pack.roles.as_ref().expect("Roles map missing");
        assert_eq!(roles.len(), 15, "Pack {} must have 15 roles", expected_id);
        for (role_name, role_info) in roles {
            let file_path = library_dir.join(&role_info.path);
            assert!(file_path.exists(), "File {:?} for role {} in {} does not exist", file_path, role_name, expected_id);
            let metadata = std::fs::metadata(&file_path).unwrap();
            assert_eq!(metadata.len(), 4286, "Cursor file must be 4286 bytes");
        }
    }

    let icon_assets: Vec<_> = catalog.assets.iter().filter(|a| a.kind == "icon").collect();
    assert_eq!(icon_assets.len(), 11, "Expected 11 icon packs in total (6 base + 5 themed)");

    let expected_themed_icon_ids = [
        "icon-cat-pastel",
        "icon-cyberpunk-neon",
        "icon-pixel-retro",
        "icon-forest-herbal",
        "icon-watercolor-camp",
    ];

    for expected_id in expected_themed_icon_ids {
        let found = icon_assets.iter().find(|i| i.id == expected_id);
        assert!(found.is_some(), "Icon pack {} missing from catalog", expected_id);
        let pack = found.unwrap();
        let icons = pack.icons.as_ref().expect("Icons list missing");
        assert_eq!(icons.len(), 12, "Pack {} must have 12 icons", expected_id);
        for icon_item in icons {
            let file_path = library_dir.join(&icon_item.path);
            assert!(file_path.exists(), "Icon file {:?} in {} does not exist", file_path, expected_id);
        }
    }
}
