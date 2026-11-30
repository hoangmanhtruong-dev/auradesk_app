# Quy Chuẩn Thiết Kế & Giao Diện Widget (Widget Specification) - OmniWidget

Tài liệu này xác lập quy chuẩn thiết kế, hệ thống kích thước lưới, bảng màu, hành vi tương tác và độ tương thích DPI cho mọi widget trong dự án **OmniWidget**.

---

## 1. Hệ Thống Lưới & Kích Thước Chuẩn (Grid System in DIPs)

### 1.1. Nguyên Tắc Đơn Vị Đo Lường: Effective Pixels (DIPs)
> **BẮT BUỘC**: Tất cả kích thước trong mã nguồn XAML, tính toán logic và định nghĩa layout phải được biểu diễn bằng **DIPs (Device Independent Pixels / Effective Pixels)**. Tuyệt đối không sử dụng Physical Pixels cố định.

- **Đơn vị ô cơ sở (Base Cell)**: `80 x 80 DIPs`.
- **Khoảng cách lưới (Grid Gap)**: `12 DIPs`.
- **Công thức tính kích thước Widget**:
  $$\text{Width} = (\text{Columns} \times 80) + ((\text{Columns} - 1) \times 12)$$
  $$\text{Height} = (\text{Rows} \times 80) + ((\text{Rows} - 1) \times 12)$$

### 1.2. Bảng Kích Thước Chuẩn & Bảng Quy Đổi DPI

| Tên Kích Thước | Tỷ Lệ Lưới | DIPs (WxH) | 100% DPI (1.0x) | 125% DPI (1.25x) | 150% DPI (1.5x) | 200% DPI (2.0x) | Ví Dụ Sử Dụng |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Small** | 1x1 | `80 x 80` | 80 x 80 px | 100 x 100 px | 120 x 120 px | 160 x 160 px | Đồng hồ mini, Tỷ giá 1 cặp, Icon Pet |
| **Medium** | 2x1 | `172 x 80` | 172 x 80 px | 215 x 100 px | 258 x 120 px | 344 x 160 px | Thời tiết mini, Pomodoro compact, Xung nhịp CPU |
| **Medium Square** | 2x2 | `172 x 172` | 172 x 172 px | 215 x 215 px | 258 x 258 px | 344 x 344 px | Flip Clock cổ điển, Polaroid Photo, Bonsai |
| **Wide Banner** | 4x1 | `356 x 80` | 356 x 80 px | 445 x 100 px | 534 x 120 px | 712 x 160 px | World Time Slider, Audio & Media Hub |
| **Large** | 4x2 | `356 x 172` | 356 x 172 px | 445 x 215 px | 534 x 258 px | 712 x 344 px | Lịch Âm chi tiết, Smart To-Do, Ticker thị trường |

---

## 2. Ngôn Ngữ Thiết Kế & Visual Tokens

### 2.1. Bo Góc (Corner Radius)
- **Kích thước Small (1x1)**: `8 DIPs`.
- **Kích thước Medium, Wide, Large (2x1, 2x2, 4x1, 4x2)**: `12 DIPs`.
- **Cửa sổ mẹ (Outer Window)**: Phải khớp chính xác với bo góc của `GlassContainer` bên trong để không bị răng cưa ở 4 góc.

### 2.2. Hiệu Ứng Nền Kính Mờ (Glass Backdrop)
- **DesktopAcrylic Backdrop**:
  - `AcrylicOpacity`: `0.65` (Cho phép nhìn mờ hình nền Desktop bên dưới).
  - `TintLuminosityOpacity`: `0.80`.
  - `FallbackColor`: `#202020` (Dark) hoặc `#F3F3F3` (Light) khi máy tính ở chế độ Battery Saver.
- **Mica / Mica Alt Backdrop**: Sử dụng làm tùy chọn cho các widget có phong cách thanh lịch hiện đại của Windows 11.

### 2.3. Hệ Thống 4 Bộ Giao Diện Chủ Đề (Themes)

```mermaid
graph LR
    A[Theme Manager] --> B[Fluent Modern\nKính mờ Acrylic + Bo góc 12px]
    A --> C[Minimalist Mono\nTrắng/Đen tương phản cao + Viền siêu mảnh]
    A --> D[Retro Pixel\nFont Bitmap + Khung viền pixel art]
    A --> E[Cyberpunk Neon\nNền tối sâu + Viền phát sáng Neon Glow]
```

