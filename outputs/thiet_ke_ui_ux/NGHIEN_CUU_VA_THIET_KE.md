# Nghiên cứu và thiết kế UI/UX hệ thống quản lý thư viện DAU

## 1. Mục tiêu và căn cứ

Đối tượng chính là cán bộ sử dụng máy tính ở mức cơ bản, làm việc tại quầy hoặc xử lý tài liệu.
Thiết kế ưu tiên biết mình đang làm gì, thấy đúng thông tin cần dùng và tránh sai giao dịch.
Phạm vi chức năng lấy từ kế hoạch 29 module, các quyết định trong trao đổi và code `main` tại `276dd3e`.
Nghiên cứu này là desk research và rà soát code; chưa phải phỏng vấn hay kiểm chứng thực địa.

| Nguồn nghiên cứu | Nguyên tắc sử dụng | Áp dụng cho DAU |
| --- | --- | --- |
| [Microsoft — Forms](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/forms) | Nhãn rõ, nhóm trường liên quan, chọn control phù hợp, phản hồi lỗi khi gửi | Nhãn ở trên ô; ngày dùng bộ chọn; thao tác ghi có nút xác nhận cụ thể. Tài liệu gốc minh họa XAML, dùng nguyên tắc bố cục chứ không sao chép control XAML vào WinForms. |
| [Jakob Nielsen — 10 Usability Heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/) | Cho thấy trạng thái, dùng từ quen thuộc, giúp nhận biết và ngăn sai sót | Menu theo công việc; quét từng bước; thông báo chỉ nguyên nhân và hướng xử lý; tra lại lịch sử khi chưa rõ kết quả. |
| [W3C — Labels or Instructions](https://www.w3.org/WAI/WCAG22/Understanding/labels-or-instructions.html) | Người dùng biết cần nhập dữ liệu gì | Nhãn tồn tại thường trực; placeholder là ví dụ; dấu * kèm giải thích; checkbox có câu mô tả. |
| [W3C — Contrast Minimum](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum) | Chữ thông thường đạt tối thiểu 4,5:1, chữ lớn 3:1 theo tiêu chí web | Chọn cặp màu và đo tương phản. Không chỉ dùng xanh/đỏ để truyền đạt trạng thái; có chữ đi kèm. |
| [W3C — Target Size Minimum](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum) | Mục tiêu bấm tối thiểu 24×24 CSS px, có ngoại lệ | Chọn nút chính cao 40 px và dòng bảng 44 px cho bản mẫu; đây là quyết định thiết kế, không diễn giải rằng WCAG bắt buộc mọi nút WinForms phải 40 px. |
| [Microsoft — WinForms Accessibility](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/advanced/properties-on-windows-forms-controls-that-support-accessibility-guidelines) | Tên truy cập, thứ tự Tab và phím truy cập | Đặt AccessibleName, TabIndex, nhãn/nút có access key, kiểm tra focus bằng bàn phím trong bản WinForms. |
| [Microsoft — Desktop SDK properties](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props-desktop#applicationhighdpimode) | Cấu hình DPI ở project .NET hiện đại | Thử ApplicationHighDpiMode=PerMonitorV2 qua project trước khi ghép. Không dùng hướng dẫn app.config dành cho .NET Framework cũ. |
| [Library of Congress — MARC 082](https://www.loc.gov/marc/bibliographic/bd082.html) | Chỉ thị thứ nhất mô tả loại ấn bản; $a là mã phân loại; $2 là thông tin ấn bản | Giữ luồng xác nhận mã DDC bằng bản in. Phần nâng cao phải thể hiện đúng ý nghĩa 082, không coi 082 là vị trí kệ. |

Các ngưỡng kích thước và màu dùng để tham khảo chất lượng thiết kế. Chưa đánh giá toàn bộ tiêu chí accessibility của ứng dụng native.

## 2. Những vướng mắc thấy trong UI hiện tại

| Quan sát từ code | Ảnh hưởng với người ít kinh nghiệm | Hướng sửa |
| --- | --- | --- |
| MainForm dùng menu TV2 · Biên mục, TV3 · Lưu thông; một số tiêu đề còn tên thành viên/module | Người dùng phải hiểu cơ cấu làm đồ án mới tìm được chức năng | Chuyển sang Phục vụ bạn đọc, Độc giả, Tài liệu, Kho, Báo cáo, Quản trị. Mã module giữ trong tài liệu kỹ thuật. |
| Workspace mở module bằng nhiều ShowDialog liên tiếp | Dễ mất bối cảnh và phải đóng nhiều cửa sổ để đổi việc | Một shell cố định, thay nội dung UserControl; modal cho xác nhận và form ngắn. |
| CatalogEditor và lưới tự sinh cột dùng mã trạng thái, ID, nhiều trường cùng lúc | Dễ nhầm mã kỹ thuật với dữ liệu cần nhập | Chọn từ danh mục có tên; chỉ cột phục vụ tác vụ; trường kỹ thuật thu gọn. |
| MARC hiển thị ngay Leader, nhóm, trường con, chỉ thị | Nhân viên phải xử lý cấu trúc chuẩn trước khi hiểu thông tin thư mục | Form cơ bản + phần MARC nâng cao; vẫn gọi kiểm tra profile phía server trước khi đánh dấu đã kiểm. |
| Nhiều lỗi hiện bằng MessageBox chung; tình huống timeout chưa phải lúc nào cũng đủ bối cảnh | Có thể bấm lại thao tác ghi vì không biết đã thành công chưa | Phân biệt chưa gửi / đang xử lý / chưa rõ kết quả; giữ dữ liệu, chỉ đường tra lịch sử. |
| Một số form dùng kích thước cố định và FlowLayout dày | Cần thử lại ở màn hình nhỏ/DPI cao | TableLayoutPanel, Dock/Anchor, vùng bảng có cuộn, nút chính luôn tìm thấy. |

Các quan sát trên dựa vào `MainForm.cs`, `CatalogViews.cs`, `WorkForm.cs`, `MarcForm.cs`,
`BorrowForm.cs`, `RenewForm.cs` và các form TV1 trên main. Không gọi đây là lỗi người dùng thực nghiệm.

## 3. Cấu trúc điều hướng

Một cửa sổ chính gồm nhận diện ngắn, menu trái, tiêu đề màn hình, nội dung và thanh trạng thái.
Các nhóm menu có thể mở/thu gọn. Nhóm đang dùng tự mở; Trang làm việc luôn tìm thấy.
Không dùng biểu tượng đơn độc làm lối vào chính. Mỗi nút ghi đúng việc xảy ra: Lập phiếu mượn,
Ghi nhận trả sách, Xác nhận đã thu tiền, Duyệt/chốt thanh lý.

Vai trò không phải một lựa chọn trên màn hình đăng nhập sản phẩm thật. Bộ chọn vai trò ở prototype
chỉ là công cụ duyệt thiết kế và được đặt ngoài khung ứng dụng.

| Vai trò | Khu vực chính | Giới hạn cần thể hiện |
| --- | --- | --- |
| Thủ thư | Mượn, trả, gia hạn, lịch sử/in phiếu, phòng đọc, vi phạm/thu tiền, hồ sơ xem, góp ý, báo cáo lưu thông | Không hủy hiệu lực phiếu phạt, không thay đổi hai loại khóa độc giả |
| Biên mục | Tài liệu, DDC/MARC, bản sách, kho, đề nghị thanh lý, báo cáo kho, đăng nhập độc giả | Chỉ khóa/mở đăng nhập; không khóa/mở quyền mượn hoặc duyệt/chốt thanh lý |
| Quản lý thư viện | Nghiệp vụ, nhập danh sách trường, quyền mượn, xét thanh lý, phiếu phạt, báo cáo, nhật ký và sao lưu | Không tự nhận quyền khóa/mở đăng nhập độc giả thuộc Biên mục |
| Quản trị | Cấp tài khoản và vai trò, hỗ trợ hệ thống, nhật ký, sao lưu và báo cáo độc giả theo code hiện hành | Không mặc định được mượn–trả hoặc biên mục chỉ vì là admin |
| Độc giả | Góp ý/đề xuất và nội dung của bản thân | Không mở các giao dịch tại quầy hoặc tra dữ liệu người khác |

Menu ẩn theo quyền giúp giảm nhiễu. Máy chủ vẫn là nơi kiểm quyền cuối cùng; ẩn nút không thay thế authorization.

## 4. Quy tắc bố cục và nội dung

- Dùng trắng và #b8240b làm màu chủ đạo; màu trạng thái có nhãn riêng; hạn chế trang trí để dành chỗ cho bảng và nội dung.
- Thiết kế chuẩn ở 1366×768, đối chiếu thêm 1280×720 và 1024×640. Bản native phải thử 100%, 125%, 150% DPI thật.
- Nút chính cao khoảng 40 logical px, hàng bảng khoảng 44; không suy ra pixel vật lý từ CSS.
- Mỗi vùng thao tác chỉ có một nút chính nổi bật. Tác vụ nguy hiểm đứng riêng và nêu đối tượng bị ảnh hưởng.
- Biểu mẫu dài chia nhóm; có nhãn ở trên ô, gợi ý ví dụ bên dưới. Mã trường và mã sách dùng được với máy quét dạng bàn phím.
- Ô ngày theo dd/MM/yyyy; số tiền đồng có phân cách hàng nghìn và đơn vị. Không yêu cầu gõ mã trạng thái kiểu SAN_SANG.
- Thông tin ngắn được cập nhật trên thanh trạng thái; dùng cảnh báo trong ngữ cảnh cho vấn đề cần xử lý. Modal dành cho quyết định rõ ràng.
- Kiểm tra trùng trên máy chủ ngay trước khi lưu, tải lại sau xung đột; không hướng dẫn bấm Lưu liên tiếp.
- Màn hình đọc dữ liệu có trạng thái trống, tải, lỗi, không có kết quả, và hướng làm tiếp. Không hiển thị mã ID cơ sở dữ liệu làm nhãn chính.
- Hỏi trước khi rời biểu mẫu còn thay đổi chưa lưu; không xóa nội dung chỉ vì mất kết nối.

## 5. Những luồng cần giữ chính xác

### Mượn, trả và gia hạn

Mượn: tìm đúng hồ sơ trường → kiểm điều kiện → quét từng bản → kiểm nhan đề/hạn mức → lập phiếu → xem/in phiếu.
Sinh viên tối đa 2 nhan đề/10 ngày; cán bộ tối đa 3 nhan đề/15 ngày; chặn hai bản cùng nhan đề.
Hiện hạn trả dự kiến, còn hạn mức và căn cứ chặn. Kết quả thật do server quyết định theo giờ mở cửa.
Không tiếp nhận mượn trong 15 phút cuối mỗi buổi; không tính chiều thứ Bảy/Chủ nhật là đang mở.

Trả: tìm từng mã bản sách → thêm vào danh sách trả → chọn bình thường/hư hỏng/báo mất → ghi nhận → xem vi phạm. Cho phép trả một phần phiếu.
Không gộp “trả sách” với “đã thu tiền” thành một hành động không rõ.

Gia hạn: danh sách khoản còn mở → lý do đủ/chưa đủ điều kiện → chọn ngày trả mới → căn cứ → xác nhận nghiệp vụ tại quầy.
Code hiện hành có xác nhận không có bạn đọc khác đăng ký mượn; đó là xác nhận theo nội quy, không tạo thêm module đặt trước.
Không tự áp số ngày/lần hoặc số lần gia hạn. Không bắt quản lý cấu hình một hạn mức mới chỉ để bật màn hình.

### Hai trạng thái độc giả

Hiện hai cột riêng: Đăng nhập và Quyền mượn. Biên mục đổi trạng thái đăng nhập có lý do;
Quản lý đổi quyền mượn có lý do và kiểm điều kiện mở. Hồ sơ trường được nhập/cập nhật qua danh sách trường.
Không xóa độc giả hoặc tạo thẻ thư viện; dùng thẻ trường để định danh.

### Nhập danh sách trường

Chọn tệp → kiểm tra/xem trước → phân biệt thêm mới/cập nhật/lỗi → xác nhận dòng hợp lệ → xuất dòng lỗi.
Nêu số dòng hợp lệ và dòng lỗi, chỉ ra dòng Excel gốc. Theo triển khai hiện tại: tối đa 500 dòng, 10 MiB.
Một quy trình chung cho sinh viên và cán bộ/giảng viên; Portal chỉ là nguồn dữ liệu khác khi có tích hợp được phép.
Không tự nhận là đã kết nối Portal thật; không thêm pipeline nhập thứ hai trong UI.

### DDC23 và MARC21

Phân loại DDC được cán bộ đối chiếu bộ bản in tiếng Việt rút gọn đã chốt; có vị trí tra và người xác nhận.
Mã DDC mô tả chủ đề; dãy kệ/ngăn là vị trí vật lý riêng.
MARC cơ bản cho nhập nhan đề, tác giả, ISBN, xuất bản; các trường ánh xạ profile địa phương.
Phần nâng cao giữ Leader, 008, các lần xuất hiện trường/chỉ thị/trường con và thứ tự.
Lưu nháp không được đổi thành đã kiểm tra. Thay hồ sơ nhan đề hoặc DDC có thể yêu cầu kiểm MARC lại.

082 chỉ thị thứ nhất 1 diễn đạt bản rút gọn; chỉ thị thứ hai 4 cho cơ quan khác LC.
Profile hiện có đang dùng $2=23. LOC hiện mô tả chi tiết thông tin ấn bản in, có thể bao gồm ngôn ngữ/năm;
chưa có dữ liệu thư mục chính xác của bộ bản in trường để tự điền các thành phần đó.
Đây là điểm phải đối chiếu bộ sách/profile khi triển khai thực tế, không tự khẳng định profile cục bộ là toàn bộ MARC21.

### Kiểm kê và thanh lý

Kiểm kê lập danh sách dự kiến và số lượng trước, loại sách đang mượn; quét đối chiếu; xác minh chênh lệch;
bắt đầu kiểm; ghi vị trí thực tế; chốt/hủy và xuất kết quả. Chưa kiểm được ghi thiếu khi chốt, không tự coi là mất. Bản chưa kiểm phát sinh khoản mượn phải chặn chốt.
Chỉ quản lý dãy kệ/ngăn trong một phòng, một tầng theo phạm vi đã chốt.

Thanh lý: Biên mục đề nghị → Quản lý duyệt/chốt trong một quyết định, hoặc từ chối có căn cứ.
Hiển thị chờ duyệt/chốt, đã thanh lý hoặc đã từ chối. Không có trạng thái đã duyệt nhưng chưa chốt. Kiểm lại khoản mượn mở ngay lúc chốt, không xóa lịch sử chứng từ.

### Vi phạm, thu tiền và phòng đọc

Sinh viên quá hạn có phép tính theo ngày/cuốn và ngày được miễn; cán bộ quá hạn có thông báo tới đơn vị.
Chưa xác nhận lịch miễn phạt thì không giả vờ phép tính đã chốt. Các mức bồi thường lấy đúng căn cứ hiện hành;
giá tương đương/chi phí trang cần người có quyền quyết định.
Thủ thư thu tiền nhưng không hủy hiệu lực phiếu phạt. Quản lý hủy hiệu lực có lý do, kể cả phiếu đã thu; giữ biên lai, không tự hoàn tiền.
Không tự mở quyền mượn ngay khi thu tiền.

Phòng đọc: quét thẻ trường, nhận thẻ/giao chìa khóa; lúc ra nhận lại chìa khóa/trả thẻ và đóng lượt.
Phải chặn trùng chìa khóa hoặc lượt đang mở. Đọc tại chỗ không tạo phiếu mượn về nhà.

### Hệ thống và phục hồi

Nhân viên chỉ cần biết kết nối hoạt động hay cần hỗ trợ. Chi tiết TCP/IP và lỗi kỹ thuật mở theo nhu cầu hỗ trợ.
Phục hồi cần chọn đúng bản sao, thông báo ảnh hưởng và xác nhận có chủ đích; giữ bản sao an toàn và chặn ghi theo server.
Cấu hình trên main hiện là API đọc; thiết kế không giả tạo nút lưu cấu hình phía client.

## 6. Chuyển sang WinForms mà giữ kiến trúc hiện tại

| Thành phần thiết kế | Gợi ý triển khai native | Khu vực code liên quan |
| --- | --- | --- |
| Shell và menu theo vai trò | MainForm + TableLayoutPanel, panel điều hướng + UserControl nội dung, trạng thái cố định | TV1/HT-01, Program.cs |
| Phiên và quyền | Dùng SessionContext sẵn có; map vai trò sang menu; kiểm lại ở service/server | TV1/HT-02, Catalog/Shared, Circulation/Shared |
| Form có nhãn, lỗi cạnh ô | Label, TextBox, ComboBox, DateTimePicker, ErrorProvider; TabIndex và AccessibleName | Base form dùng chung, CatalogEditor, các form TV1/TV3 |
| Danh sách | DataGridView chọn cột rõ ràng, tên tiếng Việt, trạng thái có chữ; phân trang/lọc theo API | CatalogListForm, ReaderDirectory, các grid TV3 |
| Nhập trường | Wizard trong một vùng nội dung, vẫn gọi preview/commit hiện có | ReaderImportForm, ReaderImportClientService |
| Biên mục | Form cơ bản ánh xạ codec hiện có + chế độ nâng cao; không bỏ kiểm profile | TitleForm, MarcForm, MarcEditorCodec |
| Kho | Chung panel tiến độ/trạng thái, phân biệt bước và quyền | StocktakeForm, DisposalForm |
| Máy quét / in | Dùng ô có focus nhận Enter; giữ ZXing/PrintPreview/ReceiptPrinter hiện có | TL-07, LT-01/02/04, PD-01 |
| DPI / bàn phím | Cân nhắc project property PerMonitorV2; thống nhất AutoScaleMode ở base/derived form; thử DPI thật | ThuVienDAU.WinForms.csproj, các base form |

Không đưa HTML/CSS, framework web hoặc mã Stitch trực tiếp vào project như một thay đổi kiến trúc.
Prototype là hợp đồng bố cục và thao tác. Giữ DTO/TCP, giao dịch, nhật ký và kiểm quyền trên máy chủ.

## 7. Phân công áp dụng đề xuất

- **TV1 — Huỳnh Công Thủ:** shell, đăng nhập, menu theo vai trò, độc giả/nhập trường, tài khoản, hệ thống/báo cáo độc giả; cùng nhóm chốt base controls.
- **TV2 — Võ Ngọc Bình:** tài liệu, DDC/MARC, bản sách, dãy/ngăn, đề tài, in nhãn, kiểm kê, thanh lý và báo cáo kho.
- **TV3 — Trần Mỹ Nhung:** mượn–trả/gia hạn, lịch sử/in, vi phạm/thu tiền, phòng đọc, góp ý và báo cáo lưu thông.

Thứ tự tích hợp: shell/base controls → mượn–trả và hồ sơ độc giả → biên mục/kho → hệ thống/báo cáo.
Đây là thứ tự triển khai đề xuất, không phải xác nhận rằng code giao diện đã được sửa hoặc đã nghiệm thu.

## 8. Giới hạn và bước nghiệm thu

Kết quả tự động nằm trong KIEM_TRA_PROTOTYPE.json: mở các màn hình theo quyền ở ba kích thước,
thử luồng chính và đo tương phản một số cặp màu. Các kiểm tra đó không xác minh SQL/TCP, hardware,
đầy đủ MARC, screen reader, DPI native hoặc khả năng sử dụng thực tế của cán bộ.
Trước khi áp dụng rộng, chạy bộ thử người dùng và đối chiếu nghiệp vụ với đại diện thư viện.

## 9. Rà soát theo yêu cầu mới — 28/11/2026

Menu và lối tắt chỉ dùng nhãn chữ; bỏ icon trang trí. Màu chủ đạo đã chốt: trắng và **#b8240b**, hover #941c08, nền chọn #fff0eb; màu trạng thái vẫn có nhãn đi kèm. Chi tiết các lệch chức năng và những phần chưa mô phỏng đầy đủ nằm trong **DOI_CHIEU_CODE.md**. Kết quả thử bản mẫu nằm trong **KIEM_TRA_PROTOTYPE.json**.

## 10. Nhận diện và typography — 28/11/2026

Font chủ đạo đổi sang **Roboto**, nhúng local cho prototype và nhúng trực tiếp trong năm bản HTML tĩnh. Logo gốc do người dùng gửi được đặt ở đầu sidebar và phần đăng nhập, giữ nguyên tỉ lệ/màu/nền trong suốt. Menu chức năng vẫn chỉ có nhãn chữ. Token font native là đề xuất cho lần triển khai WinForms, chưa thay C# hoặc cài font Windows.

### Menu phẳng theo ảnh đã chốt

Bỏ khung và bo góc ở menu. Nhóm cha là dòng chữ in hoa với đường phân cách ngang mảnh; mục con thụt vào. Mục đang chọn dùng chữ đỏ trên nền trắng, không hộp màu hay đường nhánh. Mở/thu gọn bằng dấu chỉ hướng nhỏ; giữ trạng thái mở khi thao tác. Thanh bên 256px (224px khi cửa sổ nhỏ).