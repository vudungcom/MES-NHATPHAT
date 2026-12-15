// [PH1112C-RANGBUOC 2026-12-11] Bộ thử RÀNG BUỘC CHECK của DB thật với MỌI giá trị code ghi vào cột có CHECK — CHỈ ĐỌC.
//   Ghi nhớ từ [RASOAT-DB] 11/12 sáng (khách gặp "Chưa lưu được" 2 lần vì CHECK trên DB thiếu giá trị code mới: FromCell XL, ToCell LOIV / XLBU, OriginKind WTSBL —
//   bộ kiểm EF giả không có CHECK nên không bắt được). SQL 24 phần C đã thử 151 phép bằng tay; bộ này đưa vào trạm để gói sau thêm giá trị mới
//   (ô / loại phiếu / nguồn báo lỗi / loại vụ…) mà quên SQL thì trạm báo SAI ngay.
//   Danh sách giá trị lấy TỪ CODE (hằng / mảng của HandoverCell, HandoverPurpose, NgOrigin, HandoverNgSource, GroupCodes… — phản chiếu hằng string),
//   không gõ tay; chỗ code chỉ có chữ rời (Status phiếu, ProcessGroup WTS, Action lịch sử DS lỗi) ghi rõ nguồn ở dưới.
//   Cách thử: lấy ĐỊNH NGHĨA THẬT của CHECK trên DB (sys.check_constraints) → SELECT đếm dòng của (VALUES (@p…)) WHERE NOT (định nghĩa) — như SQL 24 phần C,
//   giá trị truyền bằng tham số (NULL = nvarchar NULL). Không đụng bảng thật. Chạy: tools\QuetSo  dotnet run -c Release -- --rangbuoc  (trạm: lệnh "rangbuoc";
//   kiemtra.bat bước [1c]). File lõi này không nối DB (bộ kiểm GiaoNhanFuzz kịch bản quet kiểm danh sách).
//   Nguồn: CLAUDE ([RASOAT-DB] 11/12 — Hùng 10:52 "sao ko rà soát được à", 10:59 "ko sửa cái này mà sai cái khác"); HÙNG 11/12 19:08 OK gói PH1112c.
using System.Reflection;
using MES.Web.Services;

namespace QuetSo;

public static class RangBuocCore
{
    /// <summary>1 phép thử: CHECK <paramref name="RangBuoc"/> với bộ giá trị cho các cột.</summary>
    public record Thu(string RangBuoc, string[] Cot, object?[] GiaTri, string Nguon)
    {
        public string GiaTriText => string.Join(", ", GiaTri.Select(v => v == null ? "NULL" : v is string s ? "'" + s + "'" : Convert.ToString(v)));
    }

