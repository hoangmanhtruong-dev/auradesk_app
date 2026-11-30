use crate::{AuraWin32Error, Result};
use serde::{Deserialize, Serialize};
use windows::core::PCWSTR;
use windows::Win32::Foundation::{ERROR_FILE_NOT_FOUND, ERROR_MORE_DATA};
use windows::Win32::System::Registry::*;

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(Some(0)).collect()
}

/// Owns an HKCU handle. Never close the predefined HKEY_CURRENT_USER handle.
pub struct RegistryKey(HKEY);

impl Drop for RegistryKey {
    fn drop(&mut self) {
        unsafe { let _ = RegCloseKey(self.0); }
    }
}

pub fn open_hkcu_key(subkey: &str, write: bool) -> Result<RegistryKey> {
    let name = wide(subkey);
    let mut handle = HKEY::default();
    let access = KEY_READ | KEY_WOW64_64KEY | if write { KEY_SET_VALUE | KEY_CREATE_SUB_KEY } else { REG_SAM_FLAGS(0) };
    unsafe {
        if write {
            RegCreateKeyExW(
                HKEY_CURRENT_USER,
                PCWSTR(name.as_ptr()),
                0,
                PCWSTR::null(),
                REG_OPTION_NON_VOLATILE,
                access,
                None,
                &mut handle,
                None,
            )
            .map_err(|e| AuraWin32Error::Win32(e.code().0, format!("Create/Open HKCU\\{subkey}")))?;
        } else {
            RegOpenKeyExW(HKEY_CURRENT_USER, PCWSTR(name.as_ptr()), 0, access, &mut handle)
                .map_err(|e| AuraWin32Error::Win32(e.code().0, format!("Open HKCU\\{subkey}")))?;
        }
    }
    Ok(RegistryKey(handle))
}

/// None means the value did not exist; raw bytes retain the original registry type.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct RegistryValue {
    pub value_type: u32,
    pub bytes: Vec<u8>,
}

pub fn read_value(subkey: &str, name: &str) -> Result<Option<RegistryValue>> {
    let key = match open_hkcu_key(subkey, false) {
        Ok(key) => key,
        Err(AuraWin32Error::Win32(code, _)) if code == ERROR_FILE_NOT_FOUND.to_hresult().0 => return Ok(None),
        Err(e) => return Err(e),
    };
    let name = wide(name);
    // Retry when another process grows a value between size and data queries.
    for _ in 0..4 {
        let mut size = 0;
        let mut kind = REG_VALUE_TYPE(0);
        let status = unsafe {
            RegQueryValueExW(key.0, PCWSTR(name.as_ptr()), None, Some(&mut kind), None, Some(&mut size))
        };
        if let Err(e) = status {
            let code = e.code().0;
            if code == ERROR_FILE_NOT_FOUND.to_hresult().0 { return Ok(None); }
            return Err(AuraWin32Error::Win32(code, "Query registry size".into()));
        }
        if size > 1024 * 1024 {
            return Err(AuraWin32Error::InvalidState("Registry value exceeds snapshot limit".into()));
        }
        let mut bytes = vec![0; size as usize];
        let status = unsafe {
            RegQueryValueExW(key.0, PCWSTR(name.as_ptr()), None, Some(&mut kind), Some(bytes.as_mut_ptr()), Some(&mut size))
        };
        if let Err(e) = status {
            let code = e.code().0;
            if code == ERROR_MORE_DATA.to_hresult().0 { continue; }
            if code == ERROR_FILE_NOT_FOUND.to_hresult().0 { return Ok(None); }
            return Err(AuraWin32Error::Win32(code, "Query registry data".into()));
        }
        bytes.truncate(size as usize);
        return Ok(Some(RegistryValue { value_type: kind.0, bytes }));
    }
    Err(AuraWin32Error::InvalidState("Registry changed repeatedly during snapshot".into()))
}

