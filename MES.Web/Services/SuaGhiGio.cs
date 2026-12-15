using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MES.Web.Data;
using MES.Web.Data.Entities;

namespace MES.Web.Services;

// =====================================================================
// [DONG17-GHI-DU 2026-12-14] Dòng 17 — "ghi đủ giờ sửa mới giao" + cộng dồn Số lượng theo vụ.
//   Nguồn: KHÁCH 12/12 Câu hỏi 6 (Hùng chuyển 15:22): 6.1 A mã vụ như 1 NC — tổng Số lượng ghi giờ sửa (Việc không ra sản phẩm) của vụ
//   ≤ số chiếc, ghi đủ thì mới giao (như Gia công nhập WTS NC rồi mới giao) · 6.2 A Kho không chặn · 6.3 A chiếc sửa chưa đạt cũng
//   tính trong số đã ghi · 6.4 vụ đã ghi giờ trước bản này giữ như cũ; chiếc XXN không ghi giờ. HÙNG 14/12 16:43 cho Claude tự quyết.
//   Luật (theo bộ phận + vụ, giống "Chưa làm" của 1 NC):
//     Còn chờ sửa = Σ Số lượng ghi giờ (dòng còn hiệu lực, có bộ phận) − Σ Kết quả sửa (đạt + chưa đạt; loại sửa thường + 3a SUACHO)
//     • Ghi giờ: Số lượng mới + Còn chờ sửa ≤ số chiếc bộ phận đang giữ (ô Hàng lỗi + Hàng sửa).
//     • Kết quả sửa (Sửa tại bộ phận mình / 3a Sửa xong — chờ XXN): đạt + chưa đạt ≤ Còn chờ sửa. Kho không chặn. XXN 1 OK / 3b không chặn.
//     • Huỷ / sửa dòng ghi giờ làm Còn chờ sửa âm → chặn (huỷ Kết quả sửa trước).
//     • Workflow OFF: chỉ cảnh báo (ghi giờ) / không chặn (Kết quả sửa — form không có kênh cảnh báo).
//     • Chỉ vụ tạo từ mốc "Dong17.ApDungTu" (SystemSettings, SQL 29); không có mốc = luật tắt (DB chưa chạy SQL 29).
//   Số chỉ để kiểm — KHÔNG vào sổ Giao nhận (L6 không đổi). Mọi chỗ kiểm chạy dưới khoá PO MES_PO_<id> (ghi giờ + Kết quả sửa cùng khoá).
// =====================================================================
public static class SuaGhiGio
{
    public const string KeyMoc = "Dong17.ApDungTu";

    /// <summary>Mốc áp luật (null = chưa chạy SQL 29 / giá trị hỏng → luật tắt).</summary>
    public static async Task<DateTime?> MocAsync(AppDbContext db)
    {
        var v = await db.SystemSettings.AsNoTracking().Where(x => x.SettingKey == KeyMoc).Select(x => x.SettingValue).FirstOrDefaultAsync();
        return ParseMoc(v);
    }