    /// <summary>Hằng string public của 1 lớp (chỉ const) — gói sau thêm hằng mới thì bộ thử tự có giá trị đó.</summary>
    public static List<string> Consts(Type t, params string[] boQua)
        => t.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string) && !boQua.Contains(f.Name))
            .Select(f => (string)f.GetRawConstantValue()!).Distinct().ToList();

    /// <summary>Ô chỉ có trong sổ, KHÔNG ghi DB (bỏ khỏi phép thử ToCell): HandoverCell.LamHo (ô giữ của vụ làm hộ — xem chú thích tại hằng).</summary>
    public static readonly string[] CellChiTrongSo = { nameof(HandoverCell.LamHo) };
    /// <summary>HandoverNgSource: hằng không phải ô nguồn (Origin của phiếu báo lỗi) — thử riêng ở CK_HandoverNgReports_Origin / _Cause.</summary>
    public static readonly string[] NgSourceKhongPhaiO = { nameof(HandoverNgSource.DauVao), nameof(HandoverNgSource.DauRa) };

    public static List<Thu> DanhSach()
    {
        var l = new List<Thu>();
        void A(string rb, string cot, object? v, string ng) => l.Add(new Thu(rb, new[] { cot }, new[] { v }, ng));
        void A2(string rb, string c1, string c2, object? v1, object? v2, string ng) => l.Add(new Thu(rb, new[] { c1, c2 }, new[] { v1, v2 }, ng));
        var groups = HandoverLedgerService.GroupCodes;
        var outTo = HandoverPurpose.All.Select(HandoverPurpose.OutTarget).Where(x => x != null).Select(x => x!).Distinct().ToList();   // HUY, KHACH
        var cells = Consts(typeof(HandoverCell), CellChiTrongSo);   // MOI LOI SUA XL LOIV XLBU (+ ô mới sau này)

        // ── HandoverTransactions ─────────────────────────────────────
        A("CK_HandoverTransactions_FromCell", "FromCell", null, "phiếu cũ / suy theo loại");
        foreach (var c in HandoverCell.IssueCellsXl) A("CK_HandoverTransactions_FromCell", "FromCell", c, "HandoverCell.IssueCellsXl");
        A("CK_HandoverTransactions_ToCell", "ToCell", null, "theo loại phiếu");
        foreach (var c in cells) A("CK_HandoverTransactions_ToCell", "ToCell", c, "HandoverCell (hằng, trừ ô chỉ trong sổ)");
        A("CK_HandoverTransactions_Purpose", "Purpose", null, "phiếu cũ");
        foreach (var p in HandoverPurpose.All) A("CK_HandoverTransactions_Purpose", "Purpose", p, "HandoverPurpose.All");
        foreach (var s in new[] { "PENDING", "PARTIAL", "COMPLETED" })   // chữ rời trong HandoverService (lập / nhận / huỷ phần còn lại) + HandoverWhy.StatusOf
            A("CHK_HandoverTx_Status", "Status", s, "HandoverService Status");
        foreach (var f in groups)
            foreach (var t in groups.Concat(outTo))
                if (f != t) A2("CK_HandoverTransactions_FromGroupCode", "FromGroupCode", "ToGroupCode", f, t, "GroupCodes + OutTarget");
        foreach (var t in groups.Concat(outTo)) A("CK_HandoverTransactions_ToGroupCode", "ToGroupCode", t, "GroupCodes + OutTarget");
        // ── HandoverReceives: ô nhận = ô chỉ định thật (LOIV → LOI, XLBU → XL) ──
        A("CK_HandoverReceives_ToCell", "ToCell", null, "theo ô chỉ định");
        foreach (var c in cells.Select(HandoverCell.DesigOf).Where(x => x != null).Select(x => x!).Distinct())
            A("CK_HandoverReceives_ToCell", "ToCell", c, "HandoverCell.DesigOf");
        // ── NgCases ──────────────────────────────────────────────────
        foreach (var o in Consts(typeof(NgOrigin))) A("CK_NgCases_OriginKind", "OriginKind", o, "NgOrigin (hằng)");
        foreach (var g in groups) A("CK_NgCases_DetectGroup", "DetectGroupCode", g, "GroupCodes");
        A("CK_NgCases_CauseGroup", "CauseGroupCode", null, "không có nơi gây");
        foreach (var c in HandoverNgSource.Causes) A("CK_NgCases_CauseGroup", "CauseGroupCode", c, "HandoverNgSource.Causes");
        // ── HandoverNgReports: Kho chỉ nguồn Phôi; nhóm khác mọi nguồn còn lại ──
        var src = Consts(typeof(HandoverNgSource), NgSourceKhongPhaiO);   // PHOI CHUA DA NGW
        foreach (var g in groups)
            foreach (var s in src.Where(s => (g == "KHO") == (s == HandoverNgSource.Phoi)))
                foreach (var rb in new[] { "CK_HandoverNgReports_KhoPhoi", "CK_HandoverNgReports_Source" })
                    A2(rb, "GroupCode", "SourceCell", g, s, "HandoverNgSource (hằng ô nguồn)");
        foreach (var g in groups) A("CK_HandoverNgReports_Group", "GroupCode", g, "GroupCodes");
        foreach (var rb in new[] { "CK_HandoverNgReports_Cause", "CK_HandoverNgReports_Origin" })
        {
            foreach (var c in HandoverNgSource.Causes) A2(rb, "Origin", "CauseGroupCode", HandoverNgSource.DauVao, c, "Đầu vào × HandoverNgSource.Causes");
            A2(rb, "Origin", "CauseGroupCode", HandoverNgSource.DauRa, null, "Đầu ra × không nơi gây");
        }
        // ── HandoverRepairResults: ô sửa Hàng lỗi / Hàng sửa, chưa đạt chỉ ở ô Hàng sửa ──
        foreach (var c in new[] { HandoverCell.Loi, HandoverCell.Sua }) A("CK_HandoverRepairResults_Cell", "SourceCell", c, "CreateRepairResult (ô Hàng lỗi / Hàng sửa)");
        A2("CK_HandoverRepairResults_Fail", "SourceCell", "QtyFail", HandoverCell.Loi, 0, "ô Hàng lỗi: không có chưa đạt");
        A2("CK_HandoverRepairResults_Fail", "SourceCell", "QtyFail", HandoverCell.Sua, 1, "ô Hàng sửa: chưa đạt [N23-SUA-CHUADAT]");
        foreach (var g in groups) A("CK_HandoverRepairResults_Group", "GroupCode", g, "GroupCodes");
        // ── WTS ──────────────────────────────────────────────────────
        foreach (var pg in new[] { "GC", "TARO", "BAVIA", "WASHING", "KCS", "PKG" })   // WtsSaveService / HandoverWhy.Pg2Group (6 nhóm công đoạn ghi WTS)
            A("CK_WtsProductionLogs_ProcessGroup", "ProcessGroup", pg, "WtsSaveService ProcessGroup");
        foreach (var pg in WtsCategoryGroupMappingService.ProcessGroups.Select(x => x.Code)) A("CK_WtsCategoryGroupMappings_ProcessGroup", "ProcessGroup", pg, "WtsCategoryGroupMappingService.ProcessGroups");
        foreach (var a in new[] { "ADD", "EDIT", "DEL", "ON", "OFF" })   // NgCaseService (thêm / sửa / xoá / bật / tắt loại lỗi)
            A("CK_NgCategoryChangeLogs_Action", "Action", a, "NgCaseService Action");
        // ── [ACT-SL-VU 2026-12-12] WorkerActivityLogs.Qty (SQL 27): việc chung / dòng cũ NULL, giờ sửa có PO + vụ số nguyên ≥ 1 (WtsSaveService chặn ≤ 0 + số lẻ) ──
        A("CK_WorkerActivityLogs_Qty", "Qty", null, "việc chung / dòng cũ");
        A("CK_WorkerActivityLogs_Qty", "Qty", 1, "WtsSaveService [ACT-SL-VU] (số nguyên ≥ 1)");
        // ── [DONG17-GHI-DU 2026-12-14] WorkerActivityLogs.ProcessGroup (SQL 29): việc chung / dòng cũ NULL, ghi giờ sửa có PO + vụ = bộ phận (GroupCodes) ──
        A("CK_WorkerActivityLogs_ProcessGroup", "ProcessGroup", null, "việc chung / dòng cũ");
        foreach (var g in groups) A("CK_WorkerActivityLogs_ProcessGroup", "ProcessGroup", g, "WtsSaveService [DONG17-GHI-DU] (HandoverLedgerService.GroupCodes)");
        // ── [XXN-KH 2026-12-13] SQL 28: HandoverRepairResults.Kind (NULL = sửa + loại mục XXN) + bảng HandoverXxn (Kết quả XXN của KCS) ──
        A("CK_HandoverRepairResults_Kind", "Kind", null, "sửa thường / dòng cũ");
        foreach (var k in new[] { MES.Web.Data.Entities.HandoverRepairKind.Xxn, MES.Web.Data.Entities.HandoverRepairKind.XxnCho, MES.Web.Data.Entities.HandoverRepairKind.SuaCho })
            A("CK_HandoverRepairResults_Kind", "Kind", k, "HandoverRepairKind (mục XXN)");
        A("CK_HandoverXxn_Group", "GroupCode", HandoverService.XxnGroup, "HandoverService.XxnGroup (8.4 A chỉ KCS)");
        foreach (var k in new[] { MES.Web.Data.Entities.HandoverRepairKind.KqCho, MES.Web.Data.Entities.HandoverRepairKind.KqOk, MES.Web.Data.Entities.HandoverRepairKind.KqNg })
            A("CK_HandoverXxn_Kind", "Kind", k, "HandoverRepairKind (Kết quả XXN)");
        A("CK_HandoverXxn_Qty", "Qty", 1, "SaveXxnResultAsync (số nguyên ≥ 1)");
        foreach (var c in new object?[] { null, MES.Web.Data.Entities.HandoverRepairKind.SrcChua, MES.Web.Data.Entities.HandoverRepairKind.SrcDa })
            A("CK_HandoverXxn_Source", "SourceCell", c, "HandoverRepairKind.SrcChua / SrcDa (NG) · NULL (OK)");
        A2("CK_HandoverXxn_SourceNg", "Kind", "SourceCell", MES.Web.Data.Entities.HandoverRepairKind.KqOk, null, "OK: không có ô");
        foreach (var c in new[] { MES.Web.Data.Entities.HandoverRepairKind.SrcChua, MES.Web.Data.Entities.HandoverRepairKind.SrcDa })
            A2("CK_HandoverXxn_SourceNg", "Kind", "SourceCell", MES.Web.Data.Entities.HandoverRepairKind.KqNg, c, "NG: Chưa kiểm / Đã kiểm xong");
        return l;
    }

    /// <summary>Câu thử cho 1 phép: số dòng bị CHECK chặn (0 = DB cho). CHECK chặn khi biểu thức = FALSE (NULL vẫn cho qua) → đếm NOT (định nghĩa).</summary>
    public static string Sql(string dinhNghia, Thu t)
        => "SELECT COUNT(*) FROM (VALUES (" + string.Join(", ", t.Cot.Select((_, i) => "@p" + i)) + ")) x(" + string.Join(", ", t.Cot.Select(c => "[" + c + "]")) + ") WHERE NOT (" + dinhNghia + ")";
}
