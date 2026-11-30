use thiserror::Error;

#[derive(Error, Debug)]
pub enum AuraWin32Error {
    #[error("Win32 API failed (code {0}): {1}")]
    Win32(i32, String),
    #[error("Serialization error: {0}")]
    Serialization(#[from] serde_json::Error),
    #[error("IO error: {0}")]
    Io(#[from] std::io::Error),
    #[error("Backup not found: {0}")]
    BackupNotFound(String),
    #[error("Invalid state: {0}")]
    InvalidState(String),
    #[error("Panic revert failed: {0}")]
    PanicRevert(String),
    #[error("Catalog validation failed: {0}")]
    CatalogValidation(String),
    #[error("Coordinator conflict: {0}")]
    CoordinatorConflict(String),
}

pub type Result<T> = std::result::Result<T, AuraWin32Error>;