    /// <summary>Chỉ nhận dạng năm-tháng-ngày (không nhầm ngày / tháng — rà độc lập mục 8). Sai dạng → null (luật tắt).</summary>
    public static DateTime? ParseMoc(string? v)
        => DateTime.TryParseExact((v ?? "").Trim(), new[] { "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd" },
               CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>Có mốc áp luật không (form Giao / xử lý hàng: báo sớm lỗi mới phát hiện chưa ghi giờ được).</summary>
    public static async Task<bool> BatAsync(AppDbContext db) => await MocAsync(db) != null;

    /// <summary>Vụ có áp luật không: có mốc và vụ tạo từ mốc trở đi.</summary>
    public static async Task<bool> ApDungAsync(AppDbContext db, long caseId)
    {
        var moc = await MocAsync(db);
        if (moc == null) return false;
        var tao = await db.NgCases.AsNoTracking().Where(c => c.NgCaseId == caseId).Select(c => (DateTime?)c.CreatedAt).FirstOrDefaultAsync();
        return tao != null && tao.Value >= moc.Value;
    }

    /// <summary>Kết quả sửa có tính vào "đã sửa" không: sửa thường (Kind null) + 3a SUACHO. XXN 1 OK / 3b không ghi giờ.</summary>
    public static bool KindTinh(string? kind) => kind == null || kind == HandoverRepairKind.SuaCho;

    /// <summary>Σ Số lượng đã ghi giờ của (vụ, bộ phận) — bỏ dòng <paramref name="truId"/> (dòng đang sửa / huỷ).</summary>
    public static async Task<decimal> DaGhiAsync(AppDbContext db, long caseId, string group, long? truId = null)
    {
        var q = await db.WorkerActivityLogs.AsNoTracking()
            .Where(a => !a.IsVoided && a.NgCaseId == caseId && a.ProcessGroup == group && a.Qty != null)
            .Select(a => new { a.ActivityLogId, a.Qty }).ToListAsync();
        return q.Where(a => truId == null || a.ActivityLogId != truId.Value).Sum(a => a.Qty ?? 0m);
    }

    /// <summary>Σ Kết quả sửa (đạt + chưa đạt) của (vụ, bộ phận) còn hiệu lực, loại tính (KindTinh).</summary>
    public static async Task<decimal> DaSuaAsync(AppDbContext db, long caseId, string group)
    {
        var q = await db.HandoverRepairResults.AsNoTracking()
            .Where(r => !r.IsVoided && r.NgCaseId == caseId && r.GroupCode == group)
            .Select(r => new { r.Kind, r.QtyPass, r.QtyFail }).ToListAsync();
        return q.Where(r => KindTinh(r.Kind)).Sum(r => r.QtyPass + r.QtyFail);
    }

    /// <summary>Còn chờ sửa = đã ghi − đã sửa (có thể âm khi dữ liệu OFF / huỷ ghi giờ OFF).</summary>
    public static async Task<(decimal DaGhi, decimal DaSua, decimal ConCho)> TinhAsync(AppDbContext db, long caseId, string group, long? truId = null)
    {
        var g = await DaGhiAsync(db, caseId, group, truId);
        var s = await DaSuaAsync(db, caseId, group);
        return (g, s, g - s);
    }

    /// <summary>Tất cả vụ của 1 PO: (vụ, bộ phận) → (áp luật, đã ghi, còn được bấm Kết quả sửa). Dùng cho form (chỉ hiển thị).</summary>
    public static async Task<Dictionary<(long Case, string Group), (bool ApDung, decimal DaGhi, decimal ConCho)>> TheoPoAsync(AppDbContext db, int khPlanDetailId)
    {
        var res = new Dictionary<(long, string), (bool, decimal, decimal)>();
        var moc = await MocAsync(db);
        if (moc == null) return res;
        var cases = await db.NgCases.AsNoTracking().Where(c => c.KhPlanDetailId == khPlanDetailId)
            .Select(c => new { c.NgCaseId, c.CreatedAt }).ToListAsync();
        if (cases.Count == 0) return res;
        var ids = cases.Select(c => c.NgCaseId).ToList();
        var acts = await db.WorkerActivityLogs.AsNoTracking()
            .Where(a => !a.IsVoided && a.NgCaseId != null && ids.Contains(a.NgCaseId.Value) && a.ProcessGroup != null && a.Qty != null)
            .Select(a => new { Case = a.NgCaseId!.Value, G = a.ProcessGroup!, a.Qty }).ToListAsync();
        var reps = await db.HandoverRepairResults.AsNoTracking()
            .Where(r => !r.IsVoided && r.KhPlanDetailId == khPlanDetailId && r.NgCaseId != null)
            .Select(r => new { Case = r.NgCaseId!.Value, G = r.GroupCode, r.Kind, r.QtyPass, r.QtyFail }).ToListAsync();
        foreach (var c in cases)
        {
            bool ap = c.CreatedAt >= moc.Value;
            foreach (var g in HandoverLedgerService.GroupCodes)
            {
                if (g == "KHO") continue;
                var ghi = acts.Where(a => a.Case == c.NgCaseId && a.G == g).Sum(a => a.Qty ?? 0m);
                var sua = reps.Where(r => r.Case == c.NgCaseId && r.G == g && KindTinh(r.Kind)).Sum(r => r.QtyPass + r.QtyFail);
                res[(c.NgCaseId, g)] = (ap, ghi, ghi - sua);
            }
        }
        return res;
    }

    /// <summary>Trang Nhập WTS (chỉ hiển thị): (vụ, bộ phận) → còn chờ sửa của các vụ ÁP LUẬT thuộc các PO; bỏ dòng đang sửa <paramref name="truId"/>.</summary>
    public static async Task<Dictionary<(long Case, string Group), decimal>> ConChoTheoPoAsync(AppDbContext db, ICollection<int> poIds, long? truId = null)
    {
        var res = new Dictionary<(long, string), decimal>();
        var moc = await MocAsync(db);
        if (moc == null || poIds.Count == 0) return res;
        var ids = await db.NgCases.AsNoTracking().Where(c => poIds.Contains(c.KhPlanDetailId) && c.CreatedAt >= moc.Value).Select(c => c.NgCaseId).ToListAsync();
        if (ids.Count == 0) return res;
        var acts = await db.WorkerActivityLogs.AsNoTracking()
            .Where(a => !a.IsVoided && a.NgCaseId != null && ids.Contains(a.NgCaseId.Value) && a.ProcessGroup != null && a.Qty != null)
            .Select(a => new { a.ActivityLogId, Case = a.NgCaseId!.Value, G = a.ProcessGroup!, a.Qty }).ToListAsync();
        var reps = await db.HandoverRepairResults.AsNoTracking()
            .Where(r => !r.IsVoided && r.NgCaseId != null && ids.Contains(r.NgCaseId.Value))
            .Select(r => new { Case = r.NgCaseId!.Value, G = r.GroupCode, r.Kind, r.QtyPass, r.QtyFail }).ToListAsync();
        foreach (var a in acts.Where(a => truId == null || a.ActivityLogId != truId.Value))
            res[(a.Case, a.G)] = res.GetValueOrDefault((a.Case, a.G)) + (a.Qty ?? 0m);
        foreach (var r in reps.Where(r => KindTinh(r.Kind)))
            res[(r.Case, r.G)] = res.GetValueOrDefault((r.Case, r.G)) - (r.QtyPass + r.QtyFail);
        return res;
    }

    // ── Lời báo (dùng chung máy chủ + bộ kiểm) ───────────────────────────────────────
    public static string GhiVuotMsg(long caseId, string group, decimal held, decimal conCho)
    {
        var no = NgCaseNo.Format(caseId);
        var gl = HandoverLedgerService.GroupLabel(group);
        var toiDa = Math.Max(0, held - Math.Max(0, conCho));
        return conCho > 0
            ? $"{NgCaseNo.TermCap} {no}: {gl} đang giữ {held:0.##} chiếc, đã ghi giờ sửa {conCho:0.##} chiếc chưa bấm Kết quả sửa — Số lượng tối đa {toiDa:0.##}."
              + (toiDa <= 0 ? " Bấm Kết quả sửa (Giao / xử lý hàng → Sửa tại bộ phận mình) cho số đã ghi trước khi ghi thêm." : "")
            : $"{NgCaseNo.TermCap} {no}: {gl} đang giữ {held:0.##} chiếc — Số lượng tối đa {toiDa:0.##}.";
    }

    public static string SuaVuotMsg(long caseId, string group, decimal daGhi, decimal conCho, decimal muon)
        => $"{NgCaseNo.TermCap} {NgCaseNo.Format(caseId)}: {HandoverLedgerService.GroupLabel(group)} đã ghi giờ sửa {daGhi:0.##} chiếc, còn được bấm Kết quả sửa {Math.Max(0, conCho):0.##} chiếc — "
           + $"không ghi được {muon:0.##}. Ghi giờ sửa ở trang Nhập WTS → Việc không ra sản phẩm (chọn PO + {NgCaseNo.Term} + Số lượng) trước (luật \"ghi đủ giờ sửa mới giao\")."
           + (daGhi <= 0 ? $" Lỗi mới phát hiện: chọn \"{LblGiuLai}\" để có {NgCaseNo.Term}, ghi giờ sửa, rồi mới bấm Sửa tại bộ phận mình." : "");

    /// <summary>Chữ nút "Giữ lại" của form (HandoverForm LblGiu) — lời báo chỉ đường cho lỗi mới.</summary>
    public const string LblGiuLai = "Giữ lại, xử lý sau";

    public static string HuyAmMsg(long caseId, string group, decimal daSua, decimal conLai)
        => $"{NgCaseNo.TermCap} {NgCaseNo.Format(caseId)}: {HandoverLedgerService.GroupLabel(group)} đã bấm Kết quả sửa {daSua:0.##} chiếc — tổng Số lượng ghi giờ sửa còn lại {conLai:0.##} "
           + $"không được nhỏ hơn {daSua:0.##}. Huỷ Kết quả sửa trước (Giao nhận → Lịch sử phiếu) rồi mới huỷ / giảm dòng ghi giờ.";
}
