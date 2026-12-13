# HT-03 Cấu hình và nhật ký

Người phụ trách **Huỳnh Công Thủ** (TV1, 2351220232). Người rà soát **TV3**.

Phụ thuộc trước khi hoàn tất HT-01.

## Nghiệm thu

Dịch vụ ghi/tra cứu nhật ký; đọc cấu hình; giờ đóng cửa, lịch miễn phạt và gia hạn chưa chốt phải hiện rõ.

## Trách nhiệm server

Controller TCP nhận yêu cầu và trả JSON; Service kiểm quyền, xử lý nghiệp vụ;
Repository/Data thực hiện truy vấn có tham số và dùng chung giao dịch khi cần.

Lệnh TCP `TV1_CONFIGURATION` đọc cấu hình chuẩn cùng server và trả các điểm chưa chốt. `TV1_AUDIT` lọc `NhatKy` theo thời gian, phân quyền Quản trị/Quản lý, tối đa 500 bản ghi. Các lệnh cấp tài khoản, thay đổi quyền mượn, import hồ sơ và backup/restore ghi audit; HT-02 ghi đăng nhập thành công/thất bại và đăng xuất.

## Cấu hình lịch lễ/Tết miễn phạt

Quản lý thư viện hoặc Quản trị mở **Quản trị → Cấu hình thư viện**:

1. Chọn từ ngày, đến ngày, bấm **Thêm khoảng ngày** (có thể chọn cùng ngày).
2. Kiểm tra danh sách; chọn dòng rồi **Xóa ngày đã chọn** nếu nhập nhầm.
3. Đánh dấu xác nhận danh sách và bấm **Lưu cấu hình**. Không đánh dấu thì lưu dạng chưa xác nhận và chưa chốt phạt quá hạn sinh viên.

Lệnh TCP `TV1_HOLIDAY_SAVE` nhận `dates` (ngày thực tế `yyyy-MM-dd`), `confirmed` và `revision` từ `TV1_CONFIGURATION`. Server kiểm quyền, ngày hợp lệ, trùng ngày và phiên bản; hai client không ghi đè thay đổi của nhau. Lưu nguyên tử vào `Cau_hinh_du_an.json` cạnh server và ghi nhật ký `CAU_HINH_NGAY_LE_TET`. Các mục cấu hình khác được giữ nguyên. Cần cập nhật cả client và server để sử dụng chức năng lưu.

Lịch áp dụng ngay ở yêu cầu nghiệp vụ kế tiếp, không cần khởi động lại. Mỗi yêu cầu dùng một bản lịch thống nhất. Ngày trong danh sách được trừ khỏi ngày tính phạt quá hạn; các phiếu đã lập giữ nguyên. Thứ Bảy/Chủ nhật không tự miễn; ngày nghỉ bù và lịch Tết từng năm phải nhập theo lịch trường. Không tự đoán ngày nghỉ từ lịch âm. Lịch đã xác nhận cũng được cơ chế giờ mở cửa hiện có dùng để chặn giao dịch mượn/trả vào ngày nghỉ lễ/Tết.

Ví dụ: quá hạn 5 ngày, có 2 ngày miễn phạt trong khoảng đó → 3 × 2.000 = 6.000 đồng/cuốn đối với sinh viên. Cán bộ/giảng viên quá hạn vẫn lập thông báo đơn vị, không phát sinh tiền phạt theo ngày.
