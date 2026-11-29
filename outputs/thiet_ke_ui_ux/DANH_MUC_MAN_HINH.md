# Danh mục màn hình và module

Danh mục ghi lại 32 chế độ xem của bản mẫu thiết kế trước khi triển khai WinForms. Bản HTML xem trước đã được gỡ; mã màn hình được giữ để đối chiếu tài liệu và ảnh thiết kế.
Mã module xuất hiện trong tài liệu này để phân công, không phải tên chức năng trong menu người dùng.

| Màn hình | Công việc | Vai trò | Module | Mức mô phỏng / giới hạn |
| --- | --- | --- | --- | --- |
| home | Trang làm việc | Thủ thư, Biên mục, Quản lý thư viện, Quản trị, Độc giả |  | Lối vào theo vai trò và danh sách công việc; số liệu giả lập. |
| borrow | Mượn sách | Thủ thư, Quản lý thư viện | LT-01 | Tìm/quét, kiểm nhan đề và hạn mức, lập và xem phiếu giả lập. |
| return | Trả sách | Thủ thư, Quản lý thư viện | LT-02 | Danh sách trả nhiều bản/partial; bình thường, hỏng hoặc báo mất; xử lý vi phạm riêng. |
| renew | Gia hạn | Thủ thư, Quản lý thư viện | LT-03 | Ngày trả mới + căn cứ + xác nhận thủ thư; không tự đặt hạn mức. |
| history | Lịch sử và in phiếu | Thủ thư, Quản lý thư viện | LT-04 | Lịch sử và xem/in phiếu; tìm theo bộ lọc trong prototype chỉ minh họa. |
| readers | Hồ sơ độc giả | Thủ thư, Biên mục, Quản lý thư viện, Quản trị | DG-02, DG-03 | Tìm mã/tên, xem hồ sơ; quản lý khóa/mở quyền mượn có lý do. |
| import | Nhập danh sách trường | Quản lý thư viện | DG-01 | Ba bước xem trước và xác nhận; không đọc tệp Excel thật. |
| reader-accounts | Đăng nhập độc giả | Biên mục | HT-02 | Khóa/mở đăng nhập độc giả, giữ nguyên quyền mượn. |
| titles | Đầu tài liệu | Biên mục, Quản lý thư viện | TL-02 | Danh sách và liên kết sang hồ sơ/biên mục/bản sách; tìm chỉ minh họa. |
| title-edit | Thông tin đầu tài liệu | Biên mục, Quản lý thư viện | TL-02 | Form hồ sơ, kiểm điều kiện phân loại; lưu dữ liệu trong bộ nhớ. |
| marc | Biên mục thư mục | Biên mục, Quản lý thư viện | TL-03 | Form cơ bản và nâng cao; kiểm tối thiểu minh họa, không thay validator MARC thật. |
| ddc | Phân loại DDC23 | Biên mục, Quản lý thư viện | TL-01 | Form thêm/sửa mã, cha, tên, nguồn, căn cứ ghép và đối chiếu bản in; danh mục một mục giả lập. |
| copies | Bản sách | Biên mục, Quản lý thư viện | TL-04 | Thêm/sửa có ký hiệu xếp giá, trạng thái, tình trạng, giá và ngày nhập; bản đang mượn chỉ xem. |
| locations | Dãy kệ và ngăn | Biên mục, Quản lý thư viện | TL-04 | Chỉ dãy kệ/ngăn; form minh họa, không DB. |
| projects | Đồ án và luận văn | Biên mục, Quản lý thư viện | TL-05 | Chọn đầu tài liệu đã có; ngành, khóa, nhiều người thực hiện/hướng dẫn; PDF chỉ giữ metadata ở local. |
| labels | In mã vạch và nhãn gáy | Biên mục, Quản lý thư viện | TL-07 | Chọn bản và xem trước; hình mã vạch không phải Code128 hoạt động. |
| inventory | Kiểm kê | Biên mục, Quản lý thư viện | KK-01 | Lập dự kiến cố định, bắt đầu kiểm, vị trí thực tế, thừa/thiếu/hỏng, chốt/hủy và xuất; chặn khoản mượn mới. |
| disposal | Thanh lý | Biên mục, Quản lý thư viện | KK-02 | Biên mục đề nghị → Quản lý duyệt/chốt một lần hoặc từ chối; cần căn cứ. |
| violations | Vi phạm và bồi thường | Thủ thư, Quản lý thư viện | VP-01, VP-03 | Căn cứ, số tiền, trạng thái; quản lý hủy hiệu lực có lý do. |
| collection | Thu tiền và biên lai | Thủ thư, Quản lý thư viện | VP-02 | Xác nhận đã nhận tiền và xem biên lai, không thanh toán online. |
| room | Phòng đọc | Thủ thư, Quản lý thư viện | PD-01 | Nhận/trả thẻ và chìa khóa, ngăn trùng lượt/chìa khóa. |
| feedback | Góp ý và đề xuất sách | Thủ thư, Quản lý thư viện, Độc giả | PH-01 | Nhân viên/độc giả gửi; đánh giá cần tài liệu và điểm; nhân viên xử lý, độc giả chỉ xem nội dung của mình. |
| reader-report | Báo cáo độc giả | Quản trị, Quản lý thư viện | BC-01 | Bố cục lọc/chỉ tiêu/xuất; số liệu mẫu, không chạy SQL thật. |
| stock-report | Báo cáo tài liệu và kho | Biên mục, Quản lý thư viện | BC-02 | Phân biệt số đầu/số bản; bộ lọc minh họa. |
| circulation-report | Báo cáo phục vụ bạn đọc | Thủ thư, Quản lý thư viện | BC-03 | Mượn, trả, quá hạn, thu; bộ lọc minh họa. |
| settings | Cấu hình thư viện | Quản trị, Quản lý thư viện | HT-03 | Chỉ xem quy định và quyết định đang chờ xác nhận; không thêm API lưu cấu hình. |
| audit | Nhật ký thao tác | Quản trị, Quản lý thư viện | HT-03 | Nhật ký và chi tiết theo nhu cầu; bộ lọc thời gian minh họa. |
| backup | Sao lưu và phục hồi | Quản trị, Quản lý thư viện | HT-04 | Sao lưu/khôi phục giả lập; nhập câu xác nhận khi phục hồi. |
| provision | Cấp tài khoản | Quản trị | HT-02 | Đủ 5 vai trò, nhập lại mật khẩu; chỉ Độc giả bắt buộc gắn hồ sơ trong form code hiện hành; không lưu mật khẩu. |
| connection | Kiểm tra kết nối | Thủ thư, Biên mục, Quản lý thư viện, Quản trị, Độc giả | HT-01 | Mô phỏng kết nối tốt/mất mạng/chưa rõ kết quả. |
| help | Hướng dẫn sử dụng | Thủ thư, Biên mục, Quản lý thư viện, Quản trị, Độc giả |  | Hướng dẫn theo công việc và phím điều hướng. |
| login | Đăng nhập | Thủ thư, Biên mục, Quản lý thư viện, Quản trị, Độc giả | HT-02 | Chỉ giao diện đăng nhập; vai trò ở thanh reviewer, không xác thực thật. |

## Hai module tích hợp/kiểm thử

| Module | Sản phẩm thiết kế tương ứng |
| --- | --- |
| TC-01 | Shell, điều hướng theo vai trò, style chung, hướng chuyển thành WinForms và đóng gói ứng dụng hiện có |
| TC-02 | Kiểm tra prototype tự động, ảnh xem trước và kế hoạch thử với nhân sự cơ bản |

## Kiểm soát phạm vi

27 module nghiệp vụ có màn hình cộng với 2 module tích hợp/kiểm thử = 29 module theo kế hoạch.
Không tạo màn hình CRUD theo từng bảng DB. Các quyền và giao dịch tiếp tục kiểm ở server.
Các tính năng không nằm trong phạm vi đã chốt không được biến thành menu mới.
