# Kiến Trúc Kỹ Thuật (Architecture Specification) - OmniWidget

Tài liệu này mô tả chi tiết kiến trúc phần mềm, cơ chế quản lý cửa sổ cấp thấp trên Windows 11, luồng dữ liệu, cơ chế kết xuất (render) và quản lý bộ nhớ của dự án **OmniWidget**.

---

## 1. Sơ Đồ Kiến Trúc Tổng Thể (System Architecture)

```mermaid
graph TD
    subgraph OS_Hardware["Windows 11 OS & Hardware Layer"]
        DWM["Desktop Window Manager (DWM / Acrylic / Mica)"]
        Win32API["User32 / Shell32 / DwmApi (Win32 Hooks)"]
        StorePlatform["Microsoft Store Services (StoreContext)"]
        Display["Multi-Monitor & DPI Scaling Engine"]
    end

    subgraph Core_Engine["OmniWidget.Core"]
        Windowing["Windowing Manager\n(ToolWindow, Win+D Shield, Ghost Mode)"]
        Snapping["Smart Snapping & Grid Engine"]
        GamingDetector["Zero-Resource Gaming Mode Detector"]
        Chameleon["Chameleon Color Engine (Wallpaper Extraction)"]
    end

    subgraph UI_System["OmniWidget.UI"]
        GlassCtrl["GlassContainer (Acrylic/Mica)"]
        ThemeMgr["Theme Manager (Fluent/Pixel/Cyberpunk)"]
        Controls["BaseWidgetWindow & WidgetCard"]
    end

    subgraph Store_System["OmniWidget.Store"]
        LicenseMgr["License Manager (StoreAppLicense & Cache)"]
        TrialEngine["15-Minute Live Preview Engine"]
        Catalog["Product Add-ons Catalog"]
    end

    subgraph Packs_Layer["OmniWidget.Packs (Modular)"]
        BasePack["Base Pack (Free Clocks, Notes, Weather)"]
        ProdPack["Productivity Pack (Pomodoro, To-Do, Calendar)"]
        PCMasterPack["PC Master Pack (Hardware Monitor, Audio Hub)"]
        CozyPack["Cozy Aesthetic Pack (Flip Clock, Polaroid, Bonsai)"]
        FinancePack["Finance Pack (Market Ticker, Currency, World Time)"]
        StudyLocalPack["Study & Local Pack (Lịch Âm, Deadline, TKB)"]
    end

    subgraph Widget_Board["OmniWidget.WidgetBoard"]
        AdaptiveProvider["Windows 11 Widget Board Provider (Win + W)"]
    end

    Win32API --> Windowing
    Win32API --> GamingDetector
    Display --> Snapping
    StorePlatform --> LicenseMgr

    Windowing --> UI_System
    GamingDetector --> Packs_Layer
    Chameleon --> ThemeMgr

    LicenseMgr --> Packs_Layer
    TrialEngine --> Packs_Layer

    UI_System --> Packs_Layer
    Packs_Layer --> AdaptiveProvider
```

---

## 2. Quản Lý Cửa Sổ Cấp Thấp (Win32 Windowing Engine)

Để đạt được trải nghiệm widget hòa nhập hoàn toàn vào màn hình Desktop mà không gây cản trở công việc của người dùng, `OmniWidget.Core.Windowing` triển khai các cơ chế Win32 đặc thù:

### 2.1. Cờ Cửa Sổ `WS_EX_TOOLWINDOW` & `WS_EX_NOACTIVATE`
- **Ẩn khỏi Taskbar & Alt+Tab**: Khi tạo cửa sổ WinUI 3 (thông qua `AppWindow` hoặc `HWND`), hệ thống can thiệp vào `GWL_EXSTYLE` và thêm cờ `WS_EX_TOOLWINDOW`:
  ```csharp
  var exStyle = PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
  exStyle |= (int)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
  PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, exStyle);
  ```
