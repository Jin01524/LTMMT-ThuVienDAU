# Kiểm thử merge TV1 qua TCP

Build Release rồi chạy từ gốc repo:

```powershell
python cong_cu/kiem_tra_tv1/integration.py
```

Cần MySQL Server 8 bin tại đường dẫn mặc định; truyền thư mục bin làm đối số đầu
nếu khác. Fixture tạo DB/server riêng, 5 tài khoản giả, kiểm đăng nhập/phân quyền,
độc giả, mượn, nhật ký/cấu hình, báo cáo, phiên TV2 và giới hạn frame. Sau đó gọi
bộ `kiem_tra_tv1_client` để kiểm dịch vụ client thật, không chỉ gửi JSON thủ công.
Kết quả ở `kiem_tra/TV1_Merge_TCP.txt` và `TV1_Client_TCP.txt`. Tệp fixture chứa cấu
hình/tài khoản giả nằm trong `.tooling/`, Git bỏ qua; không dùng lại cho dữ liệu thật.

Không sửa cấu hình/DB thật; tiến trình fixture dừng trong finally. Chưa bao gồm
thao tác UI đầy đủ hoặc nhiều máy LAN.

DG-01 kiểm thêm ngày sinh Excel/CSV (cả lịch Excel 1904), tự cấp tài khoản sinh viên, đăng nhập bằng MSSV/ngày sinh ddMMyyyy, giữ tài khoản khi nhập lại và tạo 500 tài khoản qua TCP. Bộ kiểm CSDL trong cong_cu/kiem_tra_server_bootstrap còn xác nhận rollback và bảo toàn mật khẩu/trạng thái khóa.

HT-03 kiểm lưu lịch lễ/Tết qua TCP: phân quyền, dữ liệu ngày, phiên bản đồng thời, lưu/xác nhận, áp dụng ngay vào phạt thực tế, giữ phiếu cũ, ghi nhật ký, lỗi CSDL không đổi lịch, bảo toàn các cấu hình khác và khởi động lại server. Toàn bộ dùng bản sao cấu hình trong fixture; không điền lịch giả vào cấu hình thật.

Kiểm tương tác WinForms riêng: `dotnet run --project cong_cu/kiem_tra_ui -c Release -- --holidays`. Kết quả và ảnh giả lập nằm trong `.tooling/holiday-calendar-20261210/ui`.
