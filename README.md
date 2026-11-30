<div align="center">

<img src="docs/store/assets/logo-150.png" width="96" alt="AuraDesk logo" />

# AuraDesk

**Cá nhân hóa desktop Windows 11 trong một ứng dụng — an toàn, nhẹ, và luôn hoàn tác được.**

[![CI](https://github.com/hoangmanhtruong-dev/auradesk_app/actions/workflows/ci.yml/badge.svg)](https://github.com/hoangmanhtruong-dev/auradesk_app/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/hoangmanhtruong-dev/auradesk_app?label=release)](https://github.com/hoangmanhtruong-dev/auradesk_app/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2011-0078D4?logo=windows11&logoColor=white)
![Tauri](https://img.shields.io/badge/Tauri-v2-24C8DB?logo=tauri&logoColor=white)
![Rust](https://img.shields.io/badge/Rust-stable-000000?logo=rust&logoColor=white)
![React](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)

[Tính năng](#tính-năng) · [Kiến trúc](#kiến-trúc) · [Bắt đầu](#bắt-đầu) · [Build & đóng gói](#build--đóng-gói) · [Bảo mật](#an-toàn--bảo-mật)

<img src="docs/store/assets/01-tong-quan.png" width="820" alt="Màn hình Tổng quan của AuraDesk" />

</div>

---

## Giới thiệu

AuraDesk gom mọi thao tác cá nhân hóa Windows vào một giao diện duy nhất: chế độ Sáng/Tối, màu nhấn, hình nền, màn hình khóa, con trỏ, icon thư mục, âm thanh hệ thống, widget trên desktop và tự động hóa theo ngữ cảnh.

Ba nguyên tắc thiết kế:

- **Không cần quyền Administrator.** Mọi thay đổi chỉ ghi vào `HKEY_CURRENT_USER`; không patch DLL hay visual style của hệ thống.
- **Luôn hoàn tác được.** Trước mỗi lần áp dụng, AuraDesk chụp lại trạng thái. Có **Undo** cho thao tác gần nhất và **Panic Revert** để trả mọi thứ về mốc ban đầu.
- **Chạy nền nhẹ.** Đóng cửa sổ là ẩn xuống khay hệ thống; tự động hóa và widget vẫn hoạt động, WebView ngừng vẽ khi bị ẩn.

## Tính năng

| | Tính năng | Mô tả |
|---|---|---|
| 🎨 | **Giao diện & màu nhấn** | Light/Dark, màu nhấn DWM/Start, *Chameleon* trích màu chủ đạo từ hình nền (K-Means). |
| 🖼️ | **Hình nền & màn hình khóa** | Ảnh cục bộ hoặc URL, đồng bộ Lock Screen qua WinRT. |
| 📚 | **Thư viện 36 bộ phối** | Xem trước trực tiếp, chọn từng thành phần để áp dụng, lọc Free/Pro, yêu thích. |
| 🖱️ | **Con trỏ, icon, âm thanh** | Bộ con trỏ 15 vai trò, icon thư mục qua `desktop.ini`, Sound Schemes. |
| 🗂️ | **Hồ sơ desktop** | Lưu và chuyển nhanh giữa các cấu hình hoàn chỉnh (chế độ, màu, hình nền, con trỏ, bố cục widget). |
| ⏰ | **Tự động hóa** | Lịch Sáng/Tối theo giờ hoặc mặt trời mọc/lặn, hồ sơ theo ứng dụng đang dùng, Game Mode, OLED Care, theme theo thời tiết. |
| 🧩 | **Widget** | *Bento* ghim dưới desktop, *OmniWidget* (WPF), *Dynamic Island* với điều khiển media, Drop Shelf, lịch sử clipboard, Pomodoro. |
| 🌦️ | **Thời tiết** | Dữ liệu MET Norway, tìm địa điểm offline tới cấp phường/xã, dự báo 24 giờ và 7 ngày. |
| 📦 | **AuraPack** | Xuất/nhập gói tùy biến `.aurapack` để chia sẻ. |
| 🕰️ | **AuraFlipClock** | Screen saver đồng hồ lật, dịch pixel chống burn-in cho màn OLED. |
| 🌐 | **Đa ngôn ngữ** | Tiếng Việt và tiếng Anh, mặc định theo ngôn ngữ Windows. |

<div align="center">
<img src="docs/store/assets/02-thu-vien.png" width="820" alt="Thư viện bộ phối của AuraDesk" />
</div>

## Kiến trúc

```mermaid
flowchart LR
    subgraph UI["Frontend · React 18 + TypeScript"]
        Main["Cửa sổ chính"]
        Island["Dynamic Island"]
        Bento["Bento widgets"]
    end

    subgraph Core["Backend · Rust + Tauri v2"]
        Cmd["Tauri commands"]
        Mut["mutation.rs<br/>transaction · undo · rollback"]
        Ctx["Smart Context<br/>lịch · thời tiết"]
    end

    Win32["aura-win32<br/>registry · theme · cursor · icon · backup"]
    Omni["OmniWidget<br/>.NET 10 / WPF"]
    OS[("Windows<br/>HKCU · Shell · WinRT")]

    UI -- "invoke / events" --> Cmd
    Cmd --> Mut --> Win32 --> OS
    Ctx --> Mut
    Cmd -- "quản lý tiến trình" --> Omni
```

| Thành phần | Công nghệ |
|---|---|
| Frontend | React 18, TypeScript, Vite 5, Tailwind CSS, Framer Motion, Zustand |
| Backend | Rust, Tauri v2, `windows-rs` 0.52, Tokio, `tracing` |
| Thư viện Win32 | [`crates/aura-win32`](crates/aura-win32) |
| Widget host | [`omniwidget/`](omniwidget) — .NET 10, WPF |
| Screen saver | [`crates/aura-flipclock-scr`](crates/aura-flipclock-scr) |

Đặc tả chi tiết: [ARCHITECTURE.md](ARCHITECTURE.md).

<details>
<summary><b>Cấu trúc thư mục</b></summary>

```text
auradesk_app/
├── src/                        # Frontend React
│   ├── components/             # UI theo nhóm tính năng
│   ├── stores/                 # Zustand stores
│   ├── i18n/                   # Khóa tiếng Việt → bản dịch tiếng Anh
│   └── lib/api.ts              # Wrapper có kiểu cho mọi Tauri command
├── src-tauri/                  # Backend Tauri
│   ├── src/commands/           # Lệnh theo nhóm: theme, wallpaper, cloud, widgets, ...
│   ├── src/commands/mutation.rs
│   ├── capabilities/           # Quyền tách riêng cho main, island, desktop-widgets
│   └── tauri.conf.json
├── crates/
│   ├── aura-win32/             # Win32 dùng chung + catalog validator
│   └── aura-flipclock-scr/     # AuraFlipClock.scr
├── omniwidget/                 # Solution .NET (App, Core, UI, Packs, Store, Tests)
├── public/library/             # catalog.json + tài sản các bộ phối
├── scripts/                    # Build, đóng gói MSIX, sinh tài sản
└── vendor/windows-core-0.52.0/ # Bản vá windows-core (xem Cargo.toml)
```

</details>

## Bắt đầu

### Yêu cầu

- Windows 10/11 x64 có WebView2
- [Node.js](https://nodejs.org/) 18 trở lên
- [Rust](https://rustup.rs/) toolchain `stable-x86_64-pc-windows-msvc`
- Visual Studio 2022 Build Tools, workload **Desktop development with C++**
- [.NET SDK](https://dotnet.microsoft.com/download) 10.0.403 (theo [`omniwidget/global.json`](omniwidget/global.json))

### Chạy ở chế độ dev

```powershell
git clone https://github.com/hoangmanhtruong-dev/auradesk_app.git
cd auradesk_app
npm install
npm run tauri dev
```

Lần chạy đầu sẽ build backend Rust và publish OmniWidget nên mất vài phút. Chỉ cần xem giao diện thì `npm run dev` mở UI trên trình duyệt tại `http://localhost:1420` (không có backend).

### Kiểm tra

```powershell
npx tsc --noEmit                      # kiểm tra kiểu TypeScript
npm run check:i18n                    # độ phủ bản dịch tiếng Anh
cargo test --workspace                # test Rust
dotnet test omniwidget/OmniWidget.sln -c Release
```

CI chạy toàn bộ các bước trên cho mỗi push và pull request.

## Build & đóng gói

```powershell
npm run tauri build                   # bộ cài MSI x64, kèm OmniWidget
.\scripts\build-scr.ps1               # AuraFlipClock.scr
.\scripts\package-msix.ps1 -Preview -PackageVersion 1.4.0.0   # gói MSIX thử nghiệm
```

Đóng gói MSIX cần Windows SDK (`MakePri.exe`, `MakeAppx.exe`). Gói đầu ra nằm trong `artifacts/`.

## Cấu hình

| Biến môi trường | Tác dụng |
|---|---|
| `AURADESK_R2_ENDPOINT`, `AURADESK_R2_BUCKET`, `AURADESK_R2_PUBLIC_URL` | Nguồn Cloud Theme Pack trên Cloudflare R2 (tùy chọn) |
| `AURADESK_R2_CACHE_MB` | Giới hạn cache theme cloud, mặc định 5120 |
| `AURADESK_DEV_PRO=1` | Mở nội dung Pro khi phát triển — chỉ có tác dụng ở bản debug |

Dữ liệu của ứng dụng:

- `%USERPROFILE%\.auradesk\` — tài sản Explorer cần đọc trực tiếp (hình nền, con trỏ, icon, âm thanh). Đặt ngoài `%LOCALAPPDATA%` để tránh MSIX filesystem virtualization.
- `%LOCALAPPDATA%\AuraDesk\` — cấu hình, backup/undo, log.

## An toàn & bảo mật

- Mọi thao tác ghi hệ thống đi qua một lớp giao dịch duy nhất: khóa chống ghi đồng thời, snapshot ghi atomic, tự rollback nếu lỗi giữa chừng.
- Content Security Policy chặt; mỗi cửa sổ có capability Tauri riêng và backend kiểm tra cửa sổ gọi lệnh.
- Chống path traversal, zip bomb, SSRF khi tải hình nền từ URL, và INI injection trong `desktop.ini`.

Phát hiện lỗ hổng? Vui lòng báo riêng qua [GitHub Security Advisories](https://github.com/hoangmanhtruong-dev/auradesk_app/security/advisories/new) thay vì mở issue công khai.

## Về mã nguồn công khai

Repo này là bản mã nguồn công khai của AuraDesk. Phần xác thực bản quyền Microsoft Store được thay bằng bản rút gọn: mọi người dùng ở gói Free và không có luồng mua hàng. Mọi tính năng cá nhân hóa còn lại giữ nguyên như bản phát hành.

## Lịch sử phiên bản

Xem [CHANGELOG.md](CHANGELOG.md) và trang [Releases](https://github.com/hoangmanhtruong-dev/auradesk_app/releases).

## Giấy phép

Phát hành theo [giấy phép MIT](LICENSE).
