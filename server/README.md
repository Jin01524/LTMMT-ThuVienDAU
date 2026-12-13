# Vận hành server thư viện DAU

Server .NET 10 nhận yêu cầu qua TCP và truy cập MySQL. Cửa sổ WinForms nằm trong project `server_launcher/`; dùng cùng `TcpServerHost` với Console. Chỉ chạy một server trên cùng IP/cổng.

## Cửa sổ khởi chạy

```powershell
dotnet run --project server_launcher/ThuVienDAU.ServerLauncher.csproj
```

Trong Visual Studio chọn **ThuVienDAU.ServerLauncher** làm Startup Project. Publish bằng `cong_cu/phat_hanh_server.ps1`, sau đó mở `artifacts/server-khoi-chay/win-x64/ThuVienDAU.ServerLauncher.exe` cùng các tệp kèm theo; bản self-contained không cần cài .NET riêng.

1. Bật MySQL Server **8.0.21+**, nhập host/cổng MySQL, tên CSDL và tài khoản MySQL. Mặc định TCP `127.0.0.1:5080`, MySQL `localhost:3306`, CSDL `ThuVienDAU`, SSL `Preferred`.
2. Lần đầu cần tài khoản MySQL có quyền tạo CSDL/bảng, ALTER, INDEX, INSERT, CREATE ROUTINE, TRIGGER và CREATE VIEW; có thể dùng root trên máy học tập. Workbench không thay thế MySQL Server.
3. Nếu CSDL chưa có tài khoản, nhập tên quản trị ứng dụng và mật khẩu mới **8–256 ký tự**. Mật khẩu này khác mật khẩu MySQL. Không tự import SQL02 hoặc tạo tài khoản có mật khẩu mẫu công khai.
4. Bấm **Khởi chạy**. Schema mới/rỗng được khởi tạo từ SQL chính thức đóng gói trong assembly: 20 bảng/160 cột, danh mục, ràng buộc, thủ tục, trigger và view. Không cần mysql.exe hoặc chạy SQL thủ công cho bước này. Đợi **Đang phục vụ** rồi mở client.
5. Log hiện trong cửa sổ, gồm tiến độ khởi tạo, listener và kết quả xử lý theo nhóm chức năng; không ghi payload, mật khẩu hoặc token. Log giới hạn bộ nhớ và có nút xóa phần hiển thị; không thay thế nhật ký nghiệp vụ trong CSDL.
6. Bấm **Dừng server** để hủy khởi tạo hoặc dừng TCP và các yêu cầu đang xử lý. Đóng cửa sổ sẽ chờ dừng xong. Có thể sửa cấu hình và chạy lại sau đó.

Thông tin MySQL được lưu vào `appsettings.local.json` cạnh ứng dụng đang chạy, giữ các phần JSON khác. File này chứa mật khẩu MySQL, được Git bỏ qua và không tự đưa vào publish. Chọn thư mục chạy có quyền ghi, không gửi file này cho client hoặc kèm bản phát hành. Mật khẩu quản trị ứng dụng chỉ lưu dạng PBKDF2 trong CSDL, không lưu trong JSON.

## DB hiện hữu và lỗi khởi chạy

