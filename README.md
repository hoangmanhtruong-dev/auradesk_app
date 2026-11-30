# AuraDesk

> Tùy biến desktop Windows theo cách của bạn — gọn nhẹ, an toàn, hoàn nguyên được.

AuraDesk là ứng dụng desktop Windows 11 (Tauri v2 + React 18 + Rust) gom toàn bộ việc cá nhân hóa hệ thống vào một nơi: Light/Dark, màu nhấn, hình nền, màn hình khóa, con trỏ, icon thư mục, âm thanh, widget và tự động hóa theo ngữ cảnh.

Ứng dụng **chỉ ghi vào `HKEY_CURRENT_USER`**, không cần quyền Administrator, và mọi thao tác đều có **Undo** cùng **Panic Revert** để trả hệ thống về trạng thái ban đầu.

| | |
|---|---|
| Phiên bản app | `1.4.0` (`package.json`, `tauri.conf.json`) |
| Bản Store gần nhất | `1.3.1.0` — xem [CHANGELOG.md](CHANGELOG.md) |
| Định danh | `com.auradesk.app` · Store identity `MTDStudio.AuraDeskApp` |
| Nền tảng | Windows 11 (build 22000+), x64 |
| Ngôn ngữ UI | Tiếng Việt (mặc định) và tiếng Anh |

---

## Tính năng chính

- **Thư viện 36 bộ phối** (Offline + Cloud/Pro): xem trước, chọn từng thành phần để áp dụng, hoàn tác ngay.
- **Giao diện & màu nhấn**: Light/Dark, màu nhấn DWM/Start, Chameleon trích màu từ hình nền (K-Means).
- **Hình nền & màn hình khóa**: ảnh cục bộ hoặc URL, đồng bộ Lock Screen qua WinRT.
- **Con trỏ** (15 vai trò), **icon thư mục** (`desktop.ini` an toàn UTF-16 LE), **gói âm thanh**.
- **Hồ sơ desktop Pro**: lưu chế độ, màu, hình nền, con trỏ, Bento và vị trí OmniWidget; chuyển nhanh giữa các hồ sơ.
- **Tự động hóa**: lịch Sáng/Tối theo giờ hoặc mặt trời, quy tắc theo ứng dụng (Smart Context), Game Mode, OLED Care, theme theo thời tiết.
- **Widget**:
  - *Bento Desktop Widgets* — lớp widget ghim đáy màn hình (đồng hồ, thời tiết, ghi chú, Pomodoro).
  - *OmniWidget* — tiến trình widget WPF/.NET riêng, được AuraDesk quản lý.
  - *Dynamic Island* — thanh nổi có Media SMTC, Drop Shelf, Clipboard History.
- **AuraPack** (`.aurapack`): xuất/nhập gói tùy biến.
- **Cloud Theme Pack** (Cloudflare R2): tải streaming, kiểm SHA-256, cache LRU.
- **AuraFlipClock**: screen saver đồng hồ lật chống burn-in cho OLED.
- **Bản quyền**: dùng thử 7 ngày + Microsoft Store IAP (add-on `auradesk_pro_lifetime`).
- **System Tray**: đóng cửa sổ là ẩn xuống khay; tự động hóa vẫn chạy nền.

Chi tiết thay đổi từng bản: [CHANGELOG.md](CHANGELOG.md).

---

## Tech stack

| Lớp | Công nghệ |
|---|---|
| Frontend | React 18, TypeScript, Vite 5, Tailwind CSS, Framer Motion, Zustand |
| Backend | Rust, Tauri v2, `windows-rs` 0.52, Tokio, `tracing` |
| Widget host | .NET 10 / WPF (`omniwidget/`) |
| Đóng gói | MSI (Tauri bundler), MSIX (`MakePri` + `MakeAppx`) |
| CI | GitHub Actions — [.github/workflows](.github/workflows) |

---

## Cấu trúc dự án

```text
auradesk_app/
├── src/                      # Frontend React
│   ├── components/           # UI theo nhóm: gallery, personalization, desktop, weather, store, ...
│   ├── stores/               # Zustand stores
│   ├── hooks/                # useTheme, useWeather, useLicense, ...
│   ├── i18n/                 # Câu tiếng Việt là khóa, en.ts là bản dịch
│   └── lib/api.ts            # Wrapper có kiểu cho mọi Tauri command
│
├── src-tauri/                # Backend Tauri
│   ├── src/main.rs           # Tray, close-to-tray, đăng ký Tauri commands
│   ├── src/commands/         # Mỗi module một nhóm lệnh (theme, wallpaper, cloud, store, widgets, ...)
│   ├── src/commands/mutation.rs  # Mọi thao tác ghi hệ thống đi qua đây (transaction + undo)
│   ├── src/state/            # AppState: BackupEngine, Coordinator, Weather, R2, License
│   ├── capabilities/         # Quyền Tauri v2 cho 3 cửa sổ: main, island, desktop-widgets
│   └── tauri.conf.json
│
├── crates/
│   ├── aura-win32/           # Thư viện Win32 dùng chung: registry, theme, cursor, icon, backup, catalog
│   └── aura-flipclock-scr/   # Screen saver AuraFlipClock.scr
│
├── omniwidget/               # Solution .NET của OmniWidget (App, Core, UI, Packs, Store, Tests)
├── public/library/           # catalog.json + tài sản 36 bộ phối
├── scripts/                  # Build/đóng gói/sinh tài sản (PowerShell, Python, Node)
├── vendor/windows-core-0.52.0/  # Bản vá windows-core (xem ghi chú trong Cargo.toml)
├── docs/store/               # Chính sách quyền riêng tư, ảnh Store
└── ARCHITECTURE.md           # Đặc tả kiến trúc chi tiết
```