1. **Fluent Modern (Mặc định)**:
   - Nền: Kính mờ Acrylic với hiệu ứng phản quang khi rê chuột.
   - Viền: `1 DIP` với brush bán trong suốt `rgba(255, 255, 255, 0.12)`.
   - Chữ: Font chuẩn Windows `Segoe UI Variable`.
2. **Minimalist Mono**:
   - Dành cho dân lập trình và tối giản bàn làm việc.
   - Nền mờ đục đơn sắc (Monochrome), không bóng đổ, tối đa hóa độ tập trung.
3. **Retro Pixel**:
   - Dành cho Cozy Aesthetic Pack và Retro Flip Clock.
   - Font chữ bitmap (ví dụ: *Press Start 2P* hoặc *VT323*).
   - Bo góc: `0 DIPs`, viền dày `2 DIPs` với phong cách pixel 8-bit.
4. **Cyberpunk Neon**:
   - Dành cho PC Master Pack và Game thủ.
   - Điểm nhấn viền dạ quang (Cyan `#00FFFF`, Magenta `#FF007F`, Neon Green `#39FF14`).

---

## 3. Cấu Trúc Thành Phần Chuẩn (Component Anatomy)

Mỗi widget bao gồm các tầng phân lớp trực quan sau:

```text
+-------------------------------------------------------------+
| [Icon] TÊN WIDGET (8pt, Semibold, Mờ)          [Pin] [Ghost] [x] |  <- Header Bar (Hiện khi Hover)
+-------------------------------------------------------------+
|                                                             |
|                                                             |
|                    VÙNG NỘI DUNG CHÍNH                      |
|                  (Content Canvas - XAML)                    |
|                                                             |
|                                                             |
+-------------------------------------------------------------+
| [Dùng thử: 12:45]                           [Quick Action]  |  <- Footer / Badge dùng thử
+-------------------------------------------------------------+
```

1. **Header Bar**: Ẩn mặc định để đảm bảo tính thẩm mỹ tối đa. Tự động mờ hiện (Fade-in 150ms) khi con trỏ chuột di vào vùng biên trên của widget. Chứa nút Ghim (Pin), Nút Ghost Mode, và Cài đặt nhanh.
2. **Content Canvas**: Khu vực hiển thị thông tin chính của từng loại widget.
3. **Trial Watermark / Badge**: Chỉ xuất hiện đối với widget thuộc gói trả phí đang trong thời gian 15 phút Live Preview.

---

## 4. Hành Vi Tương Tác & Trạng Thái Cửa Sổ (Interaction & States)

### 4.1. Trạng Thái Mặc Định (Idle)
- Nằm cố định trên nền Desktop.
- Không nhận focus bàn phím để không ảnh hưởng đến ứng dụng làm việc khác.

### 4.2. Trạng Thái Kéo Thả & Snapping (Drag & Snap)
- Người dùng có thể nhấn giữ chuột trái tại bất kỳ vùng trống nào trên widget để di chuyển.
- Khi mép widget đến gần cạnh màn hình hoặc widget khác trong phạm vi `12 DIPs`:
  - Hiển thị thanh dẫn hướng căn lề bán trong suốt (Snapping Guide Line).
  - Tự động bắt dính chính xác vào đường lưới.

### 4.3. Chế Độ Xuyên Thấu (Ghost Mode)
- Khi kích hoạt:
  - Cửa sổ chuyển cờ Win32 sang `WS_EX_TRANSPARENT`.
  - Chuột click qua hoàn toàn, thao tác quét chọn file hay mở icon trên desktop bên dưới hoạt động bình thường.
  - Phím tắt phục hồi: `Ctrl + Alt + W`.

### 4.4. Đóng Băng Tiết Kiệm Năng Lượng (Frozen Mode)
- Khi Gaming Detector báo `IsFullscreenAppActive == true`:
  - Mọi hoạt ảnh và timer ngừng hoàn toàn.
  - Màn hình render giữ nguyên frame tĩnh cuối cùng hoặc ngắt render surface.