- DB đúng cấu trúc được dùng lại, không chạy lại DDL/seed, không đổi tài khoản hoặc mật khẩu. Thông tin quản trị ban đầu bị bỏ qua khi đã có tài khoản.
- Với DB cũ chỉ thiếu thủ tục `DoiTrangThaiDangNhapDocGia`, server kiểm tra các đối tượng còn lại rồi bổ sung thủ tục từ SQL chuẩn đã đóng gói. Không thay thủ tục đã tồn tại và không chạy lại dữ liệu danh mục. Tài khoản MySQL cần quyền `CREATE ROUTINE` cho bước này.
- Với ràng buộc vai trò cũ gồm 4 vai trò và thiếu `BIEN_MUC`, server mở rộng đúng ràng buộc `RB_TaiKhoan_2` để cho phép cấp tài khoản Biên mục. Bước này cần quyền `ALTER`, giữ nguyên tài khoản và nhật ký; ràng buộc tùy chỉnh khác bị từ chối thay vì tự ghi đè.
- DB không tương thích hoặc khởi tạo dở bị chặn và giữ dữ liệu. Kiểm tra/khôi phục đúng phiên bản hoặc chọn DB mới; không tự DROP/migration. Hủy giữa chừng có thể để lại DDL chưa hoàn tất vì MySQL không rollback toàn bộ DDL.
- Đối chiếu cấu trúc kiểm các cột/kiểu cơ bản và tên ràng buộc, index, routine, trigger, view; không phải công cụ so sánh toàn bộ định nghĩa/độ dài cột hoặc migration.
- Sai mật khẩu, thiếu quyền, MySQL chưa chạy hoặc cổng TCP bị chiếm được hiển thị để sửa và thử lại. Tên DB chỉ gồm chữ không dấu, số và `_`, tối đa 64 ký tự. Hỗ trợ tên khác ThuVienDAU.

## Console

```powershell
dotnet run --project server/ThuVienDAU.Server.csproj
dotnet run --project server/ThuVienDAU.Server.csproj -- --host 0.0.0.0 --port 5080
```

Console giữ cách vận hành cũ: cấu hình MySQL trong `server/appsettings.local.json` được chép sang output khi build; Ctrl+C để dừng. Mặc định không tự tạo DB để các fixture TCP có thể thử PING khi không có MySQL. Thêm `--initialize-db` để khởi tạo **cấu trúc** trước khi lắng nghe; DB mới chưa có tài khoản thì dùng cửa sổ để đặt quản trị ban đầu.

Client dùng IP thật của máy server và cổng TCP; `0.0.0.0` là địa chỉ lắng nghe mọi card mạng, không dùng làm IP đích trên client. Giữ giới hạn 32 request, 1 MiB/frame, 15 giây/request; phục hồi có giới hạn riêng 10 phút và maintenance gate. Giao thức: [Giao_thuc_TCP.md](../tai_lieu/Giao_thuc_TCP.md).

## Kiểm thử

DG-01 tự cấp tài khoản Độc giả cho sinh viên chưa có tài khoản khi xác nhận nhập Excel/CSV. Tên đăng nhập lấy từ MSSV; mật khẩu ban đầu là ngày sinh ddMMyyyy, chỉ lưu băm PBKDF2, không ghi mật khẩu/ngày sinh vào nhật ký nhập. Hồ sơ và tài khoản được ghi trong cùng giao dịch; không thay mật khẩu hoặc trạng thái khóa của tài khoản đã tồn tại. Cần cột NgaySinh khi tạo tài khoản mới. Preview không tạo dữ liệu. Chỉ hai lệnh nhập preview/commit dùng timeout 2 phút (client đợi 130 giây); các lệnh khác giữ giới hạn hiện có.

```powershell
dotnet restore ThuVienDAU.sln --locked-mode
dotnet build ThuVienDAU.sln -c Release --no-restore
dotnet run --project cong_cu/kiem_tra_server_host -c Release
dotnet run --project cong_cu/kiem_tra_server_launcher -c Release
dotnet run --project cong_cu/kiem_tra_tcp -c Release -- .
```

`cong_cu/kiem_tra_server_bootstrap/integration.py --with-ui` tạo mysqld/datadir/cổng riêng trong `.tooling`, kiểm tạo/reuse/cancel/quyền/đăng nhập và luồng GUI qua TCP, sau đó dừng tiến trình thử. Cần Python 3 và thư mục bin MySQL Server; không dùng MySQL80 hoặc CSDL thư viện thật. Có thể truyền đường dẫn bin MySQL khác làm đối số. Ảnh render kiểm tra nằm trong `.tooling/server-launcher-ui/`.
