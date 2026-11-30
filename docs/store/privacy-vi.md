# Chính sách quyền riêng tư của AuraDesk

> **Ghi chú phát hành:** Thay thế các mục trong ngoặc vuông `[...]` bằng thông tin pháp lý và URL HTTPS công khai của đơn vị phát hành trước khi nộp Microsoft Store.

**Ngày hiệu lực:** [NGÀY PHÁT HÀNH]  
**Đơn vị phát hành:** MTD Studio (`[TÊN PHÁP LÝ ĐẦY ĐỦ]`)  
**Liên hệ hỗ trợ & quyền riêng tư:** `[EMAIL HỖ TRỢ]`  
**URL công bố:** `[URL HTTPS CÔNG KHAI CỦA CHÍNH SÁCH]`

---

## 1. Dữ liệu lưu trữ trên thiết bị

AuraDesk hoạt động chủ yếu cục bộ trên máy tính Windows của bạn và **không** yêu cầu tạo tài khoản, đăng nhập hay thu thập dữ liệu định danh cá nhân về máy chủ của nhà phát hành.

- **Cấu hình & bản sao lưu cục bộ (`%LOCALAPPDATA%\AuraDesk`):** Lưu thiết lập ứng dụng, danh sách preset cá nhân, bản sao lưu trạng thái gốc của Windows (`backup_state.json`, `undo_state.json`) để phục vụ Hoàn tác (Undo) và Khôi phục gốc (Panic Revert), bộ nhớ đệm nội dung tải về, nhật ký chẩn đoán (`logs\auradesk.log`) và trạng thái bản quyền/dùng thử 7 ngày được mã hóa bằng **Windows DPAPI** gắn với tài khoản Windows hiện tại.
- **Tài sản cá nhân hóa ngoài sandbox (`%USERPROFILE%\.auradesk`):** Lưu bản sao các tệp hình nền, bộ con trỏ chuột (`.cur`), biểu tượng thư mục (`.ico`), bộ âm thanh hệ thống (`.wav`) và hình nền nhập từ `.aurapack` để Windows Explorer và các tiến trình hệ thống ngoài gói MSIX đọc được ổn định.
- **Tệp do người dùng chọn:** Khi bạn chọn hình nền, chọn thư mục đổi icon, nhập/xuất tệp `.aurapack` hoặc kéo thả tệp vào Drop Shelf, ứng dụng chỉ xử lý cục bộ đường dẫn và nội dung tệp bạn chủ động cung cấp.

---

## 2. Quyền truy cập API hệ thống & xử lý nền (100% cục bộ)

Để cung cấp các tính năng cá nhân hóa thông minh, AuraDesk sử dụng các API chuẩn của Windows **chỉ xử lý trong bộ nhớ (RAM) trên máy và tuyệt đối không gửi dữ liệu ra ngoài thiết bị**:

