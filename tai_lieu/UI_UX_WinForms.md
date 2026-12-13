# Giao diện WinForms thư viện DAU

Bản triển khai ngày 28/11/2026 trên nhánh `feature/UI-UX-ThuVienDAU`, từ `origin/main` tại `276dd3e7714e1c70182f22332216a041a8b07d20`. Đây là control WinForms gốc, dùng các service TCP hiện có.

## Bố cục và nhận diện

- Trắng và `#b8240b`; logo trường do người dùng cung cấp giữ nguyên; Roboto Regular/Bold nhúng trong ứng dụng, kèm giấy phép OFL.
- Menu phẳng theo ảnh đã chốt: nhóm cha in hoa, dòng phân cách ngang mảnh, con thụt vào, dấu mở/thu gọn nhỏ. Không icon chức năng, khung menu, nền hộp đang chọn hay góc bo ở menu. Chữ đỏ biểu thị mục hiện tại; điều hướng theo quyền đăng nhập.
- Thanh trên hiển thị chức năng, người dùng và trạng thái kết nối thực tế; thanh dưới hiển thị trạng thái thao tác. Màn hình được giữ khi chuyển mục để không mất nội dung đang nhập.
- Form có nhãn trên ô nhập, các bước công việc, nút chính ở cuối màn hình và vùng cuộn cho nội dung dài. Cửa sổ hẹp chuyển các khối sang một cột.

## Liên kết với chương trình

| Khu vực | Triển khai |
|---|---|
| Khung chung, menu, vai trò | `client/Presentation/UiShell.cs`, MainForm |
| Màu, Roboto, logo, control dùng chung | `client/Presentation/UiTheme.cs`, `UiControls.cs`, `UiDialog.cs` |
| Mượn, trả, gia hạn, lịch sử, vi phạm, thu tiền, phòng đọc, phản hồi, báo cáo | `NativeLayouts.cs`, các partial `*.Ui.cs` dùng lại control và sự kiện đang có |
| Hồ sơ, tài khoản, nhập danh sách trường, báo cáo độc giả, cấu hình, nhật ký, backup | Cùng lớp bố cục; service TV1 giữ nguyên |
| Đầu tài liệu, bản sách, vị trí | CatalogListForm, CatalogEditor, CatalogPicker |
| DDC23 | Cây danh mục + form nguồn, vị trí tra bản in, xác nhận đối chiếu; giữ revision khi lưu |
| MARC21 | Các trường thường dùng + khối nâng cao; lưu vào bộ dòng MARC cũ, giữ trường lặp, thứ tự, khoảng trắng 008, phiên bản hồ sơ |
| Đồ án, nhãn, kiểm kê, thanh lý, báo cáo kho | Cùng service TV2 hiện có và bố cục phân bước |

Biên mục khóa/mở đăng nhập độc giả. Quản lý khóa/mở quyền mượn, hủy hiệu lực vi phạm và duyệt/chốt thanh lý. Quản trị không được tự dùng nghiệp vụ quầy. Các chặn quyền phía server được giữ nguyên.

Không có OPAC, đặt trước hoặc phát hành thẻ thư viện. DDC23 dùng bản in tiếng Việt rút gọn và đối chiếu bởi cán bộ. Không tự gán mã theo ngành. Các màn hình hiện số liệu thật khi service tải được; trang làm việc dùng lối tắt/hướng dẫn thay các con số giả của prototype.

Các khác biệt có chủ đích với HTML: không có thanh chọn vai trò/tình huống giả lập; đăng nhập dùng mật khẩu thật qua service; file, lịch, bảng và máy in dùng hộp thoại Windows. Tài khoản nhân viên hiện vẫn theo ràng buộc của code trên main, chưa tự sửa nghiệp vụ hoặc CSDL. Không dùng số phần trăm tương đồng tự ước lượng để thay việc xem ảnh thực tế.

## Chạy và kiểm tra

Chạy client từ solution như hướng dẫn README sau khi đã chạy server TCP. Bản chạy thử trong `outputs/ban_chay_UI_UX_20261128/` chỉ được xuất cục bộ, không lưu vào Git. Có thể xuất lại bằng `dotnet publish client/ThuVienDAU.WinForms.csproj -c Release --self-contained false -o outputs/ban_chay_UI_UX_20261128`; bản này cần .NET 10 Windows Desktop Runtime x64. Nếu cần đổi máy chủ, sao chép `appsettings.example.json` thành `appsettings.local.json` bên cạnh EXE và sửa Host/Port. Không chép mật khẩu MySQL vào client.

Các kiểm tra đã đạt:

- Restore khóa package và Release build: 0 lỗi, 0 cảnh báo; 21 kiểm tra giao thức TCP.
- Dựng control thật của các màn hình, điều hướng cả 5 vai trò; kiểm bố cục 1366×768, 1280×720, 1024×650 logical tại DPI hệ thống 125%. Trong bộ render này các truy vấn tự tải được tắt ở chương trình kiểm thử.
- Bấm control thật qua TCP fixture riêng: tìm độc giả, thêm/bỏ sách, lập/xem phiếu và reset; chọn/lưu DDC; sửa/lưu trường MARC thường dùng và giữ nguyên dữ liệu nâng cao.
- Bộ TV2 client (20), TV3 client và TV1 parser/maintenance (6) đạt.
- MySQL/TCP độc lập: TV1 38 server + 27 actual client service checks, TV2 toàn bộ bộ tích hợp, TV3 188 checks đạt. Mỗi bộ dùng datadir và cổng riêng, không dùng CSDL thật.
- Prototype có 20 nhóm kiểm tra; 5 bản HTML/PNG tĩnh được đồng bộ và tải lại xác minh trên Stitch.

Ảnh control WinForms thật, dữ liệu kiểm thử giả và kết quả tổng hợp ở `outputs/kiem_thu_ui_native/`. Không coi các ảnh này là nghiệm thu với cán bộ thư viện, máy quét/in thật hoặc nhiều máy LAN.

Chạy lại:

```powershell
dotnet restore ThuVienDAU.sln --locked-mode
dotnet build ThuVienDAU.sln -c Release --no-restore
dotnet run --project cong_cu/kiem_tra_tcp -- .
dotnet run --project cong_cu/kiem_tra_ui -c Release
dotnet run --project cong_cu/kiem_tra_ui -c Release -- --smoke
dotnet run --project cong_cu/kiem_tra_ui -c Release -- --workspace
```

Chương trình `kiem_tra_ui` là công cụ kiểm thử riêng; production Program không có đường tắt xác thực hay tài khoản giả.

Cửa sổ đăng nhập dùng tiêu đề “WELCOME TO THƯ VIỆN DAU”, lời giới thiệu và logo do người dùng cung cấp. Nút Đăng nhập căn thẳng và rộng bằng hai ô nhập. Kiểm tra bố cục riêng: `dotnet run --project cong_cu/kiem_tra_ui -c Release -- --login`, tại 1220×740, 1120×700 và 960×640.

Bổ sung ngày 10/12/2026: thanh tiêu đề có nút Làm mới dùng chung (`F5`, giữ bộ lọc hiện tại, hỏi xác nhận trước khi bỏ dữ liệu nháp) và màn hình Hồ sơ độc giả hỗ trợ nháy đúp / chuột phải / `Ctrl+C` / `Ctrl+Shift+C` để sao chép nhanh. Báo cáo kiểm thử tại `kiem_tra/Lam_moi_va_sao_chep_doc_gia_2026_12_10.txt`.
