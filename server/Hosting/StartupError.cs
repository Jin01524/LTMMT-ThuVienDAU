using System.Net.Sockets;
using System.Text.Json;
using MySql.Data.MySqlClient;

namespace ThuVienDAU.Server.Hosting;

public static class StartupError
{
    public static string Describe(Exception error) => error switch
    {
        SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } => "Cổng TCP đang được chương trình khác sử dụng. Dừng server cũ hoặc chọn cổng khác.",
        SocketException => "Không mở được địa chỉ/cổng TCP. Kiểm tra IP lắng nghe trên máy server.",
        MySqlException { Number: 1045 } => "MySQL từ chối đăng nhập. Kiểm tra tên tài khoản và mật khẩu MySQL.",
        MySqlException { Number: 1044 or 1142 or 1227 or 1370 } => "Tài khoản MySQL chưa đủ quyền tạo hoặc sử dụng CSDL. Cấp quyền trên CSDL đã chọn rồi thử lại.",
        MySqlException { Number: 1049 } => "Chưa có CSDL MySQL. Khởi tạo bằng cửa sổ server hoặc tùy chọn --initialize-db.",
        MySqlException { Number: 0 or 1042 or 2002 or 2003 } => "Không kết nối được MySQL. Kiểm tra dịch vụ MySQL đang chạy, host và cổng MySQL.",
        MySqlException mysql => $"MySQL báo lỗi {mysql.Number}. Kiểm tra phiên bản MySQL, quyền và cấu trúc CSDL; không tự xóa dữ liệu đang có.",
        JsonException => "File cấu hình JSON không hợp lệ. Kiểm tra appsettings.local.json.",
        UnauthorizedAccessException => "Không có quyền đọc/ghi file cấu hình. Chạy bản server trong thư mục bạn có quyền ghi.",
        IOException => "Không đọc/ghi được file cấu hình hoặc tài nguyên server. Kiểm tra thư mục chạy và quyền truy cập.",
        OperationCanceledException => "Đã hủy khởi chạy server.",
        InvalidOperationException or ArgumentException => error.Message,
        _ => "Không khởi chạy được server (" + error.GetType().Name + "). Kiểm tra cấu hình và thử lại."
    };
}
