using ThuVienDAU.Models;
using ThuVienDAU.Protocol;
using ThuVienDAU.Server.Modules.TV1_HuynhCongThu.DG;
namespace ThuVienDAU.Server.Controllers;
public sealed class ReaderManagementController(ReaderManagementService service)
{
    public async Task<object> HandleAsync(TcpRequest request, string token, CancellationToken ct)
    {
        if (request.Command == "TV1_READER_SEARCH")
            return new ReaderSearchResult(await service.SearchAsync(token, TV1Controller.Body<ReaderQuery>(request).Query, ct));
        if (request.Command == "TV1_READER_FORM_OPTIONS")
            return await service.GetFormOptionsAsync(token, ct);
        if (request.Command == "TV1_READER_UPDATE")
        {
            var update = TV1Controller.Body<ReaderUpdateCommand>(request);
            return await service.UpdateReaderAsync(new ReaderUpdateRequest(
                token, update.ReaderId, update.Name, update.ReaderType,
                update.FacultyId, update.MajorCode, update.ProfileStatus, update.CanBorrow, update.Reason, update.SuspensionDays), ct);
        }
        var command = TV1Controller.Body<BorrowPermissionCommand>(request);
        return await service.SetBorrowPermissionAsync(command.ReaderId, new BorrowPermissionRequest(token, command.CanBorrow, command.Reason, command.SuspensionDays), ct);
    }
}
