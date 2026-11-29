# Tài liệu thiết kế UI/UX — Thư viện DAU

Giao diện hiện tại được triển khai bằng C# WinForms trong `client/`, dùng Roboto và màu trắng / `#b8240b`. Logo và font cần cho ứng dụng nằm trong `client/Presentation/Assets/`.

Các bản HTML xem trước cùng JavaScript/CSS của prototype đã được gỡ ngày 29/11/2026 sau khi giao diện được triển khai. Chúng chỉ phục vụ duyệt mẫu, không tham gia build hoặc chạy client/server.

## Tài liệu và hình ảnh còn giữ

- [Bàn giao giao diện WinForms](../../tai_lieu/UI_UX_WinForms.md).
- [Danh mục màn hình](DANH_MUC_MAN_HINH.md), [đối chiếu mã nguồn](DOI_CHIEU_CODE.md), [nghiên cứu và thiết kế](NGHIEN_CUU_VA_THIET_KE.md).
- [Ảnh mẫu thiết kế](anh_xem_truoc/) và [ảnh kiểm thử control WinForms](../kiem_thu_ui_native/).
- `screen-map.json`, `design-tokens.json`, `doi-chieu-module.json`: dữ liệu tham chiếu thiết kế.
- `assets/`: logo/font và thông tin nguồn dùng trong giai đoạn thiết kế.
- `KIEM_TRA_*.json`: kết quả kiểm tra đã lưu của bản mẫu tại thời điểm thiết kế, không phải kết quả chạy lại ứng dụng hiện tại.
- [Kế hoạch thử với người dùng](KE_HOACH_THU_NGHIEM_NGUOI_DUNG.md).

## Thiết kế trên Stitch

[Dự án Stitch](https://stitch.withgoogle.com/projects/8155700177663323481) và `stitch/manifest.json` giữ thông tin các màn hình tham khảo. Các ảnh PNG cục bộ được giữ lại; HTML xuất về máy đã được gỡ. Thay đổi này không xóa thiết kế trên dịch vụ Stitch.

Để sử dụng chương trình, làm theo [hướng dẫn cài đặt và chạy WinForms](../../README.md), không mở bản mẫu HTML.