---

## Bắt đầu

### Yêu cầu

- Windows 10/11 có WebView2 (Windows 11 có sẵn)
- Node.js 18+
- Rust toolchain MSVC: `stable-x86_64-pc-windows-msvc`
- Visual Studio 2022 Build Tools — workload **Desktop development with C++**
- .NET SDK `10.0.403` (theo [omniwidget/global.json](omniwidget/global.json))
- Windows SDK (`MakePri.exe`, `MakeAppx.exe`) nếu cần đóng gói MSIX

### Chạy dev

```powershell
npm install

# Chạy app desktop đầy đủ (Tauri tự publish OmniWidget)
npm run tauri dev

# Hoặc chỉ xem UI trên trình duyệt (port 1420, không có backend)
npm run dev
```

`run.bat` làm sẵn việc dọn tiến trình `auradesk-backend.exe` cũ rồi chạy `npm run tauri dev`.

### Kiểm tra & test

```powershell
npx tsc --noEmit
npm run build
npm run check:i18n                    # độ phủ bản dịch tiếng Anh
cargo check --workspace --all-targets
cargo test --workspace

Push-Location omniwidget
dotnet test OmniWidget.sln -c Release
Pop-Location
```

### Build & đóng gói

```powershell
# Bộ cài MSI x64 (kèm OmniWidget)
npm run tauri build

# Screen saver
.\scripts\build-scr.ps1

# MSIX bản thử nội bộ
.\scripts\package-msix.ps1 -Preview -PackageVersion 1.4.0.0

# MSIX nộp Microsoft Store
.\scripts\package-msix.ps1 -IdentityName "<Identity>" -Publisher "<CN=...>" `
  -PublisherDisplayName "<Publisher>" -DisplayName "AuraDesk" -PackageVersion 1.4.0.0
```

Gói đầu ra nằm trong `artifacts/` (đã được `.gitignore`).

---

## Cấu hình

### Biến môi trường

| Biến | Tác dụng |
|---|---|
| `AURADESK_R2_ENDPOINT` | Endpoint Cloudflare R2 |
| `AURADESK_R2_BUCKET` | Tên bucket theme |
| `AURADESK_R2_PUBLIC_URL` | URL public của bucket |
| `AURADESK_R2_CACHE_MB` | Giới hạn cache (mặc định 5120) |
| `AURADESK_DEV_PRO=1` | Mở khóa Pro khi dev — **chỉ có hiệu lực ở bản debug** |

Thay cho biến môi trường, R2 có thể cấu hình ở `%APPDATA%\AuraDesk\r2.json`.

### Nơi lưu dữ liệu

- `%USERPROFILE%\.auradesk\` — tài sản mà Explorer và các tiến trình Windows phải đọc được (hình nền, con trỏ, icon, âm thanh, gói đã nhập). Đặt ngoài `%LOCALAPPDATA%` để tránh MSIX filesystem virtualization.
- `%LOCALAPPDATA%\AuraDesk\` — cấu hình, backup/undo, cache bản quyền (mã hóa DPAPI), log.
- `%LOCALAPPDATA%\OmniWidget\widgets_layout.json` — bố cục OmniWidget cũ, chỉ đọc khi AuraDesk chưa lưu vị trí widget.

---

## An toàn & bảo mật

- Chỉ ghi `HKEY_CURRENT_USER`; không patch DLL hay visual style hệ thống.
- Mọi thao tác ghi đi qua `commands/mutation.rs`: khóa giao dịch, snapshot baseline ghi atomic, Undo, tự rollback khi lỗi giữa chừng.
- CSP chặt; mỗi cửa sổ có capability riêng, backend kiểm tra cửa sổ gọi lệnh.
- Chống path traversal, zip bomb, SSRF (khi tải hình nền từ URL) và INI injection (`desktop.ini`).

Chi tiết xem [ARCHITECTURE.md](ARCHITECTURE.md).

---

## Tài liệu liên quan

- [ARCHITECTURE.md](ARCHITECTURE.md) — kiến trúc hệ thống
- [CHANGELOG.md](CHANGELOG.md) — lịch sử phiên bản
- [docs/store/](docs/store/) — chính sách quyền riêng tư và ảnh Store
- [omniwidget/docs/](omniwidget/docs/) — tài liệu OmniWidget
