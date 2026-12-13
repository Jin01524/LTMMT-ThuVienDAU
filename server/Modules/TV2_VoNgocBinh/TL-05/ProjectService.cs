using System.Text.Json;
using ThuVienDAU.Protocol;
namespace ThuVienDAU.Catalog;
internal static class ProjectService
{
    internal static async Task<ProjectSummaryItem[]> List(CatalogStore s,CatalogQuery q,CancellationToken ct)
    {
        var term=WorkRules.Like(q);
        var rows=await s.Rows(@"
            SELECT d.IdDauTaiLieu, d.NhanDe, d.LoaiTaiLieu, d.MaNganh, n.TenNganh, d.KhoaHoc,
                   COALESCE(GROUP_CONCAT(DISTINCT CASE WHEN v.VaiTro='THUC_HIEN' THEN CONCAT(dg.HoTen,' (',dg.MaDinhDanhTruong,')') END ORDER BY dg.HoTen SEPARATOR ', '), '') AS SinhVienThucHien,
                   COALESCE(GROUP_CONCAT(DISTINCT CASE WHEN v.VaiTro='HUONG_DAN' THEN dg.HoTen END ORDER BY dg.HoTen SEPARATOR ', '), '') AS NguoiHuongDan,
                   COALESCE(MAX(JSON_LENGTH(d.DanhSachTep)), 0) AS SoTep
            FROM DauTaiLieu d
            LEFT JOIN NganhDaoTao n ON n.MaNganh = d.MaNganh
            LEFT JOIN ThanhVienDeTai v ON v.IdDauTaiLieu = d.IdDauTaiLieu
            LEFT JOIN DocGia dg ON dg.IdDocGia = v.IdDocGia
            WHERE d.LoaiTaiLieu IN ('DO_AN','LUAN_VAN')
              AND (d.NhanDe LIKE @q ESCAPE '!'
                   OR CAST(d.IdDauTaiLieu AS CHAR) = @exact
                   OR COALESCE(d.MaNganh,'') LIKE @q ESCAPE '!'
                   OR COALESCE(n.TenNganh,'') LIKE @q ESCAPE '!'
                   OR COALESCE(d.KhoaHoc,'') LIKE @q ESCAPE '!'
                   OR COALESCE(dg.HoTen,'') LIKE @q ESCAPE '!'
                   OR COALESCE(dg.MaDinhDanhTruong,'') LIKE @q ESCAPE '!')
            GROUP BY d.IdDauTaiLieu, d.NhanDe, d.LoaiTaiLieu, d.MaNganh, n.TenNganh, d.KhoaHoc
            ORDER BY d.IdDauTaiLieu ASC
            LIMIT 100 OFFSET @off",ct,("q",term),("exact",q.Text.Trim()),("off",q.Offset));
        return rows.Select(r=>new ProjectSummaryItem(
            Convert.ToInt32(r["IdDauTaiLieu"]),
            (string)r["NhanDe"]!,
            (string)r["LoaiTaiLieu"]!,
            r["MaNganh"] as string,
            r["TenNganh"] as string,
            r["KhoaHoc"] as string,
            r["SinhVienThucHien"] as string ?? "",
            r["NguoiHuongDan"] as string ?? "",
            Convert.ToInt32(r["SoTep"] ?? 0))).ToArray();
    }
    internal static async Task<ProjectItem> Get(CatalogStore s,int id,CancellationToken ct)
    {
        var t=await WorkRules.Title(s,id,ct);RequireProject(t);
        var members=await s.Rows("SELECT v.IdDocGia,v.VaiTro,d.HoTen,d.MaDinhDanhTruong FROM ThanhVienDeTai v JOIN DocGia d USING(IdDocGia) WHERE v.IdDauTaiLieu=@id ORDER BY v.IdDocGia,v.VaiTro",ct,("id",id));
        return new(id,t["MaNganh"] as string,t["KhoaHoc"] as string,members.Select(x=>new ProjectMember(Convert.ToInt32(x["IdDocGia"]),(string)x["VaiTro"]!,(string)x["HoTen"]!,(string)x["MaDinhDanhTruong"]!)).ToArray(),JsonSerializer.Deserialize<AttachmentItem[]>((string)t["DanhSachTep"]!,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!,Convert.ToUInt64(t["PhienBan"]),(string)t["NhanDe"]!,(string)t["LoaiTaiLieu"]!);
    }
    internal static void RequireProject(Dictionary<string,object?> t){if(t["LoaiTaiLieu"] as string is not ("DO_AN" or "LUAN_VAN"))throw new InvalidOperationException("Chỉ áp dụng đồ án/luận văn.");}
    internal static async Task<ProjectItem> Save(CatalogStore s,ProjectItem item,int actor,CancellationToken ct)
    {
        if(item.KhoaHoc?.Length>30||item.MaNganh?.Length!=7||item.ThanhVien is null||item.ThanhVien.Length>30||item.ThanhVien.Any(x=>x is null)||item.ThanhVien.DistinctBy(x=>(x.IdDocGia,x.VaiTro)).Count()!=item.ThanhVien.Length)throw new InvalidOperationException("Cần mã ngành 7 chữ số, khóa tối đa 30 ký tự, tối đa 30 thành viên không trùng.");
        foreach(var m in item.ThanhVien)
        {
            var rows=await s.Rows("SELECT LoaiDocGia FROM DocGia WHERE IdDocGia=@id",ct,("id",m.IdDocGia));
            if(rows.Count==0||m.VaiTro is not ("THUC_HIEN" or "HUONG_DAN")||m.VaiTro=="THUC_HIEN"&&rows[0]["LoaiDocGia"] as string!="SINH_VIEN"||m.VaiTro=="HUONG_DAN"&&rows[0]["LoaiDocGia"] as string is not ("GIANG_VIEN" or "TRO_GIANG" or "CAN_BO"))throw new InvalidOperationException("Thành viên không phù hợp vai trò sinh viên / cán bộ hướng dẫn.");
        }
        int targetId;
        ProjectItem? old=null;
        if(item.IdDauTaiLieu==0)
        {
            var titleName=item.NhanDe?.Trim()??"";
            if(titleName.Length is 0 or >500)throw new InvalidOperationException("Nhập tên đồ án hoặc luận văn (tối đa 500 ký tự).");
            if(item.LoaiTaiLieu is not ("DO_AN" or "LUAN_VAN"))throw new InvalidOperationException("Loại tài liệu phải là Đồ án hoặc Luận văn.");
            targetId=await s.Execute("INSERT INTO DauTaiLieu(NhanDe,LoaiTaiLieu,TrangThaiPhanLoai,DangHienThi,MaNganh,KhoaHoc) VALUES(@ten,@loai,'CHUA_PHAN_LOAI',1,@major,@course)",ct,("ten",titleName),("loai",item.LoaiTaiLieu),("major",item.MaNganh),("course",item.KhoaHoc?.Trim()));
        }
        else
        {
            var t=await WorkRules.Title(s,item.IdDauTaiLieu,ct);RequireProject(t);WorkRules.Version(t,item.PhienBan);
            old=await Get(s,item.IdDauTaiLieu,ct);
            targetId=item.IdDauTaiLieu;
            await s.Execute("UPDATE DauTaiLieu SET MaNganh=@major,KhoaHoc=@course WHERE IdDauTaiLieu=@id",ct,("major",item.MaNganh),("course",item.KhoaHoc?.Trim()),("id",targetId));
        }
        await s.Execute("DELETE FROM ThanhVienDeTai WHERE IdDauTaiLieu=@id",ct,("id",targetId));
        foreach(var m in item.ThanhVien)await s.Execute("INSERT INTO ThanhVienDeTai VALUES(@id,@reader,@role)",ct,("id",targetId),("reader",m.IdDocGia),("role",m.VaiTro));
        // Files can only be changed by the managed upload service; never accept arbitrary paths.
        var result=await Get(s,targetId,ct);await s.Audit(actor,"TV2_PROJECT_SAVE","DauTaiLieu",targetId.ToString(),old,result,ct);return result;
    }
}