pub fn restore_value(subkey: &str, name: &str, value: &Option<RegistryValue>) -> Result<()> {
    let key = match open_hkcu_key(subkey, true) {
        Ok(key) => key,
        Err(AuraWin32Error::Win32(code, _))
            if value.is_none() && code == ERROR_FILE_NOT_FOUND.to_hresult().0 => return Ok(()),
        Err(e) => return Err(e),
    };
    let name = wide(name);
    let status = unsafe {
        match value {
            Some(value) => RegSetValueExW(key.0, PCWSTR(name.as_ptr()), 0, REG_VALUE_TYPE(value.value_type), Some(&value.bytes)),
            None => RegDeleteValueW(key.0, PCWSTR(name.as_ptr())),
        }
    };
    if let Err(e) = status {
        let code = e.code().0;
        if value.is_none() && code == ERROR_FILE_NOT_FOUND.to_hresult().0 { return Ok(()); }
        return Err(AuraWin32Error::Win32(code, "Restore registry value".into()));
    }
    Ok(())
}

/// Đọc DWORD từ HKCU theo đường dẫn. Trả về `None` nếu giá trị không tồn tại
/// hoặc không đủ 4 byte.
pub fn read_registry_dword(subkey: &str, name: &str) -> Result<Option<u32>> {
    match read_value(subkey, name)? {
        Some(value) if value.bytes.len() >= 4 => Ok(Some(u32::from_le_bytes([
            value.bytes[0],
            value.bytes[1],
            value.bytes[2],
            value.bytes[3],
        ]))),
        _ => Ok(None),
    }
}

pub fn set_registry_dword(key: &RegistryKey, name: &str, data: u32) -> Result<()> {
    let name = wide(name);
    unsafe {
        RegSetValueExW(key.0, PCWSTR(name.as_ptr()), 0, REG_DWORD, Some(&data.to_le_bytes()))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Write registry DWORD".into()))?;
    }
    Ok(())
}

pub fn set_registry_string(key: &RegistryKey, name: &str, data: &str) -> Result<()> {
    let name = wide(name);
    let bytes: Vec<u8> = wide(data).iter().flat_map(|v| v.to_le_bytes()).collect();
    unsafe {
        RegSetValueExW(key.0, PCWSTR(name.as_ptr()), 0, REG_SZ, Some(&bytes))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Write registry string".into()))?;
    }
    Ok(())
}

pub fn set_registry_binary(key: &RegistryKey, name: &str, data: &[u8]) -> Result<()> {
    let name = wide(name);
    unsafe {
        RegSetValueExW(key.0, PCWSTR(name.as_ptr()), 0, REG_BINARY, Some(data))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Write registry binary".into()))?;
    }
    Ok(())
}

pub fn get_registry_dword(key: &RegistryKey, name: &str) -> Result<u32> {
    let name = wide(name);
    let mut data = 0u32;
    let mut size = 4;
    unsafe {
        RegGetValueW(key.0, PCWSTR::null(), PCWSTR(name.as_ptr()), RRF_RT_REG_DWORD, None,
            Some(&mut data as *mut u32 as *mut _), Some(&mut size))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Read registry DWORD".into()))?;
    }
    Ok(data)
}

pub fn get_registry_string(key: &RegistryKey, name: &str) -> Result<String> {
    let name = wide(name);
    let flags = RRF_RT_REG_SZ | RRF_RT_REG_EXPAND_SZ;
    let mut size = 0;
    unsafe {
        RegGetValueW(key.0, PCWSTR::null(), PCWSTR(name.as_ptr()), flags, None, None, Some(&mut size))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Read registry string size".into()))?;
    }
    let mut data = vec![0u16; (size as usize + 1) / 2];
    unsafe {
        RegGetValueW(key.0, PCWSTR::null(), PCWSTR(name.as_ptr()), flags, None,
            Some(data.as_mut_ptr() as *mut _), Some(&mut size))
            .map_err(|e| AuraWin32Error::Win32(e.code().0, "Read registry string".into()))?;
    }
    let len = data.iter().position(|v| *v == 0).unwrap_or(data.len());
    Ok(String::from_utf16_lossy(&data[..len]))
}

pub fn read_registry_string(subkey: &str, name: &str) -> Result<Option<String>> {
    let key = match open_hkcu_key(subkey, false) {
        Ok(k) => k,
        Err(_) => return Ok(None),
    };
    get_registry_string(&key, name).map(Some).or(Ok(None))
}