- **Giám sát tên tiến trình cửa sổ đang hoạt động (`SetWinEventHook`, `OpenProcess`, `QueryFullProcessImageNameW`):** Dùng cho tính năng *App-Linked Profiles* (tự đổi bộ phối theo ứng dụng đang mở như VS Code, Word) và *Game Mode / Fullscreen Freeze* (phát hiện ứng dụng toàn màn hình để tạm dừng hoạt ảnh/ẩn Floating Island). Ứng dụng **không** đọc nội dung cửa sổ, **không** ghi lại lịch sử sử dụng ứng dụng xuống đĩa và **không** truyền tên tiến trình qua mạng.
- **Đo thời gian không thao tác (`GetLastInputInfo`):** Dùng cho tính năng *Smart OLED Care* để đếm số giây máy nhàn rỗi và tự động ẩn biểu tượng desktop chống lưu ảnh (burn-in). Ứng dụng **không** ghi lại phím bấm (không phải keylogger) hay vị trí chuột.
- **Đọc trạng thái trình phát đa phương tiện (`Windows SMTC / Media.Control`):** Hiển thị tiêu đề bài hát, nghệ sĩ và trạng thái phát/tạm dừng trên Dynamic Island. Dữ liệu chỉ giữ tạm trong giao diện, không lưu trữ và không gửi đi đâu.
- **Giả lập phím điều khiển cục bộ (`keybd_event`):** Chỉ kích hoạt khi bạn chủ động bấm nút điều khiển nhạc/âm lượng trên Dynamic Island hoặc bấm dán nhanh (`Ctrl + V`) một mục trong tab Clipboard.
- **Khay nhớ tạm (Clipboard):** Tab Clipboard đọc văn bản từ khay nhớ tạm khi tab đang mở và cửa sổ đang có tiêu điểm. Lịch sử tối đa 20 mục chỉ lưu trong RAM của tiến trình và bị xóa sạch khi bạn bấm *Xóa lịch sử* hoặc thoát hẳn ứng dụng từ khay hệ thống (lưu ý: bấm nút đóng `✕` trên cửa sổ chính sẽ thu nhỏ ứng dụng xuống khay hệ thống; chọn **Thoát ứng dụng** ở khay hệ thống để kết thúc hoàn toàn tiến trình).

---

## 3. Kết nối mạng bên thứ ba

- **Dữ liệu thời tiết:** AuraDesk truy vấn dịch vụ thời tiết công khai của Viện Khí tượng Na Uy — MET Norway (api.met.no) — khi khởi động và theo chu kỳ bạn chọn (15 / 30 / 60 phút), có tôn trọng thời hạn cache của máy chủ. Yêu cầu chỉ gồm tọa độ (vĩ độ, kinh độ, làm tròn 4 chữ số thập phân) của thành phố bạn chọn (mặc định Hà Nội) và chuỗi định danh ứng dụng `AuraDesk/<phiên bản>` kèm đường dẫn trang AuraDesk trên Microsoft Store, theo yêu cầu của nhà cung cấp. Nhà cung cấp nhận địa chỉ IP và siêu dữ liệu kết nối kỹ thuật để trả về kết quả. Dữ liệu thời tiết được cấp phép CC BY 4.0. Xem [Điều khoản dịch vụ của MET Norway](https://docs.api.met.no/doc/TermsOfService).
- **Nội dung trực tuyến & tải hình nền qua URL:** Khi bạn chủ động tải bộ phối từ nguồn Cloudflare R2 đã cấu hình hoặc dán URL ảnh HTTPS để đặt làm hình nền, ứng dụng gửi yêu cầu HTTPS trực tiếp tới máy chủ chứa nội dung đó. Chính sách quyền riêng tư của bên vận hành máy chủ đích áp dụng cho kết nối đó.
- **Microsoft Store & WebView2:** Microsoft quản lý phân phối ứng dụng, xác thực bản quyền/mua hàng (`Windows.Services.Store.StoreContext`) và cung cấp Microsoft Edge WebView2 Runtime theo [Tuyên bố quyền riêng tư của Microsoft](https://www.microsoft.com/privacy/privacystatement).

---

## 4. Kiểm soát và xóa dữ liệu

Bạn có toàn quyền kiểm soát dữ liệu trên máy:
1. Dùng các công cụ tích hợp trong AuraDesk để xóa lịch sử Clipboard, dọn sạch bộ nhớ đệm Cloud Cache, xóa preset cá nhân hoặc bấm **Cài đặt → Khôi phục gốc (Panic Revert)** trước khi gỡ cài đặt để trả toàn bộ thiết lập Windows HKCU về trạng thái ban đầu.
2. Khi gỡ cài đặt gói MSIX, Windows sẽ tự động dọn dữ liệu nằm trong vùng lưu trữ của gói; bạn có thể xóa thêm thư mục `%USERPROFILE%\.auradesk` nếu muốn gỡ bỏ hoàn toàn các tệp tài sản đã xuất.

Mọi câu hỏi về quyền riêng tư vui lòng gửi về `[EMAIL HỖ TRỢ]`.
