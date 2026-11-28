# Logo và font của bộ thiết kế

- `logo-dau.png`: logo người dùng gửi ngày 28/11/2026, sao chép nguyên bản PNG có nền trong suốt. Dùng ở nhận diện đầu sidebar, màn hình đăng nhập và biểu tượng tab; không thêm icon vào menu chức năng.
- `fonts/Roboto-Vietnamese.woff2`: font Roboto nhúng local, giữ trọng lượng biến đổi và các ký tự tiếng Việt/Latin phục vụ UI. Bản mẫu không cần Internet hoặc cài font hệ thống.
- Font lấy từ [kho Google Fonts chính thức](https://github.com/google/fonts/tree/main/ofl/roboto), phân phối kèm giấy phép `fonts/OFL-Roboto.txt`; nguồn và SHA-256 ghi trong `fonts/nguon-font.json`.
- Năm mẫu HTML tĩnh trên Stitch nhúng logo/font trực tiếp để không mất tài nguyên khi mở trên dịch vụ. Giấy phép font được kèm trong HTML.
- Khi áp dụng sang WinForms, nhóm cần đóng gói/cài phiên bản Roboto phù hợp và kiểm DPI. Lượt này chỉ đổi bộ UI/UX, chưa sửa C#.
