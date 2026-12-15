using MES.Web.Constants;   // [L7-WTS-CU 2026-11-19] SystemPermissions.WtsMaster
using MES.Web.Data;
using MES.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace MES.Web.Services
{
    // ================================================================
    // [WTS-SVC 2026-10-29] Phần LƯU / XOÁ dòng WTS tách từ trang HieuSuat_Index.razor ra service.
    //   Dời NGUYÊN VĂN các hàm cũ của trang (chữ báo lỗi giữ y cũ, quy tắc không đổi):
    //     SaveGroupAsync (6622) → CheckGroupQtyAsync (6800) → SaveRowAsync (7286) → SaveWtsLogStdsAsync (7970),
    //     CheckMachineOverlapAsync (6139), VoidSavedRow (5153) + VoidWtsLogRawAsync (5207).
    //   Trang chỉ còn: gom ô nhập thành WtsSaveGroup / WtsSaveRow (kèm số chuẩn đã tra sẵn từ snapshot) → gọi → đổ kết quả.
    //   3 điểm KHÁC bản cũ (Hùng duyệt 29/10 theo PLAN_WTS-SAVE-SERVICE_2026-10-29.md):
    //     (1) Khoá máy + khoá PO: sp_getapplock LockOwner = Transaction qua PoGuard, trong 1 giao dịch mở từ đầu
    //         (trước: LockOwner = Session, tự mở / đóng kết nối, giao dịch chỉ bọc phần ghi). Tự nhả khi Commit / Rollback → không
    //         còn trường hợp khoá treo theo kết nối; cùng cách với HandoverService / PoGuard.
    //     (2) [RS-E14] Chặn mã WTS không có trong snapshot quy trình của PO (NC với GC, mã CV với HTSP/KCS/PKG) khi PO đã có
    //         snapshot cho nhóm — trước: WtsCap cho lưu với trần "Chưa làm cả nhóm" nhưng sổ bỏ qua dòng đó → vênh in/out.
    //     (3) Gói riêng, không đổi giao diện.
    //   Các cảnh báo chỉ hiển thị (CheckQtyWarning, "Chưa chọn máy", tổng giờ vượt ca, NC máy loại trừ) đọc cache của trang
    //   nên vẫn ở trang (HieuSuat_Index.ApplyLegacySaveWarnings) — không ghi DB, không đổi kết quả lưu.
    //   Bộ kiểm tools/GiaoNhanFuzz gọi thẳng service này (kịch bản `wts` + thao tác wts / wtsedit / wtsvoid).
    // ================================================================
    public class WtsSaveService
    {
        private readonly AppDbContext _db;
        private readonly HandoverLedgerService _ledger;
        public WtsSaveService(AppDbContext db, HandoverLedgerService ledger) { _db = db; _ledger = ledger; }

        // ── DTO: trang gom ô nhập vào đây ─────────────────────────────────────

        /// <summary>Số chuẩn GC đã tra sẵn từ snapshot phiếu KH (trang: GetStdTiming) — ghi WtsProductionLogStds.</summary>
        public sealed class WtsSaveStd
        {
            public decimal? SetupTime       { get; set; }
            public decimal? MachiningTime   { get; set; }
            public decimal? InspectionTime  { get; set; }
            public decimal? PreparationTime { get; set; }
            public decimal? TrialRunTime    { get; set; }
            /// <summary>StdTrack.Table.* của dòng snapshot đã lấy số; null = lấy từ Part Master live.</summary>
            public string?  SrcTable        { get; set; }
            public long?    SrcRowId        { get; set; }
        }

        // =====================================================================
        // [N21-NGW 2026-11-25] WTS có NG KHÔNG tự sinh mã vụ (mọi bộ phận, cả Taro làm hộ): NG nằm ở "NG ở WTS chưa báo lỗi" của sổ,
        //   báo lỗi riêng ở form Giao / xử lý hàng (chọn nơi làm lỗi + loại lỗi → mã vụ). Dòng đã có vụ (lưu trước bản này) sửa lại vẫn giữ vụ + loại lỗi.
        //   Nguồn: KHÁCH 23/11 (mockup TH10 Cách 2, sheet dòng 19, chat 16:09–16:19 câu 2); HÙNG 23/11 16:24 (N21) + 25/11 16:27 "ok tự làm đi".
        // =====================================================================
        /// <summary>[N21-NGW] CHỈ để bộ kiểm dựng chứng từ kiểu cũ (dòng WTS có NG sinh vụ như trước N21). Phần mềm thật luôn false.</summary>
        public static bool SinhVuWts = false;
        /// <summary>[N21-NGW] Dòng có NG giữ / sinh vụ (cần loại lỗi): dòng sửa của dòng đã có vụ (NgCaseId đã kiểm thuộc đúng dòng cũ), hoặc chế độ kiểu cũ của bộ kiểm.</summary>
        public static bool GiuVu(WtsSaveRow r) => r.QtyNg > 0 && (r.NgCaseId != null || SinhVuWts);
        /// <summary>[N21-NGW] Vụ của dòng khi tính thử sổ (K5): giữ vụ cũ; dòng mới = không vụ (N21) — kiểu cũ: vụ mới (Id âm).</summary>
        static long? SimCase(WtsSaveRow s) => s.QtyNg > 0 ? (s.IsEditing ? s.NgCaseId : null) ?? (SinhVuWts ? -1L : (long?)null) : null;

        // =====================================================================
        // [WTS-1NGUON 2026-11-26] Mã phát sinh bắt buộc: báo cáo hiệu suất tách phút phát sinh theo cờ có ích / vô ích của mã phát sinh → phút
        //   phát sinh không mã thành "Chưa có mã". Mục phát sinh (phút > 0) phải có mã đang dùng trong WTS tiêu chuẩn, thuộc nhóm WTS của người nhập
        //   (cùng luật danh sách mã trang WtsTasksForGroup / Việc không ra SP); Admin / dòng sửa quyền cao hơn → mọi mã đang dùng. Dòng đang sửa: mục
        //   giữ y như dòng cũ (cùng mã + cùng phút, kể cả không mã / mã đã ngưng) không chặn — Sửa nhanh chép lại phát sinh cũ (6 dòng / 74 phút
        //   cũ không mã, SQL Hùng 26/11 22:57). Lưu mã đúng chữ danh mục + tên lúc lưu.
        //   Nguồn: HÙNG 26/11 22:09 + 23:00 "chốt lại làm theo bạn" (phát sinh bắt buộc mã) + 23:08 "Ok làm đi" (chi tiết giữ mục cũ: bản em hiểu).
        // =====================================================================
        public static string PsNoCodeMsg(int min) => $"Phát sinh {min} phút chưa có Mã WTS — chọn mã trong danh sách (WTS tiêu chuẩn).";
        public static string PsBadCodeMsg(string code) => $"Mã phát sinh {code} không có trong WTS tiêu chuẩn hoặc đã ngưng dùng — chọn mã trong danh sách.";
        public static string PsNotGroupMsg(string code) => $"Mã phát sinh {code} không thuộc nhóm WTS của bạn (WTS tiêu chuẩn → Cấu hình nhóm) — nhờ Admin thêm.";
        static string PsKey(string? code, int min) => (code ?? "").Trim().ToUpperInvariant() + "|" + min;
        private async Task<string?> ExtraCodeErrorAsync(WtsSaveRow sub, bool anyCode, HashSet<string> groups)
        {
            var items = sub.ExtraItems.Where(e => e.Minutes > 0).ToList();
            if (items.Count == 0) return null;
            var keep = new List<string>();
            if (sub.IsEditing && sub.WtsLogId != null)
                keep = (await _db.WtsExtraItems.AsNoTracking().Where(x => x.WtsLogId == sub.WtsLogId.Value && x.Minutes > 0).Select(x => new { x.WtsCode, x.Minutes }).ToListAsync())
                    .Select(x => PsKey(x.WtsCode, x.Minutes)).ToList();
            var tasks = await _db.StandardWtsTasks.AsNoTracking().Where(t => t.IsActive).ToListAsync();
            HashSet<string>? okCats = null;
            foreach (var e in items)
            {
                var code = (e.WtsCode ?? "").Trim();
                var task = code.Length == 0 ? null : tasks.FirstOrDefault(t => string.Equals((t.TaskCode ?? "").Trim(), code, StringComparison.OrdinalIgnoreCase));
                bool inGroup = task != null && (anyCode || (okCats ??= (await _db.WtsCategoryGroupMappings.AsNoTracking().Where(m => groups.Contains(m.ProcessGroup))
                                   .Select(m => m.CategoryCode).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase)).Contains(task.CategoryCode));
                if (task != null && inGroup)
                {
                    e.WtsCode = task.TaskCode.Trim();   // đúng chữ danh mục
                    if (string.IsNullOrWhiteSpace(e.WtsName)) e.WtsName = task.TaskName.Length > 250 ? task.TaskName[..250] : task.TaskName;
                    continue;
                }
                var k = keep.IndexOf(PsKey(e.WtsCode, e.Minutes));
                if (k >= 0) { keep.RemoveAt(k); continue; }   // mục giữ y dòng cũ
                return code.Length == 0 ? PsNoCodeMsg(e.Minutes) : task == null ? PsBadCodeMsg(code) : PsNotGroupMsg(code);
            }
            return null;
        }

        public sealed class WtsSaveExtra
        {
            public string? WtsCode { get; set; }
            public string? WtsName { get; set; }
            public int     Minutes { get; set; }
            public string? Notes   { get; set; }
        }

        public sealed class WtsSaveRow
        {
            public long?    WtsLogId       { get; set; }
            public long?    ActivityLogId  { get; set; }
            public int?     KhPlanDetailId { get; set; }
            public DateTime StartTime      { get; set; }
            public DateTime EndTime        { get; set; }
            public int      Minutes => EndTime > StartTime ? (int)(EndTime - StartTime).TotalMinutes : -1;
            public string?  PO             { get; set; }
            public string?  NC             { get; set; }
            public string?  WtsCode        { get; set; }
            public string?  WtsName        { get; set; }
            public string?  HtspSubGroup   { get; set; }
            /// <summary>[TARO-NC-MA 2026-11-06] NC Taro trang chọn (mã CV dùng ở nhiều NC của PO bắt buộc). Máy chủ kiểm + chuẩn hoá (mã 1 NC → null).</summary>
            public string?  StepNC         { get; set; }
            public string?  MachineUsed    { get; set; }
            public decimal  QtyDone        { get; set; }
            public decimal  QtyOk          { get; set; }
            public decimal  QtyNg          { get; set; }
            public int?     NgCategoryId   { get; set; }
            public long?    NgCaseId       { get; set; }
            public string?  Notes          { get; set; }
            public bool     IsOvertime     { get; set; }
            public List<WtsSaveExtra> ExtraItems { get; set; } = new();
            public int      ExtraMinutes => ExtraItems.Sum(x => x.Minutes);
            public decimal? SetupTime_Actual       { get; set; }
            public decimal? MachiningTime_Actual   { get; set; }
            public decimal? InspectionTime_Actual  { get; set; }
            public decimal? PreparationTime_Actual { get; set; }
            public decimal? TrialRunTime_Actual    { get; set; }
            public decimal? ActualTimePerPc        { get; set; }
            public string   ProductionMode         { get; set; } = "serial";
            public bool     IsEditing              { get; set; }
            /// <summary>[L7-WTS-CU 2026-11-19] Dòng đang sửa: người làm + giờ bắt đầu của dòng CŨ đọc từ DB (service tự gán ở bước kiểm nhóm; trang không gửi).
            ///   Dòng mới giữ WorkerId = OldWorkerId (sửa dòng người khác không đổi người làm → hiệu suất không nhảy sang người sửa).</summary>
            public int?     OldWorkerId            { get; set; }
            public DateTime? OldStart              { get; set; }
            /// <summary>[L7-WTS-CU] Dòng sửa đi đường "quyền cao hơn" (ngày cũ / của người khác, đã kiểm quyền + lý do) — service tự gán.</summary>
            public bool     Cu                     { get; set; }
            // [ML17-XN 2026-11-01] Khoảng nghỉ ca dòng này chạm (trang tính bằng WorkMinutes, gửi ĐỦ cả khoảng không làm thông = 0 phút).
            //   Máy chủ tự tính lại từ ca + giờ dòng (WorkMinutes.Verify) — khác tập → chặn "giờ nghỉ ca vừa đổi"; ghi vào WtsBreakWorkLogs.
            public List<WorkMinutes.SentBreak> Breaks { get; set; } = new();
            /// <summary>[ML17-XN] Bộ khoảng nghỉ máy chủ đã kiểm (service tự gán, trang không dùng).</summary>
            public List<LineBreak>? BreakRows { get; set; }
            /// <summary>[CU-NGHI-LUU] Dòng sửa quyền cao hơn: bộ khoảng nghỉ (đã lưu của dòng gốc + ca hiện tại phần còn lại) để kiểm — service tự gán.</summary>
            public List<BreakSeg>? CuSegs { get; set; }

            // Trang tra sẵn từ snapshot (cùng hàm với phần hiển thị): GC → GcStd; non-GC → StdTimePerPc + StdSrcTable/StdSrcRowId
            public WtsSaveStd? GcStd        { get; set; }
            public decimal?    StdTimePerPc { get; set; }
            public string?     StdSrcTable  { get; set; }
            public long?       StdSrcRowId  { get; set; }

            // Kết quả
            public string?  ErrorMsg   { get; set; }
            public bool     HasWarning { get; set; }
            public string?  WarningMsg { get; set; }
            public bool     Saved      { get; set; }
        }

        public sealed class WtsSaveGroup
        {
            /// <summary>Nhóm công nhân (trang: IsGcGroup — ADMIN hoặc quyền WTS_GC).</summary>
            public bool    IsGc              { get; set; }
            /// <summary>Trang: IsHtspGroup.</summary>
            public bool    IsHtsp            { get; set; }
            /// <summary>Trang: HandoverGroupCode (GC / HTSP / KCS / PKG).</summary>
            public string  HandoverGroupCode { get; set; } = "GC";
            public string? NC                { get; set; }
            public string? MachineUsed       { get; set; }
            public string  ProductionMode    { get; set; } = "serial";
            public string  HtspSubGroup      { get; set; } = "";
            public int     UserId            { get; set; }
            public int?    CaId              { get; set; }
            public DateTime WorkDate         { get; set; }
            public List<WtsSaveRow> Rows     { get; set; } = new();
            /// <summary>[L7-WTS-CU 2026-11-19] Lý do khi sửa dòng WTS ngày cũ / của người khác (Admin / Sửa WTS_MASTER) — bắt buộc ≥ 3 ký tự; ghi vào VoidReason dòng cũ.</summary>
            public string? EditReason        { get; set; }
            /// <summary>Kết quả: lời báo của nhóm (null = lưu xong).</summary>
            public string? ErrorMsg          { get; set; }
        }

        public sealed class WtsSaveResult
        {
            public bool    Ok       { get; set; }
            public string? ErrorMsg { get; set; }
            /// <summary>PO đã ghi (hoặc đã ghi dở trước khi rollback) — trang nạp lại trần / số đã làm cho các PO này.</summary>
            public List<int> DetailIds { get; set; } = new();
            /// <summary>[GOI9-OFF-CANHBAO 2026-11-08] Cảnh báo sau khi ĐÃ lưu / xoá (Workflow OFF không chặn — vụ đã đi phiếu: NC làm tiếp đổi,
            ///   ô của vụ âm). Trang hiện ở khung cảnh báo trên bảng dòng đã lưu (nhóm đã lưu bị bỏ khỏi form nên không hiện được trên dòng).</summary>
            public List<string> Warnings { get; set; } = new();
        }

        public sealed class WtsVoidRequest
        {
            public long? WtsLogId       { get; set; }
            public long? ActivityLogId  { get; set; }
            public int?  KhPlanDetailId { get; set; }
            public int   UserId         { get; set; }
            /// <summary>[L7-WTS-CU 2026-11-19] Lý do khi xoá dòng ngày cũ / của người khác (Admin / Sửa WTS_MASTER) — bắt buộc ≥ 3 ký tự.</summary>
            public string? Reason       { get; set; }
        }

        // ── [L7-WTS-CU 2026-11-19] "Quyền cao hơn" sửa / xoá WTS ngày cũ hoặc của người khác ─────────────────────
        //   Nguồn: CLAUDE quét Fable 15/11 (A2-01 Trung: lời báo "cần quyền cao hơn" nhưng quyền chưa tồn tại → chuỗi gỡ K5 đi qua dòng WTS hôm qua
        //   kẹt trên giao diện, chỉ SQL gỡ được); HÙNG 15/11 15:32 CHỐT A: Admin / người có Sửa WTS_MASTER được sửa-xoá WTS ngày cũ / của người khác,
        //   bắt lý do ≥ 3 ký tự, vẫn K5 (cả lưới thời gian) + khoá PO như nay. Luật L7 (WTS) ghi ở Sổ luật tab chính (Gói 25).
        //   Không đổi luật xưởng: người không có quyền cao hơn vẫn bị chặn y chữ cũ; nhập dòng MỚI cho ngày cũ vẫn chặn (chốt chỉ nói sửa-xoá).
        //   Sửa dòng người khác: dòng mới GIỮ WorkerId người làm gốc + GIỮ NGÀY của dòng (chỉ đổi giờ / số / NC / máy / loại lỗi), khoá WTS_WORKER_
        //   + kiểm trùng giờ theo người gốc; VoidReason dòng cũ = "Sửa lại (quyền cao hơn): <lý do>" (sổ EditOrigins vẫn ghép theo tiền tố "Sửa lại").
        //   Người có quyền cao hơn đi đường này KHÔNG cần thêm quyền nhập WTS của nhóm dòng (Sửa WTS tiêu chuẩn = quản WTS cả xưởng — Claude tự chốt B1).
        public const int CuReasonMin = 3, CuReasonMax = 150;   // VoidReason cột 200: tiền tố ≤ 30 + lý do ≤ 150
        public const string CuNoPermEditOther = "Dòng WTS này của người khác — chỉ Admin hoặc người có quyền Sửa WTS tiêu chuẩn mới sửa được (kèm lý do).";
        public const string CuNoPermEditOld   = "Dòng WTS này của ngày cũ — chỉ Admin hoặc người có quyền Sửa WTS tiêu chuẩn mới sửa được (kèm lý do).";
        public const string CuReasonMsg       = "Sửa / xoá WTS ngày cũ hoặc của người khác: nhập lý do (≥ 3 ký tự).";
        /// <summary>Dòng là "ngày cũ hoặc của người khác" so với người thao tác.</summary>
        public static bool IsCu(int actorId, int ownerId, DateTime start)
            => ownerId != actorId || start < DateTime.Today || start >= DateTime.Today.AddDays(1);
        /// <summary>Người thao tác có "quyền cao hơn": Admin (nhóm ADMIN / tên admin) hoặc Sửa WTS_MASTER — đọc ma trận DB (PermCheck).</summary>
        public static Task<bool> CanCuAsync(AppDbContext db, int userId) => PermCheck.CanEditAsync(db, userId, SystemPermissions.WtsMaster);
        /// <summary>Lời báo khi lý do thiếu / quá dài; null = hợp lệ.</summary>
        public static string? CuReasonError(string? reason)
        {
            var r = (reason ?? "").Trim();
            if (r.Length < CuReasonMin) return CuReasonMsg;
            if (r.Length > CuReasonMax) return $"Lý do dài quá {CuReasonMax} ký tự.";
            return null;
        }
        /// <summary>VoidReason ghi vào dòng cũ: "Sửa lại (quyền cao hơn): …" / "Xóa dòng (quyền cao hơn): …".</summary>
        public static string CuVoidReason(string act, string? reason) => $"{act} (quyền cao hơn): {(reason ?? "").Trim()}";

        // ── Helper thuần (chép từ trang, cùng quy tắc) ────────────────────────

        // [FLAT-QTY-ZERO] Mã CHUẨN BỊ (không có khối lượng): 1V Bavia · 1T Taro · 1R Rửa · 1K KCS · 1D Đóng gói (+ 1G giữ như cũ)
        private static readonly string[] _flatTimeCodes = { "1V", "1T", "1R", "1K", "1D", "1G" };
        private static bool IsFlatTimeCode(WtsSaveRow sub)
        {
            var code = !string.IsNullOrEmpty(sub.WtsCode) ? sub.WtsCode : sub.NC;
            return !string.IsNullOrEmpty(code)
                && _flatTimeCodes.Contains(code.Trim(), StringComparer.OrdinalIgnoreCase);
        }
        // Dòng nhập WTS non-GC đang chọn mã chuẩn bị → không có số lượng
        private static bool IsPrepNoQty(WtsSaveGroup grp, WtsSaveRow sub) => !grp.IsGc && IsFlatTimeCode(sub);
        // [TRIAL-QTY-OPTIONAL] Không bắt buộc SL > 0 khi: mã chuẩn bị (non-GC) HOẶC GC đang "Chạy thử"
        private static bool IsQtyOptional(WtsSaveGroup grp, WtsSaveRow sub) => IsPrepNoQty(grp, sub) || (grp.IsGc && sub.ProductionMode == "trial");

        // [SERIAL-TIME-REQUIRED] / [ACTUAL-REQUIRED-NONGC] / [TRIAL-PREP-REQUIRED] — nguyên văn GetMissingSerialTimesMsg của trang
        private const bool RequireActualForPrepCodes = true;
        private static string? GetMissingSerialTimesMsg(WtsSaveGroup grp, WtsSaveRow r)
        {
            // [ACTUAL-REQUIRED-NONGC]
            if (!grp.IsGc)
            {
                if (!r.KhPlanDetailId.HasValue) return null;
                if (IsPrepNoQty(grp, r) && !RequireActualForPrepCodes) return null;
                return (r.ActualTimePerPc ?? 0) <= 0
                    ? (IsPrepNoQty(grp, r) ? "Chưa nhập T.Thực tế (tổng phút chuẩn bị)." : "Chưa nhập T.Thực tế.")
                    : null;
            }
            if (!r.KhPlanDetailId.HasValue) return null;
            // [TRIAL-PREP-REQUIRED] Chạy thử: bắt buộc T.CB (thời gian chuẩn bị) > 0; T.Chạy + SL vẫn không bắt buộc (yêu cầu KH 19/10)
            if (r.ProductionMode == "trial")
                return (r.PreparationTime_Actual ?? 0) <= 0 ? "Chạy thử: chưa nhập T.CB (thời gian chuẩn bị)." : null;
            if (r.ProductionMode != "serial") return null;
            var missing = new List<string>();
            if ((r.SetupTime_Actual      ?? 0) <= 0) missing.Add("T.Gá");
            if ((r.MachiningTime_Actual  ?? 0) <= 0) missing.Add("T.GC");
            if ((r.InspectionTime_Actual ?? 0) <= 0) missing.Add("T.Ktra");
            return missing.Count == 0 ? null : $"Hàng loạt: chưa nhập {string.Join(", ", missing)}.";
        }

        // [WTS-MA-TRIM] chữ đúng của mã / NC trong snapshot quy trình PO (so đã bỏ khoảng trắng, không phân biệt hoa thường); không có → mã đã Trim
        private async Task<string?> SnapshotSpellingAsync(int detId, string pg, string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return code;
            var c = code.Trim();
            // (chữ, dự phòng, thứ tự) — dòng chính trước, theo StepOrder như trang (rà Gói 7 vòng 3: không lấy thứ tự vật lý DB)
            List<(string? Txt, bool Bk, int Ord)> cands = pg switch
            {
                "GC"      => (await _db.KhPlanRouteSnapshotMachining.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.NC, x.IsBackup, x.StepOrder }).ToListAsync()).Select(x => ((string?)x.NC, x.IsBackup, x.StepOrder)).ToList(),
                "TARO"    => (await _db.KhPlanRouteSnapshotTaro.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.WtsTaskCode, x.NC, x.IsBackup, x.StepOrder }).ToListAsync())
                                 .Select(x => ((string?)(string.IsNullOrWhiteSpace(x.WtsTaskCode) ? x.NC : x.WtsTaskCode), x.IsBackup, x.StepOrder)).ToList(),
                "BAVIA"   => (await _db.KhPlanRouteSnapshotBavia.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.NC, x.IsBackup, x.StepOrder }).ToListAsync()).Select(x => ((string?)x.NC, x.IsBackup, x.StepOrder)).ToList(),
                "WASHING" => (await _db.KhPlanRouteSnapshotWashing.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.NC, x.IsBackup, x.StepOrder }).ToListAsync()).Select(x => ((string?)x.NC, x.IsBackup, x.StepOrder)).ToList(),
                "KCS"     => (await _db.KhPlanRouteSnapshotInspection.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.NC, x.IsBackup, x.StepOrder }).ToListAsync()).Select(x => ((string?)x.NC, x.IsBackup, x.StepOrder)).ToList(),
                _         => (await _db.KhPlanRouteSnapshotPackaging.AsNoTracking().Where(x => x.KhPlanDetailId == detId).Select(x => new { x.NC, x.IsBackup, x.StepOrder }).ToListAsync()).Select(x => ((string?)x.NC, x.IsBackup, x.StepOrder)).ToList(),
            };
            if (cands.Any(x => x.Txt == code)) return code;   // trang gửi đúng chữ 1 dòng snapshot → giữ
            return cands.Where(x => x.Txt != null && string.Equals(x.Txt.Trim(), c, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(x => x.Bk).ThenBy(x => x.Ord).Select(x => x.Txt).FirstOrDefault() ?? c;
        }

        // [WTS-QUYEN-MAY-CHU] nhóm quyền WTS (PermCheck.WtsGroupKey) của nhóm công nhân / của ProcessGroup dòng đã lưu
        private static string WtsPermKey(WtsSaveGroup grp) => grp.IsGc ? "GC" : grp.IsHtsp ? "HTSP" : grp.HandoverGroupCode == "KCS" ? "KCS" : "PKG";
        private static string WtsPermKeyOfPg(string? pg) => (pg ?? "").ToUpperInvariant() switch
        {
            "GC" => "GC", "TARO" or "BAVIA" or "WASHING" => "HTSP", "KCS" => "KCS", _ => "PKG"
        };
        private static string WtsNoPermMsg(string key) =>
            $"Bạn không có quyền nhập WTS nhóm {key switch { "GC" => "Gia công", "HTSP" => "HTSP", "KCS" => "KCS", _ => "Đóng gói" }} (ma trận phân quyền) — nhờ Admin cấp quyền rồi tải lại trang.";

        // [WTS-SUA-NHOM 2026-11-08] Nguồn: HÙNG 08/11 08:01 ("phải chặn, user nhóm nào chỉ sửa nhóm đó thôi"; chốt GOI8-THAP (b)).
        //   Nút Sửa dòng đã lưu: chỉ sửa trong NHÓM LỚN của dòng (Gia công / HTSP / KCS / Đóng gói). Dòng của nhóm lớn khác → chặn, báo xoá dòng rồi
        //   nhập lại ở nhóm đúng (sửa = huỷ + dòng mới; dòng mới mang nhóm của form → đổi nhóm lớn qua nút Sửa làm lệch sổ nhóm cũ / mới mà người sửa
        //   không thấy). Trong HTSP vẫn đổi nhóm nhỏ Taro / Bavia / Rửa (cùng nhóm lớn — khối LAMHO-SUA-MA-VU vẫn kiểm vụ Taro làm hộ).
        //   Dòng cũ không ghi ProcessGroup (dữ liệu rất cũ) → không chặn (như trước). Trang dùng chung hàm này để báo ngay lúc bấm Sửa.
        /// <summary>[WTS-SUA-NHOM] Nhóm lớn của form nhập (cùng khoá quyền WTS): GC / HTSP / KCS / PKG.</summary>
        public static string FormGroupKey(bool isGc, bool isHtsp, string? handoverGroupCode)
            => isGc ? "GC" : isHtsp ? "HTSP" : handoverGroupCode == "KCS" ? "KCS" : "PKG";
        /// <summary>[WTS-SUA-NHOM] Lời báo khi dòng đã lưu (ProcessGroup) thuộc nhóm lớn khác form; null = sửa được.</summary>
        public static string? OtherGroupEditMsg(string? savedPg, string formKey)
        {
            if (string.IsNullOrWhiteSpace(savedPg)) return null;
            var k = WtsPermKeyOfPg(savedPg.Trim());
            if (k == formKey) return null;
            string Name(string x) => x switch { "GC" => "Gia công", "HTSP" => "HTSP", "KCS" => "KCS", _ => "Đóng gói" };
            var sub = savedPg.Trim().ToUpperInvariant() switch { "TARO" => " (Taro)", "BAVIA" => " (Bavia)", "WASHING" => " (Rửa)", _ => "" };
            // rà độc lập Gói 9 (Thấp-1): nói rõ form của người sửa là nhóm nào + đường gỡ khi không còn quyền nhóm cũ
            return $"Dòng này của nhóm {Name(k)}{sub} — form nhập của bạn là nhóm {Name(formKey)} nên không sửa ở đây được: xoá dòng rồi nhập lại ở nhóm đúng (không còn quyền nhóm {Name(k)} thì nhờ Admin).";
        }

        // [GOI9-OFF-CANHBAO 2026-11-08] Ô của các vụ cho trước mới âm / âm thêm (như NewNegatives nhưng chỉ ô "VU|<id>|…") — Workflow OFF chỉ cảnh báo.
        private static List<string> CaseNewNegatives(LedgerRow before, LedgerRow after, long caseId)
        {
            var pre = "VU|" + caseId + "|";
            var no = NgCaseNo.Format(caseId) + " ở ";   // rà độc lập Gói 9 (Thấp-3): tên ô bắt đầu bằng mã vụ — lời cảnh báo đã nêu mã vụ, bỏ lặp
            var b = HandoverLedgerService.NegativeCells(before);
            return HandoverLedgerService.NegativeCells(after)
                .Where(kv => kv.Key.StartsWith(pre, StringComparison.Ordinal) && (!b.TryGetValue(kv.Key, out var bv) || kv.Value.Value < bv.Value))
                .Select(kv => $"{(kv.Value.Text.StartsWith(no, StringComparison.Ordinal) ? kv.Value.Text[no.Length..] : kv.Value.Text)} còn {kv.Value.Value:0.##}").ToList();
        }
        // [GOI9-OFF-CANHBAO] chữ cảnh báo ô vụ âm (sửa / xoá) — 1 chỗ cho cả 2 đường
        private static string CaseNegWarn(string po, long caseId, string act, List<string> cells)
            => $"PO {po} · {NgCaseNo.Format(caseId)} đã đi phiếu — sau khi {act}: {string.Join("; ", cells)} (đã giao đi nhiều hơn NG còn ghi).";
        private const string OffWarnTail = " Workflow OFF nên vẫn lưu — kiểm lại số liệu.";
        /// <summary>[GOI9-LOAILOI-OFF 2026-11-08] PO bật Workflow (đọc DB; không tìm thấy PO = coi như ON — chặn như cũ).</summary>
        private async Task<bool> WorkflowOnAsync(int? detailId)
            => detailId == null || (await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == detailId.Value)
                   .Select(d => (bool?)(d.KhPlan != null && d.KhPlan.ApplyWorkflow)).FirstOrDefaultAsync() ?? true);

        // ProcessGroup ghi trên WTS theo nhóm công nhân (trang: CurrentPg — khớp SaveRowAsync)
        private static string CurrentPg(WtsSaveGroup grp)
        {
            if (grp.IsGc) return "GC";
            if (grp.IsHtsp)
                return grp.HtspSubGroup switch { "Taro" => "TARO", "Bavia" => "BAVIA", "Rua" => "WASHING", _ => "" };
            return grp.HandoverGroupCode == "KCS" ? "KCS" : "PKG";
        }

        // [GN-WTS-CAP] Phép tính có tên từng số hạng: "Hàng vào 60 − OK đã làm 0 − NG đã làm 0 = 60" (trang GetWfNcCeiling cũng gọi)
        public static string CapDetail(HandoverLedgerService.WtsCapInfo cap)
        {
            var e = cap.Explain;
            var detail = e.Terms.Count > 0
                ? string.Join(" ", e.Terms.Select((t, i) => (i == 0 ? "" : (t.Sign < 0 ? "− " : "+ ")) + $"{t.Label} {t.Value:0.##}")) + $" = còn {e.Result:0.##}"   // [WTS-CAP-TEXT 2026-10-31] "= còn", chỉ đổi chữ
                : $"{e.Result:0.##}";
            // [GN-TEXT] bỏ phần ghi chú công thức (chữ kỹ thuật) — xem đủ ở trang Giao nhận, nút Hiện công thức
            if (!string.IsNullOrEmpty(cap.Hint)) detail += " — " + cap.Hint;   // [WTS-3T-BAO] mã gộp: câu giải thích (khách test TH9)
            return detail;
        }

        // ── Lưu toàn bộ nhóm (nguyên văn SaveGroupAsync của trang) ───────────────────

        // [RS-D10b 2026-10-31] SQL Server chọn giao dịch lưu nhóm WTS làm "nạn nhân deadlock" (1205): SQL đã rollback CẢ giao dịch.
        //   Trước: lỗi ở bước ghi số chuẩn bị nuốt rồi báo "Đã lưu WTS nhưng chưa ghi được số chuẩn" và vẫn Commit trên giao dịch đã chết
        //   (lời báo sai — dòng WTS không còn; Commit ném lỗi, trang hỏng phiên); lỗi ở bước ghi dòng báo "Lỗi khi lưu: … deadlocked".
        //   Nay: lỗi 1205 đi ra ngoài (giao dịch Dispose = Rollback, khoá máy + PO nhả), trả trạng thái dòng như trước khi bấm Lưu
        //   rồi tự lưu lại cả nhóm (giao dịch mới: khoá lại, kiểm trùng máy / trần / K5 lại), tối đa 3 lần — như HandoverService [RS-D10].
        //   Lỗi khác giữ y cách cũ.
        public async Task<WtsSaveResult> SaveGroupAsync(WtsSaveGroup grp)
        {
            var snap = grp.Rows.Select(s => (Row: s, s.WtsLogId, s.ActivityLogId, s.IsEditing, s.NgCaseId, s.HasWarning, s.WarningMsg,
                                             s.Saved, s.GcStd, s.StdTimePerPc)).ToList();
            for (int attempt = 1; ; attempt++)
            {
                try { return await SaveGroupOnceAsync(grp); }
                catch (Exception ex) when (HandoverService.IsDeadlock(ex))
                {
                    _db.ChangeTracker.Clear();   // bỏ mọi thứ đã Add trong lần hỏng (SQL đã rollback)
                    foreach (var sn in snap)
                    {
                        sn.Row.WtsLogId = sn.WtsLogId; sn.Row.ActivityLogId = sn.ActivityLogId; sn.Row.IsEditing = sn.IsEditing; sn.Row.NgCaseId = sn.NgCaseId;
                        sn.Row.HasWarning = sn.HasWarning; sn.Row.WarningMsg = sn.WarningMsg; sn.Row.Saved = sn.Saved;
                        sn.Row.GcStd = sn.GcStd; sn.Row.StdTimePerPc = sn.StdTimePerPc; sn.Row.ErrorMsg = null;
                    }
                    if (attempt >= 3)
                    {
                        grp.ErrorMsg = HandoverService.DeadlockMsg;
                        return new WtsSaveResult { Ok = false, ErrorMsg = grp.ErrorMsg };
                    }
                    await Task.Delay(150 * attempt);
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════════════════════════════════
        // [WTS-SUA-NHANH 2026-11-20] Gói 25b — "Sửa nhanh" 1 dòng WTS đã lưu của nhóm KHÁC form người sửa (G25-GHI-NHO R-01).
        //   Nguồn: CLAUDE rà độc lập Gói 25 20/11 (R-01: Admin form Gia công sửa dòng HTSP / KCS / Đóng gói người khác bị [WTS-SUA-NHOM] chặn,
        //   chỉ xoá được — nhập lại ngày cũ thì bị chặn); HÙNG 20/11 18:12 chốt phương án modal "Sửa nhanh" theo dòng + 18:32 OK ô sửa:
        //   giờ bắt đầu / kết thúc (giữ ngày), OK, NG, loại lỗi, T.Thực tế (HTSP / KCS / Đóng gói) hoặc 5 ô giờ (Gia công), ghi chú.
        //   KHÔNG đổi: PO, mã CV / NC, nhóm nhỏ, NC Taro, máy, chế độ — muốn đổi thì Xoá rồi nhập lại.
        //   Máy chủ tự dựng nhóm lưu từ DÒNG CŨ trong DB (không tin trang): nhóm lớn / nhỏ, PO, mã, NC Taro, máy, chế độ, vụ lỗi, phát sinh,
        //   nguồn số chuẩn (WtsProductionLogStds), ca + khoảng nghỉ dòng gốc (R-10) → đi ĐÚNG đường SaveGroupAsync → SaveGroupOnceAsync
        //   (khoá người / máy / PO, trần + K5 cả lưới thời gian, giữ người làm + ngày, VoidReason "Sửa lại (quyền cao hơn): …"). Không có đường ghi số thứ hai.
        //   Chỉ Admin / Sửa WTS_MASTER (đọc ma trận DB); lý do 3–150 ký tự bắt buộc.
        public sealed class WtsQuickEdit
        {
            public long     WtsLogId     { get; set; }
            public int      UserId       { get; set; }
            public DateTime StartTime    { get; set; }
            public DateTime EndTime      { get; set; }
            public decimal  QtyOk        { get; set; }
            public decimal  QtyNg        { get; set; }
            public int?     NgCategoryId { get; set; }
            /// <summary>HTSP / KCS / Đóng gói: T.Thực tế/pc.</summary>
            public decimal? ActualTimePerPc        { get; set; }
            /// <summary>Gia công: 5 ô giờ thực tế.</summary>
            public decimal? SetupTime_Actual       { get; set; }
            public decimal? MachiningTime_Actual   { get; set; }
            public decimal? InspectionTime_Actual  { get; set; }
            public decimal? PreparationTime_Actual { get; set; }
            public decimal? TrialRunTime_Actual    { get; set; }
            public string?  Notes        { get; set; }
            public string?  Reason       { get; set; }
        }
        public const string QuickNoPermMsg = "Sửa nhanh chỉ dành cho Admin hoặc người có quyền Sửa WTS tiêu chuẩn.";
        public const int NotesMax = 500;   // cột WtsProductionLogs.Notes

        public async Task<WtsSaveResult> EditRowCuAsync(WtsQuickEdit q)
        {
            WtsSaveResult Fail(string msg) => new() { Ok = false, ErrorMsg = msg };
            if (!await CanCuAsync(_db, q.UserId)) return Fail(QuickNoPermMsg);
            if (CuReasonError(q.Reason) is string _rs) return Fail(_rs);
            if (LenCheck.FirstOver((q.Notes, NotesMax, "Ghi chú")) is string _ln) return Fail(_ln);
            var old = await _db.WtsProductionLogs.AsNoTracking().FirstOrDefaultAsync(l => l.WtsLogId == q.WtsLogId);
            if (old == null || old.IsVoided) return Fail("Dòng WTS này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang.");
            var pg = (old.ProcessGroup ?? "").Trim().ToUpperInvariant();
            // rà độc lập Gói 25b R25b-06 / R25b-07: nhóm lạ / dòng cũ thiếu NC-máy (GC) hoặc mã CV → không dựng được nhóm lưu đúng, báo rõ thay vì lời khó hiểu
            if (pg is not ("GC" or "TARO" or "BAVIA" or "WASHING" or "KCS" or "PKG"))
                return Fail($"Dòng WTS này không rõ nhóm (\"{old.ProcessGroup}\") — không sửa nhanh được, chỉ Xoá.");
            if (pg == "GC" ? string.IsNullOrWhiteSpace(old.NC) || string.IsNullOrWhiteSpace(old.MachineUsed) : string.IsNullOrWhiteSpace(old.WtsCode))
                return Fail("Dòng WTS cũ thiếu " + (pg == "GC" ? "NC / máy" : "mã CV") + " — không sửa nhanh được: Xoá dòng rồi nhờ người làm nhập lại.");
            bool isGc = pg == "GC", isHtsp = pg is "TARO" or "BAVIA" or "WASHING";
            string sub = pg switch { "TARO" => "Taro", "BAVIA" => "Bavia", "WASHING" => "Rua", _ => "" };
            string mode = isGc ? (old.ProductionMode ?? ((old.PreparationTime_Actual.HasValue || old.TrialRunTime_Actual.HasValue) ? "trial" : "serial")) : "serial";
            var po = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == old.KhPlanDetailId).Select(d => d.PurchaseOrder).FirstOrDefaultAsync();
            var grp = new WtsSaveGroup
            {
                IsGc = isGc, IsHtsp = isHtsp, HandoverGroupCode = isGc ? "GC" : isHtsp ? "HTSP" : pg == "KCS" ? "KCS" : "PKG",
                NC = isGc ? old.NC : null, MachineUsed = isGc ? old.MachineUsed : null, ProductionMode = mode, HtspSubGroup = sub,
                UserId = q.UserId, CaId = old.CaId, WorkDate = old.StartTime.Date, EditReason = q.Reason,
            };
            var row = new WtsSaveRow
            {
                WtsLogId = old.WtsLogId, IsEditing = true, KhPlanDetailId = old.KhPlanDetailId, PO = po,
                StartTime = q.StartTime, EndTime = q.EndTime,
                WtsCode = isGc ? null : old.WtsCode, StepNC = old.StepNC, HtspSubGroup = isHtsp ? sub : null,
                QtyOk = q.QtyOk, QtyNg = q.QtyNg, QtyDone = q.QtyOk + q.QtyNg,
                NgCategoryId = q.QtyNg > 0 ? q.NgCategoryId : null, NgCaseId = old.NgCaseId,
                Notes = string.IsNullOrWhiteSpace(q.Notes) ? null : q.Notes.Trim(), IsOvertime = old.IsOvertime, ProductionMode = mode,
                SetupTime_Actual       = isGc ? q.SetupTime_Actual       : null,
                MachiningTime_Actual   = isGc ? q.MachiningTime_Actual   : null,
                InspectionTime_Actual  = isGc ? q.InspectionTime_Actual  : null,
                PreparationTime_Actual = isGc ? q.PreparationTime_Actual : null,
                TrialRunTime_Actual    = isGc ? q.TrialRunTime_Actual    : null,
                ActualTimePerPc        = isGc ? null : q.ActualTimePerPc,
            };
            // phát sinh của dòng gốc giữ nguyên (không sửa ở Sửa nhanh)
            row.ExtraItems = (await _db.WtsExtraItems.AsNoTracking().Where(x => x.WtsLogId == old.WtsLogId).OrderBy(x => x.Id).ToListAsync())
                .Select(x => new WtsSaveExtra { WtsCode = x.WtsCode, WtsName = x.WtsName, Minutes = x.Minutes, Notes = x.Notes }).ToList();
            // nguồn số chuẩn = dòng snapshot dòng gốc đã lấy (RefreshStdFromSnapshotAsync đọc lại số + kiểm đúng NC / máy)
            var stds = await _db.WtsProductionLogStds.AsNoTracking().Where(x => x.WtsLogId == old.WtsLogId).ToListAsync();
            var src0 = stds.FirstOrDefault(x => !string.IsNullOrEmpty(x.SnapshotTable) && x.SnapshotRowId.HasValue);
            //   dòng gốc không ghi nguồn (dữ liệu cũ / trang không tra được) → tra lại snapshot PO như trang (GetStdTiming / GetStdSourceForSubRow)
            var src = src0 != null ? (src0.SnapshotTable!, src0.SnapshotRowId!.Value) : await GuessStdSrcAsync(old.KhPlanDetailId, pg, old.WtsCode, old.NC, old.MachineUsed);
            if (isGc) row.GcStd = src == null ? null : new WtsSaveStd { SrcTable = src.Value.Table, SrcRowId = src.Value.RowId };
            else
            {
                row.StdSrcTable = src?.Table; row.StdSrcRowId = src?.RowId;
                row.StdTimePerPc = stds.FirstOrDefault(x => x.FieldName == StdTrack.Field.Standard)?.StdValue;   // RefreshStdFromSnapshotAsync đọc lại số mới nhất
            }
            // ca + khoảng nghỉ dòng gốc (dòng cu: SaveGroupOnceAsync tính lại y hệt; dòng của chính mình hôm nay: dùng bộ này)
            var ca = await CuCaAsync(old.CaId);
            grp.CaId = ca?.CaId;
            row.Breaks = await CuBreaksAsync(ca, old.WtsLogId, WorkMinutes.RoundToMinute(q.StartTime), WorkMinutes.RoundToMinute(q.EndTime), null);
            grp.Rows.Add(row);
            // [QUICK-CU-MINH 2026-11-20] Sửa nhanh LUÔN đi đường quyền cao hơn, kể cả dòng của CHÍNH người sửa hôm nay (trước: dòng mình hôm nay đi đường
            //   thường → (a) lý do gõ trong modal không được ghi, VoidReason chỉ "Sửa lại"; (b) người chỉ có Sửa WTS_MASTER không có quyền nhóm dòng thì
            //   bị chặn "không có quyền nhập WTS nhóm …" dù đã qua kiểm quyền cao hơn ở trên). Cờ chỉ đặt ở đây (không qua trang), gỡ trong finally.
            //   Nguồn: CLAUDE rà độc lập Gói 25b 20/11 (G25B-GHI-NHO R25b-03); HÙNG 20/11 22:51 OK Gói 28 (câu B2 — như B1 Gói 25).
            _quickCuLogId = old.WtsLogId;
            WtsSaveResult res;
            try { res = await SaveGroupAsync(grp); }
            finally { _quickCuLogId = null; }
            if (!res.Ok && string.IsNullOrEmpty(res.ErrorMsg)) res.ErrorMsg = grp.ErrorMsg ?? row.ErrorMsg;
            return res;
        }
        /// <summary>[QUICK-CU-MINH] Dòng đang Sửa nhanh (EditRowCuAsync) — SaveGroupOnceAsync coi là dòng quyền cao hơn dù của chính mình hôm nay.</summary>
        private long? _quickCuLogId;

        /// <summary>[WTS-SUA-NHANH] Tra dòng snapshot lấy số chuẩn khi dòng gốc không ghi nguồn — cùng cách trang: GC theo NC + máy (máy đăng ký /
        ///   máy đồng dạng / NC không đăng ký máy); non-GC theo mã CV (khớp mã có số chuẩn trước, rồi NC). RefreshStdFromSnapshotAsync kiểm lại.</summary>
        private async Task<(string Table, long RowId)?> GuessStdSrcAsync(int dId, string pg, string? code, string? nc, string? machine)
        {
            static bool Eq(string? a, string? b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            if (pg == "GC")
            {
                var ms = await _db.KhPlanRouteSnapshotMachining.AsNoTracking().Where(x => x.KhPlanDetailId == dId).ToListAsync();
                var main = ms.Where(x => Eq(x.NC, nc)).OrderBy(x => x.IsBackup).ThenBy(x => x.StepOrder).ToList();
                var reg = main.FirstOrDefault(x => Eq(x.MachineRegistered, machine));
                if (reg != null) return (StdTrack.Table.Machining, reg.SnapshotId);
                var ids = main.Select(x => x.SnapshotId).ToList();
                var tms = await _db.KhPlanRouteSnapshotMachiningTimings.AsNoTracking().Where(x => x.KhPlanDetailId == dId && ids.Contains(x.MachiningSnapshotId)).ToListAsync();
                var tm = tms.FirstOrDefault(t => (t.SoMay ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(m => Eq(m, machine)));
                if (tm != null) return (StdTrack.Table.MachiningTiming, tm.TimingSnapshotId);
                var noReg = main.FirstOrDefault(x => string.IsNullOrWhiteSpace(x.MachineRegistered));
                return noReg == null ? null : (StdTrack.Table.Machining, noReg.SnapshotId);
            }
            (string Table, long RowId)? Pick<T>(List<T> list, string table, Func<T, string?> key, Func<T, string?> ncKey, Func<T, decimal?> val, Func<T, long> id)
            {
                var byCode = list.Where(x => Eq(key(x), code)).ToList();
                var hit = byCode.FirstOrDefault(x => val(x).HasValue) ?? byCode.FirstOrDefault() ?? list.FirstOrDefault(x => Eq(ncKey(x), code));
                return hit == null ? null : (table, id(hit));
            }
            return pg switch
            {
                "TARO"    => Pick((await _db.KhPlanRouteSnapshotTaro.AsNoTracking().Where(x => x.KhPlanDetailId == dId && !x.IsBackup).OrderBy(x => x.StepOrder).ToListAsync()), StdTrack.Table.Taro, x => string.IsNullOrWhiteSpace(x.WtsTaskCode) ? x.NC : x.WtsTaskCode, x => x.NC, x => x.StandardTime, x => x.SnapshotId),
                "BAVIA"   => Pick((await _db.KhPlanRouteSnapshotBavia.AsNoTracking().Where(x => x.KhPlanDetailId == dId && !x.IsBackup).OrderBy(x => x.StepOrder).ToListAsync()), StdTrack.Table.Bavia, x => x.NC, x => x.NC, x => x.StandardTime, x => x.SnapshotId),
                "WASHING" => Pick((await _db.KhPlanRouteSnapshotWashing.AsNoTracking().Where(x => x.KhPlanDetailId == dId && !x.IsBackup).OrderBy(x => x.StepOrder).ToListAsync()), StdTrack.Table.Washing, x => x.NC, x => x.NC, x => x.StandardTime, x => x.SnapshotId),
                "KCS"     => Pick((await _db.KhPlanRouteSnapshotInspection.AsNoTracking().Where(x => x.KhPlanDetailId == dId && !x.IsBackup).OrderBy(x => x.StepOrder).ToListAsync()), StdTrack.Table.Inspection, x => x.NC, x => x.NC, x => x.StandardTime, x => x.SnapshotId),
                _         => Pick((await _db.KhPlanRouteSnapshotPackaging.AsNoTracking().Where(x => x.KhPlanDetailId == dId && !x.IsBackup).OrderBy(x => x.StepOrder).ToListAsync()), StdTrack.Table.Packaging, x => x.NC, x => x.NC, x => x.StandardTime, x => x.SnapshotId),
            };
        }

        /// <summary>[WTS-SUA-NHANH] Ca (kèm giờ nghỉ) của dòng gốc; null = dòng không ca / ca không còn.</summary>
        private async Task<CaLamViec?> CuCaAsync(int? caId)
            => caId == null ? null : await _db.CaLamViecs.AsNoTracking().Include(c => c.NghiGiaiLaos).FirstOrDefaultAsync(c => c.CaId == caId.Value);

        /// <summary>[WTS-SUA-NHANH] R-10: khoảng nghỉ dòng sửa chạm theo CA DÒNG GỐC; phút làm thông = trang gửi (đúng khoảng) → đã lưu dòng gốc → 0.
        ///   Phút đã lưu bị kẹp vào phần chồng mới; phút trang gửi để nguyên (WorkMinutes.Verify báo nếu sai).</summary>
        private Task<List<WorkMinutes.SentBreak>> CuBreaksAsync(CaLamViec? ca, long oldId, DateTime s, DateTime e, IReadOnlyList<WorkMinutes.SentBreak>? sent)
            => CuBreaksAsync(ca, oldId, null, s, e, sent);
        /// <summary>[ACT-SUA-CU] bản chung dòng WTS (wtsId) / việc không ra SP (actId).</summary>
        private async Task<List<WorkMinutes.SentBreak>> CuBreaksAsync(CaLamViec? ca, long? wtsId, long? actId, DateTime s, DateTime e, IReadOnlyList<WorkMinutes.SentBreak>? sent)
            => (await CuBreakSegsAsync(ca, wtsId, actId, s, e, sent)).Sent;
        /// <summary>[CU-NGHI-LUU] Như CuBreaksAsync, trả thêm bộ khoảng nghỉ dùng để kiểm (giờ nghỉ đã lưu của dòng gốc + ca hiện tại phần còn lại).</summary>
        private async Task<(List<WorkMinutes.SentBreak> Sent, List<BreakSeg> Segs)> CuBreakSegsAsync(CaLamViec? ca, long? wtsId, long? actId, DateTime s, DateTime e, IReadOnlyList<WorkMinutes.SentBreak>? sent)
        {
            var oldB = await _db.WtsBreakWorkLogs.AsNoTracking().Where(x => wtsId != null ? x.WtsLogId == wtsId : x.ActivityLogId == actId).ToListAsync();
            var segs = WorkMinutes.SavedSegs(ca, s, e, oldB);   // [CU-NGHI-LUU]
            var calc = WorkMinutes.TouchingSegs(segs, s, e, ca?.CaId);
            if (calc.Count == 0) return (new(), segs);
            return (calc.Select(c =>
            {
                var fromPage = sent?.FirstOrDefault(x => x.BreakStart == c.BreakStart && x.BreakEnd == c.BreakEnd);
                var fromOld  = oldB.FirstOrDefault(x => x.BreakStart == c.BreakStart && x.BreakEnd == c.BreakEnd);
                int w = fromPage != null ? fromPage.WorkedMin : Math.Clamp(fromOld?.WorkedMin ?? 0, 0, c.OverlapMin);
                return new WorkMinutes.SentBreak { BreakStart = c.BreakStart, BreakEnd = c.BreakEnd, WorkedMin = w };
            }).ToList(), segs);
        }

        private async Task<WtsSaveResult> SaveGroupOnceAsync(WtsSaveGroup grp)   // [RS-D10b] thân cũ của SaveGroupAsync, không đổi
        {
            grp.ErrorMsg = null;
            var result = new WtsSaveResult();
            WtsSaveResult Fail() { result.Ok = false; result.ErrorMsg = grp.ErrorMsg; return result; }

            // [WTS-MA-TRIM 2026-11-07] Mã CV / NC / NC Taro bỏ khoảng trắng đầu cuối TRƯỚC mọi bước (kiểm trần, K5, ghi DB).
            // Nguồn: rà độc lập toàn hệ thống 07/11 (Cao) — trước: WtsCap so mã đã Trim nhưng SaveRowAsync ghi nguyên chữ ("K1 "),
            //   sổ so thô → OK mất khỏi sổ (công nhân ghi thêm được), NG vẫn trừ cả nhóm, K5 không bắt. Sổ cũng Trim khi đọc (dòng cũ).
            //   Rà Gói 7 vòng 3: GIỮ chữ trang gửi (chữ snapshot) cho mã / NC — chỉ trống → null; bước kiểm so bản Trim, bước ghi lấy đúng chữ snapshot
            //   (SnapshotSpellingAsync ưu tiên trùng y chữ) để 2 dòng snapshot "2V" / "2V " (MA_TRUNG) không bị đổi chữ khi lưu. NC Taro: Trim (trang so có Trim).
            static string? Tn(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
            grp.NC = Blank(grp.NC);
            foreach (var s0 in grp.Rows) { s0.NC = Blank(s0.NC); s0.WtsCode = Blank(s0.WtsCode); s0.StepNC = Tn(s0.StepNC); s0.Cu = false; }   // [L7-WTS-CU] cờ đường quyền cao hơn tính lại mỗi lần lưu

            // Validate nhóm
            if (grp.IsGc && string.IsNullOrEmpty(grp.NC))
            { grp.ErrorMsg = "Chưa chọn NC cho nhóm."; return Fail(); }
            if (grp.IsGc && string.IsNullOrEmpty(grp.MachineUsed))
            { grp.ErrorMsg = "Chưa chọn máy sử dụng."; return Fail(); }
            // [FIX-NONGC-SUBGROUP] HTSP bắt buộc chọn nhóm nhỏ (Taro/Bavia/Rửa) — không để rơi về mặc định TARO
            if (grp.IsHtsp && string.IsNullOrEmpty(grp.HtspSubGroup))
            { grp.ErrorMsg = "Chưa chọn nhóm nhỏ (Taro / Bavia / Rửa)."; return Fail(); }
            if (!grp.Rows.Any())
            { grp.ErrorMsg = "Nhóm trống."; return Fail(); }

            // [WTS-QUYEN-MAY-CHU 2026-11-07] quyền nhập WTS của nhóm đọc DB lúc lưu (ma trận phân quyền), không tin quyền trang nạp lúc mở.
            // Nguồn: rà độc lập toàn hệ thống 07/11 (Trung) — trước: chỉ "Việc không ra SP" kiểm PermCheck; Admin rút quyền / khoá tài khoản
            //   thì tab đang mở vẫn lưu WTS có số lượng vào nhóm theo quyền cũ.
            var _wgPerm = await PermCheck.WtsProcessGroupsAsync(_db, grp.UserId);
            if (_wgPerm == null) { grp.ErrorMsg = "Tài khoản không hoạt động — đăng nhập lại."; return Fail(); }
            var _permKey = WtsPermKey(grp);

            // [L7-WTS-CU 2026-11-19] Dòng đang sửa: đọc người làm + giờ của dòng CŨ từ DB TRƯỚC mọi bước (trang không gửi, không tin trang).
            //   Dòng ngày cũ / của người khác → chỉ Admin / Sửa WTS_MASTER (đọc ma trận DB) + lý do ≥ 3 ký tự + giữ nguyên ngày của dòng;
            //   không có quyền → báo đúng nghĩa (trước: câu UPDATE lọc WorkerId + hôm nay trả 0 dòng → báo "đã bị sửa / xoá ở nơi khác (tab khác)" sai nghĩa — A2-11).
            //   Dòng cũ không còn / đã huỷ: để nguyên đường cũ (UPDATE 0 dòng → báo tải lại, rollback cả nhóm — ca W6).
            bool? _canCu = null; int _cuRows = 0;
            var _cuCa = new List<int?>();   // [WTS-SUA-NHANH 2026-11-20] ca của từng dòng sửa đi đường quyền cao hơn (R-10)
            foreach (var s1 in grp.Rows.Where(s => s.IsEditing && s.WtsLogId.HasValue))
            {
                s1.Cu = false; s1.OldWorkerId = null; s1.OldStart = null;
                var _old = await _db.WtsProductionLogs.AsNoTracking().Where(l => l.WtsLogId == s1.WtsLogId!.Value)
                    .Select(l => new { l.WorkerId, l.StartTime, l.IsVoided, l.ProcessGroup, l.CaId }).FirstOrDefaultAsync();   // [WTS-SUA-NHANH 2026-11-20] + CaId (R-10)
                // rà độc lập Gói 25b R25b-05: sửa dòng NGÀY CŨ mà dòng đã bị tab khác sửa / xoá → trước rơi xuống lời "Chỉ được nhập WTS cho ngày hôm nay" (sai nghĩa).
                //   Chỉ áp ngày cũ — hôm nay giữ đường cũ (UPDATE 0 dòng → báo tải lại, ca W6).
                if ((_old == null || _old.IsVoided) && grp.WorkDate.Date != DateTime.Today)
                { s1.ErrorMsg = "Dòng WTS này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang."; grp.ErrorMsg = s1.ErrorMsg; return Fail(); }
                if (_old == null || _old.IsVoided) continue;
                // [WTS-SUA-NHOM 2026-11-08] sửa dòng đã lưu: nhóm lớn của dòng cũ (đọc DB, không tin trang) phải = nhóm lớn của form — kiểm TRƯỚC quyền cao hơn
                //   (lời "xoá dòng rồi nhập lại ở nhóm đúng" có đường gỡ; dời từ vòng kiểm dòng lên đây để đọc dòng cũ 1 lần — [L7-WTS-CU])
                if (OtherGroupEditMsg(_old.ProcessGroup, _permKey) is string _grpMsg)
                { s1.ErrorMsg = _grpMsg; grp.ErrorMsg = _grpMsg; return Fail(); }
                s1.OldWorkerId = _old.WorkerId; s1.OldStart = _old.StartTime;
                if (!IsCu(grp.UserId, _old.WorkerId, _old.StartTime) && s1.WtsLogId != _quickCuLogId) continue;   // [QUICK-CU-MINH] Sửa nhanh dòng mình hôm nay cũng đi đường này
                _canCu ??= await CanCuAsync(_db, grp.UserId);
                if (_canCu != true)
                { s1.ErrorMsg = _old.WorkerId != grp.UserId ? CuNoPermEditOther : CuNoPermEditOld; grp.ErrorMsg = s1.ErrorMsg; return Fail(); }
                if (CuReasonError(grp.EditReason) is string _rsErr)
                { s1.ErrorMsg = _rsErr; grp.ErrorMsg = _rsErr; return Fail(); }
                if (WorkMinutes.RoundToMinute(s1.StartTime).Date != _old.StartTime.Date)   // so sau khi làm tròn phút như lúc ghi (R-05)
                {
                    s1.ErrorMsg = $"Sửa WTS ngày cũ / của người khác: giữ nguyên ngày của dòng ({_old.StartTime:dd/MM/yyyy}) — chỉ sửa giờ, số lượng, NC / máy, loại lỗi.";
                    grp.ErrorMsg = s1.ErrorMsg; return Fail();
                }
                s1.Cu = true; _cuRows++;
                _cuCa.Add(_old.CaId);   // [WTS-SUA-NHANH] R-10: ca của dòng gốc
            }
            // [L7-WTS-CU] nhóm có dòng sửa đi đường quyền cao hơn thì CHỈ gồm dòng đó (không trộn dòng mới / dòng thường — dòng mới sẽ ghi người sửa, rà độc lập R-02)
            bool _allCu = _cuRows > 0 && _cuRows == grp.Rows.Count;
            if (_cuRows > 0 && !_allCu)
            { grp.ErrorMsg = "Nhóm sửa WTS ngày cũ / của người khác chỉ gồm dòng đang sửa — bỏ dòng thêm mới rồi Lưu lại."; return Fail(); }
            // nhóm CHỈ gồm dòng sửa đi đường quyền cao hơn → không cần quyền nhập WTS của nhóm dòng (B1); còn lại kiểm như cũ
            if (!_wgPerm.Value.IsAdmin && !_wgPerm.Value.Groups.Contains(_permKey) && !_allCu)
            { grp.ErrorMsg = WtsNoPermMsg(_permKey); return Fail(); }
            // [WTS-SUA-NHANH 2026-11-20] R-10 (rà độc lập Gói 25): dòng sửa đi đường quyền cao hơn GIỮ CA của dòng gốc — trước: lấy ca người sửa đang chọn
            //   (Admin ca HC sửa dòng ca 2 → phút làm / giờ nghỉ tính theo ca HC). Nay máy chủ ép grp.CaId = ca dòng gốc; khoảng nghỉ tính lại theo ca đó
            //   (giờ nghỉ hiện tại của ca), phút làm thông: lấy phút trang gửi nếu đúng khoảng nghỉ đó, không thì phút đã lưu của dòng gốc, không có = 0.
            //   Nhóm có 2 dòng cu khác ca → chặn (sửa từng dòng). Nguồn: HÙNG 20/11 18:12 chốt "giữ ca + giờ nghỉ dòng gốc — đóng R-10".
            if (_allCu)
            {
                if (_cuCa.Distinct().Count() > 1)
                { grp.ErrorMsg = "Các dòng đang sửa thuộc ca khác nhau — sửa từng dòng một."; return Fail(); }
                var _caKeep = await CuCaAsync(_cuCa[0]);
                grp.CaId = _caKeep?.CaId;
                foreach (var s2 in grp.Rows)
                    (s2.Breaks, s2.CuSegs) = await CuBreakSegsAsync(_caKeep, s2.WtsLogId!.Value, null, WorkMinutes.RoundToMinute(s2.StartTime), WorkMinutes.RoundToMinute(s2.EndTime), s2.Breaks);   // [CU-NGHI-LUU] + bộ khoảng nghỉ đã lưu để kiểm
            }

            // Validate từng sub-row
            foreach (var sub in grp.Rows)
            {
                sub.ErrorMsg = null;
                // [FIX-NONGC-NC] non-GC lấy NC = Mã CV của chính dòng đó (SaveRowAsync lưu row.NC vào cột WtsCode). GC giữ nguyên.
                sub.NC          = grp.IsGc ? grp.NC : sub.WtsCode;
                if (grp.IsHtsp) sub.HtspSubGroup = grp.HtspSubGroup;   // [FIX-NONGC-SUBGROUP]
                sub.MachineUsed = grp.MachineUsed;
                sub.ProductionMode = grp.ProductionMode;

                // [A1-01-ROWSAVED 2026-11-15] dòng đã có WtsLogId mà không ở chế độ Sửa = dòng vừa lưu xong được gửi lại (bấm Lưu 2 lần
                //   trước khi nút kịp khoá, hoặc trang khác gọi lặp) → từ chối cả nhóm. Trước: coi là dòng mới → Add thêm 1 dòng y hệt
                //   (nhóm không máy KCS / HTSP / Đóng gói không có chặn trùng giờ máy → 2 dòng lọt khi trần còn đủ; sổ vẫn cân nên không bắt được).
                //   Nguồn: CLAUDE quét Fable 14/11 (A1-01 Trung, ca a1 A1-2); Hùng 15/11 15:10 OK Gói 22.
                if (sub.WtsLogId.HasValue && !sub.IsEditing)
                { sub.ErrorMsg = "Dòng này đã lưu rồi — tải lại trang để xem."; grp.ErrorMsg = "Nhóm có dòng đã lưu rồi (bấm Lưu 2 lần?) — tải lại trang, không lưu lại."; return Fail(); }

                // [WTS-SUA-NHOM 2026-11-08] nhóm lớn dòng cũ = nhóm form: đã kiểm ở bước đọc dòng cũ phía trên ([L7-WTS-CU] gộp 1 lần đọc)

                if (!sub.KhPlanDetailId.HasValue)
                { sub.ErrorMsg = "Chưa chọn số kế hoạch."; grp.ErrorMsg = "Có hàng chưa chọn KH."; return Fail(); }
                if (sub.QtyDone <= 0 && !IsQtyOptional(grp, sub))   // [FLAT-QTY-ZERO] + [TRIAL-QTY-OPTIONAL]
                { sub.ErrorMsg = "SL (OK+NG) phải > 0."; grp.ErrorMsg = "Có hàng SL = 0."; return Fail(); }
                if (QtyRule.CheckWhole(sub.QtyDone, sub.QtyOk, sub.QtyNg) is string eWholeS)   // [B3-SO-NGUYEN 2026-11-06] chỉ nhận số nguyên (QtyRule)
                { sub.ErrorMsg = eWholeS; grp.ErrorMsg = "Có hàng " + eWholeS; return Fail(); }
                if (QtyRule.CheckNonNegative(sub.QtyOk, sub.QtyNg) is string eAmS)   // [WTS-AM 2026-11-06] OK / NG không âm (QtyRule)
                { sub.ErrorMsg = eAmS; grp.ErrorMsg = "Có hàng " + eAmS; return Fail(); }
                // [WTS-GIO-AM 2026-11-16] (BW1-02) giờ thực tế 5 ô GC + T.Thực tế/pc: không âm, không vượt cột decimal(10,2) — trước: âm lọt vào DB, quá lớn nổ SQL
                if (QtyRule.CheckTimeRange(QtyRule.WtsTimeItems(sub.SetupTime_Actual, sub.MachiningTime_Actual, sub.InspectionTime_Actual, sub.PreparationTime_Actual, sub.TrialRunTime_Actual, sub.ActualTimePerPc)) is string eGioS)
                { sub.ErrorMsg = eGioS; grp.ErrorMsg = "Có hàng giờ sai — " + eGioS; return Fail(); }
                // [WTS-PREP-NG 2026-11-07] mã chuẩn bị (1V/1T/1R/1K/1D/1G) chỉ tính giờ: máy chủ chặn số lượng ≠ 0 (trần + K5 bỏ qua dòng này).
                // Nguồn: rà độc lập toàn hệ thống 07/11 (Trung) — trước: chỉ trang ẩn ô OK / NG; gửi thẳng "1K" NG 15 → vụ + NG trừ nhóm → ô âm cả khi Workflow ON.
                if (IsPrepNoQty(grp, sub) && (sub.QtyDone != 0 || sub.QtyOk != 0 || sub.QtyNg != 0))
                { sub.ErrorMsg = "Mã chuẩn bị chỉ tính giờ, không nhập số lượng."; grp.ErrorMsg = "Có hàng mã chuẩn bị mang số lượng — để SL = 0."; return Fail(); }

                // [LEN-CHECK 2026-11-16] (BW1-01 / BW2-03) phát sinh: Mã WTS PS ≤ 50, tên ≤ 250, Nội dung PS ≤ 500 (cột WtsExtraItems) — kiểm TRƯỚC
                //   vòng ghi; trước: ghi thẳng → SqlException "String or binary data would be truncated" (tiếng Anh, có tên bảng), cả nhóm rollback.
                // [WTS-GHICHU-LEN 2026-11-20] gói nhỏ G23-GHI-NHO L16: Ghi chú dòng WTS ≤ 500 (cột WtsProductionLogs.Notes) — trước chưa kiểm (Sửa nhanh đã kiểm).
                //   Nguồn: CLAUDE rà độc lập Gói 23 (L16); Hùng 20/11 18:12 chốt làm hết nhóm A + G25 mục B.
                if (sub.Notes != null) sub.Notes = sub.Notes.Trim();   // rà độc lập G27N L6: lưu đúng chuỗi đã đếm (bỏ dấu cách đầu / cuối)
                if (LenCheck.Over(sub.Notes, NotesMax, "Ghi chú") is string _nLen) { sub.ErrorMsg = _nLen; grp.ErrorMsg = "Có hàng ghi chú dài quá cột — " + _nLen; return Fail(); }
                foreach (var _ei in sub.ExtraItems.Where(e => e.Minutes > 0))
                {
                    var _eLen = LenCheck.FirstOver((_ei.WtsCode, 50, "Mã WTS phát sinh"), (_ei.WtsName, 250, "Tên việc phát sinh"), (_ei.Notes, 500, "Nội dung PS"));
                    if (_eLen != null) { sub.ErrorMsg = _eLen; grp.ErrorMsg = "Có hàng phát sinh ghi chữ dài quá cột — " + _eLen; return Fail(); }
                }
                // [WTS-1NGUON 2026-11-26] phát sinh T.PS > 0 bắt buộc mã có trong WTS tiêu chuẩn (đang dùng, thuộc nhóm WTS của người nhập — Admin / sửa
                //   quyền cao hơn mọi mã, như Việc không ra SP); mục giữ y dòng cũ khi sửa (cùng mã + phút) thì không chặn (dữ liệu cũ không mã).
                if (await ExtraCodeErrorAsync(sub, _wgPerm.Value.IsAdmin || sub.Cu, _wgPerm.Value.Groups) is string _ePs)
                { sub.ErrorMsg = _ePs; grp.ErrorMsg = "Có hàng phát sinh chưa đúng mã — " + _ePs; return Fail(); }

                // [SERIAL-TIME-REQUIRED] GC Hàng loạt: bắt buộc đủ T.Gá / T.GC / T.Ktra | [ACTUAL-REQUIRED-NONGC] Non-GC: bắt buộc T.Thực tế
                var _missSerial = GetMissingSerialTimesMsg(grp, sub);
                if (_missSerial != null)
                { sub.ErrorMsg = _missSerial; grp.ErrorMsg = grp.IsGc ? $"Có hàng thiếu thời gian — {_missSerial}" : "Có hàng chưa nhập T.Thực tế."; return Fail(); }   // [ACTUAL-REQUIRED-NONGC]   // [TRIAL-PREP-REQUIRED] msg chung Hàng loạt / Chạy thử

                // [WTS-NGCASE-PO 2026-11-01] Giữ vụ lỗi cũ CHỈ khi đang sửa dòng VÀ vụ thuộc đúng PO của dòng (đọc DB, không tin trang).
                //   Trước: dùng thẳng sub.NgCaseId trang gửi → đổi PO lúc sửa dòng thì WTS PO2 gắn vụ của PO1 (đổi loại lỗi vụ PO1 khi chỉ giữ
                //   khoá PO2); dòng mới (không sửa) còn sót NgCaseId thì bước thử K5 coi là vụ mới nhưng lúc ghi lại gắn vụ cũ.
                //   Nay: không giữ được → để trống = vụ mới của PO dòng này (cùng cách bước thử K5 ở CheckGroupQtyAsync).
                if (sub.NgCaseId != null)
                {
                    //   (rà độc lập 01/11) + vụ phải đúng vụ của dòng cũ trong DB (WtsLogId đang sửa), không nhận vụ khác cùng PO trang gửi.
                    long? _oldCase = sub.IsEditing && sub.WtsLogId.HasValue
                        ? await _db.WtsProductionLogs.AsNoTracking().Where(l => l.WtsLogId == sub.WtsLogId.Value).Select(l => l.NgCaseId).FirstOrDefaultAsync()
                        : null;
                    int? _casePo = _oldCase != null && _oldCase == sub.NgCaseId
                        ? await _db.NgCases.AsNoTracking().Where(c => c.NgCaseId == sub.NgCaseId.Value).Select(c => (int?)c.KhPlanDetailId).FirstOrDefaultAsync()
                        : null;
                    if (_casePo == null || _casePo != sub.KhPlanDetailId) sub.NgCaseId = null;
                }

                // [VULOI][DS-LOI] NG: bắt buộc CHỌN loại lỗi trong DS Lỗi (trước: gõ lý do). Sửa dòng đã có vụ lỗi đã đi phiếu: không đổi loại lỗi.
                if (sub.QtyNg > 0 && GiuVu(sub) && sub.NgCategoryId == null)   // [N21-NGW] chỉ dòng giữ vụ cũ (sửa dòng trước N21) mới chọn loại lỗi
                { sub.ErrorMsg = "Chọn loại lỗi (DS Lỗi)."; grp.ErrorMsg = "Có hàng NG chưa chọn loại lỗi. " + NgCaseService.MsgPickCategory; return Fail(); }
                if (sub.QtyNg > 0 && GiuVu(sub) && (await NgCaseService.GetCategoryForCaseAsync(_db, sub.NgCategoryId, sub.IsEditing ? sub.NgCaseId : null)) == null)   // [N21-NGW]
                { sub.ErrorMsg = "Loại lỗi đã ngưng dùng — chọn loại khác."; grp.ErrorMsg = sub.ErrorMsg; return Fail(); }
                if (sub.QtyNg > 0 && sub.IsEditing && sub.NgCaseId != null && sub.NgCategoryId != null
                    && await NgCaseService.CategoryChangeBlockedAsync(_db, sub.NgCaseId.Value, sub.NgCategoryId.Value) is string _catBlk
                    && await WorkflowOnAsync(sub.KhPlanDetailId))   // [GOI9-LOAILOI-OFF 2026-11-08] Workflow OFF: không chặn ở đây — SaveRowAsync đổi + cảnh báo (Hùng 08/11 11:24)
                { sub.ErrorMsg = _catBlk; grp.ErrorMsg = _catBlk; return Fail(); }

                // [ML17-MIN 2026-11-01] Giờ dòng làm tròn tới phút (chia giờ nhóm cũ để lại số lẻ giây ở dòng giữa) → phút luôn nguyên,
                //   phút dòng + khoảng nghỉ cân đúng. Trang cũng làm tròn khi chia giờ nhóm (RecalcGroupTimeline) nên số thấy = số lưu.
                sub.StartTime = WorkMinutes.RoundToMinute(sub.StartTime);
                sub.EndTime   = WorkMinutes.RoundToMinute(sub.EndTime);
                if (sub.EndTime <= sub.StartTime)
                { sub.ErrorMsg = "T.Kết thúc phải sau T.Bắt đầu."; grp.ErrorMsg = "Lỗi thời gian."; return Fail(); }
                // OT removed 2026-09: bỏ validate khung giờ ca — CN tự do nhập thời gian
            }

            // [ML17-XN][CA-NGHI-HIST 2026-11-01] Máy chủ tự tính khoảng nghỉ mỗi dòng chạm từ ca (đọc DB) + giờ dòng, so với bộ trang gửi
            //   (trang để cũ khi admin vừa sửa giờ nghỉ ca → chặn); phút làm thông phải trong [0, phần chồng]. Bộ đã kiểm ghi cùng dòng WTS.
            //   Không đụng sổ số lượng / khoá PO / K5; kiểm trùng giờ máy vẫn theo giờ thô như cũ.
            {
                var _brkErr = await VerifyBreaksAsync(grp.CaId, grp.Rows.Select(r => (r.StartTime, r.EndTime, (IReadOnlyList<WorkMinutes.SentBreak>)r.Breaks)).ToList(),
                                                      grp.Rows.Select(r => r.Cu ? r.CuSegs : null).ToList());   // [CU-NGHI-LUU] dòng quyền cao hơn kiểm theo giờ nghỉ đã lưu
                for (int i = 0; i < grp.Rows.Count; i++) grp.Rows[i].BreakRows = _brkErr.Rows[i];
                if (_brkErr.Error != null)
                {
                    if (_brkErr.Index >= 0) grp.Rows[_brkErr.Index].ErrorMsg = _brkErr.Error;
                    grp.ErrorMsg = _brkErr.Error; return Fail();
                }
            }

            // [WTS-SVC] (1) Mở giao dịch TRƯỚC khi khoá: khoá máy + khoá PO đều LockOwner = Transaction (PoGuard), tự nhả khi Commit / Rollback.
            //   Trước: khoá Session + tự mở / đóng kết nối, giao dịch chỉ bọc phần ghi ([B2B3-WTS-TRX]). Thứ tự kiểm giữ nguyên.
            (int DetailId, List<long> RemoveIds, List<InWts> Add, bool Loop)? _pendingWhy = null;   // [K5-VONG-HO-WTS-SUA] + Loop: chặn theo thời gian   // [GN-WHY] Lưu bị chặn K5: tìm gốc rễ SAU khi nhả khoá
            var _notify = new List<int>();   // [B2B3-WTS-TRX] PO cần báo màn Giao nhận — báo sau khi ghi hẳn
            var _warns = new List<(WtsSaveRow Row, string Msg)>();   // [GOI9-OFF-CANHBAO] cảnh báo Workflow OFF — chỉ gắn khi đã Commit
            bool _allOk = false;
            await using (var _wtsTrx = await _db.Database.BeginTransactionAsync())
            {
                // [ML16-Q 2026-11-02] Hùng duyệt (chat 02/11 13:16 "cứ làm theo bạn"): lưu WTS sản xuất cũng chặn chồng giờ với "Việc không ra sản phẩm"
                //   đã lưu của CHÍNH người này (trước: chỉ chiều ngược lại chặn → báo cáo coi phút chồng là có ích, giấu giờ vô ích).
                //   Khoá WTS_WORKER_<người> ĐẦU TIÊN — thứ tự khoá toàn hệ thống: WTS_WORKER_ → WTS_MACHINE_ → MES_PO_ (tăng dần) → MES_KH_NUMBERS,
                //   giống SaveActivityAsync (chỉ giữ khoá người) → 2 đường không chờ vòng nhau. WTS chồng WTS (GC đứng nhiều máy) giữ như cũ.
                // [L7-WTS-CU 2026-11-19] sửa dòng người khác: khoá thêm WTS_WORKER_<người làm gốc> (tăng dần theo id — người đó chỉ khoá 1 khoá của mình nên không vòng)
                foreach (var _wk in grp.Rows.Where(r => r.Cu && r.OldWorkerId != null).Select(r => r.OldWorkerId!.Value).Append(grp.UserId).Distinct().OrderBy(x => x))
                if (!await PoGuard.TryLockInTransactionAsync(_db, "WTS_WORKER_" + _wk, deadlockThrows: true))   // [RS-D10c] −3 → SaveGroupAsync tự lưu lại
                {
                    grp.ErrorMsg = _wk == grp.UserId ? "Bạn đang lưu WTS ở tab khác — bấm Lưu lại sau vài giây." : "Người làm dòng này đang lưu WTS — bấm Lưu lại sau vài giây.";
                    return Fail();
                }
                var _actOverlapMsg = await CheckActivityOverlapAsync(grp);
                if (_actOverlapMsg != null) { grp.ErrorMsg = _actOverlapMsg; return Fail(); }

                // [MACHINE-OVERLAP] Mục 19: 1 máy không được chạy 2 việc trùng giờ (mọi công nhân, cả Hàng loạt + Chạy thử).
                // Trùng = Bắt đầu A < Kết thúc B và Bắt đầu B < Kết thúc A (chạm mép 08:15→08:15 không tính). Trùng → chặn lưu.
                if (grp.IsGc && !string.IsNullOrEmpty(grp.MachineUsed))
                {
                    // [MACHINE-LOCK] Khoá theo máy (sp_getapplock) trước khi kiểm tra trùng → giữ đến khi ghi xong.
                    // 2 người cùng lưu 1 máy: người sau phải chờ người trước ghi xong rồi mới kiểm tra → thấy log mới → bị chặn.
                    // Máy khác nhau không chờ nhau. Logic lưu bên dưới giữ nguyên.
                    // [MACHINE-CASE 2026-11-01] Tên khoá chuẩn hoá Trim + viết hoa: sp_getapplock so tên khoá phân biệt hoa / thường, còn câu kiểm
                    //   trùng máy (CheckMachineOverlapAsync, so trong SQL) thì không → 'm1' và 'M1 ' lưu cùng lúc trước đây không chờ nhau.
                    if (!await PoGuard.TryLockInTransactionAsync(_db, MachineLockName(grp.MachineUsed), deadlockThrows: true))   // [RS-D10c] −3 → SaveGroupAsync tự lưu lại
                    {
                        grp.ErrorMsg = $"Máy {grp.MachineUsed} đang có người khác lưu WTS. Vui lòng bấm Lưu lại sau vài giây.";
                        return Fail();
                    }
                    var _overlapMsg = await CheckMachineOverlapAsync(grp);
                    if (_overlapMsg != null) { grp.ErrorMsg = _overlapMsg; return Fail(); }
                }

                // [GN-WTS-CAP] Kiểm SL theo sổ giao nhận — MỌI nhóm (GC / HTSP / KCS / Đóng gói), từng PO,
                // TRƯỚC khi void dòng cũ hay lưu dòng nào.
                var _capErr = await CheckGroupQtyAsync(grp, r => _pendingWhy = r, _warns);   // [GOI9-OFF-CANHBAO] + cảnh báo OFF
                if (_capErr != null) { grp.ErrorMsg = _capErr; }
                else
                {
                    // Lưu từng sub-row
                    // [B2B3-WTS-TRX 2026-10-28] Cả nhóm lưu trong 1 giao dịch: 1 dòng lỗi → không dòng nào được ghi (kể cả vụ lỗi vừa tạo),
                    //   dòng đang sửa giữ nguyên dòng cũ. Trạng thái từng dòng trên form trả về như trước khi bấm Lưu.
                    var _rowSnap = grp.Rows.Select(s => (Row: s, s.WtsLogId, s.ActivityLogId, s.IsEditing, s.NgCaseId, s.HasWarning, s.WarningMsg)).ToList();   // [29/10] + cảnh báo (lưu lại không cộng dồn)
                    _allOk = true;
                    foreach (var sub in grp.Rows)
                    {
                        await SaveRowAsync(grp, sub, _notify, _warns);   // [GOI9-OFF-CANHBAO] + cảnh báo OFF (đổi NC phát hiện vụ đã đi)
                        if (sub.ErrorMsg != null)
                        { grp.ErrorMsg = $"Lỗi hàng KH {sub.PO}: {sub.ErrorMsg} — chưa dòng nào trong nhóm được lưu, sửa xong bấm Lưu lại."; _allOk = false; break; }
                    }
                    if (_allOk) await _wtsTrx.CommitAsync();
                    else
                    {
                        await _wtsTrx.RollbackAsync();
                        _db.ChangeTracker.Clear();
                        foreach (var sn in _rowSnap)
                        { sn.Row.WtsLogId = sn.WtsLogId; sn.Row.ActivityLogId = sn.ActivityLogId; sn.Row.IsEditing = sn.IsEditing; sn.Row.NgCaseId = sn.NgCaseId; sn.Row.HasWarning = sn.HasWarning; sn.Row.WarningMsg = sn.WarningMsg; }
                    }
                }
            }   // chưa Commit → Dispose = Rollback, khoá máy + khoá PO nhả theo giao dịch

            result.DetailIds = _notify.Distinct().ToList();
            if (_pendingWhy is { } pw)
            {
                // [GN-WHY] Lưu bị chặn K5: chỉ đọc + tính thử sau khi đã nhả khoá
                var opDocs = new HashSet<string>(pw.RemoveIds.Select(x => "W:" + x));
                grp.ErrorMsg += await HandoverWhy.ExplainAsync(_db, pw.DetailId, HandoverWhy.OpWts(pw.RemoveIds, pw.Add), opDocs, loopOp: pw.Loop);   // [K5-VONG-HO-WTS-SUA]
            }
            if (!_allOk) return Fail();

            foreach (var id in result.DetailIds) HandoverChangeNotifier.Notify(id);   // [GN-LIVE] báo sau khi đã ghi hẳn
            // [GOI9-OFF-CANHBAO 2026-11-08] đã Commit → gắn cảnh báo lên dòng + kết quả (trang hiện ở khung cảnh báo)
            foreach (var (wr, wm) in _warns)
            {
                wr.HasWarning = true;
                wr.WarningMsg = string.IsNullOrEmpty(wr.WarningMsg) ? wm : wr.WarningMsg + " " + wm;
                if (!result.Warnings.Contains(wm)) result.Warnings.Add(wm);
            }
            _db.ChangeTracker.Clear();
            result.Ok = true;
            return result;
        }

        // [ML17-XN][CA-NGHI-HIST 2026-11-01] Đọc ca từ DB rồi kiểm từng dòng (WorkMinutes.Verify). Ca không còn → chặn (trang để cũ).
        //   Trả bộ khoảng nghỉ đã kiểm cho mọi dòng (theo thứ tự) + lời báo + chỉ số dòng lỗi (−1 = lỗi chung).
        private async Task<(List<List<LineBreak>> Rows, string? Error, int Index)> VerifyBreaksAsync(int? caId,
            List<(DateTime S, DateTime E, IReadOnlyList<WorkMinutes.SentBreak> Sent)> lines, List<List<BreakSeg>?>? segsPerLine = null)
        {
            var rows = lines.Select(_ => new List<LineBreak>()).ToList();
            CaLamViec? ca = null;
            if (caId.HasValue)
            {
                ca = await _db.CaLamViecs.AsNoTracking().Include(c => c.NghiGiaiLaos).FirstOrDefaultAsync(c => c.CaId == caId.Value);
                if (ca == null) return (rows, "Ca làm việc đã chọn không còn — tải lại trang, chọn lại ca.", -1);
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var v = segsPerLine?[i] is { } _sg   // [CU-NGHI-LUU] dòng sửa quyền cao hơn: theo giờ nghỉ đã lưu của dòng gốc
                    ? WorkMinutes.VerifySegs(_sg, ca?.CaId, lines[i].S, lines[i].E, lines[i].Sent)
                    : WorkMinutes.Verify(ca, lines[i].S, lines[i].E, lines[i].Sent);
                rows[i] = v.Rows;
                if (v.Error != null) return (rows, v.Error, i);
            }
            return (rows, null, -1);
        }

        // [MACHINE-CASE 2026-11-01] Tên khoá máy dùng chung mọi chỗ khoá máy WTS (không phân biệt hoa / thường, bỏ khoảng trắng 2 đầu)
        public static string MachineLockName(string? machine) => "WTS_MACHINE_" + (machine ?? "").Trim().ToUpperInvariant();

        // [ML16-Q 2026-11-02] Dòng WTS sản xuất của nhóm chồng giờ với "Việc không ra sản phẩm" ĐÃ LƯU (chưa huỷ) của chính người nhập → trả lời báo.
        //   Cùng điều kiện với SaveActivityOnceAsync: Bắt đầu A < Kết thúc B và Kết thúc A > Bắt đầu B (chạm mép không tính), giờ đầy đủ ngày + giờ.
        //   Bỏ qua dòng việc mà chính dòng này đang sửa (row.ActivityLogId — sẽ bị huỷ trong cùng giao dịch). Gọi SAU khi đã khoá WTS_WORKER_.
        public async Task<string?> CheckActivityOverlapAsync(WtsSaveGroup grp)
        {
            foreach (var row in grp.Rows)
            {
                var s0 = row.StartTime; var e0 = row.EndTime; var skip = row.IsEditing ? row.ActivityLogId : null;   // chỉ dòng việc mà SaveRowAsync sẽ huỷ (IsEditing) mới được bỏ qua
                var _wkr = row.Cu && row.OldWorkerId != null ? row.OldWorkerId.Value : grp.UserId;   // [L7-WTS-CU] sửa dòng người khác: so với việc của NGƯỜI LÀM gốc
                var hit = await _db.WorkerActivityLogs.AsNoTracking()
                    .Where(a => a.WorkerId == _wkr && !a.IsVoided && a.StartTime < e0 && a.EndTime > s0
                             && (skip == null || a.ActivityLogId != skip.Value))
                    .OrderBy(a => a.StartTime)
                    .Select(a => new { a.StartTime, a.EndTime, a.WtsCode })
                    .FirstOrDefaultAsync();
                if (hit != null)
                {
                    row.ErrorMsg = $"Trùng giờ với việc không ra sản phẩm {hit.WtsCode} {hit.StartTime:HH:mm}–{hit.EndTime:HH:mm}";
                    return $"Trùng giờ với việc không ra sản phẩm {hit.WtsCode} {hit.StartTime:HH:mm}–{hit.EndTime:HH:mm} đã lưu — sửa giờ, hoặc sửa / xoá dòng việc đó.";
                }
            }
            return null;
        }

        // ── [MACHINE-OVERLAP] Kiểm tra máy trùng giờ khi lưu nhóm GC (nguyên văn CheckMachineOverlapAsync của trang) ──
        // 1) Các dòng trong cùng form với nhau (cùng máy của nhóm).
        // 2) Với log đã lưu (chưa void) của MỌI công nhân trên cùng máy — bỏ qua log cũ của dòng đang sửa (sẽ bị void).
        // So theo DateTime đầy đủ (ngày + giờ). Trả thông báo lỗi hoặc null nếu không trùng.
        public async Task<string?> CheckMachineOverlapAsync(WtsSaveGroup grp)
        {
            var machine = grp.MachineUsed!;
            var subs = grp.Rows.Where(s => s.EndTime > s.StartTime).ToList();
            if (!subs.Any()) return null;

            // 1) Trong cùng form
            for (int i = 0; i < subs.Count; i++)
            {
                for (int j = i + 1; j < subs.Count; j++)
                {
                    var a = subs[i];
                    var b = subs[j];
                    if (a.StartTime < b.EndTime && b.StartTime < a.EndTime)
                    {
                        b.ErrorMsg = $"Máy {machine}: trùng giờ với dòng {a.StartTime:HH:mm}–{a.EndTime:HH:mm} trong form.";
                        return $"Máy {machine} trùng giờ giữa các dòng đang nhập ({a.StartTime:HH:mm}–{a.EndTime:HH:mm} và {b.StartTime:HH:mm}–{b.EndTime:HH:mm}).";
                    }
                }
            }

            // 2) Với log đã lưu trong DB
            var minStart  = subs.Min(s => s.StartTime);
            var maxEnd    = subs.Max(s => s.EndTime);
            var skipIds   = subs.Where(s => s.IsEditing && s.WtsLogId.HasValue)
                                .Select(s => s.WtsLogId!.Value).ToList();
            var savedLogs = await _db.WtsProductionLogs
                .AsNoTracking()
                .Include(l => l.Worker)
                .Include(l => l.KhPlanDetail)   // [WTS-SVC] số PO đọc từ DB (trước: _allRows của trang, chỉ 1000 PO mới nhất)
                .Where(l => !l.IsVoided
                         && l.MachineUsed == machine
                         && l.StartTime < maxEnd
                         && l.EndTime   > minStart
                         && !skipIds.Contains(l.WtsLogId))
                .ToListAsync();
            if (!savedLogs.Any()) return null;

            foreach (var sub in subs)
            {
                var hit = savedLogs
                    .Where(l => l.StartTime < sub.EndTime && sub.StartTime < l.EndTime)
                    .OrderBy(l => l.StartTime)
                    .FirstOrDefault();
                if (hit == null) continue;

                var ovStart = hit.StartTime > sub.StartTime ? hit.StartTime : sub.StartTime;
                var ovEnd   = hit.EndTime   < sub.EndTime   ? hit.EndTime   : sub.EndTime;
                var po      = hit.KhPlanDetail?.PurchaseOrder ?? $"KH#{hit.KhPlanDetailId}";
                var worker  = hit.Worker?.FullName ?? $"#{hit.WorkerId}";
                var fmt     = hit.StartTime.Date == sub.StartTime.Date ? "HH:mm" : "dd/MM HH:mm";
                var msg     = $"Máy {machine} đã có log {hit.StartTime.ToString(fmt)}–{hit.EndTime.ToString(fmt)} "
                            + $"(PO {po}, NC {hit.NC}, {worker}) — trùng {ovStart:HH:mm}–{ovEnd:HH:mm}. Không cho lưu.";
                sub.ErrorMsg = msg;
                return msg;
            }
            return null;
        }

        // ── [GN-WTS-CAP] Kiểm SL 1 nhóm WTS theo sổ giao nhận, từng PO (nguyên văn CheckGroupQtyAsync của trang) ─────
        // Workflow OFF (N7): chỉ chặn mỗi dòng ≤ SL PO (giữ như cũ).
        // Workflow ON:
        //   1) Khoá theo PO (sp_getapplock "MES_PO_<id>") đến khi lưu xong — 2 người lưu cùng PO thì người sau chờ,
        //      rồi kiểm lại trên số mới (K8).
        //   2) Trần L3: tổng OK + NG trong form của mỗi NC / mã CV ≤ Còn chờ làm (sổ đọc MỚI từ DB, bỏ dòng đang sửa).
        //   3) K5/K8: thử "lưu xong" (bỏ dòng đang sửa + thêm dòng mới) — ô nào mới âm thì chặn
        //      (vd sửa giảm OK NC1 khi NC2 / nhóm sau đã dùng số đó).
        // [RS-E14] Mọi Workflow: mã không có trong snapshot quy trình của PO (khi PO đã có snapshot cho nhóm) → chặn.
        // Trả null = qua; khác null = lời báo, chưa có gì bị void / lưu.
        private async Task<string?> CheckGroupQtyAsync(WtsSaveGroup grp, Action<(int, List<long>, List<InWts>, bool)> setPendingWhy,
                                                       List<(WtsSaveRow Row, string Msg)> warns)   // [GOI9-OFF-CANHBAO] cảnh báo OFF (gắn sau Commit)
        {
            var pg = CurrentPg(grp);
            string? CodeOf(WtsSaveRow s) => grp.IsGc ? grp.NC : (s.WtsCode ?? s.NC);
            // [TARO-NC-MA 2026-11-06] khoá sổ của dòng: Taro mã dùng ở nhiều NC = (mã, NC) — NC đã kiểm / chuẩn hoá ở bước dưới
            LedgerRow? keyRow = null;
            string? KeyOf(WtsSaveRow s) => keyRow == null ? CodeOf(s) : HandoverLedgerService.WtsKey(keyRow, pg, CodeOf(s), s.StepNC) ?? CodeOf(s);

            // Dòng đang sửa: lấy PO gốc của log cũ từ DB (người dùng có thể đã đổi PO trên dòng)
            var editIdsAll = grp.Rows.Where(s => s.IsEditing && s.WtsLogId.HasValue).Select(s => s.WtsLogId!.Value).ToList();
            var editLogs = editIdsAll.Any()
                ? await _db.WtsProductionLogs.AsNoTracking().Where(l => editIdsAll.Contains(l.WtsLogId))
                          .Select(l => new { l.WtsLogId, l.KhPlanDetailId }).ToListAsync()
                : new();

            var detIds = grp.Rows.Where(s => s.KhPlanDetailId.HasValue).Select(s => s.KhPlanDetailId!.Value)
                            .Concat(editLogs.Select(l => l.KhPlanDetailId))
                            .Distinct().OrderBy(x => x).ToList();   // thứ tự cố định → khoá không chéo nhau

            foreach (var id in detIds)
            {
                // [B4-WF-DB 2026-10-28] Khoá PO trước, rồi đọc PO + cờ Workflow MỚI từ DB.
                // [WTS-SVC] Số PO cho lời báo "đang có người khác lưu" đọc từ DB (trước: _allRows của trang).
                if (!await PoGuard.TryLockInTransactionAsync(_db, "MES_PO_" + id, deadlockThrows: true))   // [RS-D10c]
                {
                    var poName = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == id).Select(d => d.PurchaseOrder).FirstOrDefaultAsync();
                    return $"PO {poName ?? $"KH#{id}"} đang có người khác lưu WTS / giao nhận. Bấm Lưu lại sau vài giây.";
                }
                _db.ChangeTracker.Clear();   // [B1-STALE] có khoá rồi mới đọc (như PoGuard.LockAsync)
                var det  = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == id)
                    .Select(d => new { d.PurchaseOrder, d.Quantity, d.Unit, ApplyWorkflow = d.KhPlan != null && d.KhPlan.ApplyWorkflow })
                    .FirstOrDefaultAsync();
                var po   = det?.PurchaseOrder ?? $"KH#{id}";
                var subs = grp.Rows.Where(s => s.KhPlanDetailId == id && s.QtyDone > 0 && !IsPrepNoQty(grp, s)).ToList();

                var editIds = editLogs.Where(l => l.KhPlanDetailId == id).Select(l => l.WtsLogId).ToList();
                var before  = await _ledger.GetLedgerForDetailAsync(id);
                var basis   = editIds.Any() ? await _ledger.GetLedgerForDetailAsync(id, editIds) : before;
                keyRow = basis;
                // [N21-NGW rà độc lập G-D C1] dòng sửa: thử lưu xếp NG ở WTS theo giờ lưu gốc của dòng bị sửa (như sau khi lưu thật — NgwTimeline)
                var ngwAtOf = editIds.Any() ? (await _ledger.GetInputForDetailAsync(id))?.Wts.Where(w => editIds.Contains(w.Id)).ToDictionary(w => w.Id) : null;
                // [N21-NGW rà độc lập G-D lượt 2 M1] chỉ khi dòng sửa CÙNG KHOÁ dòng cũ (nhóm, NC, mã, NC Taro — như EditOriginsFull ghép chuỗi sửa); đổi khoá (máy đồng dạng,
                //   mã CV, NC Taro) → sau khi lưu là dòng mới (giờ lưu mới) → thử lưu cũng xếp mới nhất. Trước: luôn giờ gốc → thử lưu cho qua, lưu thật âm / đếm 2 lần.
                static string KeyNg(string? x) => (x ?? "").Trim().ToUpperInvariant();
                DateTime? NgwAt(WtsSaveRow s) => s.IsEditing && s.WtsLogId is long o && ngwAtOf != null && ngwAtOf.TryGetValue(o, out var v)
                    && KeyNg(v.ProcessGroup) == KeyNg(pg) && KeyNg(v.NC) == KeyNg(grp.IsGc ? s.NC : null) && KeyNg(v.WtsCode) == KeyNg(grp.IsGc ? null : s.NC)
                    && KeyNg(v.StepNC) == KeyNg(pg == "TARO" ? s.StepNC : null) ? v.Saved : null;
                // [N21-NGW rà độc lập G-D T4] dòng sửa của dòng rất cũ (CuNg) giữ nghĩa cũ khi thử lưu — như SaveRowAsync giữ chữ lý do
                bool CuOf(WtsSaveRow s) => s.IsEditing && s.QtyNg > 0 && SimCase(s) == null && s.WtsLogId is long o && ngwAtOf != null && ngwAtOf.TryGetValue(o, out var v) && v.CuNg;

                // [TARO-NC-MA 2026-11-06] Taro: mã CV dùng ở NHIỀU NC của PO (snapshot) → dòng phải chọn đúng 1 NC có mã đó (đọc sổ dưới khoá PO,
                //   không tin trang); lưu NC đúng chữ của quy trình. Mã chỉ ở 1 NC → bỏ NC trang gửi (sổ không cần, StepNC = NULL như dòng cũ).
                //   Áp dụng cả Workflow OFF (không phải luật số lượng — không có NC thì sổ không biết chiếc làm ở NC nào).
                //   Nguồn: KHÁCH 02/11 09:14 (chọn B: form WTS Taro thêm ô chọn NC); HÙNG 05/11 15:37 (mã trùng NC bắt buộc chọn NC).
                if (pg == "TARO")
                    foreach (var s in grp.Rows.Where(s => s.KhPlanDetailId == id))
                    {
                        // + mã chuẩn bị dùng ở nhiều NC cũng phải chọn NC (chỉ để lấy T.Chuẩn đúng dòng — sổ không đếm mã chuẩn bị; rà độc lập 06/11 mục 4)
                        var ncs = HandoverLedgerService.TaroNcChoices(basis, pg, CodeOf(s));
                        if (ncs == null) { s.StepNC = null; continue; }
                        var hit = ncs.FirstOrDefault(n => string.Equals(n, (s.StepNC ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                        if (hit == null)
                        {
                            var msg = $"PO {po} · mã {CodeOf(s)?.Trim()}: mã này dùng ở {ncs.Count} NC Taro ({string.Join(", ", ncs.Select(n => "NC " + n))}) — "
                                    + (string.IsNullOrWhiteSpace(s.StepNC) ? "chọn NC đang làm ở ô NC Taro." : $"NC {s.StepNC!.Trim()} không có mã này, chọn lại NC.");
                            s.ErrorMsg = msg;
                            return msg;
                        }
                        s.StepNC = hit;
                    }

                // [RS-E14 2026-10-29] Mã WTS phải có trong snapshot quy trình của PO (NC với GC — kể cả máy đồng dạng đã gộp về NC chính;
                //   mã CV với HTSP/KCS/PKG). PO đã có snapshot cho nhóm mà mã không có → sổ giao nhận bỏ qua dòng này (OK không tính,
                //   NG vẫn tính) → vênh in/out. Trước: WtsCap cho lưu với trần "Chưa làm cả nhóm". PO chưa có snapshot cho nhóm: giữ như cũ.
                //   Áp dụng cả Workflow OFF (không phải luật số lượng — mã không tồn tại trong quy trình thì không có chỗ ghi).
                if (basis != null)
                {
                    var G = basis.G(HandoverLedgerService_GroupOf(pg));
                    if (G.Steps.Any())
                        foreach (var s in grp.Rows.Where(s => s.KhPlanDetailId == id && !IsPrepNoQty(grp, s) && !string.IsNullOrEmpty(CodeOf(s))))
                        {   // (mã trống → SaveRowAsync báo "Chọn NC (nếu có PO) hoặc Mã WTS khác" như cũ)
                            var cp = HandoverLedgerService.WtsCap(basis, pg, KeyOf(s));   // [TARO-NC-MA] khoá (mã, NC)
                            if (cp.Max == null) continue;   // mã chuẩn bị
                            // [N3-FIRST 2026-11-04] dòng ảo "Nhận vào (chưa qua NC)" (@VAO) của sổ không phải NC — coi như không có trong quy trình
                            //   (Workflow OFF bỏ qua trần nên phải chặn ở đây; trang WTS chỉ cho chọn NC của snapshot nên bình thường không gặp).
                            if (HandoverLedgerService.IsVao(cp.Code) || !G.Steps.Any(l => l.Pg == pg && !HandoverLedgerService.IsVao(l.Code) && string.Equals(l.Code, cp.Code, StringComparison.OrdinalIgnoreCase)))
                            {
                                var what = grp.IsGc ? $"NC {cp.Code}" : $"mã {cp.Code}";
                                // HTSP: PO có snapshot Taro nhưng không có Bavia/Rửa (hoặc ngược lại) → nói rõ "chưa có quy trình nhóm nhỏ" thay vì "sai mã"
                                var msg = !G.Steps.Any(l => l.Pg == pg)
                                    ? $"PO {po} · {what}: PO chưa có quy trình {HtspSubLabel(pg)} trong snapshot — không lưu được. Nhờ Kế hoạch cập nhật quy trình."
                                    : $"PO {po} · {what}: không có trong quy trình (snapshot) của PO — không lưu được. Chọn lại {(grp.IsGc ? "NC" : "mã CV")} hoặc nhờ Kế hoạch cập nhật quy trình.";
                                s.ErrorMsg = msg;
                                return msg;
                            }
                        }
                }

                // [LAMHO-SUA-MA-VU 2026-11-07] Nguồn: CLAUDE (rà Gói 7 vòng 2, sổ dòng LAMHO-SUA-MA-VU); Hùng 07/11 22:38 giao Gói 8.
                //   Sửa dòng WTS Taro có NG giữ vụ mà đổi mã / NC Taro: vụ Taro làm hộ lấy NC Gia công làm tiếp (K2) từ ĐOẠN
                //   máy loại trừ của mã (sổ tính LedgerCase.HelpFromNc khi đọc, không lưu ở vụ) → đổi sang mã của đoạn khác / sang Taro thường (hoặc ngược lại)
                //   thì NC làm tiếp của vụ đổi theo. Như WTS-SUA-NC-VU (Gia công): chỉ chặn khi vụ đã đi phiếu / có Kết quả sửa (chưa đi thì cứ đổi — sổ tự theo).
                //   So đúng giá trị sổ dùng (HelpFromNc trước / sau khi lưu thử), cả Workflow OFF (K2 không phải luật số lượng).
                //   Rà độc lập Gói 8 (Trung-1): xét cả dòng CŨ là Taro mà sửa sang Bavia / Rửa (pg là nhóm nhỏ mới); (Thấp-3) chỉ tính sổ thử khi
                //   dòng sửa đổi nhóm nhỏ / mã / NC Taro so với dòng cũ (không đổi thì HelpFromNc không đổi).
                if (!grp.IsGc && before != null && basis != null && editIds.Any())
                {
                    static string KeyN(string? x) => (x ?? "").Trim().ToUpperInvariant();
                    var oldLh = await _db.WtsProductionLogs.AsNoTracking().Where(l => editIds.Contains(l.WtsLogId))
                        .Select(l => new { l.WtsLogId, l.ProcessGroup, l.WtsCode, l.StepNC }).ToListAsync();
                    var chgLh = subs.Where(s => s.IsEditing && s.NgCaseId != null && s.QtyNg > 0
                                                && oldLh.FirstOrDefault(o => o.WtsLogId == s.WtsLogId) is { } ow
                                                && (pg == "TARO" || ow.ProcessGroup == "TARO")
                                                && (KeyN(ow.ProcessGroup) != KeyN(pg) || KeyN(ow.WtsCode) != KeyN(CodeOf(s))
                                                    || KeyN(ow.StepNC) != KeyN(pg == "TARO" ? s.StepNC : null))).ToList();
                    if (chgLh.Count > 0)
                    {
                        var extraLh = subs.Select(s => new InWts(-1, DateTime.Now, pg, null, CodeOf(s), s.QtyOk, s.QtyNg, null,
                                                                 SimCase(s) /* [N21-NGW] */, StepNC: pg == "TARO" ? s.StepNC : null, NgwAt: NgwAt(s), CuNg: CuOf(s))).ToList();
                        var afterLh = await _ledger.GetLedgerForDetailAsync(id, editIds, extraLh);
                        foreach (var s in chgLh)
                        {
                            var cid = s.NgCaseId!.Value;
                            string? HelpNc(LedgerRow? r) => r != null && r.Cases.TryGetValue(cid, out var c) && !string.IsNullOrWhiteSpace(c.HelpFromNc) ? c.HelpFromNc.Trim() : null;
                            var o = HelpNc(before); var n = HelpNc(afterLh);
                            if (string.Equals(o, n, StringComparison.OrdinalIgnoreCase)) continue;
                            var moved = await _db.HandoverTransactions.AsNoTracking().AnyAsync(t => t.NgCaseId == cid && !t.IsVoided)
                                     || await _db.HandoverRepairResults.AsNoTracking().AnyAsync(r => r.NgCaseId == cid && !r.IsVoided);
                            if (!moved) continue;
                            string Nc(string? x) => x == null ? "không có (Taro thường)" : HandoverLedgerService.NcName(x);
                            // [GOI9-OFF-CANHBAO 2026-11-08] Nguồn: HÙNG 08/11 07:54 (GOI8-THAP (a): Workflow OFF "kệ thôi, có chút cảnh báo là được,
                            //   số liệu họ phải tự cân đối"). Workflow ON chặn như cũ; OFF lưu được + cảnh báo (trước Gói 9: chặn cả OFF).
                            if (det?.ApplyWorkflow != true)
                            {
                                warns.Add((s, $"PO {po} · {NgCaseNo.Format(cid)} (Taro làm hộ) đã đi phiếu — NC Gia công làm tiếp của vụ đổi {Nc(o)} → {Nc(n)}." + OffWarnTail));
                                continue;
                            }
                            var msg = $"PO {po} · {NgCaseNo.Format(cid)} (Taro làm hộ) đã giao / huỷ / trả khách / có Kết quả sửa — đổi mã / NC Taro của dòng có NG "
                                    + $"sẽ đổi NC Gia công làm tiếp của vụ ({Nc(o)} → {Nc(n)}). Huỷ các chứng từ đó trước, hoặc giữ mã / NC Taro cũ.";
                            s.ErrorMsg = msg;
                            return msg;
                        }
                    }
                }

                if (det?.ApplyWorkflow != true)
                {
                    var over = subs.FirstOrDefault(s => det != null && s.QtyDone > det.Quantity);
                    if (over != null)
                    {
                        over.ErrorMsg = $"Tổng OK+NG ({over.QtyDone:0.##}) vượt KH ({det!.Quantity:0.##} {det.Unit}).";
                        return $"PO {po}: dòng {over.QtyDone:0.##} vượt SL PO {det.Quantity:0.##} (Workflow OFF chỉ chặn mỗi dòng ≤ PO).";
                    }
                    // [GOI9-OFF-CANHBAO 2026-11-08] Nguồn: HÙNG 08/11 07:54 (GOI8-THAP (a)). Workflow OFF không chặn K5 (N7) → sửa dòng có NG của vụ
                    //   đã đi phiếu thành NG 0 / NG ít hơn số đã đi / đổi sang PO khác vẫn lưu; ô của vụ âm thì cảnh báo (ON: K5 bên dưới chặn như cũ).
                    //   Chỉ xét ô của vụ dòng cũ (đọc DB) — ô nhóm / NC âm khi OFF là bình thường (chưa nhận hàng qua Giao nhận) nên không báo.
                    if (editIds.Any() && before != null)
                    {
                        var oldCases = await _db.WtsProductionLogs.AsNoTracking().Where(l => editIds.Contains(l.WtsLogId) && l.NgCaseId != null)
                            .Select(l => new { l.WtsLogId, Cid = l.NgCaseId!.Value }).ToListAsync();
                        if (oldCases.Count > 0)
                        {
                            var extraOff = subs.Select(s => new InWts(-1, DateTime.Now, pg, grp.IsGc ? grp.NC : null, grp.IsGc ? null : CodeOf(s), s.QtyOk, s.QtyNg, null,
                                                                      SimCase(s) /* [N21-NGW] */,
                                                                      StepNC: pg == "TARO" ? s.StepNC : null, NgwAt: NgwAt(s), CuNg: CuOf(s))).ToList();   // = phần "thử lưu xong" của Workflow ON
                            var afterOff = await _ledger.GetLedgerForDetailAsync(id, editIds, extraOff);
                            if (afterOff != null)
                                foreach (var oc in oldCases)
                                {
                                    var badOff = CaseNewNegatives(before, afterOff, oc.Cid);
                                    var wRow = grp.Rows.FirstOrDefault(r => r.WtsLogId == oc.WtsLogId);
                                    if (badOff.Count > 0 && wRow != null)
                                        warns.Add((wRow, CaseNegWarn(po, oc.Cid, "sửa", badOff) + OffWarnTail));
                                }
                        }
                        // [N21-NGW rà độc lập G-D L1] dòng WTS N21 sửa giảm NG sau khi đã báo lỗi từ "NG ở WTS": phần báo thành dư, ô hàng đã làm xong âm → OFF cảnh báo
                        //   (ON: K5 bên dưới chặn). Chỉ xét khi PO có phiếu báo lỗi nguồn NGW và tổng phần dư TĂNG (rà lượt 2 M3: ô âm vì lý do khác khi OFF là bình thường).
                        //   Nguồn: CLAUDE (rà độc lập G-D 25/11; luật N7 "OFF chỉ cảnh báo").
                        if (await _db.HandoverNgReports.AsNoTracking().Where(b => b.KhPlanDetailId == id && !b.IsVoided && b.SourceCell == HandoverNgSource.NgW).AnyAsync())
                        {
                            var extraN = subs.Select(s => new InWts(-1, DateTime.Now, pg, grp.IsGc ? grp.NC : null, grp.IsGc ? null : CodeOf(s), s.QtyOk, s.QtyNg, null,
                                                                    SimCase(s), StepNC: pg == "TARO" ? s.StepNC : null, NgwAt: NgwAt(s), CuNg: CuOf(s))).ToList();
                            var afterN = await _ledger.GetLedgerForDetailAsync(id, editIds, extraN);
                            var badN = afterN == null ? new List<string>() : HandoverLedgerService.NewNegatives(before, afterN).ToList();
                            if (badN.Count > 0 && afterN!.NgwDu > before.NgwDu && (grp.Rows.FirstOrDefault(r => r.IsEditing && r.KhPlanDetailId == id) ?? subs.FirstOrDefault()) is { } nRow)
                                warns.Add((nRow, $"PO {po}: sau khi sửa, số đã báo lỗi từ NG ở WTS nhiều hơn NG ở WTS — phần báo dư làm âm {string.Join("; ", badN)}." + OffWarnTail));
                        }
                    }
                    continue;
                }

                if (before == null || basis == null) continue;

                // 2) Trần từng NC / mã CV
                // [KCS-3K12-CHIA 2026-12-02] gom theo khoá dùng chung trần (ShareKey): cặp KCS 3K1 + 3K2 nhập cùng 1 lần lưu cộng chung (trước: gom theo từng mã →
                //   3K1 60 + 3K2 60 trên 100 qua bước này, chỉ bị bước 3 chặn với lời K5 sai lý do). Mã thường: ShareKey = Code như cũ.
                //   Nguồn: CLAUDE rà độc lập gói KCS-3K12-CHIA 02/12 (T1); luật KHÁCH 02/12 qua Hùng (3K1 + 3K2 = hàng KCS nhận vào).
                foreach (var g in subs.GroupBy(s => HandoverLedgerService.WtsCap(basis, pg, KeyOf(s)).ShareKey, StringComparer.OrdinalIgnoreCase))   // [TARO-NC-MA] khoá (mã, NC)
                {
                    var cap = HandoverLedgerService.WtsCap(basis, pg, KeyOf(g.First()));
                    if (cap.Max == null) continue;   // mã chuẩn bị
                    var tot = g.Sum(s => s.QtyDone);
                    var what = grp.IsGc ? $"NC {cap.Code}" : cap.ShareText != "" ? $"mã {cap.ShareText} (chia số lượng)" : $"mã {cap.Code}";   // [KCS-3K12-CHIA]
                    if (cap.Locked || tot > cap.Max.Value)
                    {
                        var msg = cap.Locked
                            ? $"PO {po} · {what}: chưa nhận hàng — chưa nhập số lượng được."   // [GN-TEXT]
                            : $"PO {po} · {what}: nhập {tot:0.##} (OK + NG) vượt Chưa làm {cap.Max.Value:0.##}.";   // [GN-TEXT]
                        msg += $" ({CapDetail(cap)})";
                        foreach (var s in g) s.ErrorMsg = msg;
                        return msg;
                    }
                }

                // 3) Thử lưu xong — ô nào mới âm thì chặn (K5, K8)
                // [VULOI] dòng sửa giữ vụ cũ (NG giảm mà vụ đã đi phiếu → ô vụ âm → chặn); dòng mới = vụ mới (Id âm)
                var extra = subs.Select(s => new InWts(-1, DateTime.Now, pg, grp.IsGc ? grp.NC : null, grp.IsGc ? null : CodeOf(s), s.QtyOk, s.QtyNg, null,
                                                       SimCase(s) /* [N21-NGW] */,
                                                       StepNC: pg == "TARO" ? s.StepNC : null, NgwAt: NgwAt(s), CuNg: CuOf(s))).ToList();   // [TARO-NC-MA] + NC Taro
                var after = await _ledger.GetLedgerForDetailAsync(id, editIds, extra);
                if (after == null) continue;
                var bad = HandoverLedgerService.NewNegatives(before, after);
                if (bad.Any())
                {
                    setPendingWhy((id, editIds.ToList(), extra, false));   // [GN-WHY] tìm gốc rễ sau khi nhả khoá (SaveGroupAsync)
                    return $"PO {po}: lưu xong sẽ làm sai số ở {string.Join("; ", bad)}. Kiểm lại số lượng (nhóm sau / NC sau có thể đã dùng số này — K5).";
                }

                // [K5-VONG-HO-WTS-SUA 2026-11-05] Sửa dòng WTS (huỷ dòng cũ + dòng mới) = huỷ chứng từ nguồn → xét thêm K5 theo thời gian
                //   hàng sửa trả về, như xoá dòng [K5-VONG-HO-WTS]. Rà độc lập 05/11 (Vừa 3): xoá dòng NC1 bị chặn nhưng sửa chính dòng đó
                //   OK 1 → NG 1 (hoặc đổi PO / NC) vẫn lưu → tạo được vòng tròn. Dòng thay mang giờ lưu GỐC nếu cùng khoá với dòng cũ
                //   (cùng PO, người, nhóm, NC / mã — đúng cách HandoverLedgerService.EditOrigins ghép sau khi lưu [WTS-SUA-GIO-GOC]),
                //   khác khoá = dòng mới nhất (như xoá dòng cũ + ghi dòng mới). Lý do cũ không xét (rà độc lập C1: dòng sửa giờ mới → âm giả)
                //   hết nhờ giờ gốc. Chỉ khi có dòng sửa của PO này; lưu dòng mới không đổi.
                //   Nguồn: CLAUDE (rà độc lập 05/11 gói A2–A4); Hùng 05/11 10:28 OK K5 theo thời gian là sửa ruột.
                if (editIds.Any())
                {
                    var loopBeforeIn = await _ledger.GetInputForDetailAsync(id);
                    var loopAfterIn  = loopBeforeIn == null ? null : await _ledger.GetInputForDetailAsync(id);
                    if (loopBeforeIn != null && loopAfterIn != null && loopBeforeIn.ApplyWorkflow
                        && HandoverLedgerService.RepairedReturnTimes(loopBeforeIn).Count > 0)
                    {
                        static string KeyN(string? x) => (x ?? "").Trim().ToUpperInvariant();
                        var oldById = loopBeforeIn.Wts.Where(w => editIds.Contains(w.Id)).ToDictionary(w => w.Id);
                        var timed = new List<InWts>();
                        for (int i = 0; i < subs.Count; i++)
                        {
                            var s = subs[i]; var x = extra[i];
                            var tx = x;   // khác khoá / dòng mới: Saved null = mới nhất
                            if (s.IsEditing && s.WtsLogId is long oid && oldById.TryGetValue(oid, out var ow))
                            {
                                // giá trị dòng mới sẽ ghi (SaveRowAsync): GC → NC = row.NC; nhóm khác → WtsCode = row.NC
                                string? nNc = grp.IsGc ? s.NC : null, nCode = grp.IsGc ? null : s.NC;
                                if (KeyN(ow.ProcessGroup) == KeyN(pg) && KeyN(ow.NC) == KeyN(nNc) && KeyN(ow.WtsCode) == KeyN(nCode)
                                    && KeyN(ow.StepNC) == KeyN(pg == "TARO" ? s.StepNC : null))   // [TARO-NC-MA] đổi NC Taro = khác khoá (như EditOrigins)
                                    // [WTS-SUA-PHAN 2026-11-05] dòng thay = bản mới nhất của chuỗi sửa (At = MaxValue: sau mọi mốc hàng sửa đã về),
                                    //   các bản cũ giữ giờ của chúng → ảnh sổ đúng như sổ nạp lại sau khi lưu (rà độc lập lần 2 / lần 3).
                                    tx = x with { Saved = ow.Saved,
                                                  Vers = (ow.Vers ?? new List<WtsVer> { new(ow.Saved ?? DateTime.MaxValue, ow.Ok, ow.Ng) })
                                                         .Append(new WtsVer(DateTime.MaxValue, x.Ok, x.Ng)).ToList() };
                            }
                            timed.Add(tx);
                        }
                        loopAfterIn.Wts = loopAfterIn.Wts.Where(w => !editIds.Contains(w.Id)).ToList();
                        loopAfterIn.Wts.AddRange(timed);
                        var loopBad = HandoverLedgerService.NewLoopKeys(loopBeforeIn, before, loopAfterIn);
                        if (loopBad.Any())
                        {
                            setPendingWhy((id, editIds.ToList(), timed, true));   // [GN-WHY] + xét theo thời gian
                            return $"PO {po}: sửa dòng WTS này sẽ làm sai số ở {string.Join("; ", loopBad.Select(z => $"{z.Text} = {z.Value:0.##}"))}. "
                                 + "Sửa dòng = huỷ dòng cũ: hàng của dòng cũ đã được dùng trước lúc hàng sửa trả về (K5).";
                        }
                    }
                }
            }
            return null;
        }

        private static string HtspSubLabel(string pg) => pg switch { "TARO" => "Taro", "BAVIA" => "Bavia", "WASHING" => "Rửa", "KCS" => "KCS", "PKG" => "Đóng gói", _ => pg };

        // Nhóm giao nhận của ProcessGroup (GC | TARO/BAVIA/WASHING → HTSP | KCS | PKG)
        private static string HandoverLedgerService_GroupOf(string pg) => pg switch
        {
            "GC" => "GC", "TARO" or "BAVIA" or "WASHING" => "HTSP", "KCS" => "KCS", "PKG" => "PKG", _ => ""
        };

        // ── Lưu 1 dòng (nguyên văn SaveRowAsync của trang; cảnh báo chỉ hiển thị để lại trang) ───────
        private async Task SaveRowAsync(WtsSaveGroup grp, WtsSaveRow row, List<int> notify, List<(WtsSaveRow Row, string Msg)> warns)   // [GOI9-OFF-CANHBAO] + warns
        {
            row.ErrorMsg = null;
            // [L7-WTS-CU 2026-11-19] dòng SỬA đi đường quyền cao hơn (đã kiểm ở SaveGroupOnceAsync: quyền + lý do + giữ ngày) được lưu cho ngày cũ; dòng mới vẫn chặn
            if (grp.WorkDate.Date != DateTime.Today && !row.Cu)
            { row.ErrorMsg = "Chỉ được nhập WTS cho ngày hôm nay. Ngày cũ cần quyền cao hơn."; return; }
            // [WTS-NGAY-DONG 2026-11-20] gói nhỏ G25-GHI-NHO R-06: dòng không đi đường quyền cao hơn phải BẮT ĐẦU trong hôm nay (trước chỉ kiểm WorkDate của nhóm —
            //   gọi thẳng service với WorkDate hôm nay + giờ hôm qua thì lọt; trang luôn gửi cùng ngày nên chỉ là chặn cứng ở máy chủ). Nguồn: CLAUDE rà độc lập Gói 25 (R-06).
            if (!row.Cu && row.StartTime.Date != DateTime.Today)
            { row.ErrorMsg = "Chỉ được nhập WTS cho ngày hôm nay. Ngày cũ cần quyền cao hơn."; return; }

            // Validate chung
            if (row.Minutes <= 0)
            { row.ErrorMsg = "T.Kết thúc phải sau T.Bắt đầu"; return; }
            if (string.IsNullOrEmpty(row.NC) && string.IsNullOrEmpty(row.WtsCode))
            { row.ErrorMsg = "Chọn NC (nếu có PO) hoặc Mã WTS khác"; return; }

            // Validate SL > 0 — áp dụng cho TẤT CẢ nhóm (GC, HTSP, KCS, PKG)
            if (row.QtyDone <= 0 && row.KhPlanDetailId.HasValue && !IsQtyOptional(grp, row))   // [FLAT-QTY-ZERO] + [TRIAL-QTY-OPTIONAL]
            { row.ErrorMsg = "SL (OK + NG) phải lớn hơn 0."; return; }
            if (QtyRule.CheckWhole(row.QtyDone, row.QtyOk, row.QtyNg) is string eWholeR)   // [B3-SO-NGUYEN 2026-11-06] chỉ nhận số nguyên (QtyRule)
            { row.ErrorMsg = eWholeR; return; }
            if (QtyRule.CheckNonNegative(row.QtyOk, row.QtyNg) is string eAmR)   // [WTS-AM 2026-11-06] OK / NG không âm (QtyRule)
            { row.ErrorMsg = eAmR; return; }
            if (QtyRule.CheckTimeRange(QtyRule.WtsTimeItems(row.SetupTime_Actual, row.MachiningTime_Actual, row.InspectionTime_Actual, row.PreparationTime_Actual, row.TrialRunTime_Actual, row.ActualTimePerPc)) is string eGioR)   // [WTS-GIO-AM 2026-11-16]
            { row.ErrorMsg = eGioR; return; }

            // [SERIAL-TIME-REQUIRED] GC Hàng loạt: bắt buộc đủ T.Gá / T.GC / T.Ktra | [ACTUAL-REQUIRED-NONGC] Non-GC: bắt buộc T.Thực tế — kiểm tra TRƯỚC khi void bản ghi cũ
            var _missSerialRow = GetMissingSerialTimesMsg(grp, row);
            if (_missSerialRow != null)
            { row.ErrorMsg = _missSerialRow; return; }

            // Nếu đang sửa dòng cũ → void record cũ trước
            // [WTS-SUA-GIO-GOC 2026-11-05] 1 giờ máy chủ chung: VoidedAt dòng cũ = CreatedAt dòng mới → sổ ghép đúng dòng mới với dòng nó thay
            //   (HandoverLedgerService.EditOrigins: ảnh sổ theo thời gian [K5-VONG-SUA] dùng giờ lưu GỐC, không che phần OK có từ trước).
            DateTime? _editAt = null;
            string? _cuReason = null;   // [N21-NGW rà độc lập G-D T4] chữ lý do của dòng RẤT CŨ bị sửa (NG không vụ) — đọc trước khi huỷ dòng cũ
            if (row.IsEditing)
            {
                if (row.WtsLogId is long _oldW && row.QtyNg > 0)
                    _cuReason = await _db.WtsProductionLogs.AsNoTracking()   // (rà lượt 2 M5) cùng điều kiện CuOf lúc thử lưu: dòng cũ cùng PO, có NG, không vụ, có chữ lý do
                        .Where(l => l.WtsLogId == _oldW && l.NgCaseId == null && l.QtyNg > 0 && l.KhPlanDetailId == row.KhPlanDetailId).Select(l => l.NgReason).FirstOrDefaultAsync();
                // [D8-WTS-VOID 2026-10-28] Chỉ huỷ dòng còn hiệu lực; không huỷ được (tab khác đã sửa / xoá dòng này) thì dừng, không ghi dòng mới
                //   (trước: 2 tab cùng sửa 1 dòng → cả 2 bản mới cùng hiệu lực, số nhân đôi).
                if (row.WtsLogId.HasValue)
                {
                    // [WTS-VOID-PO 2026-11-01] chỉ huỷ dòng của CHÍNH người nhập, bắt đầu trong ngày hôm nay (như trang: chỉ hiện dòng của mình,
                    //   chỉ sửa ngày hôm nay) — trước: id trang gửi là huỷ, kể cả dòng người khác / ngày cũ.
                    _editAt = DateTime.Now;   // [WTS-SUA-GIO-GOC]
                    // [L7-WTS-CU 2026-11-19] đường quyền cao hơn (ngày cũ / người khác, đã kiểm quyền + lý do): huỷ theo đúng WtsLogId còn hiệu lực,
                    //   VoidedBy = người sửa, VoidReason "Sửa lại (quyền cao hơn): <lý do>" (sổ ghép dòng sửa theo tiền tố "Sửa lại"). Đường thường giữ y cũ.
                    var _nVoid = row.Cu
                        ? await _db.Database.ExecuteSqlRawAsync(
                            "UPDATE WtsProductionLogs SET IsVoided=1, VoidReason={3}, VoidedBy={0}, VoidedAt={1} WHERE WtsLogId={2} AND IsVoided=0",
                            grp.UserId, _editAt.Value, row.WtsLogId.Value, CuVoidReason(HandoverLedgerService.WtsEditVoidReason, grp.EditReason))
                        : await _db.Database.ExecuteSqlRawAsync(
                            "UPDATE WtsProductionLogs SET IsVoided=1, VoidReason=N'Sửa lại', VoidedBy={0}, VoidedAt={1} WHERE WtsLogId={2} AND IsVoided=0 AND WorkerId={0} AND StartTime>={3} AND StartTime<{4}",
                            grp.UserId, _editAt.Value, row.WtsLogId.Value, DateTime.Today, DateTime.Today.AddDays(1));
                    if (_nVoid != 1)
                    { row.ErrorMsg = "Dòng WTS này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại."; return; }
                    // [WTS-PO-CU-NOTIFY 2026-11-20] Sửa dòng đổi PO A → B: PO A cũng đổi số (dòng cũ vừa huỷ) — báo cả PO A (trước: chỉ PO B →
                    //   màn Giao nhận đang mở của PO A chờ lưới 2 phút, trang WTS không nạp lại trần PO A). Chỉ màn hình, không đổi số.
                    //   Nguồn: CLAUDE rà độc lập Gói 27 / nhỏ 20/11 (G26-27-GHI-NHO L8); HÙNG 20/11 22:51 OK Gói 28.
                    var _oldPoId = await _db.WtsProductionLogs.AsNoTracking().Where(l => l.WtsLogId == row.WtsLogId.Value).Select(l => l.KhPlanDetailId).FirstOrDefaultAsync();
                    if (_oldPoId > 0) notify.Add(_oldPoId);
                }
                if (row.ActivityLogId.HasValue)
                {
                    // [DONG17-GHI-DU 2026-12-14] dòng ghi giờ sửa đã tính cộng dồn (có bộ phận) chỉ sửa / xoá qua form "Việc không ra sản phẩm" (khoá PO + kiểm không âm).
                    //   Nguồn: CLAUDE rà độc lập DONG17 14/12 (mục 7 — chỗ hở máy chủ, trang không đi đường này).
                    if (await _db.WorkerActivityLogs.AsNoTracking().AnyAsync(a => a.ActivityLogId == row.ActivityLogId.Value && a.ProcessGroup != null))
                    { row.ErrorMsg = "Dòng ghi giờ sửa (có PO + vụ + Số lượng) — sửa ở form \"Việc không ra sản phẩm\"."; return; }
                    var _nVoidA = await _db.Database.ExecuteSqlRawAsync(
                        "UPDATE WorkerActivityLogs SET IsVoided=1, VoidReason=N'Sửa lại', VoidedBy={0}, VoidedAt={1} WHERE ActivityLogId={2} AND IsVoided=0 AND WorkerId={0}",   // [WTS-VOID-PO] chỉ dòng của chính người nhập
                        grp.UserId, DateTime.Now, row.ActivityLogId.Value);
                    if (_nVoidA != 1)
                    { row.ErrorMsg = "Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại."; return; }
                }
                row.WtsLogId      = null;
                row.ActivityLogId = null;
                row.IsEditing     = false;
            }

            // ── Loại 1: Có NC → link PO → WtsProductionLog ──────
            if (!string.IsNullOrEmpty(row.NC))
            {
                if (row.KhPlanDetailId == null)
                { row.ErrorMsg = "Chọn PO để link với NC"; return; }

                // (Cảnh báo "Chưa chọn máy", tổng giờ vượt ca, CheckQtyWarning, NC máy loại trừ: chỉ hiển thị — tính ở trang)

                // v0.8b: Không block theo cascade. Chỉ block khi QtyDone > PlanQty.
                if (row.QtyDone <= 0 && !IsQtyOptional(grp, row))   // [FLAT-QTY-ZERO] + [TRIAL-QTY-OPTIONAL]
                { row.ErrorMsg = "SL (OK + NG) phải lớn hơn 0."; return; }

                if (row.QtyNg > 0 && GiuVu(row) && row.NgCategoryId == null)   // [VULOI][DS-LOI] trước: kiểm lý do NG gõ tay · [N21-NGW] chỉ dòng giữ vụ cũ
                { row.ErrorMsg = "Chọn loại lỗi (DS Lỗi) khi có số lượng NG."; return; }

                // [GN-WTS-CAP] Kiểm SL đã làm 1 lần trong SaveGroupAsync → CheckGroupQtyAsync, trước khi void / lưu bất kỳ dòng nào.

                try
                {
                    // Xác định ProcessGroup và NC/WtsCode theo nhóm công nhân
                    string processGroup;
                    string? ncValue;
                    string? wtsCodeValue;
                    if (grp.IsGc)
                    {
                        processGroup  = "GC";
                        ncValue       = row.NC;
                        wtsCodeValue  = null;
                    }
                    else if (grp.IsHtsp)
                    {
                        processGroup = row.HtspSubGroup switch
                        {
                            "Taro"  => "TARO",
                            "Bavia" => "BAVIA",
                            "Rua"   => "WASHING",
                            _       => "TARO"
                        };
                        ncValue      = null;
                        wtsCodeValue = row.NC;  // NC chọn từ WtsItem lưu vào WtsCode
                    }
                    else if (grp.HandoverGroupCode == "KCS")
                    {
                        processGroup  = "KCS";
                        ncValue       = null;
                        wtsCodeValue  = row.NC;
                    }
                    else // PKG
                    {
                        processGroup  = "PKG";
                        ncValue       = null;
                        wtsCodeValue  = row.NC;
                    }
                    // [WTS-MA-TRIM] ghi ĐÚNG CHỮ mã / NC trong quy trình (snapshot) của PO — trang WTS so chữ snapshot thô khi sửa dòng / lấy số chuẩn / máy
                    //   (rà Gói 7 vòng 2: lưu bản đã Trim mà snapshot "NC2 " → sửa dòng mất số chuẩn). Không có trong snapshot → bản đã Trim. Sổ so 2 phía đã Trim.
                    if (grp.IsGc) ncValue = await SnapshotSpellingAsync(row.KhPlanDetailId!.Value, processGroup, ncValue);
                    else wtsCodeValue = await SnapshotSpellingAsync(row.KhPlanDetailId!.Value, processGroup, wtsCodeValue);

                    // [VULOI 2026-10-28] NG → vụ lỗi: dòng mới tạo vụ (nơi phát hiện = nơi gây lỗi = nhóm này);
                    //   sửa dòng (void + dòng mới) thì GIỮ vụ cũ (đổi loại lỗi chỉ khi vụ chưa đi phiếu — đã kiểm ở SaveGroupAsync).
                    string? _ngLabel = null; long? _ngCaseId = null;
                    // [N21-NGW 2026-11-25] Dòng mới / dòng sửa không có vụ: NG KHÔNG sinh vụ, không loại lỗi (NgReason, NgCaseId để trống) → sổ tính
                    //   "NG ở WTS chưa báo lỗi", báo lỗi riêng ở form Giao / xử lý hàng. Chỉ dòng sửa của dòng đã có vụ (trước N21) mới giữ vụ + loại lỗi như cũ.
                    if (row.QtyNg > 0 && GiuVu(row))
                    {
                        var _cat = await NgCaseService.GetCategoryForCaseAsync(_db, row.NgCategoryId, row.NgCaseId);
                        if (_cat == null) { row.ErrorMsg = NgCaseService.MsgPickCategory; return; }
                        _ngLabel = _cat.Label;
                        if (row.NgCaseId != null)
                        {
                            // [GOI9-OFF-CANHBAO 2026-11-08] Workflow OFF: vụ đã đi phiếu vẫn đổi NC phát hiện (NC làm tiếp) + cảnh báo; ON chặn như cũ.
                            //   Cờ Workflow đọc DB (đã giữ khoá PO của dòng từ CheckGroupQtyAsync). Nguồn: HÙNG 08/11 07:54 (GOI8-THAP (a)).
                            // [GOI9-LOAILOI-OFF 2026-11-08] đọc cờ TRƯỚC khi đổi loại lỗi — OFF: đổi loại lỗi vụ đã đi cũng chỉ cảnh báo (Hùng 08/11 11:24).
                            var _wfRow = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == row.KhPlanDetailId!.Value)
                                .Select(d => new { d.PurchaseOrder, On = d.KhPlan != null && d.KhPlan.ApplyWorkflow }).FirstOrDefaultAsync();
                            var _ncWarn = _wfRow?.On == true ? null : new List<string>();
                            var _chg = await NgCaseService.ChangeCaseCategoryAsync(_db, row.NgCaseId.Value, _cat.NgCategoryId, _ncWarn);   // [GOI9-LOAILOI-OFF] + cảnh báo OFF
                            if (_chg != null) { row.ErrorMsg = _chg; return; }
                            var _chgNc = await NgCaseService.ChangeCaseDetectNcAsync(_db, row.NgCaseId.Value, ncValue ?? wtsCodeValue, _ncWarn);   // [WTS-SUA-NC-VU]
                            if (_chgNc != null) { row.ErrorMsg = _chgNc; return; }
                            foreach (var _w in _ncWarn ?? new List<string>()) warns.Add((row, $"PO {_wfRow?.PurchaseOrder ?? row.PO} · {_w}" + OffWarnTail));
                            _ngCaseId = row.NgCaseId;
                        }
                        else
                        {
                            var _ngGrp = processGroup switch { "GC" => "GC", "TARO" or "BAVIA" or "WASHING" => "HTSP", "KCS" => "KCS", _ => "PKG" };
                            var _vu = await NgCaseService.CreateCaseAsync(_db, row.KhPlanDetailId!.Value, _cat, NgOrigin.Wts,
                                _ngGrp, ncValue ?? wtsCodeValue, _ngGrp, grp.UserId);
                            _ngCaseId = _vu.NgCaseId;
                        }
                    }
                    // [N21-NGW rà độc lập G-D T4] sửa dòng RẤT CŨ (trước vụ lỗi 28/10: NG không vụ, có chữ lý do — sổ giữ Tồn hàng lỗi, vụ khoá 0): giữ chữ lý do
                    //   → dòng mới vẫn nghĩa cũ (InWts.CuNg). Trước: Sửa nhanh (Admin) đổi giờ làm là NG chuyển sang "NG ở WTS chưa báo lỗi". Nguồn: CLAUDE (rà độc lập G-D 25/11).
                    else if (row.QtyNg > 0 && !string.IsNullOrWhiteSpace(_cuReason))
                        _ngLabel = _cuReason;

                    await RefreshStdFromSnapshotAsync(grp, row, row.KhPlanDetailId.Value);   // [STD-SNAP] số chuẩn mới nhất trước khi tính IsActualManual + ghi số chuẩn
                    var log = new WtsProductionLog
                    {
                        KhPlanDetailId          = row.KhPlanDetailId.Value,
                        ProcessGroup            = processGroup,
                        NC                      = ncValue,
                        WtsCode                 = wtsCodeValue,
                        HtspSubGroup            = grp.IsHtsp ? row.HtspSubGroup : null,
                        StepNC                  = processGroup == "TARO" && !string.IsNullOrWhiteSpace(row.StepNC) ? row.StepNC.Trim() : null,   // [TARO-NC-MA 2026-11-06] đã kiểm ở CheckGroupQtyAsync
                        WorkerId                = row.Cu && row.OldWorkerId != null ? row.OldWorkerId.Value : grp.UserId,   // [L7-WTS-CU 2026-11-19] sửa dòng người khác: giữ NGƯỜI LÀM gốc (hiệu suất không nhảy sang người sửa)
                        // [FIX-NONGC-MACHINE] Non-GC (HTSP/KCS/PKG) chưa có khái niệm máy → để NULL, cột Máy hiện "—".
                        MachineUsed             = grp.IsGc ? row.MachineUsed : null,
                        QtyDone                 = row.QtyDone,
                        QtyOk                   = row.QtyOk,
                        QtyNg                   = row.QtyNg,
                        NgReason                = row.QtyNg > 0 ? _ngLabel : null,   // [VULOI] tên loại lỗi (DS Lỗi)
                        NgCaseId                = row.QtyNg > 0 ? _ngCaseId : null,  // [VULOI] vụ lỗi (sửa dòng: giữ vụ cũ)
                        StartTime               = row.StartTime,
                        EndTime                 = row.EndTime,
                        Notes                   = row.Notes,
                        ExtraMinutes            = row.ExtraMinutes > 0 ? row.ExtraMinutes : (int?)null,
                        CaId                    = grp.CaId,  // Ca làm việc — dùng cho báo cáo
                        IsOvertime              = row.IsOvertime,  // Tăng ca flag
                        SetupTime_Actual        = row.SetupTime_Actual,
                        MachiningTime_Actual    = row.MachiningTime_Actual,
                        InspectionTime_Actual   = row.InspectionTime_Actual,
                        PreparationTime_Actual  = row.PreparationTime_Actual,
                        TrialRunTime_Actual     = row.TrialRunTime_Actual,
                        // [SERIAL-TIME-REQUIRED] Lưu chế độ Hàng loạt / Chạy thử (chỉ GC; non-GC = NULL)
                        ProductionMode          = grp.IsGc ? row.ProductionMode : null,
                        // [ACTUAL-PC] Non-GC: lưu T.Thực tế/pc + đánh dấu có khác chuẩn không (GC: NULL)
                        ActualTimePerPc         = grp.IsGc ? null : row.ActualTimePerPc,
                        IsActualManual          = grp.IsGc || !row.ActualTimePerPc.HasValue ? null
                                                  : row.ActualTimePerPc != row.StdTimePerPc,
                        CreatedAt               = _editAt ?? DateTime.Now,   // [WTS-SUA-GIO-GOC] dòng sửa: đúng giờ huỷ dòng cũ (vẫn là giờ máy chủ của lần lưu này)
                        IsVoided                = false,
                    };
                    _db.WtsProductionLogs.Add(log);
                    await _db.SaveChangesAsync();
                    row.WtsLogId = log.WtsLogId;
                    row.NgCaseId = log.NgCaseId;   // [VULOI]
                    // [N21-NGW 2026-11-25] nhắc người nhập: NG không tự sinh vụ — báo lỗi riêng ở Giao nhận (chỉ lời nhắc, không chặn)
                    if (row.QtyNg > 0 && log.NgCaseId == null && string.IsNullOrWhiteSpace(log.NgReason))   // (rà lượt 2 M6) dòng rất cũ giữ chữ lý do: không nhắc
                        warns.Add((row, $"NG {row.QtyNg:0.##} chưa báo lỗi — báo lỗi ở trang Giao nhận (Giao / xử lý hàng → Hàng lỗi → NG ở WTS chưa báo lỗi)."));

                    // [ML17-XN][CA-NGHI-HIST] Khoảng nghỉ dòng chạm (giờ nghỉ ca LÚC LƯU + phút làm thông) — cùng giao dịch nhóm
                    if (row.BreakRows is { Count: > 0 } _brk)
                    {
                        _db.WtsBreakWorkLogs.AddRange(WorkMinutes.ToEntities(_brk, log.WtsLogId, null));
                        await _db.SaveChangesAsync();
                    }

                    // Lưu từng dòng phát sinh chi tiết vào WtsExtraItems
                    if (row.ExtraItems.Any())
                    {
                        foreach (var ei in row.ExtraItems.Where(e => e.Minutes > 0))
                        {
                            _db.WtsExtraItems.Add(new WtsExtraItemLog
                            {
                                WtsLogId   = log.WtsLogId,
                                WtsCode    = ei.WtsCode,
                                WtsName    = ei.WtsName,
                                Minutes    = ei.Minutes,
                                Notes      = ei.Notes,
                                CreatedAt  = DateTime.Now,
                            });
                        }
                        await _db.SaveChangesAsync();
                    }

                    // [STD-UPDATE] Đóng băng số chuẩn + trạng thái xác nhận (theo snapshot phiếu KH) cho dòng WTS vừa lưu.
                    // Lỗi ở bước này KHÔNG làm hỏng dòng WTS (đã lưu) — chỉ báo cảnh báo, chạy lại SQL backfill để bù.
                    await SaveWtsLogStdsAsync(grp, log, row);

                    _db.ChangeTracker.Clear(); // clear EF cache để reload mới nhất
                    notify.Add(row.KhPlanDetailId.Value);   // [B2B3-WTS-TRX] đang trong giao dịch nhóm: báo sau khi ghi hẳn (trang nạp lại trần + số đã làm)
                }
                catch (Exception ex) when (!HandoverService.IsDeadlock(ex))   // [RS-D10b] deadlock: đi ra SaveGroupAsync để tự lưu lại cả nhóm
                {
                    row.ErrorMsg = "Lỗi khi lưu: " + UiSafe.Text(ex, null, "lưu WTS");   // [C-11 2026-11-16] trước: SqlException thô (tên bảng) hiện cho công nhân
                    return;
                }
            }
            // [WTS-LOAI2-DEAD 2026-11-03] Bỏ nhánh "Loại 2" (dòng không NC → ghi WorkerActivityLogs từ form nhóm): không tới được —
            //   SaveGroupOnceAsync đầu hàm bắt Gia công phải chọn NC nhóm, mọi dòng phải có PO, non-GC NC = Mã CV (không Mã CV → báo "Chọn NC
            //   hoặc Mã WTS khác" ở trên), nên dòng tới đây luôn có NC. Nhánh cũ ghi
            //   WorkerActivityLogs KHÔNG qua kiểm chồng giờ / PO / ca của "Việc không ra sản phẩm" (SaveActivityAsync [ML16-ACT]) → nếu sau này
            //   có đường lọt tới thì chặn rõ thay vì ghi lặng lẽ. Nguồn: CLAUDE (PHAT-HIEN-0211 mục 5, viết bộ kiểm 02/11).
            else
            {
                row.ErrorMsg = "Dòng chưa có NC / Mã CV — chọn NC (Gia công) hoặc Mã CV; việc không ra sản phẩm nhập bằng nút \"+ Việc không ra sản phẩm\".";
                return;
            }

            row.Saved = true;
        }

        // ── [STD-UPDATE] Ghi WtsProductionLogStds cho 1 dòng WTS vừa lưu (nguyên văn SaveWtsLogStdsAsync của trang) ──
        // Dùng ĐÚNG số + dòng snapshot trang đã tra (GcStd / StdTimePerPc + StdSrc) — cùng GetStdTiming / GetStdTimeForSubRow /
        // GetStdSourceForSubRow như phần hiển thị. Trạng thái xác nhận đọc mới từ KhPlanRouteSnapshotStdConfirms
        // (trước: cache _snapStdConfirmCache của trang, nạp bằng cùng câu đọc KhPlanService.GetSnapshotStdConfirmsAsync).
        // [STD-SNAP 2026-10-30] Gọi TRƯỚC khi dựng dòng WTS (IsActualManual so với số chuẩn mới) và trước SaveWtsLogStdsAsync.
        private async Task RefreshStdFromSnapshotAsync(WtsSaveGroup grp, WtsSaveRow row, int dId)
        {
                // [STD-SNAP 2026-10-30] SỐ chuẩn đọc lại từ đúng dòng snapshot (bảng + id trang đã tra) trong giao dịch lưu — trước: số lấy từ
                //   cache trang (nạp lúc chọn PO). Trang mở từ trước khi "Update TG chuẩn" chạy sẽ lưu số CŨ kèm trạng thái xác nhận MỚI
                //   (đã đọc DB từ [WTS-SVC]) và Update đã chạy xong không ai sửa lại. Không tìm thấy dòng snapshot → GC: để trống ([RS-E6-Q] 02/11, trước: giữ số trang).
                if (grp.IsGc && row.GcStd is { } gs0 && !string.IsNullOrEmpty(gs0.SrcTable) && gs0.SrcRowId.HasValue)
                {
                    var sid = gs0.SrcRowId.Value;
                    // [RS-E6-Q 2026-11-02] Hùng duyệt (02/11 13:16): máy chủ tự kiểm dòng chuẩn trang gửi ĐÚNG NC của nhóm + ĐÚNG máy đang chọn —
                    //   dòng NC chính: máy = máy đăng ký, hoặc NC không đăng ký máy VÀ không có dòng máy đồng dạng; dòng đồng dạng: SoMay chứa máy.
                    //   Sai (vd trang cũ còn mượn số NC chính cho máy không có trong quy trình PO) → KHÔNG ghi số chuẩn (GcStd = null, hiệu suất
                    //   dòng đó không tính chuẩn) thay vì ghi số của máy khác như số thật.
                    string mUse = (grp.MachineUsed ?? "").Trim(), ncUse = (grp.NC ?? "").Trim();
                    if (gs0.SrcTable == StdTrack.Table.Machining)
                    {
                        var m = await _db.KhPlanRouteSnapshotMachining.AsNoTracking().Where(x => x.SnapshotId == sid && x.KhPlanDetailId == dId)
                            .Select(x => new { x.NC, x.MachineRegistered, x.SetupTime, x.MachiningTime, x.InspectionTime, x.PreparationTime, x.TrialRunTime }).FirstOrDefaultAsync();
                        if (m != null)
                        {
                            var hasSub = await _db.KhPlanRouteSnapshotMachiningTimings.AsNoTracking().AnyAsync(x => x.MachiningSnapshotId == sid && x.KhPlanDetailId == dId);
                            var reg = (m.MachineRegistered ?? "").Trim();
                            bool okRow = string.Equals((m.NC ?? "").Trim(), ncUse, StringComparison.OrdinalIgnoreCase)
                                && (string.Equals(reg, mUse, StringComparison.OrdinalIgnoreCase) || (reg.Length == 0 && !hasSub));
                            row.GcStd = okRow ? new WtsSaveStd { SetupTime = m.SetupTime, MachiningTime = m.MachiningTime, InspectionTime = m.InspectionTime, PreparationTime = m.PreparationTime, TrialRunTime = m.TrialRunTime, SrcTable = gs0.SrcTable, SrcRowId = gs0.SrcRowId } : null;
                        }
                        else row.GcStd = null;   // [RS-E6-Q] rà độc lập V1: dòng snapshot trang tra đã bị Làm mới / thuộc PO khác → không ghi số cũ như số thật
                    }
                    else if (gs0.SrcTable == StdTrack.Table.MachiningTiming)
                    {
                        var t = await _db.KhPlanRouteSnapshotMachiningTimings.AsNoTracking().Where(x => x.TimingSnapshotId == sid && x.KhPlanDetailId == dId)
                            .Select(x => new { x.MachiningSnapshotId, x.SoMay, x.SetupTime, x.MachiningTime, x.InspectionTime, x.PreparationTime, x.TrialRunTime }).FirstOrDefaultAsync();
                        if (t != null)
                        {
                            var pNc = await _db.KhPlanRouteSnapshotMachining.AsNoTracking().Where(x => x.SnapshotId == t.MachiningSnapshotId && x.KhPlanDetailId == dId)
                                .Select(x => x.NC).FirstOrDefaultAsync();
                            bool okRow = string.Equals((pNc ?? "").Trim(), ncUse, StringComparison.OrdinalIgnoreCase)
                                && (t.SoMay ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Any(x => string.Equals(x, mUse, StringComparison.OrdinalIgnoreCase));
                            row.GcStd = okRow ? new WtsSaveStd { SetupTime = t.SetupTime, MachiningTime = t.MachiningTime, InspectionTime = t.InspectionTime, PreparationTime = t.PreparationTime, TrialRunTime = t.TrialRunTime, SrcTable = gs0.SrcTable, SrcRowId = gs0.SrcRowId } : null;
                        }
                        else row.GcStd = null;   // [RS-E6-Q] V1
                    }
                }
                // [TARO-NC-MA 2026-11-06] Taro mã dùng ở nhiều NC: máy chủ tự lấy dòng chuẩn ĐÚNG (mã, NC) của PO (trước: trang lấy dòng đầu
                //   cùng mã → làm NC 5 vẫn ghi chuẩn NC 3). Không thấy dòng → không ghi số chuẩn (như RS-E6-Q của Gia công).
                else if (!grp.IsGc && grp.IsHtsp && row.HtspSubGroup == "Taro" && !string.IsNullOrWhiteSpace(row.StepNC))
                {
                    var code = (row.NC ?? "").Trim(); var nc = row.StepNC.Trim();
                    var x = (await _db.KhPlanRouteSnapshotTaro.AsNoTracking().Where(r => r.KhPlanDetailId == dId && !r.IsBackup).ToListAsync())
                        .Where(r => string.Equals((string.IsNullOrWhiteSpace(r.WtsTaskCode) ? r.NC : r.WtsTaskCode)?.Trim(), code, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals((r.NC ?? "").Trim(), nc, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(r => r.StepOrder).FirstOrDefault();
                    row.StdTimePerPc = x?.StandardTime;
                    row.StdSrcTable  = x == null ? null : StdTrack.Table.Taro;
                    row.StdSrcRowId  = x?.SnapshotId;
                }
                else if (!grp.IsGc && !string.IsNullOrEmpty(row.StdSrcTable) && row.StdSrcRowId.HasValue)
                {
                    var sid = row.StdSrcRowId.Value;
                    decimal? v = null; bool found = false;
                    switch (row.StdSrcTable)
                    {
                        case StdTrack.Table.Taro:       { var x = await _db.KhPlanRouteSnapshotTaro.AsNoTracking().FirstOrDefaultAsync(r => r.SnapshotId == sid && r.KhPlanDetailId == dId);       if (x != null) { v = x.StandardTime; found = true; } break; }
                        case StdTrack.Table.Bavia:      { var x = await _db.KhPlanRouteSnapshotBavia.AsNoTracking().FirstOrDefaultAsync(r => r.SnapshotId == sid && r.KhPlanDetailId == dId);      if (x != null) { v = x.StandardTime; found = true; } break; }
                        case StdTrack.Table.Washing:    { var x = await _db.KhPlanRouteSnapshotWashing.AsNoTracking().FirstOrDefaultAsync(r => r.SnapshotId == sid && r.KhPlanDetailId == dId);    if (x != null) { v = x.StandardTime; found = true; } break; }
                        case StdTrack.Table.Inspection: { var x = await _db.KhPlanRouteSnapshotInspection.AsNoTracking().FirstOrDefaultAsync(r => r.SnapshotId == sid && r.KhPlanDetailId == dId); if (x != null) { v = x.StandardTime; found = true; } break; }
                        case StdTrack.Table.Packaging:  { var x = await _db.KhPlanRouteSnapshotPackaging.AsNoTracking().FirstOrDefaultAsync(r => r.SnapshotId == sid && r.KhPlanDetailId == dId);  if (x != null) { v = x.StandardTime; found = true; } break; }
                    }
                    if (found) row.StdTimePerPc = v;
                }

        }

        private async Task SaveWtsLogStdsAsync(WtsSaveGroup grp, WtsProductionLog log, WtsSaveRow row)
        {
            try
            {
                var detailId = log.KhPlanDetailId;
                var confirms = (await _db.KhPlanRouteSnapshotStdConfirms
                        .Where(x => x.KhPlanDetailId == detailId).AsNoTracking().ToListAsync())
                    .ToDictionary(x => (x.SnapshotTable, x.SnapshotRowId, x.FieldName));

                KhPlanRouteSnapshotStdConfirm? GetSnapConfirm(string? table, long? rowId, string field)
                {
                    if (string.IsNullOrEmpty(table) || !rowId.HasValue) return null;
                    return confirms.TryGetValue((table, rowId.Value, field), out var c) ? c : null;
                }

                var now  = DateTime.Now;
                var list = new List<WtsProductionLogStd>();

                WtsProductionLogStd Make(string field, decimal? value, string? table, long? rowId, string? note)
                {
                    var cf = GetSnapConfirm(table, rowId, field);
                    var ok = cf?.IsConfirmed == true;
                    return new WtsProductionLogStd
                    {
                        WtsLogId        = log.WtsLogId,
                        KhPlanDetailId  = detailId,
                        FieldName       = field,
                        StdValue        = value,
                        IsConfirmed     = ok,
                        ConfirmedBy     = ok ? cf!.ConfirmedBy     : null,
                        ConfirmedByName = ok ? cf!.ConfirmedByName : null,
                        ConfirmedAt     = ok ? cf!.ConfirmedAt     : null,
                        SnapshotTable   = table,
                        SnapshotRowId   = rowId,
                        SyncSource      = StdTrack.Source.Save,
                        SyncedAt        = now,
                        SyncedBy        = grp.UserId,
                        Note            = note,
                    };
                }

                if (grp.IsGc)
                {
                    var std  = row.GcStd;
                    var note = std == null                       ? $"Không tìm thấy chuẩn trong snapshot phiếu KH (NC {grp.NC} · máy {grp.MachineUsed})"   // [RS-E6-Q] ghi rõ máy
                             : string.IsNullOrEmpty(std.SrcTable) ? "Chuẩn lấy từ Part Master live (không có trong snapshot)"
                             : null;
                    list.Add(Make(StdTrack.Field.Setup,       std?.SetupTime,       std?.SrcTable, std?.SrcRowId, note));
                    list.Add(Make(StdTrack.Field.Machining,   std?.MachiningTime,   std?.SrcTable, std?.SrcRowId, note));
                    list.Add(Make(StdTrack.Field.Inspection,  std?.InspectionTime,  std?.SrcTable, std?.SrcRowId, note));
                    list.Add(Make(StdTrack.Field.Preparation, std?.PreparationTime, std?.SrcTable, std?.SrcRowId, note));
                    list.Add(Make(StdTrack.Field.TrialRun,    std?.TrialRunTime,    std?.SrcTable, std?.SrcRowId, note));
                }
                else
                {
                    var hasSrc = !string.IsNullOrEmpty(row.StdSrcTable) && row.StdSrcRowId.HasValue;
                    list.Add(Make(StdTrack.Field.Standard, row.StdTimePerPc, hasSrc ? row.StdSrcTable : null, hasSrc ? row.StdSrcRowId : null,
                        hasSrc ? null : "Không tìm thấy chuẩn trong snapshot phiếu KH"));
                }

                _db.WtsProductionLogStds.AddRange(list);
                await _db.SaveChangesAsync();
            }
            catch (Exception ex) when (!HandoverService.IsDeadlock(ex))   // [RS-D10b] deadlock = SQL đã rollback CẢ giao dịch (dòng WTS cũng mất) → không báo "Đã lưu", ném ra để lưu lại cả nhóm
            {
                _db.ChangeTracker.Clear();
                row.HasWarning = true;
                row.WarningMsg = (row.WarningMsg ?? "") + " Đã lưu WTS nhưng chưa ghi được số chuẩn: "
                               + UiSafe.Text(ex, null, "ghi số chuẩn");   // [C-11 2026-11-16]
            }
        }

        // ════════════════════════════════════════════════════════════════════════════════════════════════
        // [ML16-ACT 2026-10-30] Master list 16 + 11 — "Việc không ra sản phẩm" (Hùng duyệt kế hoạch 30/10, cách B)
        //   1 dòng = Mã CV (WTS tiêu chuẩn, theo cấu hình nhóm của người nhập — không gõ tự do) + Bắt đầu + Kết thúc + Ghi chú,
        //   tuỳ chọn PO + vụ lỗi khi là giờ sửa hàng. Ghi vào bảng có sẵn WorkerActivityLogs (append-only: sửa = huỷ + dòng mới).
        //   KHÔNG mang số lượng, KHÔNG đụng sổ Giao nhận / trần WTS / K5 → không cần khoá PO. Hiệu suất theo cờ Có ích / Vô ích
        //   của mã (WtsReportService đọc sẵn). Xoá dòng: VoidRowAsync (ActivityLogId) có sẵn.
        //   Kiểm ở máy chủ: người nhập đang hoạt động; mã đang dùng + thuộc nhóm WTS người đó được nhập (Admin: mọi mã);
        //   chỉ ngày hôm nay; Kết thúc sau Bắt đầu, trong cùng ngày; không trùng giờ với dòng WTS / việc khác CỦA CHÍNH NGƯỜI ĐÓ;
        //   PO phải có thật; vụ lỗi phải thuộc đúng PO; sửa dòng: dòng cũ phải của người đó, còn hiệu lực, của hôm nay.
        // ════════════════════════════════════════════════════════════════════════════════════════════════
        public sealed class WtsActivityRequest
        {
            /// <summary>Đang sửa dòng nào (null = dòng mới).</summary>
            public long?    ActivityLogId     { get; set; }
            public int      UserId            { get; set; }
            public string?  WtsCode           { get; set; }
            public DateTime StartTime         { get; set; }
            public DateTime EndTime           { get; set; }
            public string?  Notes             { get; set; }
            public int?     RefKhPlanDetailId { get; set; }
            public long?    NgCaseId          { get; set; }
            /// <summary>[ACT-SL-VU 2026-12-12] Số chiếc sửa trong khoảng giờ (chỉ khi có PO + vụ) — null = việc chung.</summary>
            public decimal? Qty               { get; set; }
            // [ML17-XN 2026-11-01] Ca đang chọn trên trang + khoảng nghỉ dòng chạm (phút làm thông). WorkerActivityLogs không có cột ca:
            //   ca + giờ nghỉ lúc lưu chép vào WtsBreakWorkLogs (trước: phút của dòng tính theo ca ĐANG CHỌN mỗi lần mở trang).
            public int?     CaId              { get; set; }
            public List<WorkMinutes.SentBreak> Breaks { get; set; } = new();
            /// <summary>[ACT-SUA-CU 2026-11-20] Lý do khi sửa việc ngày cũ / của người khác (Admin / Sửa WTS_MASTER) — 3–150 ký tự.</summary>
            public string?  EditReason        { get; set; }
        }

        public const int ActivityNotesMax = 500;

        // ════════════════════════════════════════════════════════════════════════════
        // [ACT-SL-VU 2026-12-12] Dòng 17 — "Việc không ra sản phẩm" sửa hàng có PO: bắt buộc mã vụ + Số lượng; danh sách PO / mã vụ chỉ cái
        //   bộ phận mình ĐANG GIỮ hàng lỗi (ô Hàng lỗi + Hàng sửa — 2 ô "Sửa tại bộ phận mình" lấy hàng); Số lượng mỗi lần ≤ số chiếc của vụ
        //   bộ phận đang giữ. Workflow OFF: vượt số đang giữ chỉ cảnh báo, vẫn lưu (như luật khác). Số lượng chỉ để tra cứu — không vào sổ.
        //   Bộ phận của dòng = nhóm WTS của mã CV (WTS tiêu chuẩn → Cấu hình nhóm) ∩ nhóm WTS của người làm (Admin: mọi nhóm của mã);
        //   mã thuộc nhiều nhóm → lấy nhóm giữ nhiều nhất của vụ. Dòng sửa lại giữ nguyên PO + vụ + Số lượng (vd dòng ghi trước bản này,
        //   chỉ sửa giờ / ghi chú) → không kiểm lại (hàng đã rời ô sau khi sửa đạt / giao đi).
        //   CHƯA LÀM (chờ khách Câu hỏi 6): chặn CỘNG DỒN số đã ghi của vụ, "ghi đủ mới giao".
        //   Nguồn: KHÁCH 12/12 (Câu hỏi 2 chọn A "giới hạn SL = SL bộ phận đang giữ", Câu hỏi 3 chọn A "giới hạn số Order và mã vụ bộ phận có hàng
        //   đang giữ"); HÙNG 12/12 14:25 chuyển, 15:07 "trong khi chờ thì code các phần khác".
        // ════════════════════════════════════════════════════════════════════════════
        public const string ActQtyNoPo = "Số lượng chỉ ghi khi sửa hàng có PO + mã vụ — việc chung để trống ô Số lượng.";
        public static string ActNeedCase => $"Có chọn PO thì phải chọn {NgCaseNo.Term} đang sửa (chỉ {NgCaseNo.Term} bộ phận bạn đang giữ) — việc chung thì để trống ô PO.";
        public const string ActNeedQty = "Nhập Số lượng chiếc sửa trong khoảng giờ này.";
        public const string ActQtyPos = "Số lượng phải lớn hơn 0.";

        /// <summary>[ACT-SL-VU] Bộ phận của dòng việc: nhóm của mã CV ∩ nhóm của người làm (Admin, hoặc không giao nhau: mọi nhóm của mã).</summary>
        public static List<string> ActGroups(IEnumerable<string> codeGroups, bool workerAdmin, IEnumerable<string> workerGroups)
        {
            var cg = codeGroups.Where(g => HandoverLedgerService.GroupCodes.Contains(g)).Distinct().ToList();
            if (workerAdmin) return cg;
            var both = cg.Where(workerGroups.Contains).ToList();
            return both.Count > 0 ? both : cg;
        }

        /// <summary>[ACT-SL-VU] Số chiếc của vụ <paramref name="caseId"/> bộ phận đang giữ (ô Hàng lỗi + Hàng sửa); nhiều nhóm → nhóm giữ nhiều nhất.</summary>
        public static (decimal Qty, string Group) ActVuGiu(LedgerRow row, long caseId, IReadOnlyCollection<string> groups)
        {
            (decimal Qty, string Group) best = (0m, groups.FirstOrDefault() ?? "");
            foreach (var g in groups)
            {
                var q = row.CaseHeld(caseId, g, HandoverCell.Loi) + row.CaseHeld(caseId, g, HandoverCell.Sua);
                if (q > best.Qty) best = (q, g);
            }
            return best;
        }

        /// <summary>[DONG17-GHI-DU 2026-12-14] Số lượng ghi giờ tối đa của vụ (trang, chỉ hiển thị): bộ phận còn chỗ nhiều nhất = đang giữ − còn chờ sửa
        ///   (<paramref name="con"/> từ SuaGhiGio.ConChoTheoPoAsync — chỉ vụ áp luật; vụ khác còn chờ = 0). Máy chủ kiểm lại dưới khoá PO.</summary>
        public static decimal ActRoom(LedgerRow row, long caseId, IReadOnlyCollection<string> groups, IReadOnlyDictionary<(long Case, string Group), decimal> con)
        {
            decimal best = 0;
            foreach (var g in groups)
            {
                var held = row.CaseHeld(caseId, g, HandoverCell.Loi) + row.CaseHeld(caseId, g, HandoverCell.Sua);
                var room = held - Math.Max(0, con.GetValueOrDefault((caseId, g)));
                if (room > best) best = room;
            }
            return best;
        }

        /// <summary>[ACT-SL-VU] Các vụ (có mã) bộ phận đang giữ của 1 PO → số đang giữ.</summary>
        public static Dictionary<long, decimal> ActCasesHeld(LedgerRow row, IReadOnlyCollection<string> groups)
            => row.Cases.Keys.Where(id => id > 0).Select(id => (id, q: ActVuGiu(row, id, groups).Qty)).Where(x => x.q > 0).ToDictionary(x => x.id, x => x.q);

        /// <summary>[ACT-SL-VU] Chữ tên bộ phận (1 hoặc nhiều nhóm).</summary>
        public static string ActGroupText(IReadOnlyCollection<string> groups)
            => groups.Count == 0 ? "Bộ phận của bạn" : string.Join(" / ", groups.Select(HandoverLedgerService.GroupLabel));
        // [ACT-SUA-CU 2026-11-20] gói nhỏ G25-GHI-NHO R-03: "Việc không ra sản phẩm" ngày cũ / của người khác sửa được bằng quyền cao hơn như dòng WTS (Gói 25 L7):
        //   Admin / Sửa WTS_MASTER + lý do 3–150; dòng mới GIỮ người làm + ngày; khoá + kiểm trùng giờ theo người làm gốc; VoidReason "Sửa lại (quyền cao hơn): …";
        //   không cần quyền nhóm của mã (B1); ca giờ nghỉ = ca đã lưu ở khoảng nghỉ dòng gốc (R-10). Không số lượng, không đụng sổ.
        //   Nguồn: CLAUDE rà độc lập Gói 25 20/11 (R-03); HÙNG 20/11 18:12 (gói nhỏ ghi nhớ G25).
        public const string ActNoPermEditOther = "Dòng việc không ra sản phẩm này của người khác — chỉ Admin hoặc người có quyền Sửa WTS tiêu chuẩn mới sửa được (kèm lý do).";
        public const string ActNoPermEditOld   = "Dòng việc không ra sản phẩm này của ngày cũ — chỉ Admin hoặc người có quyền Sửa WTS tiêu chuẩn mới sửa được (kèm lý do).";

        // [RS-D10c 2026-10-31] Lưu "Việc không ra sản phẩm" bị chọn làm nạn nhân deadlock (1205, hoặc khoá người nhập −3): SQL đã rollback.
        //   Trước: báo "Lỗi khi lưu: … deadlocked", người dùng bấm lại. Nay: tự lưu lại (giao dịch mới: khoá lại, kiểm trùng giờ lại),
        //   tối đa 3 lần — như SaveGroupAsync [RS-D10b]. req không bị sửa trong lúc lưu nên thử lại an toàn. Lỗi khác giữ y cũ.
        public async Task<WtsSaveResult> SaveActivityAsync(WtsActivityRequest req)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return await SaveActivityOnceAsync(req); }
                catch (Exception ex) when (HandoverService.IsDeadlock(ex))
                {
                    _db.ChangeTracker.Clear();
                    if (attempt >= 3) return new WtsSaveResult { Ok = false, ErrorMsg = HandoverService.DeadlockMsg };
                    await Task.Delay(150 * attempt);
                }
            }
        }

        private async Task<WtsSaveResult> SaveActivityOnceAsync(WtsActivityRequest req)   // [RS-D10c] thân cũ của SaveActivityAsync
        {
            var result = new WtsSaveResult();
            WtsSaveResult Fail(string msg) { result.Ok = false; result.ErrorMsg = msg; return result; }

            var code = (req.WtsCode ?? "").Trim();
            if (code.Length == 0) return Fail("Chưa chọn Mã CV.");
            var today = DateTime.Now.Date;   // giờ máy chủ (CLAUDE-RULES 8.5)
            // [ML17-MIN] giờ tròn phút (form gõ giờ:phút — chỉ chặn số lẻ giây từ nơi khác). Biến cục bộ: req không bị sửa (lưu lại khi deadlock an toàn).
            var reqStart = WorkMinutes.RoundToMinute(req.StartTime);
            var reqEnd   = WorkMinutes.RoundToMinute(req.EndTime);
            // [ACT-SUA-CU] sửa dòng ngày cũ / của người khác: đọc dòng cũ TRƯỚC (không tin trang) → quyền cao hơn + lý do, giữ ngày + người làm
            WorkerActivityLog? _oldA = req.ActivityLogId == null ? null
                : await _db.WorkerActivityLogs.AsNoTracking().FirstOrDefaultAsync(a => a.ActivityLogId == req.ActivityLogId.Value);
            // [G27-L11-CHU 2026-11-20] dòng việc đang sửa đã bị huỷ (tab khác / người khác sửa trước) → báo đúng nghĩa (trước: dòng người khác / ngày cũ
            //   đã huỷ rơi xuống đường thường → "Không tìm thấy dòng cần sửa của bạn"). Nguồn: CLAUDE rà độc lập Gói 27 / nhỏ (G26-27-GHI-NHO L11); HÙNG 20/11 22:51 OK Gói 28.
            if (_oldA != null && _oldA.IsVoided)
            {
                if (IsCu(req.UserId, _oldA.WorkerId, _oldA.StartTime) && !await CanCuAsync(_db, req.UserId))   // rà độc lập Gói 28 L6: không quyền thì báo không quyền trước
                    return Fail(_oldA.WorkerId != req.UserId ? ActNoPermEditOther : ActNoPermEditOld);
                return Fail("Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại.");
            }
            bool cuA = _oldA != null && !_oldA.IsVoided && IsCu(req.UserId, _oldA.WorkerId, _oldA.StartTime);
            int worker = cuA ? _oldA!.WorkerId : req.UserId;
            int? caUse = req.CaId;
            IReadOnlyList<WorkMinutes.SentBreak> sentUse = req.Breaks;
            List<BreakSeg>? segsUse = null;   // [CU-NGHI-LUU] dòng sửa quyền cao hơn: giờ nghỉ đã lưu của dòng gốc
            if (cuA)
            {
                if (!await CanCuAsync(_db, req.UserId)) return Fail(_oldA!.WorkerId != req.UserId ? ActNoPermEditOther : ActNoPermEditOld);
                if (CuReasonError(req.EditReason) is string _rsA) return Fail(_rsA);
                if (reqStart.Date != _oldA!.StartTime.Date)
                    return Fail($"Sửa việc ngày cũ / của người khác: giữ nguyên ngày của dòng ({_oldA.StartTime:dd/MM/yyyy}) — chỉ sửa giờ, mã, ghi chú, PO.");
                // R-10: ca = ca đã lưu ở khoảng nghỉ dòng gốc (dòng không chạm nghỉ thì giữ ca trang gửi)
                var _oldCa = await _db.WtsBreakWorkLogs.AsNoTracking().Where(b => b.ActivityLogId == _oldA.ActivityLogId && b.CaId != null).Select(b => b.CaId).FirstOrDefaultAsync();
                if (_oldCa != null)
                {
                    var _caK = await CuCaAsync(_oldCa);
                    caUse = _caK?.CaId;
                    (var _snt, segsUse) = await CuBreakSegsAsync(_caK, null, _oldA.ActivityLogId, reqStart, reqEnd, req.Breaks);   // [CU-NGHI-LUU]
                    sentUse = _snt;
                }
            }
            var day = cuA ? _oldA!.StartTime.Date : today;
            if (reqStart.Date != day)
                return Fail("Việc không ra sản phẩm chỉ nhập cho ngày hôm nay.");
            if (reqEnd <= reqStart)
                return Fail("T.Kết thúc phải sau T.Bắt đầu.");
            if (reqEnd > day.AddDays(1))
                return Fail(cuA ? "T.Kết thúc phải trong ngày của dòng." : "T.Kết thúc phải trong ngày hôm nay.");
            // [ML17-XN][CA-NGHI-HIST] khoảng nghỉ dòng chạm: máy chủ tự tính từ ca + giờ, so với bộ trang gửi
            var _vb = await VerifyBreaksAsync(caUse, new() { (reqStart, reqEnd, sentUse) }, new() { segsUse });   // [CU-NGHI-LUU]
            if (_vb.Error != null) return Fail(_vb.Error);
            var _actBreaks = _vb.Rows[0];
            var notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
            if (notes != null && notes.Length > ActivityNotesMax)
                return Fail($"Ghi chú dài quá {ActivityNotesMax} ký tự.");
            if (req.NgCaseId != null && req.RefKhPlanDetailId == null)
                return Fail($"Chọn PO trước khi chọn {NgCaseNo.Term}.");

            // Quyền + mã: cùng luật danh sách mã trên trang (WtsTasksForGroup), đọc từ DB
            var wg = await PermCheck.WtsProcessGroupsAsync(_db, req.UserId);
            if (wg == null) return Fail("Tài khoản không hoạt động — đăng nhập lại.");
            var task = (await _db.StandardWtsTasks.AsNoTracking().Where(t => t.IsActive).ToListAsync())
                .FirstOrDefault(t => string.Equals((t.TaskCode ?? "").Trim(), code, StringComparison.OrdinalIgnoreCase));   // so mã không phân biệt hoa thường (như SQL Server)
            if (task == null) return Fail($"Mã CV {code} không có trong WTS tiêu chuẩn hoặc đã ngưng dùng.");
            if (task.TaskCode.Trim().Length > 20) return Fail($"Mã CV {task.TaskCode} dài quá 20 ký tự (cột WtsCode) — nhờ Admin đặt mã ngắn hơn.");
            if (!wg.Value.IsAdmin && !cuA)   // [ACT-SUA-CU] quyền cao hơn không cần quyền nhóm của mã (B1)
            {
                var allowed = wg.Value.Groups.Count > 0 && await _db.WtsCategoryGroupMappings.AsNoTracking()
                    .AnyAsync(m => m.CategoryCode == task.CategoryCode && wg.Value.Groups.Contains(m.ProcessGroup));
                if (!allowed)
                    return Fail($"Mã CV {code} không thuộc nhóm WTS của bạn (WTS tiêu chuẩn → Cấu hình nhóm) — nhờ Admin thêm.");
            }

            // PO + vụ lỗi (tuỳ chọn) — chỉ nhãn tra cứu
            if (req.RefKhPlanDetailId != null
                && !await _db.KhPlanDetails.AsNoTracking().AnyAsync(d => d.KhPlanDetailId == req.RefKhPlanDetailId.Value))
                return Fail("PO đã chọn không còn trong Kế hoạch — chọn lại.");
            if (req.NgCaseId != null
                && !await _db.NgCases.AsNoTracking().AnyAsync(c => c.NgCaseId == req.NgCaseId.Value && c.KhPlanDetailId == req.RefKhPlanDetailId!.Value))
                return Fail($"{NgCaseNo.TermCap} {NgCaseNo.Format(req.NgCaseId.Value)} không thuộc PO đã chọn — chọn lại.");

            // [ACT-SL-VU 2026-12-12] PO → bắt buộc vụ + Số lượng; Số lượng ≤ số chiếc của vụ bộ phận đang giữ (Workflow OFF: chỉ cảnh báo)
            var qty = req.Qty;
            if (qty != null)
            {
                if (QtyRule.CheckWhole(qty.Value) is string _eQw) return Fail(_eQw);
                if (qty.Value <= 0) return Fail(ActQtyPos);
                if (req.RefKhPlanDetailId == null) return Fail(ActQtyNoPo);
            }
            string? actOffWarn = null;
            List<string>? _actGrps = null;   // [DONG17-GHI-DU] bộ phận có thể của dòng — chọn dưới khoá PO
            bool _giuNguyen = _oldA != null && _oldA.RefKhPlanDetailId == req.RefKhPlanDetailId && _oldA.NgCaseId == req.NgCaseId && _oldA.Qty == qty
                && string.Equals((_oldA.WtsCode ?? "").Trim(), task.TaskCode.Trim(), StringComparison.OrdinalIgnoreCase);   // rà độc lập L1: đổi mã CV = có thể đổi bộ phận → kiểm lại
            if (req.RefKhPlanDetailId != null && !_giuNguyen)
            {
                if (req.NgCaseId == null) return Fail(ActNeedCase);
                if (qty == null) return Fail(ActNeedQty);
                var _lr = await _ledger.GetLedgerForDetailAsync(req.RefKhPlanDetailId.Value);
                if (_lr == null) return Fail("PO đã chọn không còn trong Kế hoạch — chọn lại.");
                var _codeGroups = await _db.WtsCategoryGroupMappings.AsNoTracking().Where(m => m.CategoryCode == task.CategoryCode).Select(m => m.ProcessGroup).ToListAsync();
                var _wgW = cuA && worker != req.UserId ? await PermCheck.WtsProcessGroupsAsync(_db, worker) : wg;   // [ACT-SUA-CU] dòng người khác: nhóm của người làm
                var _grps = ActGroups(_codeGroups, _wgW?.IsAdmin ?? false, _wgW?.Groups ?? new HashSet<string>());
                _actGrps = _grps;   // [DONG17-GHI-DU]
                var (_held, _hg) = ActVuGiu(_lr, req.NgCaseId.Value, _grps);
                if (qty.Value > _held)
                {
                    var _no = NgCaseNo.Format(req.NgCaseId.Value);
                    var _msg = _held <= 0
                        ? $"{ActGroupText(_grps)} không giữ chiếc nào của {NgCaseNo.Term} {_no} (ô Hàng lỗi / Hàng sửa) — chỉ ghi giờ sửa cho {NgCaseNo.Term} bộ phận mình đang giữ."
                        : $"{NgCaseNo.TermCap} {_no}: {HandoverLedgerService.GroupLabel(_hg)} đang giữ {_held:0.##} chiếc — Số lượng tối đa {_held:0.##}.";
                    if (_lr.ApplyWorkflow) return Fail(_msg);
                    actOffWarn = $"PO {_lr.PurchaseOrder} · " + _msg + OffWarnTail;
                }
            }

            await using var trx = await _db.Database.BeginTransactionAsync();
            // Khoá theo người nhập: 2 tab cùng lưu không lọt trùng giờ (LockOwner = Transaction, nhả khi Commit / Rollback)
            // [ACT-SUA-CU] sửa dòng người khác: khoá thêm người làm gốc, tăng dần theo id (như SaveGroupOnceAsync)
            foreach (var _wk in new[] { req.UserId, worker }.Distinct().OrderBy(x => x))
            if (!await PoGuard.TryLockInTransactionAsync(_db, "WTS_WORKER_" + _wk, deadlockThrows: true))   // [RS-D10c]
                return Fail(_wk == req.UserId ? "Bạn đang lưu WTS ở tab khác — bấm Lưu lại sau vài giây." : "Người làm dòng này đang lưu WTS — bấm Lưu lại sau vài giây.");

            if (req.ActivityLogId != null && !cuA)
            {
                var old = await _db.WorkerActivityLogs.AsNoTracking().FirstOrDefaultAsync(a => a.ActivityLogId == req.ActivityLogId.Value);
                if (old == null || old.WorkerId != req.UserId)
                    return Fail("Không tìm thấy dòng cần sửa của bạn — tải lại trang.");
                if (old.IsVoided)
                    return Fail("Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại.");
                if (old.WorkDate != DateOnly.FromDateTime(today))
                    return Fail("Chỉ sửa được dòng của ngày hôm nay.");
            }

            // Trùng giờ với dòng WTS / việc khác của chính người này (chạm mép không tính)
            var s0 = reqStart; var e0 = reqEnd;
            var prodHit = await _db.WtsProductionLogs.AsNoTracking()
                .Where(w => w.WorkerId == worker && !w.IsVoided && w.StartTime < e0 && w.EndTime > s0)   // [ACT-SUA-CU] người làm gốc
                .OrderBy(w => w.StartTime)
                .Select(w => new { w.StartTime, w.EndTime, Code = w.NC ?? w.WtsCode, w.KhPlanDetailId })
                .FirstOrDefaultAsync();
            if (prodHit != null)
            {
                var po = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == prodHit.KhPlanDetailId)
                    .Select(d => d.PurchaseOrder).FirstOrDefaultAsync();
                return Fail($"Trùng giờ với dòng WTS {(worker == req.UserId ? "của bạn" : "của người làm")} {prodHit.StartTime:HH:mm}–{prodHit.EndTime:HH:mm} (PO {po} · {prodHit.Code}) — sửa giờ cho khỏi chồng nhau.");
            }
            var actHit = await _db.WorkerActivityLogs.AsNoTracking()
                .Where(a => a.WorkerId == worker && !a.IsVoided && a.StartTime < e0 && a.EndTime > s0   // [ACT-SUA-CU] người làm gốc
                         && (req.ActivityLogId == null || a.ActivityLogId != req.ActivityLogId.Value))
                .OrderBy(a => a.StartTime)
                .Select(a => new { a.StartTime, a.EndTime, a.WtsCode })
                .FirstOrDefaultAsync();
            if (actHit != null)
                return Fail($"Trùng giờ với việc {actHit.WtsCode} {actHit.StartTime:HH:mm}–{actHit.EndTime:HH:mm} đã lưu — sửa giờ cho khỏi chồng nhau.");

            // [DONG17-GHI-DU 2026-12-14] Cộng dồn Số lượng theo (bộ phận, vụ) — dưới khoá PO (Kết quả sửa cùng khoá): xem SuaGhiGio.
            //   Dòng mới: Số lượng + còn chờ sửa ≤ đang giữ (chọn bộ phận còn chỗ nhiều nhất). Dòng cũ bị thay (sửa): còn chờ sửa sau khi sửa không âm.
            //   Workflow OFF: chỉ cảnh báo. Dòng giữ nguyên PO + vụ + Số lượng + mã: giữ bộ phận cũ, không kiểm (dòng trước mốc vẫn không tính).
            string? procGroup = _giuNguyen ? _oldA?.ProcessGroup : null;
            string? _newFail = null;   // lỗi phía dòng mới — báo SAU phần dòng cũ (sửa giảm số: lời "huỷ Kết quả sửa trước" đúng nghĩa hơn)
            {
                var _oldCnt = _oldA != null && _oldA.ProcessGroup != null && _oldA.Qty != null && _oldA.NgCaseId != null && _oldA.RefKhPlanDetailId != null;
                var _newCnt = !_giuNguyen && req.RefKhPlanDetailId != null && req.NgCaseId != null && qty != null && _actGrps != null;
                var _poLock = new List<int>();
                if (_oldCnt) _poLock.Add(_oldA!.RefKhPlanDetailId!.Value);
                if (_newCnt) _poLock.Add(req.RefKhPlanDetailId!.Value);
                foreach (var _pid in _poLock.Distinct().OrderBy(x => x))
                    if (!await PoGuard.TryLockInTransactionAsync(_db, "MES_PO_" + _pid, deadlockThrows: true))
                        return Fail("PO đang có người khác lưu — bấm Lưu lại sau vài giây.");
                if (_newCnt)
                {
                    var _lr2 = await _ledger.GetLedgerForDetailAsync(req.RefKhPlanDetailId!.Value);
                    if (_lr2 == null) return Fail("PO đã chọn không còn trong Kế hoạch — chọn lại.");
                    var _cs = req.NgCaseId!.Value;
                    // bộ phận: còn chỗ (đang giữ − còn chờ sửa) nhiều nhất; hoà → giữ nhiều nhất (như ACT-SL-VU)
                    (string G, decimal Held, decimal Con) _best = ("", -1, 0);
                    // [rà độc lập DONG17 mục 3] sửa dòng cùng vụ: giữ bộ phận cũ nếu mã mới vẫn thuộc bộ phận đó (không "nhảy" giờ sang bộ phận khác)
                    var _cands = _oldA?.ProcessGroup is string _pg0 && _oldA.NgCaseId == _cs && _actGrps!.Contains(_pg0) ? new List<string> { _pg0 } : _actGrps!;
                    foreach (var _g in _cands)
                    {
                        var _h = _lr2.CaseHeld(_cs, _g, HandoverCell.Loi) + _lr2.CaseHeld(_cs, _g, HandoverCell.Sua);
                        var (_, _, _con) = await SuaGhiGio.TinhAsync(_db, _cs, _g, req.ActivityLogId);
                        var _room = _h - Math.Max(0, _con);
                        if (_best.Held < 0 || _room > _best.Held - Math.Max(0, _best.Con) || (_room == _best.Held - Math.Max(0, _best.Con) && _h > _best.Held))
                            _best = (_g, _h, _con);
                    }
                    procGroup = _best.G.Length > 0 ? _best.G : null;
                    if (procGroup != null && procGroup != "KHO" && await SuaGhiGio.ApDungAsync(_db, _cs) && qty!.Value + Math.Max(0, _best.Con) > _best.Held)   // Kho không áp (6.2 A)
                    {
                        var _m = SuaGhiGio.GhiVuotMsg(_cs, procGroup, _best.Held, _best.Con);
                        if (_lr2.ApplyWorkflow) _newFail = _m;
                        else actOffWarn ??= $"PO {_lr2.PurchaseOrder} · " + _m + OffWarnTail;
                    }
                }
                if (_oldCnt && _oldA!.ProcessGroup != "KHO" && await SuaGhiGio.ApDungAsync(_db, _oldA.NgCaseId!.Value))   // Kho không áp (6.2 A — rà độc lập mục 2)
                {
                    var _oc = _oldA.NgCaseId!.Value; var _og = _oldA.ProcessGroup!;
                    var (_g0, _s0, _) = await SuaGhiGio.TinhAsync(_db, _oc, _og, _oldA.ActivityLogId);
                    var _them = req.NgCaseId == _oc && procGroup == _og && qty != null ? qty.Value : 0m;
                    // [rà độc lập DONG17 mục 1] chỉ chặn khi lần sửa làm số XẤU đi: còn chờ sau sửa âm VÀ nhỏ hơn trước (sửa giữ nguyên / tăng không bị chặn oan)
                    if (_g0 + _them < _s0 && _them < _oldA.Qty!.Value)
                    {
                        var _lo = await _ledger.GetLedgerForDetailAsync(_oldA.RefKhPlanDetailId!.Value);
                        var _m = SuaGhiGio.HuyAmMsg(_oc, _og, _s0, _g0 + _them);
                        if (_lo == null || _lo.ApplyWorkflow) return Fail(_m);
                        actOffWarn ??= $"PO {_lo.PurchaseOrder} · " + _m + OffWarnTail;
                    }
                }
                if (_newFail != null) return Fail(_newFail);
            }

            if (req.ActivityLogId != null)
            {
                var n = cuA   // [ACT-SUA-CU] quyền cao hơn: huỷ theo id còn hiệu lực, ghi lý do + người sửa
                    ? await _db.Database.ExecuteSqlRawAsync(
                        "UPDATE WorkerActivityLogs SET IsVoided=1, VoidReason={3}, VoidedBy={0}, VoidedAt={1} WHERE ActivityLogId={2} AND IsVoided=0",
                        req.UserId, DateTime.Now, req.ActivityLogId.Value, CuVoidReason(HandoverLedgerService.WtsEditVoidReason, req.EditReason))
                    : await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE WorkerActivityLogs SET IsVoided=1, VoidReason=N'Sửa lại', VoidedBy={0}, VoidedAt={1} WHERE ActivityLogId={2} AND IsVoided=0 AND WorkerId={0}",
                    req.UserId, DateTime.Now, req.ActivityLogId.Value);
                if (n != 1)
                    return Fail("Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại.");
            }

            var log = new WorkerActivityLog
            {
                WorkerId          = worker,   // [ACT-SUA-CU] sửa dòng người khác: giữ người làm gốc
                WorkDate          = DateOnly.FromDateTime(reqStart),
                StartTime         = reqStart,
                EndTime           = reqEnd,
                WtsCode           = task.TaskCode.Trim(),
                WtsName           = task.TaskName.Length > 250 ? task.TaskName[..250] : task.TaskName,
                Notes             = notes,
                RefKhPlanDetailId = req.RefKhPlanDetailId,
                NgCaseId          = req.NgCaseId,
                Qty               = qty,   // [ACT-SL-VU]
                ProcessGroup      = procGroup,   // [DONG17-GHI-DU] bộ phận chốt lúc lưu (null = việc chung / dòng cũ giữ nguyên)
                CreatedAt         = DateTime.Now,
                IsVoided          = false,
            };
            try
            {
                _db.WorkerActivityLogs.Add(log);
                await _db.SaveChangesAsync();
                if (_actBreaks.Count > 0)   // [ML17-XN][CA-NGHI-HIST] giờ nghỉ lúc lưu + phút làm thông, cùng giao dịch
                {
                    _db.WtsBreakWorkLogs.AddRange(WorkMinutes.ToEntities(_actBreaks, null, log.ActivityLogId));
                    await _db.SaveChangesAsync();
                }
                if (req.ActivityLogId != null)
                {
                    // dòng cũ (Loại 2 bản trước) có mục phát sinh → chép sang dòng mới (dòng cũ đã huỷ, không mất dữ liệu)
                    var oldExtras = await _db.WtsExtraItems.AsNoTracking().Where(e => e.ActivityLogId == req.ActivityLogId.Value).ToListAsync();
                    foreach (var e in oldExtras)
                        _db.WtsExtraItems.Add(new WtsExtraItemLog { ActivityLogId = log.ActivityLogId, WtsCode = e.WtsCode, WtsName = e.WtsName, Minutes = e.Minutes, Notes = e.Notes, CreatedAt = DateTime.Now });
                    if (oldExtras.Count > 0) await _db.SaveChangesAsync();
                }
                await trx.CommitAsync();
            }
            catch (Exception ex) when (!HandoverService.IsDeadlock(ex))   // [RS-D10c] deadlock: đi ra SaveActivityAsync để tự lưu lại
            {
                _db.ChangeTracker.Clear();   // không để dòng lỗi ở lại DbContext dùng chung với trang
                return Fail("Lỗi khi lưu: " + UiSafe.Text(ex, null, "lưu Việc không ra sản phẩm"));   // [C-11 2026-11-16]
            }
            _db.ChangeTracker.Clear();
            result.Ok = true;
            if (actOffWarn != null) result.Warnings.Add(actOffWarn);   // [ACT-SL-VU] Workflow OFF: chỉ cảnh báo, sau Commit
            return result;
        }

        // ── Xoá dòng đã lưu (nguyên văn VoidSavedRow + VoidWtsLogRawAsync của trang) ─────────────────
        // Trả Ok = đã xoá; Ok = false = bị chặn (lời báo ở ErrorMsg). Trang gọi LoadSavedRowsAsync khi Ok.
        // [RS-D10b 2026-10-31] Xoá dòng bị chọn làm nạn nhân deadlock → tự thử lại (giao dịch mới: khoá PO + K5 lại), tối đa 3 lần.
        //   Trước: lỗi ném thẳng lên trang (hỏng phiên). Xoá dòng không đổi gì trên row nên thử lại an toàn.
        public async Task<WtsSaveResult> VoidRowAsync(WtsVoidRequest row)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return await VoidRowOnceAsync(row); }
                catch (Exception ex) when (HandoverService.IsDeadlock(ex))
                {
                    _db.ChangeTracker.Clear();
                    if (attempt >= 3) return new WtsSaveResult { Ok = false, ErrorMsg = HandoverService.DeadlockMsg };
                    await Task.Delay(150 * attempt);
                }
            }
        }

        private async Task<WtsSaveResult> VoidRowOnceAsync(WtsVoidRequest row)   // [RS-D10b] thân cũ của VoidRowAsync
        {
            var result = new WtsSaveResult();
            // [WTS-VOID-PO 2026-11-01] PO của dòng WTS đọc từ DB theo WtsLogId (không tin row.KhPlanDetailId trang gửi).
            //   Trước: khoá + K5 theo PO trang gửi — trang Sửa dòng đưa chính dòng đã lưu vào form, đổi / xoá PO trong form rồi bấm xoá
            //   dòng đó = khoá nhầm PO (sổ PO thật không kiểm K5, có thể âm), PO trống thì rơi xuống nhánh cuối huỷ không khoá, không K5.
            //   Nay: mọi dòng WTS đi 1 đường: đọc dòng → khoá PO của dòng → K5 → UPDATE phải đúng 1 dòng (còn hiệu lực, của chính
            //   người xoá, bắt đầu hôm nay — như trang) → Commit. Không đúng 1 dòng → không đổi gì, báo tải lại trang.
            if (row.WtsLogId.HasValue)
            {
                var wl = await _db.WtsProductionLogs.AsNoTracking().Where(l => l.WtsLogId == row.WtsLogId.Value)
                    .Select(l => new { l.KhPlanDetailId, l.IsVoided, l.WorkerId, l.StartTime, l.ProcessGroup, l.NgCaseId, l.QtyNg }).FirstOrDefaultAsync();   // [GOI9-OFF-CANHBAO] + vụ · [N21-NGW] + NG
                if (wl == null || wl.IsVoided)
                { result.ErrorMsg = "Dòng WTS này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang."; return result; }
                // [L7-WTS-CU 2026-11-19] dòng ngày cũ / của người khác: Admin / Sửa WTS_MASTER (đọc ma trận DB) + lý do ≥ 3 ký tự → xoá được, vẫn K5 + khoá PO bên dưới.
                //   Không có quyền cao hơn → chữ báo y cũ. Đường quyền cao hơn không cần quyền nhập WTS nhóm dòng (B1).
                bool cu = IsCu(row.UserId, wl.WorkerId, wl.StartTime);
                if (cu)
                {
                    var _wgC = await PermCheck.WtsProcessGroupsAsync(_db, row.UserId);
                    if (_wgC == null) { result.ErrorMsg = "Tài khoản không hoạt động — đăng nhập lại."; return result; }
                    if (!await CanCuAsync(_db, row.UserId))
                    {
                        result.ErrorMsg = wl.WorkerId != row.UserId ? "Chỉ xoá được dòng WTS của chính mình." : "Chỉ được xoá WTS của ngày hôm nay. Ngày cũ cần quyền cao hơn.";
                        return result;
                    }
                    if (CuReasonError(row.Reason) is string _rsV) { result.ErrorMsg = _rsV; return result; }
                }
                else
                {
                    // [WTS-QUYEN-MAY-CHU] xoá dòng WTS sản xuất cũng phải còn quyền nhập WTS nhóm của dòng (đọc DB)
                    var _wgV = await PermCheck.WtsProcessGroupsAsync(_db, row.UserId);
                    if (_wgV == null) { result.ErrorMsg = "Tài khoản không hoạt động — đăng nhập lại."; return result; }
                    if (!_wgV.Value.IsAdmin && !_wgV.Value.Groups.Contains(WtsPermKeyOfPg(wl.ProcessGroup)))
                    { result.ErrorMsg = WtsNoPermMsg(WtsPermKeyOfPg(wl.ProcessGroup)); return result; }
                }
                int detId = wl.KhPlanDetailId;   // PO thật của dòng (dòng WTS append-only: PO không đổi)

                // [GN-WTS-CAP][K5] Workflow ON: xoá dòng WTS mà làm ô nào mới âm thì chặn
                // (vd xoá WTS NC1 khi NC2 / nhóm sau đã làm từ số đó). Trước: xoá luôn, không kiểm.
                // [B4-WF-DB 2026-10-28] Luôn khoá PO và đọc cờ Workflow từ DB (sổ).
                // [WTS-SVC] Khoá PO LockOwner = Transaction (PoGuard.LockAsync) + câu UPDATE trong cùng giao dịch.
                bool blocked = false;   // [GN-WHY] bị chặn K5 → tìm gốc rễ sau khi nhả khoá
                string? blockMsg = null;
                string? offWarn = null;   // [GOI9-OFF-CANHBAO] cảnh báo OFF — vào kết quả chỉ sau Commit (rà độc lập Gói 9 Thấp-3)
                await using (var trx = await _db.Database.BeginTransactionAsync())
                {
                    var lockErr = await PoGuard.LockAsync(_db, detId, deadlockThrows: true);   // [RS-D10c] −3 → VoidRowAsync tự thử lại
                    if (lockErr != null)
                    { result.ErrorMsg = lockErr; return result; }   // = "PO đang có người khác lưu WTS / giao nhận. Thử lại sau vài giây." (chữ cũ của trang, nay 1 nguồn ở PoGuard)
                    // [K5-VONG-HO-WTS 2026-11-05] Xoá dòng WTS = huỷ chứng từ nguồn → xét thêm K5 theo thời gian hàng sửa trả về
                    //   (như huỷ lần nhận / phiếu / KCS xác nhận [K5-VONG-SUA]). Lỗi: NC1 OK 1 → NC2 NG 1 → sửa → KCS đạt về NC2;
                    //   xoá WTS NC1 vẫn lưu (số cuối NC2 = 0 − 1 + 1 = 0) dù NC2 đã làm chiếc đó TRƯỚC lúc chiếc sửa về (vòng tròn).
                    //   Chỉ xoá dòng (không phải sửa dòng: huỷ + dòng mới đi đường lưu, không xét thời gian — rà độc lập C1 05/11).
                    //   Nguồn: CLAUDE (hở ghi trong code [K5-VONG-SUA] 05/11); Hùng 05/11 10:28 OK coi K5 theo thời gian là sửa ruột.
                    var beforeIn = await _ledger.GetInputForDetailAsync(detId);
                    var before = beforeIn == null ? null : HandoverLedgerService.Compute(beforeIn);
                    LedgerInput? afterIn = null;
                    LedgerRow? after = null;
                    if (before?.ApplyWorkflow == true)   // Workflow OFF (N7): không kiểm ô âm
                    {
                        afterIn = await _ledger.GetInputForDetailAsync(detId);
                        if (afterIn != null)
                        {
                            afterIn.Wts = afterIn.Wts.Where(w => w.Id != row.WtsLogId.Value).ToList();
                            after = HandoverLedgerService.Compute(afterIn);
                        }
                    }
                    // [GOI9-OFF-CANHBAO 2026-11-08] Workflow OFF: xoá dòng có NG của vụ đã đi phiếu vẫn xoá (N7) — ô của vụ âm thì cảnh báo sau khi xoá.
                    //   Nguồn: HÙNG 08/11 07:54 (GOI8-THAP (a)). ON: K5 bên dưới chặn như cũ.
                    else if (before != null && wl.NgCaseId != null)
                    {
                        var offIn = await _ledger.GetInputForDetailAsync(detId);
                        if (offIn != null)
                        {
                            offIn.Wts = offIn.Wts.Where(w => w.Id != row.WtsLogId.Value).ToList();
                            var badOff = CaseNewNegatives(before, HandoverLedgerService.Compute(offIn), wl.NgCaseId.Value);
                            if (badOff.Count > 0)
                            {
                                var poOff = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == detId).Select(d => d.PurchaseOrder).FirstOrDefaultAsync();
                                offWarn = CaseNegWarn(poOff ?? $"KH#{detId}", wl.NgCaseId.Value, "xoá", badOff) + OffWarnTail.Replace("vẫn lưu", "vẫn xoá");
                            }
                        }
                    }
                    // [N21-NGW rà độc lập G-D lượt 2 M4] Workflow OFF: xoá dòng WTS N21 có NG đã được báo lỗi → phần báo thành dư; ô hàng đã làm xong âm → cảnh báo sau khi xoá
                    //   (chỉ khi tổng phần dư tăng). ON: K5 bên dưới chặn. Nguồn: CLAUDE (rà độc lập G-D 25/11; luật N7 "OFF chỉ cảnh báo").
                    else if (before != null && wl.NgCaseId == null && (wl.QtyNg ?? 0) > 0)
                    {
                        var offIn = await _ledger.GetInputForDetailAsync(detId);
                        if (offIn != null)
                        {
                            offIn.Wts = offIn.Wts.Where(w => w.Id != row.WtsLogId.Value).ToList();
                            var offRow = HandoverLedgerService.Compute(offIn);
                            var badOff = HandoverLedgerService.NewNegatives(before, offRow);
                            if (offRow.NgwDu > before.NgwDu && badOff.Count > 0)
                            {
                                var poOff = await _db.KhPlanDetails.AsNoTracking().Where(d => d.KhPlanDetailId == detId).Select(d => d.PurchaseOrder).FirstOrDefaultAsync();
                                offWarn = $"PO {poOff ?? $"KH#{detId}"}: xoá xong, số đã báo lỗi từ NG ở WTS nhiều hơn NG ở WTS — phần báo dư làm âm {string.Join("; ", badOff)}." + OffWarnTail.Replace("vẫn lưu", "vẫn xoá");
                            }
                        }
                    }
                    if (before != null && after != null && beforeIn != null && afterIn != null)
                    {
                        var bad = HandoverLedgerService.NewNegatives(before, after);
                        bad.AddRange(HandoverLedgerService.NewLoopKeys(beforeIn, before, afterIn).Select(x => $"{x.Text} = {x.Value:0.##}"));   // [K5-VONG-HO-WTS]
                        if (bad.Any())
                        {
                            blockMsg = $"Không xoá được: xoá xong sẽ làm sai số ở {string.Join("; ", bad)}. "
                                     + "Số của dòng này đã được dùng ở NC sau / nhóm sau hoặc đã giao đi — phải xoá / sửa từ cuối dòng ngược lên (K5).";
                            blocked = true;
                        }
                    }
                    if (!blocked)
                    {
                        // [WTS-VOID-PO] dưới khoá PO: đúng 1 dòng còn hiệu lực (tab khác vừa sửa / xoá → 0 dòng → Rollback, báo tải lại)
                        var n = cu
                            ? await _db.Database.ExecuteSqlRawAsync(   // [L7-WTS-CU] quyền cao hơn: huỷ đúng WtsLogId còn hiệu lực (người khác / ngày cũ), ghi lý do + người huỷ
                                "UPDATE WtsProductionLogs SET IsVoided=1, VoidReason={3}, VoidedBy={0}, VoidedAt={1} WHERE WtsLogId={2} AND IsVoided=0",
                                row.UserId, DateTime.Now, row.WtsLogId.Value, CuVoidReason("Xóa dòng", row.Reason))
                            : await _db.Database.ExecuteSqlRawAsync(
                            "UPDATE WtsProductionLogs SET IsVoided=1, VoidReason=N'Xóa dòng', VoidedBy={0}, VoidedAt={1} WHERE WtsLogId={2} AND IsVoided=0 AND WorkerId={0}",   // [D8-WTS-VOID] không ghi đè người huỷ trước
                            row.UserId, DateTime.Now, row.WtsLogId.Value);
                        if (n != 1)
                        { result.ErrorMsg = "Dòng WTS này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang."; return result; }   // Dispose = Rollback
                        await trx.CommitAsync();
                        if (offWarn != null) result.Warnings.Add(offWarn);   // [GOI9-OFF-CANHBAO] đã Commit
                    }
                }   // bị chặn → Dispose = Rollback, khoá PO nhả theo giao dịch
                if (blocked)
                {
                    // [GN-WHY] chỉ đọc + tính thử, khoá PO đã nhả
                    result.ErrorMsg = blockMsg + await HandoverWhy.ExplainAsync(_db, detId,
                        HandoverWhy.OpWts(new List<long> { row.WtsLogId.Value }), new HashSet<string> { "W:" + row.WtsLogId.Value }, loopOp: true);   // [K5-VONG-HO-WTS]
                    return result;
                }
                HandoverChangeNotifier.Notify(detId);   // [GN-LIVE] báo màn Giao nhận đang mở tính lại dòng PO này (huỷ WTS đổi Đã làm/Chưa làm)
                result.Ok = true;
                result.DetailIds.Add(detId);
                return result;
            }

            if (row.ActivityLogId.HasValue)
            {
                // [ML16-ACT 2026-10-30] Xoá dòng "Việc không ra sản phẩm": chỉ dòng của chính người đó, còn hiệu lực (trước: không kiểm,
                //   0 dòng đổi vẫn báo xoá xong). Không số lượng → không khoá PO / K5.
                // [L7-WTS-CU 2026-11-19] đọc dòng trước: ngày cũ / của người khác → Admin / Sửa WTS_MASTER + lý do (như dòng WTS); không quyền → báo đúng nghĩa
                var al = await _db.WorkerActivityLogs.AsNoTracking().Where(a => a.ActivityLogId == row.ActivityLogId.Value)
                    .Select(a => new { a.WorkerId, a.WorkDate, a.IsVoided, a.ProcessGroup, a.Qty, a.NgCaseId, a.RefKhPlanDetailId }).FirstOrDefaultAsync();   // [DONG17-GHI-DU] + bộ phận / vụ / Số lượng
                if (al == null || al.IsVoided)
                { result.ErrorMsg = "Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang."; return result; }
                bool cuA = al.WorkerId != row.UserId || al.WorkDate != DateOnly.FromDateTime(DateTime.Today);
                if (cuA)
                {
                    if (!await CanCuAsync(_db, row.UserId))
                    {
                        result.ErrorMsg = al.WorkerId != row.UserId ? "Chỉ xoá được việc không ra sản phẩm của chính mình." : "Chỉ được xoá việc không ra sản phẩm của ngày hôm nay. Ngày cũ cần quyền cao hơn.";
                        return result;
                    }
                    if (CuReasonError(row.Reason) is string _rsA) { result.ErrorMsg = _rsA; return result; }
                }
                // [DONG17-GHI-DU 2026-12-14] dòng ghi giờ sửa đã tính cộng dồn: huỷ làm còn chờ sửa âm (đã bấm Kết quả sửa nhiều hơn số còn ghi) → chặn
                //   (Workflow OFF: cảnh báo). Khoá PO trong giao dịch (Kết quả sửa cùng khoá). Dòng không tính: như cũ, không khoá.
                string? _offA = null;
                await using var trxA = al.ProcessGroup != null && al.Qty != null && al.NgCaseId != null && al.RefKhPlanDetailId != null
                    ? await _db.Database.BeginTransactionAsync() : null;
                if (trxA != null)
                {
                    if (!await PoGuard.TryLockInTransactionAsync(_db, "MES_PO_" + al.RefKhPlanDetailId!.Value, deadlockThrows: true))
                    { result.ErrorMsg = "PO đang có người khác lưu — bấm Xoá lại sau vài giây."; return result; }
                    if (al.ProcessGroup != "KHO" && await SuaGhiGio.ApDungAsync(_db, al.NgCaseId!.Value))   // Kho không áp (6.2 A — rà độc lập mục 2)
                    {
                        var (_g0, _s0, _) = await SuaGhiGio.TinhAsync(_db, al.NgCaseId.Value, al.ProcessGroup!, row.ActivityLogId.Value);
                        if (_g0 < _s0)
                        {
                            var _lo = await _ledger.GetLedgerForDetailAsync(al.RefKhPlanDetailId.Value);
                            var _m = SuaGhiGio.HuyAmMsg(al.NgCaseId.Value, al.ProcessGroup!, _s0, _g0);
                            if (_lo == null || _lo.ApplyWorkflow) { result.ErrorMsg = _m; return result; }
                            _offA = $"PO {_lo.PurchaseOrder} · " + _m + OffWarnTail;
                        }
                    }
                }
                var nA = cuA
                    ? await _db.Database.ExecuteSqlRawAsync(   // [L7-WTS-CU] quyền cao hơn: đúng dòng còn hiệu lực, ghi lý do + người huỷ
                        "UPDATE WorkerActivityLogs SET IsVoided=1, VoidReason={3}, VoidedBy={0}, VoidedAt={1} WHERE ActivityLogId={2} AND IsVoided=0",
                        row.UserId, DateTime.Now, row.ActivityLogId.Value, CuVoidReason("Xóa dòng", row.Reason))
                    : await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE WorkerActivityLogs SET IsVoided=1, VoidReason=N'Xóa dòng', VoidedBy={0}, VoidedAt={1} WHERE ActivityLogId={2} AND IsVoided=0 AND WorkerId={0} AND WorkDate={3}",   // [WTS-VOID-PO] + chỉ ngày hôm nay (như dòng WTS)
                    row.UserId, DateTime.Now, row.ActivityLogId.Value, DateTime.Today);   // cột date so với DateTime.Today (00:00) — như WorkDate = hôm nay
                if (nA != 1)
                { result.ErrorMsg = "Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang."; return result; }
                if (trxA != null) await trxA.CommitAsync();   // [DONG17-GHI-DU]
                if (_offA != null) result.Warnings.Add(_offA);
                result.Ok = true;
                return result;
            }
            // [WTS-VOID-PO] trước: nhánh cuối huỷ không khoá / không K5 (VoidWtsLogRawAsync) — nay không còn đường nào tới đây có dòng để huỷ
            result.ErrorMsg = "Không có dòng để xoá — tải lại trang.";
            return result;
        }

        // [WTS-VOID-PO 2026-11-01] Đã bỏ VoidWtsLogRawAsync (2 câu UPDATE không khoá, không K5) — huỷ dòng WTS chỉ còn trong VoidRowOnceAsync.
    }
}
