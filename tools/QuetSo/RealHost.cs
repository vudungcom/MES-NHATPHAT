// [RA-SOCHUNG 2026-10-31] Phần nối SQL Server THẬT của QuetSo — CHỈ ĐỌC.
//   Chuỗi kết nối: --cs "<chuỗi>"  hoặc  biến môi trường MES_CS  hoặc  ../../MES.Web/appsettings.json (ConnectionStrings:DefaultConnection).
//   An toàn: mọi câu đọc chạy trong 1 giao dịch và luôn ROLLBACK ở cuối; không gọi SaveChanges → không ghi gì vào DB.
//   Chạy được trên MES_TEST và MES (in tên DB ở đầu để chắc đang quét đúng DB).
using System.Text;
using System.Text.Json;
using MES.Web.Data;
using MES.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace QuetSo;

public static class Host
{
    static string? ReadAppSettings()
    {
        foreach (var path in new[] { "../../MES.Web/appsettings.json", "../MES.Web/appsettings.json", "MES.Web/appsettings.json" })
        {
            if (!File.Exists(path)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var c) && c.TryGetProperty("DefaultConnection", out var d))
            {
                Console.WriteLine("Chuỗi kết nối lấy từ " + Path.GetFullPath(path));
                return d.GetString();
            }
        }
        return null;
    }

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string cs = "";
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--cs" && i + 1 < args.Length) cs = args[++i];
        if (cs.Length == 0) cs = Environment.GetEnvironmentVariable("MES_CS") ?? ReadAppSettings() ?? "";
        if (cs.Length == 0) { Console.WriteLine("Không tìm thấy chuỗi kết nối. Chạy trong thư mục tools/QuetSo, hoặc thêm --cs \"Server=...;Database=MES_TEST;...\""); return 2; }
        try
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs)
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
            await db.Database.OpenConnectionAsync();
            await using var tx = await db.Database.BeginTransactionAsync();   // chỉ đọc: luôn Rollback bên dưới
            var dbName = await db.Database.SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]").SingleAsync();
            if (args.Contains("--rangbuoc"))   // [PH1112C-RANGBUOC 2026-12-11] chỉ thử ràng buộc CHECK (không quét PO)
            {
                var rc = await RangBuocAsync(db, dbName);
                await tx.RollbackAsync();
                return rc;
            }
            Console.WriteLine($"Đang quét DB: {dbName} (chỉ đọc)");
            await CauTrucN21Async(db);   // [QUET-N21-CK]
            var led = new HandoverLedgerService(db);
            var res = await QuetCore.ScanAsync(db, led);
            await tx.RollbackAsync();
            var file = $"ketqua_quet_{dbName}_{DateTime.Now:MMddHHmmss}.txt";
            await using (var fw = new StreamWriter(file, false, new UTF8Encoding(true)))
                QuetCore.Write(res, fw, dbName);
            QuetCore.Write(res, Console.Out, dbName);
            Console.WriteLine();
            Console.WriteLine("Đã ghi: " + Path.GetFullPath(file));
            return res.Findings.Count == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("LỖI CHẠY: " + ex);
            return 3;
        }
    }

    // [PH1112C-RANGBUOC 2026-12-11] Thử định nghĩa THẬT của từng CHECK trên DB với mọi giá trị code ghi (RangBuocCore.DanhSach) — CHỈ ĐỌC (SELECT trên VALUES,
    //   trong giao dịch luôn Rollback). Mã thoát: 0 = DB cho hết · 1 = có phép bị CHẶN / thiếu ràng buộc (gói mới thêm giá trị mà chưa có SQL) · 3 = lỗi chạy.
    //   In thêm (chỉ để biết) CHECK trên các bảng này mà bộ thử không đụng (ràng buộc số lượng / giờ — không phải giá trị code).
    //   Nguồn: CLAUDE ([RASOAT-DB] 11/12, SQL 24 phần C); HÙNG 11/12 19:08 OK gói PH1112c.
    static async Task<int> RangBuocAsync(AppDbContext db, string dbName)
    {
        var cn = db.Database.GetDbConnection();
        var tx = db.Database.CurrentTransaction?.GetDbTransaction();
        var defs = new Dictionary<string, (string Bang, string Def, bool Tat)>(StringComparer.OrdinalIgnoreCase);   // [rà độc lập L3] + CHECK đang tắt
        await using (var cmd = cn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT name, OBJECT_NAME(parent_object_id), definition, is_disabled FROM sys.check_constraints";
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync()) defs[rd.GetString(0)] = (rd.GetString(1), rd.GetString(2), rd.GetBoolean(3));
        }
        var list = RangBuocCore.DanhSach();
        var lines = new List<string>();
        int cho = 0, chan = 0, thieu = 0, loi = 0, tat = 0;
        foreach (var t in list)
        {
            if (!defs.TryGetValue(t.RangBuoc, out var d)) { thieu++; lines.Add($"  KHONG CO RANG BUOC  {t.RangBuoc} ({string.Join(", ", t.Cot)}) = {t.GiaTriText} · nguồn code: {t.Nguon}"); continue; }
            if (d.Tat) { tat++; lines.Add($"  CHECK DANG TAT (không thử, DB không chặn)  {t.RangBuoc} = {t.GiaTriText}"); continue; }   // [rà độc lập L3]
            try   // [rà độc lập L1] lỗi SQL của 1 phép (định nghĩa lạ…) = LOI → tính SAI, không lẫn với "không nối được DB" (mã 3)
            {
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = RangBuocCore.Sql(d.Def, t);
            for (int i = 0; i < t.GiaTri.Length; i++)
            {
                var p = cmd.CreateParameter();
                p.ParameterName = "@p" + i;
                if (t.GiaTri[i] is int iv) { p.DbType = System.Data.DbType.Int32; p.Value = iv; }
                else { p.DbType = System.Data.DbType.String; p.Size = 50; p.Value = (object?)t.GiaTri[i] ?? DBNull.Value; }
                cmd.Parameters.Add(p);
            }
            var n = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            if (n == 0) cho++;
            else { chan++; lines.Add($"  CHAN  {t.RangBuoc} ({string.Join(", ", t.Cot)}) = {t.GiaTriText} · nguồn code: {t.Nguon} · định nghĩa DB: {d.Def}"); }
            }
            catch (Exception ex) { loi++; lines.Add($"  LOI THU  {t.RangBuoc} = {t.GiaTriText} · {ex.Message} · định nghĩa DB: {d.Def}"); }
        }
        var dung = list.Select(x => x.RangBuoc).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bangs = list.Where(x => defs.ContainsKey(x.RangBuoc)).Select(x => defs[x.RangBuoc].Bang).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var khac = defs.Where(x => bangs.Contains(x.Value.Bang) && !dung.Contains(x.Key)).OrderBy(x => x.Key).ToList();
        var file = $"ketqua_rangbuoc_{dbName}_{DateTime.Now:MMddHHmmss}.txt";
        await using (var fw = new StreamWriter(file, false, new UTF8Encoding(true)))
        {
            foreach (var w in new TextWriter[] { fw, Console.Out })
            {
                await w.WriteLineAsync($"[PH1112C-RANGBUOC] Thử ràng buộc CHECK trên DB {dbName} (chỉ đọc) với mọi giá trị code ghi: {list.Count} phép · CHO {cho} · CHAN {chan} · KHÔNG CÓ RÀNG BUỘC {thieu} · LỖI THỬ {loi} · CHECK ĐANG TẮT {tat}");
                foreach (var l in lines) await w.WriteLineAsync(l);
                if (khac.Count > 0) await w.WriteLineAsync($"  (chỉ để biết) CHECK khác trên các bảng này, không phải giá trị code: {string.Join(", ", khac.Select(x => x.Key))}");
                await w.WriteLineAsync(chan == 0 && thieu == 0 && loi == 0 ? "KẾT QUẢ RÀNG BUỘC: ĐẠT" : "KẾT QUẢ RÀNG BUỘC: SAI — DB chặn giá trị code ghi (gói mới thêm giá trị mà chưa có SQL?) → gửi file cho Claude");
            }
        }
        Console.WriteLine("Đã ghi: " + Path.GetFullPath(file));
        return chan == 0 && thieu == 0 && loi == 0 ? 0 : 1;
    }

    // [QUET-N21-CK 2026-11-25] Gói G-D (luật N21): in ràng buộc CHECK của HandoverNgReports / NgCases (để biết giá trị nguồn mới có cần SQL không)
    //   + số dòng WTS có NG mà không có vụ (dòng rất cũ trước vụ lỗi). CHỈ ĐỌC, chạy trong giao dịch luôn Rollback như phần quét.
    //   Nguồn: CLAUDE 25/11 (bản em hiểu G-D, câu B); HÙNG 25/11 16:27 "ok tự làm đi".
    static async Task CauTrucN21Async(AppDbContext db)
    {
        var cn = db.Database.GetDbConnection();
        var tx = db.Database.CurrentTransaction?.GetDbTransaction();
        async Task Q(string title, string sql)
        {
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            Console.WriteLine("[QUET-N21-CK] " + title);
            await using var rd = await cmd.ExecuteReaderAsync();
            int n = 0;
            while (await rd.ReadAsync())
            {
                var cols = new List<string>();
                for (int i = 0; i < rd.FieldCount; i++) cols.Add(rd.GetName(i) + "=" + (rd.IsDBNull(i) ? "NULL" : Convert.ToString(rd.GetValue(i))));
                Console.WriteLine("   " + string.Join(" | ", cols));
                n++;
            }
            if (n == 0) Console.WriteLine("   (không có dòng nào)");
        }
        try
        {
            await Q("Rang buoc CHECK", "SELECT OBJECT_NAME(parent_object_id) AS Bang, name AS Ten, definition AS DieuKien FROM sys.check_constraints "
                + "WHERE OBJECT_NAME(parent_object_id) IN (N'HandoverNgReports', N'NgCases')");
            await Q("Dong WTS co NG khong vu", "SELECT COUNT(*) AS SoDong, SUM(CASE WHEN NgReason IS NULL THEN 1 ELSE 0 END) AS KhongChuLyDo, MIN(StartTime) AS SomNhat, MAX(StartTime) AS MuonNhat "
                + "FROM dbo.WtsProductionLogs WHERE IsVoided = 0 AND QtyNg > 0 AND NgCaseId IS NULL");
            await Q("Cot nguon", "SELECT TABLE_NAME AS Bang, COLUMN_NAME AS Cot, CHARACTER_MAXIMUM_LENGTH AS DoDai FROM INFORMATION_SCHEMA.COLUMNS "
                + "WHERE (TABLE_NAME = N'HandoverNgReports' AND COLUMN_NAME IN (N'SourceCell', N'Origin')) OR (TABLE_NAME = N'NgCases' AND COLUMN_NAME = N'OriginKind')");
        }
        catch (Exception ex) { Console.WriteLine("[QUET-N21-CK] LỖI ĐỌC: " + ex.Message); }
    }
}
