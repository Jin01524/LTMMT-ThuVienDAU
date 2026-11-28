# Thiết kế UI/UX — Thư viện DAU

**Màu chủ đạo:** trắng + `#b8240b`. Menu dùng chữ, đã bỏ icon. **Font:** Roboto nhúng offline. **Logo:** ảnh trường do bạn cung cấp.

**Ngày nghiên cứu:** 28/11/2026. **Căn cứ mã nguồn:** `origin/main` tại `276dd3e`.

## Xem ngay

Mở **index.html** bằng Edge hoặc Chrome. Không cần cài thư viện, không cần chạy server.

Thanh màu đỏ ở trên cùng là công cụ **xem bản mẫu**, không thuộc giao diện đăng nhập thật:

1. Chọn vai trò để xem đúng menu của Thủ thư, Biên mục, Quản lý, Quản trị hoặc Độc giả.
2. Chọn tình huống để thử mất kết nối, chưa rõ kết quả giao dịch hoặc khoản mượn mới khi kiểm kê.
3. Chọn **Đặt lại bản mẫu** để trở về dữ liệu ban đầu.

Mã trường thử: `SV0001`, `SV0002`, `GV0001`. Mã sách thử: `S0001`, `S0002`, `S0003`, `S0004`.
Đây là dữ liệu giả lập; không nhập mật khẩu thật hoặc dữ liệu độc giả thật.

## Phạm vi bàn giao

- **32 màn hình / chế độ xem**, bao phủ **27 module có giao diện nghiệp vụ**.
- `TC-01` là phần tích hợp giao diện/bản cài; `TC-02` là kiểm thử/demo. Hai module này được ánh xạ sang công việc triển khai và kế hoạch nghiệm thu, không tạo màn hình nghiệp vụ giả cho chúng.
- Prototype có thể thao tác các luồng mượn, gia hạn, khóa đăng nhập, kiểm kê, thanh lý, thu tiền, phòng đọc, nhập danh sách và phục hồi giả lập.
- Các ô tìm kiếm, tải tệp và báo cáo ở một số màn hình chỉ minh họa biểu mẫu/điểm tương tác. Không có kết nối TCP, MySQL, đọc tệp trường hoặc kiểm tra MARC thật.
- **Chưa thay đổi code WinForms hoặc database, chưa commit/push bộ thiết kế.**

## Các tệp chính

| Tệp / thư mục | Nội dung |
| --- | --- |
| `index.html`, `styles.css`, `app.js` | Prototype chạy offline, không có dependency bên ngoài |
| `NGHIEN_CUU_VA_THIET_KE.md` | Căn cứ nghiên cứu, đánh giá UI hiện có, quy tắc giao diện và hướng triển khai WinForms |
| `DOI_CHIEU_CODE.md` | Kết quả đối chiếu từng module với commit main, các điểm đã sửa và giới hạn còn lại |
| `DANH_MUC_MAN_HINH.md` | Màn hình, vai trò, module và giới hạn của từng phần |
| `screen-map.json` | Danh mục màn hình có cấu trúc để nhóm đối chiếu |
| `assets/` | Logo gốc, font Roboto nhúng offline, giấy phép và nguồn font |
| `design-tokens.json` | Màu, font, kích thước và trạng thái dùng chung |
| `KE_HOACH_THU_NGHIEM_NGUOI_DUNG.md` | Các bài thử với nhân sự có trình độ tin học cơ bản |
| `KIEM_TRA_MENU.json` | Kiểm tra phân cấp, thao tác bàn phím và giữ trạng thái menu mở/thu gọn |
| `KIEM_TRA_PROTOTYPE.json` | Kết quả kiểm tra tự động, có ghi rõ phạm vi |
| `anh_xem_truoc/` | Ảnh chụp prototype sau khi kiểm tra |
| `stitch/` | Thông tin dự án và màn hình tham khảo dựng qua MCP |

## Xem mẫu qua Stitch

[Dự án thiết kế Thư viện DAU trên Stitch](https://stitch.withgoogle.com/projects/8155700177663323481).

Đã đồng bộ **5 mẫu tĩnh đã rà soát**, gồm HTML trình bày và PNG 1366×768: mượn sách,
trang làm việc quản lý, biên mục, đăng nhập độc giả và kiểm kê. Canvas mở ra chỉ hiện bộ đã duyệt;
các bản nháp ban đầu được ẩn. Các mẫu tĩnh này không có logic giao dịch.

Người dùng đã xác nhận riêng việc gửi prompt và việc đồng bộ 5 HTML/5 ảnh. Không gửi source C#,
app.js của prototype, mật khẩu, database hoặc hồ sơ trường thật. Thông tin resource nằm trong
`stitch/manifest.json`. Bộ prototype tương tác đầy đủ 32 màn hình vẫn chạy bằng `index.html` local.

## Kiểm tra đã thực hiện

Đã chạy kiểm tra bằng Chromium/Playwright có sẵn trên máy, không thêm package vào solution .NET:

- Mở các màn hình được phép của cả 5 vai trò tại 1366×768, 1280×720 và 1024×640.
- 20 nhóm kiểm tra (gồm logo/Roboto offline): luồng chính, trùng nhan đề đang mượn/đang chọn, hai loại khóa, kiểm kê, duyệt/chốt thanh lý một bước, hủy phiếu đã thu, và trạng thái mất mạng.
- Kiểm tra các cặp màu chữ chính với nền; kết quả chi tiết trong JSON.
- Đây **không phải** kiểm thử ứng dụng thật, thiết bị quét/in thật hoặc chứng nhận WCAG.
- Chưa có buổi thử với cán bộ thư viện; kế hoạch thử đã chuẩn bị riêng.

Khi triển khai, giữ kiến trúc C# WinForms + TCP hiện có. HTML này dùng để duyệt luồng và bố cục,
không yêu cầu đổi dự án sang web hoặc dùng WebView để bọc toàn bộ ứng dụng.

## Kết luận đối chiếu

Đã sửa những chỗ sai về luồng, quyền và các trường chính so với `origin/main` tại commit nêu trên. Bao phủ module không đồng nghĩa mỗi thao tác đã có logic hoàn chỉnh trong HTML: tìm kiếm, nhập tệp, phân trang, báo cáo, tính phạt và kiểm MARC thật còn cần ghép service hiện có. Cấp tài khoản nhân viên trong code hiện chưa bắt buộc gắn hồ sơ trường; đó là chênh lệch giữa code và quyết định nghiệp vụ trước đây, cần nhóm thống nhất khi sửa C#.

### Menu phẳng theo ảnh đã chốt

Bỏ khung và bo góc ở menu. Nhóm cha là dòng chữ in hoa với đường phân cách ngang mảnh; mục con thụt vào. Mục đang chọn dùng chữ đỏ trên nền trắng, không hộp màu hay đường nhánh. Mở/thu gọn bằng dấu chỉ hướng nhỏ; giữ trạng thái mở khi thao tác. Thanh bên 256px (224px khi cửa sổ nhỏ).
### Bản WinForms đã triển khai

Bản mẫu HTML này vẫn dùng dữ liệu giả lập. Giao diện C# đã được triển khai riêng trong solution; xem [bàn giao và kết quả kiểm tra](../../tai_lieu/UI_UX_WinForms.md) và [ảnh control thật](../kiem_thu_ui_native/tong_quan.html).
