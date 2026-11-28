# Đối chiếu UI/UX với code trên repo

**Ngày:** 28/11/2026. **Nhánh tham chiếu:** `origin/main`.
**Commit:** [276dd3e7714e1c70182f22332216a041a8b07d20](https://github.com/Jin01524/LTMMT-ThuVienDAU/commit/276dd3e7714e1c70182f22332216a041a8b07d20).

Đã lấy snapshot client/server từ commit main để tránh bỏ sót form mới của TV1 trong nhánh làm việc local. Không sửa C#, SQL, nhánh Git hoặc dữ liệu thật trong lượt thiết kế này.

## Kết luận

Bản mẫu cũ chưa khớp hoàn toàn. Đã sửa các lệch quan trọng về quyền, thứ tự giao dịch và trường nhập. Bản mới bao phủ 27 module chức năng bằng 32 chế độ xem; TC-01/TC-02 là công việc tích hợp/kiểm thử. Đây là mức bao phủ thiết kế, không phải chứng nhận mọi tính năng trong HTML đã tương đương ứng dụng thật.

Menu đã bỏ icon và lối tắt trang làm việc dùng chữ. Đã thêm logo gốc người dùng cung cấp và đổi toàn bộ UI sang Roboto nhúng offline. Màu chủ đạo **trắng và #b8240b**, hover #941c08, nền chọn #fff0eb. Màu thành công/cảnh báo/lỗi dùng kèm nhãn; không dựa riêng vào màu.

## Các lệch đã sửa

| Trước khi rà soát | Sau khi sửa |
| --- | --- |
| Thanh lý tách duyệt rồi chốt, có trạng thái đã duyệt/chưa chốt | Một quyết định Quản lý duyệt/chốt; nhập căn cứ; chỉ còn đề nghị, đã thanh lý, từ chối |
| Kiểm kê tính lại danh sách từ sách sẵn sàng; thiếu trạng thái bắt đầu | Giữ snapshot khi lập, bắt đầu kiểm/hủy, ghi vị trí thực tế, kết quả thừa/thiếu/hỏng/sai vị trí; chặn chốt khi sách chưa kiểm phát sinh mượn |
| Mất sách bị đẩy sang màn hình khác mà chưa đóng khoản mượn | Báo mất ngay trong danh sách trả; trạng thái MAT; xử lý vi phạm/bồi thường riêng |
| Chỉ chặn trùng nhan đề trong giỏ | Chặn cả nhan đề đã có khoản mượn mở; quá hạn/vi phạm đang chờ xử lý tiếp tục chặn mượn |
| Không cho hủy hiệu lực phiếu đã thu | Quản lý được hủy, giữ nguyên biên lai, không tự hoàn tiền hoặc mở quyền |
| Bản sách thiếu trường và cho sửa cả sách đang mượn | Thêm ký hiệu xếp giá, trạng thái/tình trạng, ngày nhập; bản đang mượn chỉ xem |
| Tài khoản nhân viên bắt buộc gắn hồ sơ, thiếu vai trò Quản trị | Theo form code: đủ 5 vai trò, xác nhận mật khẩu; chỉ Độc giả bắt buộc gắn hồ sơ |
| Góp ý thiếu đánh giá theo tài liệu, nhân viên không gửi được | Bổ sung tài liệu + điểm, nhân viên nhập phản hồi và xử lý, độc giả chỉ xem của mình |
| Báo cáo thiếu ngành/đối tượng Khác và sai ý nghĩa kỳ ngày | Độc giả: 5 đối tượng, khoa/ngành, ngày lọc nhật ký. Kho: lọc ngày nhập tùy chọn, loại Khác, DDC chính xác |
| Phục hồi nhập PHUC HOI | Đúng mẫu xác nhận server: PHUC_HOI + tên CSDL |

## Bảng đối chiếu toàn bộ module

| Module | Màn hình | Kết quả đối chiếu / phạm vi mẫu | Căn cứ code tại commit tham chiếu |
| --- | --- | --- | --- |
| HT-01 | Trang làm việc / kết nối | Menu theo vai trò, trạng thái client→server→DB; ẩn kỹ thuật trong mục hỗ trợ. Dashboard là bố cục đề xuất, không phải số liệu API. | [MainForm.cs:39](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/client/Modules/TV1_HuynhCongThu/HT-01/Views/MainForm.cs#L39) |
| HT-02 | Đăng nhập / cấp tài khoản / khóa đăng nhập | Đủ 5 vai trò, nhập lại mật khẩu; Độc giả bắt buộc gắn hồ sơ. Chỉ Biên mục khóa/mở đăng nhập, độc lập quyền mượn. | [AuthenticationService.cs:98](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/HT-02/Services/AuthenticationService.cs#L98) |
| HT-03 | Cấu hình / nhật ký | Cấu hình chỉ đọc theo API hiện có; không thêm nút lưu giả. Nhật ký xem chi tiết theo nhu cầu. | [SystemAdministrationService.cs:10](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/HT-03/Services/SystemAdministrationService.cs#L10) |
| HT-04 | Sao lưu / phục hồi | Câu xác nhận PHUC_HOI + tên CSDL; giữ bản sao an toàn, chặn ghi và yêu cầu đăng nhập lại theo server. Mẫu không phục hồi DB thật. | [DatabaseBackupService.cs:97](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/HT-04/Services/DatabaseBackupService.cs#L97) |
| DG-01 | Nhập danh sách trường | Quản lý: chọn tệp → xem trước hợp lệ/lỗi → xác nhận; 500 dòng/10 MiB; chung nguồn hồ sơ SV và cán bộ. | [ReaderImportService.cs:12](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/DG-01/Services/ReaderImportService.cs#L12) |
| DG-02 | Hồ sơ độc giả | Nhân viên xem hồ sơ, đối tượng, khoa/ngành, trạng thái, khoản mượn. Không xóa hồ sơ hoặc phát hành thẻ. | [ReaderManagementService.cs:13](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/DG-02/Services/ReaderManagementService.cs#L13) |
| DG-03 | Quyền mượn | Chỉ Quản lý khóa/mở quyền mượn có lý do; không đồng nhất khóa đăng nhập. Server quyết định đủ điều kiện mở/mượn. | [ReaderManagementService.cs:60](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV1_HuynhCongThu/DG-02/Services/ReaderManagementService.cs#L60) |
| BC-01 | Báo cáo độc giả | Đủ 5 đối tượng; khoa/ngành; ngày áp dụng cho nhật ký. Các tab thống kê/danh sách/nhật ký và cảnh báo giới hạn 5.000. | [ReaderReportForm.cs:59](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/client/Modules/TV1_HuynhCongThu/BC-01/Views/ReaderReportForm.cs#L59) |
| TL-01 | DDC23 | Thêm/sửa mã, mã cha, tên mục, nguồn, căn cứ ghép và vị trí tra; đối chiếu bản in tiếng Việt rút gọn; không gán mã theo ngành tự động. | [CatalogService.cs:37](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/Shared/CatalogService.cs#L37) |
| TL-02 | Đầu tài liệu | Loại Sách/Đồ án/Luận văn/Khác; ba trạng thái phân loại; vị trí tra; hiển thị nội bộ. Chuyển Dự kiến trước khi đổi mã đã xác nhận. | [CatalogService.cs:52](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/Shared/CatalogService.cs#L52) |
| TL-03 | Biên mục MARC | Nháp/kiểm tra tách riêng; nâng cao có Leader/008 và thêm/xóa/sắp xếp dòng; 082 bản rút gọn. Kiểm cấu trúc mẫu không thay validator. | [MarcService.cs:4](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/TL-03/MarcService.cs#L4) |
| TL-04 | Bản sách / vị trí | Bổ sung ký hiệu xếp giá, trạng thái, Tốt/Cũ/Hỏng, giá, ngày nhập; giữ đầu tài liệu khi sửa; bản đang mượn chỉ xem. Vị trí dãy/ngăn. | [CopyForm.cs:21](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/client/Modules/TV2_VoNgocBinh/TL-04/Views/CopyForm.cs#L21) |
| TL-05 | Đồ án / luận văn | Chọn đầu tài liệu đã có; ngành, khóa, nhiều người thực hiện/hướng dẫn; lưu trước khi đính kèm PDF; tối đa 20 MiB. | [ProjectService.cs:4](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/TL-05/ProjectService.cs#L4) |
| TL-07 | In nhãn | Nhãn ghép barcode + gáy, A4 hai cột; xem các bản được chọn; ràng buộc 1–40 ký tự ASCII in được. | [LabelForm.cs:4](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/client/Modules/TV2_VoNgocBinh/TL-07/Views/LabelForm.cs#L4) |
| KK-01 | Kiểm kê | Dự kiến → Đang kiểm → Hoàn tất hoặc Hủy; snapshot loại đang mượn/thanh lý; vị trí thực tế; khớp/sai vị trí/hỏng/thừa/thiếu; chặn khoản mượn mới chưa kiểm. | [StocktakeService.cs:2](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/KK-01/StocktakeService.cs#L2) |
| KK-02 | Thanh lý | Biên mục đề nghị; Quản lý duyệt/chốt trong một quyết định hoặc từ chối. Cần căn cứ; bản đang mượn bị chặn; liên kết kiểm kê chỉ dùng đợt hoàn tất. | [DisposalService.cs:21](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/KK-02/DisposalService.cs#L21) |
| BC-02 | Báo cáo kho | Loại có Khác, DDC chính xác, ngày nhập tùy chọn. Không lọc ngày = tồn kho hiện tại; không nhầm số đầu và số bản. | [StockReportService.cs:2](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV2_VoNgocBinh/BC-02/StockReportService.cs#L2) |
| LT-01 | Mượn sách | Định danh trường; chặn trùng nhan đề trong giỏ và khoản đang mượn; hạn mức 2/10 hoặc 3/15; hiển thị giờ/cutoff theo nội quy, server kiểm thời điểm. | [LoanService.cs:40](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/LT-01/LoanService.cs#L40) |
| LT-02 | Trả sách | Quét barcode/ĐKCB, thêm danh sách, ghi chú; bình thường/hỏng/báo mất; có thể trả một phần phiếu, không thu tiền trong bước trả. | [LoanService.cs:85](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/LT-01/LoanService.cs#L85) |
| LT-03 | Gia hạn | Nhập ngày mới, căn cứ, xác nhận không có người khác đăng ký; không tự đặt số lần/ngày. Chặn quá hạn/nợ/vi phạm chờ xử lý. | [LoanService.cs:128](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/LT-01/LoanService.cs#L128) |
| LT-04 | Lịch sử / in phiếu | Lịch sử theo phiếu/độc giả; trạng thái báo mất tách đã trả; in lại phiếu tồn tại. Tìm/lọc thật và các chứng từ do server cung cấp. | [LoanService.cs:144](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/LT-01/LoanService.cs#L144) |
| VP-01 | Vi phạm / bồi thường | Quá hạn/lịch miễn phạt; cán bộ lập thông báo; đền tiền/đền sách; giá tương đương và hỏng trang chỉ Quản lý xác định. Mẫu biểu không tự lập thêm phiếu thật. | [ViolationService.cs:51](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/VP-01/ViolationService.cs#L51) |
| VP-02 | Thu tiền / biên lai | Chọn các phiếu chưa thu của cùng một người; tiền mặt/chuyển khoản đã đối chiếu, tham chiếu, xác nhận một lần; không tự mở quyền mượn. | [ViolationService.cs:105](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/VP-01/ViolationService.cs#L105) |
| VP-03 | Hủy hiệu lực phiếu | Chỉ Quản lý; cần lý do; phiếu đã thu vẫn được hủy hiệu lực nhưng giữ biên lai và không tự hoàn tiền. | [ViolationService.cs:138](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/VP-01/ViolationService.cs#L138) |
| PD-01 | Phòng đọc | Thẻ trường và chìa khóa; xác nhận bàn giao hai chiều; chặn trùng người/lượt/chìa khóa. | [ReaderServices.cs:19](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/PD-01/ReaderServices.cs#L19) |
| PH-01 | Phản hồi | Độc giả/nhân viên gửi; đánh giá cần tài liệu và điểm 1–5; nhân viên xử lý, độc giả chỉ xem dữ liệu của mình. | [ReaderServices.cs:57](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/PD-01/ReaderServices.cs#L57) |
| BC-03 | Báo cáo lưu thông | Kỳ báo cáo; phân biệt phiếu và chi tiết sách; thực thu không bị trừ khi phiếu đã hủy. Mẫu mới thể hiện tóm tắt; nhóm chỉ tiêu chi tiết phải nối báo cáo thật. | [ReportService.cs:8](https://github.com/Jin01524/LTMMT-ThuVienDAU/blob/276dd3e7714e1c70182f22332216a041a8b07d20/server/Modules/TV3_TranMyNhung/BC-03/ReportService.cs#L8) |

## Khác biệt giữa quyết định nghiệp vụ và code cần nhóm thống nhất

Theo quyết định trước đây, nhân viên là cán bộ/giảng viên của trường và nằm trong danh sách nhập. Tuy nhiên, AccountProvisionForm hiện gửi ReaderId = null cho vai trò nhân viên; server cũng cho phép tài khoản nhân viên không gắn hồ sơ. Thiết kế lượt này thể hiện đúng code hiện hành, ghi lại chênh lệch để nhóm quyết định khi chỉnh backend. Không tự bổ sung bảng nhân viên hoặc API mới.

## Những phần vẫn là mô phỏng hoặc giản lược

- Đăng nhập, phiên, quyền và lỗi mạng là tình huống giả lập. Quyền thật vẫn phải kiểm ở server; chọn vai trò trên thanh xem mẫu không phải chức năng sản phẩm.
- Tìm kiếm/lọc và phân trang ở một số danh mục, lịch sử, phản hồi, nhật ký và báo cáo chỉ thể hiện điểm tương tác. Chưa nạp đủ dữ liệu thật hoặc áp dụng mọi bộ lọc vào bộ dữ liệu giả.
- Nhập trường dùng dữ liệu cố định, không đọc Excel/CSV. Cấp tài khoản giữ tên/vai trò giả lập trong RAM, không lưu mật khẩu.
- DDC chỉ có danh mục giả lập nhỏ. Không số hóa hoặc xác nhận thay cho bộ bản in. MARC chỉ kiểm điều kiện cấu trúc mẫu (nhan đề, độ dài, 082), chưa gọi bộ chuyển đổi/validator của server, chưa mô phỏng đầy đủ các control field hay ánh xạ hai chiều.
- Kiểm kê/thanh lý mới có dữ liệu nhỏ trong RAM. Bản thật cần phân trang toàn bộ chi tiết, kiểm xung đột phiên bản, giao dịch/khóa và tình huống nhiều máy trạm.
- PDF chỉ kiểm tên/dung lượng và giữ metadata local. Không đọc nội dung hoặc chuyển các phần dữ liệu thật qua TCP.
- Vi phạm: biểu mẫu có trường/căn cứ chính nhưng không tự tính lịch lễ/Tết, sinh phiếu bồi thường hay thông báo đơn vị thật. Mẫu thu tiền chỉ có một khoản minh họa; API thật hỗ trợ nhiều khoản cùng người. Chưa thay thế luồng chứng từ đầy đủ của server.
- Báo cáo mới thể hiện chỉ tiêu tóm tắt và tab minh họa, chưa toàn bộ các nhóm chi tiết của báo cáo thật. In dùng trình duyệt; barcode chỉ trang trí, chưa thử máy quét/máy in hoặc bố cục native.
- Chưa áp dụng giao diện này vào WinForms; chưa kiểm DPI 125/150%, server/DB, hiệu năng hoặc buổi dùng thử với cán bộ thư viện.

## Kiểm tra và bằng chứng

Kết quả tự động trong KIEM_TRA_PROTOTYPE.json: kiểm các màn hình được phép cho 5 vai trò tại 1366×768, 1280×720, 1024×640; menu không icon; token trắng/#b8240b; các luồng nghiệp vụ đã sửa; không có lỗi JavaScript. Một số cặp màu chữ chính đạt tỷ lệ đo tối thiểu 4,5:1. Đây không phải chứng nhận WCAG hay xác minh tích hợp.

Ảnh chụp tại anh_xem_truoc/. Năm HTML tĩnh và PNG ở stitch/ được xuất cùng nguồn thiết kế, không chứa app.js hoặc code C#; trạng thái đồng bộ nằm trong stitch/KIEM_TRA_DONG_BO.json.

Khi triển khai: ưu tiên shell/menu chung → form theo module → nối service/TCP hiện có → thử quyền/giao dịch trên DB test → thử với nhân viên thư viện. Không đổi kiến trúc sang web để dùng prototype này.

### Menu phẳng theo ảnh đã chốt

Bỏ khung và bo góc ở menu. Nhóm cha là dòng chữ in hoa với đường phân cách ngang mảnh; mục con thụt vào. Mục đang chọn dùng chữ đỏ trên nền trắng, không hộp màu hay đường nhánh. Mở/thu gọn bằng dấu chỉ hướng nhỏ; giữ trạng thái mở khi thao tác. Thanh bên 256px (224px khi cửa sổ nhỏ).
