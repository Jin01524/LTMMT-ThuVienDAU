# Kiểm tra khởi tạo server

Chạy tại gốc repo bằng Python 3:

```powershell
python cong_cu/kiem_tra_server_bootstrap/integration.py --with-ui
```

Mặc định tìm MySQL tại `C:/Program Files/MySQL/MySQL Server 8.0/bin`; có thể truyền đường dẫn bin khác trước `--with-ui`.

Script tạo datadir/cổng riêng trong `.tooling`, chạy mysqld tạm và dừng trong finally. Không sử dụng dịch vụ hoặc CSDL đang có. Bộ kiểm xác nhận cấu trúc/danh mục, tên schema tùy chọn, lần chạy lại, khóa khởi tạo đồng thời, tài khoản ban đầu, sai quyền/mật khẩu và hủy DDL. `--with-ui` chạy thêm WinForms thật để khởi tạo, đăng nhập qua TCP, stop/restart và kiểm tra log/đóng cửa sổ. Không truyền cổng MySQL đang dùng vào chương trình kiểm C# trực tiếp.

Kiểm tra tương thích DB cũ: chỉ bổ sung `DoiTrangThaiDangNhapDocGia` khi phần cấu trúc còn lại hợp lệ; dữ liệu/tài khoản được giữ nguyên, lần chạy lại không thay thủ tục và DB còn thiếu đối tượng khác vẫn bị chặn trước khi ghi.

Kiểm tra ràng buộc vai trò cũ thiếu `BIEN_MUC`: tái hiện lỗi 3819, kiểm thông báo, nâng cấp ràng buộc, cấp tài khoản và đăng nhập với vai trò Biên mục/Thủ thư/Quản lý. Giữ nguyên tài khoản và nhật ký khi nâng cấp; ràng buộc tùy chỉnh không bị tự ghi đè.
