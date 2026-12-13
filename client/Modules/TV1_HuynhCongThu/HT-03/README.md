# HT-03 Cấu hình và nhật ký

Người phụ trách **Huỳnh Công Thủ** (TV1, 2351220232). Người rà soát **TV3**.

Phụ thuộc trước khi hoàn tất HT-01.

## Nghiệm thu

Dịch vụ ghi/tra cứu nhật ký; đọc cấu hình; giờ đóng cửa, lịch miễn phạt và gia hạn chưa chốt phải hiện rõ.

## Trách nhiệm client

Mục **Quản trị → Cấu hình thư viện** cho Quản trị/Quản lý xem quy định và cấu hình lịch lễ/Tết miễn phạt. Chọn khoảng ngày, thêm vào danh sách, kiểm tra, đánh dấu xác nhận rồi bấm **Lưu cấu hình**. Có thể xóa các dòng đã chọn và tải lại từ máy chủ. Ngày nghỉ bù nhập theo lịch trường; danh sách không tự lặp lại mỗi năm. Lưu chưa xác nhận thì chưa chốt phạt quá hạn sinh viên.

Lịch áp dụng ngay ở lần tính phạt tiếp theo, không đổi số tiền trên phiếu đã lập. Nút lưu luôn nằm ở thanh cuối màn hình. Nếu hai người sửa cùng lúc, máy chủ yêu cầu tải lại thay vì ghi đè lịch đã thay đổi. Cần cập nhật đồng thời client và server để dùng lệnh `TV1_HOLIDAY_SAVE`.

Mục **Quản trị → Nhật ký thao tác** truy vấn tối đa 500 dòng theo khoảng ngày.
Audit đăng nhập/đăng xuất, import và backup/restore được ghi phía server.

Đã ghép theo giao thức TCP; xem `tai_lieu/TV1_Ghep_TCP.md` để biết lệnh và cách chạy.