- **Không Cướp Tiêu Điểm (`WS_EX_NOACTIVATE`)**: Giúp người dùng click vào các nút điều khiển nhanh trên widget (như Next bài hát, Pause Pomodoro) mà cửa sổ soạn thảo văn bản hoặc IDE đang làm việc không bị mất focus.

### 2.2. Cơ Chế Chống Thu Nhỏ Khi Bấm `Win + D` (Desktop Pinning Shield)
- **Vấn đề**: Khi người dùng nhấn tổ hợp phím `Win + D` (Show Desktop), Windows sẽ gửi tín hiệu thu nhỏ (minimize) hoặc giấu toàn bộ các cửa sổ trên màn hình. Các widget nổi thông thường sẽ biến mất, gây đứt gãy trải nghiệm.
- **Giải pháp kỹ thuật của OmniWidget**:
  1. **Gắn vào Lớp Nền Desktop (Parenting to WorkerW)**:
     - Windows Explorer sử dụng cửa sổ `Progman` hoặc `WorkerW` để vẽ hình nền và các icon Desktop.
     - Ứng dụng tìm handle của `WorkerW` nằm ngay sau `SHELLDLL_DefView` bằng hàm `FindWindowEx` và `EnumWindows`.
     - Sử dụng `PInvoke.SetParent(widgetHwnd, workerWHwnd)` để biến widget thành con trực tiếp của lớp nền Desktop. Khi đó, lệnh `Win + D` chỉ thu nhỏ các ứng dụng thông thường, widget vẫn nằm cố định trên hình nền.
  2. **Phương án Z-Order Lock (`HWND_BOTTOM`)**:
     - Bắt thông điệp Win32 `WM_WINDOWPOSCHANGING` thông qua Subclassing (`SetWindowSubclass`).
     - Khi phát hiện cửa sổ bị đẩy khỏi vị trí đáy hoặc nhận thông điệp `WM_SHOWWINDOW(SW_PARENTCLOSING)`, hủy bỏ thao tác ẩn và định vị lại z-order ở mức `HWND_BOTTOM` ngay trên icon desktop.

### 2.3. Chế Độ Xuyên Thấu (Ghost Mode / Click-Through)
- Khi người dùng muốn xem widget như một phần của hình nền mà không sợ vô tình click chuột làm lệch vị trí:
  ```csharp
  public void EnableGhostMode(IntPtr hwnd)
  {
      var exStyle = PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
      exStyle |= (int)(WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_LAYERED);
      PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, exStyle);
  }

  public void DisableGhostMode(IntPtr hwnd)
  {
      var exStyle = PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
      exStyle &= ~(int)WINDOW_EX_STYLE.WS_EX_TRANSPARENT;
      PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, exStyle);
  }
  ```
- Thoát Ghost Mode: Người dùng sử dụng phím tắt toàn cục (`Ctrl + Alt + W`) hoặc click chuột phải vào icon ứng dụng dưới khay hệ thống (System Tray).

### 2.4. Smart Snapping & Bắt Dính Mép Màn Hình
- Khi người dùng kéo thả widget:
  - Hệ thống tính toán tọa độ biên giới hạn (`WorkArea`) của từng màn hình thông qua `GetMonitorInfo`.
  - Ngưỡng bắt dính (Snap Threshold): `12 DIPs`.
  - Khi khoảng cách giữa mép widget với cạnh màn hình hoặc mép của một widget khác <= 12 DIPs, tọa độ sẽ tự động nhảy (snap) chính xác vào vị trí lưới.

---

## 3. Cơ Chế Tiết Kiệm Tài Nguyên (Zero-Resource Gaming Mode)

```mermaid
sequenceDiagram
    participant User as Người Dùng
    participant OS as Windows DWM / Foreground Window
    participant GM as GamingModeService
    participant Widget as Widget ViewModels
    participant Render as Composition Rendering Pipeline

    User->>OS: Mở Game / Ứng dụng Fullscreen (CS:GO, Photoshop...)
    loop Polling / WinEventHook (Mỗi 1000ms)
        GM->>OS: Kiểm tra cửa sổ Foreground (GetForegroundWindow)
        OS-->>GM: Trả về HWND và Window Rect
        GM->>GM: Đối chiếu Rect với Monitor Bounds
    end
    GM->>GM: Xác nhận Fullscreen App Active = TRUE
    GM->>Widget: Phát sự kiện StateChanged (IsFullscreen = true)
    Widget->>Widget: Stop Timers & Data Fetching
    Widget->>Render: Ngắt Canvas Redraw & Storyboards
    Note over Widget,Render: Mức tiêu thụ CPU/GPU giảm về đúng 0.0%

    User->>OS: Thoát Game / Thu nhỏ về Desktop
    GM->>OS: Kiểm tra Foreground Window
    OS-->>GM: Cửa sổ thông thường
    GM->>Widget: Phát sự kiện StateChanged (IsFullscreen = false)
    Widget->>Widget: Restart Timers & Fetch Fresh Data
    Widget->>Render: Khôi phục Render Pipeline
```

### 3.1. Thuật Toán Nhận Diện Cửa Sổ Fullscreen
- Lắng nghe thông qua kết hợp giữa:
  1. Hook `SetWinEventHook` với sự kiện `EVENT_SYSTEM_FOREGROUND`.
  2. Fallback Timer quét mỗi `1000ms`:
     - Lấy `HWND fgHwnd = GetForegroundWindow()`.
     - Lấy kích thước `GetWindowRect(fgHwnd, out RECT appRect)`.
     - Lấy thông tin màn hình chứa cửa sổ `MonitorFromWindow(fgHwnd, MONITOR_DEFAULTTONEAREST)`.
     - Nếu `appRect` bao phủ hoàn toàn `monitorRect` và class name khác `Progman` / `WorkerW`, hệ thống xác định trạng thái **FULLSCREEN_ACTIVE**.

---

## 4. Quản Lý Bộ Nhớ & Vòng Đời Kết Xuất (Memory & Rendering)

### 4.1. Ngân Sách Bộ Nhớ (Memory Budget)
| Thành Phần | Baseline RAM Mục Tiêu | Max Cho Phép |
| :--- | :--- | :--- |
| **Core App + Shell Tray** | 20 MB | 30 MB |
| **Mỗi Widget Nhỏ (1x1, 2x1)** | 3 – 5 MB | 8 MB |
| **Mỗi Widget Lớn (Ảnh/Biểu đồ)**| 8 – 12 MB | 18 MB |
| **Tổng Hệ Thống (Chạy 5 Widget)**| **35 – 50 MB** | **< 65 MB** |

### 4.2. Chiến Lược Giải Phóng Tài Nguyên
- **Hình ảnh**: Sử dụng cơ chế downsampling ngay tại luồng I/O:
  ```csharp
  var decoder = await BitmapDecoder.CreateAsync(stream);
  var transform = new BitmapTransform() { 
      ScaledWidth = (uint)(targetDipWidth * dpiScale), 
      ScaledHeight = (uint)(targetDipHeight * dpiScale) 
  };
  ```
- **Hủy kết nối sự kiện**: Tất cả các View khi bị Remove hoặc ẩn phải gọi `UnregisterEvents()` để tránh rò rỉ bộ nhớ qua Delegate References.

---

## 5. Chameleon Color Engine (Đồng Bộ Màu Hình Nền)

- Sử dụng Windows Shell API để lấy đường dẫn file ảnh hình nền Desktop hiện tại:
  `SystemParametersInfo(SPI_GETDESKWALLPAPER)`.
- Sử dụng thuật toán k-means clustering trên kích thước ảnh thu nhỏ (`64x64 pixels`) để trích xuất 3 màu chủ đạo:
  1. `DominantAccentColor`: Dùng làm viền sáng hoặc thanh tiến trình.
  2. `SurfaceColor`: Dùng làm màu phủ kính mờ.
  3. `HighContrastTextColor`: Tự động tính toán độ tương phản (WCAG 2.1) để chọn màu chữ Trắng hoặc Đen phù hợp, đảm bảo luôn đọc được rõ ràng.
