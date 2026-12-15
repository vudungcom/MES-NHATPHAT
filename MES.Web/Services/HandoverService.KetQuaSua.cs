using Microsoft.EntityFrameworkCore;
using MES.Web.Data;
using MES.Web.Data.Entities;

namespace MES.Web.Services
{
    // =====================================================================
    // [GC-SUA-TAI-CHO 2026-11-04] KẾT QUẢ SỬA + KCS XÁC NHẬN HÀNG SỬA
    //   Khách chốt 04/11 14:53: nhóm nào cũng có thể sửa tại chỗ (kể cả Kho) hàng nhóm khác gửi nhờ sửa (ô Hàng sửa)
    //   hoặc hàng lỗi của mình (ô Hàng lỗi); hàng sửa ĐẠT phải có KCS xác nhận rồi mới làm tiếp; KHÔNG ĐẠT theo quy trình
    //   lỗi bình thường (ở lại ô Hàng lỗi của nhóm, cùng vụ). Hùng chốt 04/11 16:11: 2 bảng mới (SQL 08), người KCS xác nhận
    //   phải khác người ghi Kết quả sửa.
    //   [N17-KCS-BO 2026-11-23] Bỏ bước KCS xác nhận cho chứng từ mới (khách 23/11): đạt vào thẳng ô đạt — xem AutoCheckNote.
    //   Trước: nhóm không tự trả cho chính mình được (CheckRoute chặn nhóm giao = nhóm nhận) → phải vòng qua nhóm khác,
    //   hoặc đổi ô lúc nhận (mất vết vụ gốc khi sửa hỏng).
    //   Số: chỉ sổ chung HandoverLedgerService tính (xem Compute "Kết quả sửa"). Mọi lưu / huỷ: khoá PO MES_PO_ + K5 trong
    //   cùng giao dịch, tự thử lại khi deadlock, quyền đọc ma trận DB (không tin trang), giờ máy chủ, chỉ ghi thêm.
    // =====================================================================

    /// <summary>[GC-SUA-TAI-CHO] 1 dòng Kết quả sửa cho Lịch sử phiếu / modal KCS xác nhận.</summary>
    public class HandoverRepairItem
    {
        public long      Id            { get; set; }
        public int       KhPlanDetailId { get; set; }
        public string    GroupCode     { get; set; } = string.Empty;
        public string    SourceCell    { get; set; } = string.Empty;
        public long?     NgCaseId      { get; set; }
        public string    CaseLabel     { get; set; } = string.Empty;
        public decimal   QtyPass       { get; set; }
        public decimal   QtyFail       { get; set; }
        public string?   ToNC          { get; set; }
        public string?   Notes         { get; set; }
        /// <summary>[XXN-KH 2026-12-13] Loại lần bấm (HandoverRepairKind) — null = sửa.</summary>
        public string?   Kind          { get; set; }
        public int       CreatedBy     { get; set; }
        public string    CreatedByName { get; set; } = string.Empty;
        public DateTime  CreatedAt     { get; set; }
        public bool      IsVoided      { get; set; }
        public string?   VoidReason    { get; set; }
        public string    VoidedByName  { get; set; } = string.Empty;
        public DateTime? VoidedAt      { get; set; }
        public List<HandoverRepairCheckItem> Checks { get; set; } = new();
        /// <summary>[N17-KCS-BO 2026-11-23] Kết quả sửa ghi từ 23/11: phần đạt tự tính vào ô đạt lúc ghi (không cần KCS xác nhận) — có dòng tự xác nhận.</summary>
        public bool      AutoOk        => Checks.Any(c => c.Auto);
        /// <summary>Số KCS đã xác nhận (đạt + loại) ở các lần chưa huỷ.</summary>
        public decimal   Checked       => Checks.Where(c => !c.IsVoided).Sum(c => c.QtyOk + c.QtyNg);
        /// <summary>Số đạt còn chờ KCS xác nhận (chứng từ đã huỷ: 0).</summary>
        public decimal   Waiting       => IsVoided ? 0 : QtyPass - Checked;
    }

    /// <summary>[GC-SUA-TAI-CHO] 1 lần KCS xác nhận.</summary>
    public class HandoverRepairCheckItem
    {
        public long      Id            { get; set; }
        public decimal   QtyOk         { get; set; }
        public decimal   QtyNg         { get; set; }
        public string?   Notes         { get; set; }
        public int       CheckedBy     { get; set; }
        public string    CheckedByName { get; set; } = string.Empty;
        public DateTime  CheckedAt     { get; set; }
        public bool      IsVoided      { get; set; }
        public string?   VoidReason    { get; set; }
        public string    VoidedByName  { get; set; } = string.Empty;
        public DateTime? VoidedAt      { get; set; }
        /// <summary>[N17-KCS-BO 2026-11-23] Dòng tự xác nhận lúc ghi Kết quả sửa (không phải KCS bấm) — Lịch sử ẩn dòng này, không có nút huỷ riêng.</summary>
        public bool      Auto          { get; set; }
    }

    public partial class HandoverService
    {
        /// <summary>[GC-SUA-TAI-CHO] Nhóm phải xác nhận hàng sửa đạt.</summary>
        public const string RepairCheckGroup = "KCS";

        // [N17-KCS-BO 2026-11-23] Luật N17 (khách chốt mockup giao nhận 23/11 — TH3 + sheet dòng 14 "bỏ", Hùng 23/11 16:24 OK ghi sổ, 19:05 cho code):
        //   Nguồn: KHÁCH 23/11 (mockup PGi3QtkmwVSZFCXZXWrGiZ TH3, sheet dòng 14); HÙNG 23/11 16:24 + 19:05; Sổ luật N17.
        //   sửa đạt KHÔNG cần KCS xác nhận trên phần mềm, ở mọi bộ phận (cả Kho) — hàng sửa đạt vào thẳng ô đạt, làm tiếp / giao luôn.
        //   Cách làm (không SQL, không đổi công thức sổ): ghi Kết quả sửa có số đạt thì ghi luôn 1 dòng xác nhận trong CÙNG giao dịch
        //   (người = người ghi, giờ = giờ ghi, ghi chú cố định AutoCheckNote) → sổ chung tính y như KCS đã xác nhận đạt; Chờ KCS của chứng từ mới = 0.
        //   Dòng tự xác nhận nhận ra được: KCS bấm thật không thể trùng người ghi (ConfirmRepair chặn từ 04/11) + ghi chú cố định.
        //   Chứng từ cũ (ghi trước bản này, chưa có dòng tự xác nhận) GIỮ NGHĨA CŨ: phần đạt còn chờ thì KCS vẫn xác nhận được (Hùng 23/11 câu B).
        //   Trước: đạt → ô Chờ KCS (tính vào Tồn, chưa WTS / giao được) → người KCS khác người ghi xác nhận.
        /// <summary>[N17-KCS-BO] Tiền tố cố định (chỉ chữ ASCII) của ghi chú dòng tự xác nhận — KHÔNG đổi (dòng đã lưu nhận ra bằng tiền tố này).</summary>
        public const string AutoCheckTag = "[N17]";
        /// <summary>[N17-KCS-BO] Ghi chú ghi vào dòng tự xác nhận (phần sau tiền tố chỉ để đọc — đổi chữ phần này không làm hỏng dòng cũ).</summary>
        public const string AutoCheckNote = AutoCheckTag + " Sửa đạt — không cần KCS xác nhận";
        /// <summary>[N17-KCS-BO] Dòng xác nhận này là dòng tự xác nhận lúc ghi Kết quả sửa (không phải KCS bấm): người xác nhận = người ghi (KCS bấm thật
        ///   không thể trùng — ConfirmRepair chặn từ 04/11) + ghi chú bắt đầu bằng AutoCheckTag. [rà độc lập G-C Thấp 5: so tiền tố, không so nguyên câu tiếng Việt]</summary>
        public static bool IsAutoCheck(int checkedBy, int createdBy, string? notes) => checkedBy == createdBy && notes != null && notes.StartsWith(AutoCheckTag, StringComparison.Ordinal);
        /// <summary>[N17-KCS-BO] CHỈ bộ kiểm đặt false để dựng chứng từ kiểu cũ (ghi trước bản N17: đạt chờ KCS xác nhận). Phần mềm luôn true.
        ///   public vì tools\SqlDongThoi tham chiếu MES.Web như thư viện ngoài (không dùng được internal).</summary>
        public static bool TuXacNhanSuaDat = true;

        /// <summary>[GC-SUA-TAI-CHO] Huỷ Kết quả sửa: người ghi, hoặc người có quyền Sửa nhóm sửa.</summary>
        public static bool CanVoidRepair(int createdBy, string groupCode, int userId, IReadOnlyCollection<string> editGroups)
            => createdBy == userId || editGroups.Contains(groupCode);

        /// <summary>[GC-SUA-TAI-CHO] Huỷ lần KCS xác nhận: người xác nhận, hoặc người có quyền Sửa nhóm KCS.</summary>
        public static bool CanVoidRepairCheck(int checkedBy, int userId, IReadOnlyCollection<string> editGroups)
            => checkedBy == userId || editGroups.Contains(RepairCheckGroup);

        /// <summary>[DONG17-GHI-DU 2026-12-14] Form "Giao / xử lý hàng": (vụ, bộ phận) → (áp luật, đã ghi giờ sửa, còn được bấm Kết quả sửa) — chỉ hiển thị.</summary>
        public Task<Dictionary<(long Case, string Group), (bool ApDung, decimal DaGhi, decimal ConCho)>> SuaGhiGioTheoPoAsync(int khPlanDetailId)
            => SuaGhiGio.TheoPoAsync(_db, khPlanDetailId);
        /// <summary>[DONG17-GHI-DU] Có mốc áp luật (form báo sớm lỗi mới phát hiện).</summary>
        public Task<bool> SuaGhiGioBatAsync() => SuaGhiGio.BatAsync(_db);

        // ----------------------------------------------------------------
        // Ghi Kết quả sửa
        // ----------------------------------------------------------------
        public Task<(bool Ok, string Error)> CreateRepairResultAsync(
            int khPlanDetailId, string groupCode, string sourceCell, long? ngCaseId,
            decimal qtyPass, decimal qtyFail, string? toNC, string? notes, int userId,
            string? ncReason = null)   // [GN-FORM1][K2] lý do khi làm lại từ NC đứng trước NC của vụ
            => RetryDeadlockAsync(() => CreateRepairResultOnceAsync(khPlanDetailId, groupCode, sourceCell, ngCaseId, qtyPass, qtyFail, toNC, notes, userId, ncReason));

        private async Task<(bool Ok, string Error)> CreateRepairResultOnceAsync(
            int khPlanDetailId, string groupCode, string sourceCell, long? ngCaseId,
            decimal qtyPass, decimal qtyFail, string? toNC, string? notes, int userId,
            string? ncReason = null,
            FormTx? ftx = null,   // [GN-FORM1] chạy trong giao dịch của form "Giao / xử lý hàng" (đã khoá PO; K5 + Commit ở SaveFormAsync)
            string? kind = null)  // [XXN-KH 2026-12-13] null = sửa · HandoverRepairKind.Xxn / XxnCho = mục XXN khách hàng
        {
            toNC = HandoverLedgerService.TrimCode(toNC);   // [WTS-MA-TRIM]
            if (!HandoverLedgerService.GroupCodes.Contains(groupCode)) return (false, "Mã nhóm không hợp lệ.");
            // [XXN-KH 2026-12-13] Mục "Xin xác nhận KH (XXN)" (tách khỏi nút "Sửa tại bộ phận mình"): 1 OK = đi như sửa đạt (Kind XXN) · 3b chỉ XXN sau gia công
            //   = chiếc đi tiếp như hàng mới, vụ "chờ XXN" (Kind XXNCHO). Không có số chưa đạt. "Sửa xong — chờ XXN" (SUACHO) chờ khách tích lại Câu 8.1.
            //   Nguồn: HÙNG 12/12 16:06; KHÁCH 12/12 20:09 Câu hỏi 8 (8.2–8.4 A).
            // [XXN-3A 2026-12-13] + 3a "Sửa xong — chờ XXN" (SUACHO): ô Hàng sửa (a.1) = số "chưa đạt" + phiếu tự trả nơi báo lỗi (HandoverService.GiaoXuLy);
            //   ô Hàng lỗi của mình (a.2) = như 3b. Nguồn: KHÁCH 13/12 14:36; HÙNG 13/12 14:41.
            bool suaA1 = kind == HandoverRepairKind.SuaCho && sourceCell == HandoverCell.Sua;
            if (kind != null)
            {
                if (kind is not (HandoverRepairKind.Xxn or HandoverRepairKind.XxnCho or HandoverRepairKind.SuaCho))
                    return (false, "Loại lần bấm XXN không hợp lệ.");
                if (suaA1)
                {
                    if (qtyPass != 0) return (false, XxnSuaA1Msg);
                }
                else
                {
                    if (qtyFail != 0) return (false, "Xin xác nhận khách hàng: không có số chưa đạt — khách không nhận thì chọn \"2 · NG — trả khách xin phôi\".");
                    if (HandoverRepairKind.IsCho(kind) && (sourceCell != HandoverCell.Loi || !XxnChoGroupOf(kind, groupCode)))   // [XXN-KHO] 3b + Kho
                        return (false, XxnChoGroupMsgOf(kind));
                }
            }
            var deny = await DenyGroupAsync(userId, groupCode, "ghi Kết quả sửa");
            if (deny != null) return (false, deny);
            if (sourceCell is not (HandoverCell.Sua or HandoverCell.Loi))
                return (false, "Chọn hàng sửa lấy từ ô Hàng sửa (nhóm khác gửi nhờ sửa) hay ô Hàng lỗi (hàng lỗi của nhóm).");
            if (qtyPass < 0 || qtyFail < 0) return (false, "Số lượng không được âm.");
            if (QtyRule.CheckWhole(qtyPass, qtyFail) is string eWhole) return (false, eWhole);   // [B3-SO-NGUYEN 2026-11-06] chỉ số nguyên (trước: tối đa 2 số lẻ — cột decimal(10,2), rà độc lập T5)
            if (qtyPass + qtyFail <= 0) return (false, "Nhập số sửa đạt hoặc không đạt.");
            if (sourceCell == HandoverCell.Loi && qtyFail > 0)
                return (false, "Lấy từ ô Hàng lỗi: chiếc sửa không đạt vẫn nằm ở ô Hàng lỗi — chỉ ghi số đạt.");
            toNC = string.IsNullOrWhiteSpace(toNC) ? null : toNC.Trim();
            notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (notes != null && notes.Length > 500) notes = notes[..500];

            using var trx = ftx == null ? await _db.Database.BeginTransactionAsync() : null;
            if (ftx == null)   // [GN-FORM1] form đã mở giao dịch + khoá PO
            {
                var lockErr = await LockPoAsync(khPlanDetailId);
                if (lockErr != null) return (false, lockErr);
            }
            var row = await new HandoverLedgerService(_db).GetLedgerForDetailAsync(khPlanDetailId);
            if (row == null) return (false, "Không tìm thấy PO.");

            // Vụ lấy hàng: thuộc PO này; không chọn vụ = hàng lỗi cũ chưa có mã (chỉ khi còn)
            if (ngCaseId != null)
            {
                if (ngCaseId.Value <= 0 || !row.Cases.ContainsKey(ngCaseId.Value))
                    return (false, $"{NgCaseNo.Format(ngCaseId.Value)} không thuộc PO này.");
            }
            if (row.ApplyWorkflow && groupCode != "GC" && ngCaseId is long lhCs && row.Cases.TryGetValue(lhCs, out var lhC) && lhC.IsLamHo)   // [TARO-LAMHO-NC] vụ hàng làm hộ: chỉ sửa ở Gia công · [LAMHO-OFF] chỉ Workflow ON (OFF: sổ cảnh báo)
                return (false, $"{NgCaseNo.Format(lhCs)} là {lhC.LamHoTen} (chiếc của chuỗi Gia công): sửa ở Gia công — giao trả Gia công, không sửa tại {HandoverLedgerService.GroupLabel(groupCode)}.");
            if (ngCaseId == null && row.CaseHeld(0, groupCode, sourceCell) <= 0)
                return (false, $"Chọn {NgCaseNo.Term} đang giữ ở ô {HandoverCell.Label(sourceCell)} của {HandoverLedgerService.GroupLabel(groupCode)}.");

            // [SUA-XL-GIU][SUA-OK-NC][SUA-KHONG-LUI 2026-11-10] Đích hàng đạt theo vụ (HandoverForm.RepairTarget): nhóm sửa đã làm xong chiếc trước lúc phát hiện
            //   → "@XONG" (KCS xác nhận: nơi phát hiện = Đã làm; nhóm đứng trước nơi phát hiện = Tồn hàng lỗi đã xử lý); Gia công làm hỏng ở NC k → "@OK" (xong NC k).
            //   Workflow ON: không chọn khác đích (không làm lại NC trước); OFF: vẫn cho chọn NC như cũ (K2, lùi + lý do).
            //   Nguồn: KHÁCH 10/11 vòng 1 (hỏi lại 2.2 A, hỏi tiếp 2.1 A); HÙNG 10/11 19:22 OK thiết kế Gói 15.
            // [XXN-KH] 3b chỉ cho chiếc bộ phận mình phát hiện (đi tiếp như hàng mới ở chính bộ phận mình) — vụ bộ phận khác phát hiện: XXN ở nơi phát hiện.
            if (HandoverRepairKind.IsCho(kind) && !suaA1
                && (ngCaseId is not long xc || !row.Cases.TryGetValue(xc, out var xcs) || xcs.DetectGroup != groupCode || xcs.IsLamHo))
                return (false, XxnChoCaseMsg);
            if (suaA1 && XxnSuaA1Why(row, ngCaseId, groupCode) is string a1Why)   // [XXN-3A] a.1: vụ có nơi báo lỗi là bộ phận khác, không phải vụ làm hộ
                return (false, "3a · Sửa xong — chờ XXN: " + a1Why + ".");
            var tgt = qtyPass > 0 ? HandoverForm.RepairTarget(row, ngCaseId ?? 0, groupCode) : null;
            bool markOk = false;
            if (groupCode != "GC" || qtyPass <= 0)
                toNC = qtyPass > 0 && tgt is HandoverLedgerService.RepXong or HandoverLedgerService.RepTot ? tgt : null;   // nhóm khác: chỉ có dấu, không chọn NC · [PH1112D-TU-SUA-MOI] + @TOT
            else if (HandoverLedgerService.IsRepMark(tgt))
            {
                if (toNC == tgt) markOk = true;
                else if (row.ApplyWorkflow && ngCaseId is long kq0 && row.Cases.TryGetValue(kq0, out var kqc) && kqc.DetectGroup == "KHO")   // [TH23-KHO-NHO 2026-12-11] chữ: Kho tự phát hiện, Gia công sửa giúp
                    return (false, "Không làm lại NC: hàng Kho tự phát hiện lỗi, Gia công sửa giúp — sửa đạt giữ chờ trả về Kho (nơi báo lỗi, ô Hàng lỗi đã xử lý), không vào NC của Gia công." + (toNC == null ? "" : " Bỏ chọn NC làm tiếp."));   // [TH23-KHO-NHO rà độc lập 11/12 Thấp 7] chữ theo lựa chọn
                else if (row.ApplyWorkflow)
                    return (false, HandoverForm.SuaKhongLuiMsg(tgt == HandoverLedgerService.RepOk ? "NC của chiếc lỗi (tính là đã xong NC đó)"
                        : tgt == HandoverLedgerService.RepTot ? "Đã làm chưa giao của Gia công (xong NC cuối — bên nhận chưa từng nhận chiếc này)"   // [PH1112D-TU-SUA-MOI]
                        : "Gia công đã làm xong (không làm lại NC)"));
            }
            if (markOk || HandoverLedgerService.IsRepMark(toNC) && groupCode != "GC") { }   // dấu: không kiểm NC
            else if (HandoverLedgerService.IsRepMark(toNC))
                return (false, "Đích hàng sửa đạt không hợp lệ cho vụ này — chọn lại.");   // dấu gửi sai vụ (vd vụ đổi) — rà độc lập
            else if (toNC != null)
            {
                var gcSteps = row.G("GC").Steps;
                if (HandoverLedgerService.IsVao(toNC) || !gcSteps.Any(s => !s.IsExcluded && s.Code == toNC))
                    return (false, HandoverLedgerService.IsVao(toNC)
                        ? $"\"{HandoverLedgerService.VaoLabel}\" không phải NC làm tiếp — chọn \"như hàng mới\" nếu hàng đạt quay lại từ đầu."
                        : $"NC {toNC} không phải NC nhận hàng của PO này (không có trong quy trình hoặc là máy loại trừ). Chọn lại NC làm tiếp.");
            }
            // [GN-FORM1][K2 2026-11-05] Nguồn: KHÁCH 05/11 15:39 ("sửa xong làm tiếp NC2 chứ không phải NC1 hay NC3"), HÙNG 17:35 duyệt.
            //   NC làm tiếp của hàng đạt = NC của vụ (chiếc đang chờ NC nào thì làm tiếp NC đó); chỉ cho làm lại từ NC ĐỨNG TRƯỚC + lý do
            //   (ghi vào Ghi chú để truy); NC sau bị chặn (bỏ qua NC = mất truy vết công đoạn). Trước: chọn NC nào cũng lưu.
            if (groupCode == "GC" && qtyPass > 0 && !markOk)
            {
                var defNc = HandoverForm.CaseNextNc(row, ngCaseId ?? 0, groupCode);   // [GN-FORM1] vòng 2 C1: nhóm giữ (vụ 0) · [SUA-XL-GIU] dấu chỉ khi Workflow OFF chọn NC khác
                var (ncErr, ncNote) = HandoverForm.CheckNextNc(row, defNc, toNC, ncReason, free: (ngCaseId ?? 0) == 0,
                    allowEarlier: !row.ApplyWorkflow);   // [SUA-KHONG-LUI] ON: không làm lại NC trước
                if (ncErr != null) return (false, ncErr);
                if (ncNote != null)
                {
                    notes = notes == null ? ncNote : ncNote + " | " + notes;
                    if (notes.Length > 500) notes = notes[..500];
                }
            }

            var (max, ex) = HandoverLedgerService.RepairCap(row, groupCode, sourceCell, ngCaseId);
            if (qtyPass + qtyFail > max)
                return (false, $"Ô {HandoverCell.Label(sourceCell)}: tối đa {max:0.##} ({ex.Title}{(string.IsNullOrEmpty(ex.Arithmetic) ? "" : ": " + ex.Arithmetic)}). Không thể ghi {qtyPass + qtyFail:0.##}.");
            // [DONG17-GHI-DU 2026-12-14] "ghi đủ giờ sửa mới giao" (khách 12/12 Câu hỏi 6.1 A / 6.3 A): sửa thường + 3a (SUACHO) — đạt + chưa đạt
            //   ≤ Σ Số lượng bộ phận đã ghi giờ sửa của vụ − Σ Kết quả sửa trước (SuaGhiGio). Kho không chặn (6.2 A); XXN 1 OK / 3b không ghi giờ.
            //   Chỉ vụ tạo từ mốc (6.4: vụ trước giữ như cũ); Workflow OFF không chặn (form không có kênh cảnh báo). Dưới khoá PO (ghi giờ cùng khoá).
            if (row.ApplyWorkflow && groupCode != "KHO" && ngCaseId is long gdCs && SuaGhiGio.KindTinh(kind) && await SuaGhiGio.ApDungAsync(_db, gdCs))
            {
                var (gdGhi, _, gdCon) = await SuaGhiGio.TinhAsync(_db, gdCs, groupCode);
                if (qtyPass + qtyFail > gdCon)
                    return (false, SuaGhiGio.SuaVuotMsg(gdCs, groupCode, gdGhi, gdCon, qtyPass + qtyFail));
            }

            var nowRep = DateTime.Now;   // [N17-KCS-BO] dòng tự xác nhận cùng giờ với Kết quả sửa (sổ cắt theo thời gian thấy cả 2 cùng lúc)
            var repRow = new HandoverRepairResult
            {
                KhPlanDetailId = khPlanDetailId,
                GroupCode      = groupCode,
                SourceCell     = sourceCell,
                NgCaseId       = ngCaseId,
                QtyPass        = qtyPass,
                QtyFail        = qtyFail,
                ToNC           = toNC,
                Notes          = notes,
                Kind           = kind,   // [XXN-KH]
                CreatedBy      = userId,
                CreatedAt      = nowRep,
            };
            _db.HandoverRepairResults.Add(repRow);
            await _db.SaveChangesAsync();
            if (qtyPass > 0 && TuXacNhanSuaDat)
            {   // [N17-KCS-BO 2026-11-23] sửa đạt vào thẳng ô đạt: dòng tự xác nhận trong cùng giao dịch (K5 bên dưới / ở SaveFormAsync xét cả dòng này)
                _db.HandoverRepairChecks.Add(new HandoverRepairCheck
                {
                    HandoverRepairResultId = repRow.HandoverRepairResultId,
                    QtyOk     = qtyPass,
                    QtyNg     = 0,
                    Notes     = AutoCheckNote,
                    CheckedBy = userId,
                    CheckedAt = nowRep,
                });
                await _db.SaveChangesAsync();
            }
            if (ftx != null) return (true, string.Empty);   // [GN-FORM1] K5 + Commit ở SaveFormAsync
            var k8 = await CheckNoNewNegativeAsync(khPlanDetailId, row);   // [GN-K8][K5]
            if (k8 != null) { _db.ChangeTracker.Clear(); return (false, k8); }   // không Commit → rollback
            await trx!.CommitAsync();
            HandoverChangeNotifier.Notify(khPlanDetailId);   // [GN-LIVE]
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        // ----------------------------------------------------------------
        // KCS xác nhận (từng phần được)
        // ----------------------------------------------------------------
        public Task<(bool Ok, string Error)> ConfirmRepairAsync(long repairId, decimal qtyOk, decimal qtyNg, string? notes, int userId)
            => RetryDeadlockAsync(() => ConfirmRepairOnceAsync(repairId, qtyOk, qtyNg, notes, userId));

        private async Task<(bool Ok, string Error)> ConfirmRepairOnceAsync(long repairId, decimal qtyOk, decimal qtyNg, string? notes, int userId)
        {
            if (qtyOk < 0 || qtyNg < 0) return (false, "Số lượng không được âm.");
            if (QtyRule.CheckWhole(qtyOk, qtyNg) is string eWhole) return (false, eWhole);   // [B3-SO-NGUYEN 2026-11-06] chỉ số nguyên (trước: tối đa 2 số lẻ, rà độc lập T5)
            if (qtyOk + qtyNg <= 0) return (false, "Nhập số KCS xác nhận đạt hoặc loại.");
            var head = await _db.HandoverRepairResults.AsNoTracking().Where(x => x.HandoverRepairResultId == repairId && !x.IsVoided)
                .Select(x => new { x.KhPlanDetailId, x.CreatedBy }).FirstOrDefaultAsync();
            if (head == null) return (false, "Kết quả sửa không tồn tại hoặc đã huỷ.");
            var deny = await DenyGroupAsync(userId, RepairCheckGroup, "xác nhận hàng sửa");
            if (deny != null) return (false, deny);
            if (head.CreatedBy == userId)
                return (false, "Người KCS xác nhận phải khác người ghi Kết quả sửa.");
            // [N17-KCS-BO 2026-11-23] Kết quả sửa ghi từ 23/11: phần đạt đã tính vào ô đạt lúc ghi — không còn bước KCS xác nhận
            //   (trước: rơi xuống "Còn chờ KCS xác nhận 0 chiếc"). Chứng từ cũ vẫn xác nhận như trước.
            var autoNotes = await _db.HandoverRepairChecks.AsNoTracking()
                .Where(c => c.HandoverRepairResultId == repairId && !c.IsVoided && c.CheckedBy == head.CreatedBy)
                .Select(c => c.Notes).ToListAsync();
            if (autoNotes.Any(n => n != null && n.StartsWith(AutoCheckTag, StringComparison.Ordinal)))
                return (false, $"Kết quả sửa #{repairId}: sửa đạt không cần KCS xác nhận (luật N17) — hàng đạt đã vào ô đạt lúc ghi.");
            notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (notes != null && notes.Length > 500) notes = notes[..500];

            using var trx = await _db.Database.BeginTransactionAsync();
            var lockErr = await LockPoAsync(head.KhPlanDetailId);
            if (lockErr != null) return (false, lockErr);
            var before = await new HandoverLedgerService(_db).GetLedgerForDetailAsync(head.KhPlanDetailId);
            if (before == null) return (false, "Không tìm thấy PO.");
            // Đọc lại dưới khoá (người khác có thể vừa huỷ / xác nhận)
            var rep = await _db.HandoverRepairResults.AsNoTracking().Where(x => x.HandoverRepairResultId == repairId && !x.IsVoided)
                .Select(x => new { x.QtyPass }).FirstOrDefaultAsync();
            if (rep == null) return (false, "Kết quả sửa không tồn tại hoặc đã huỷ.");
            var done = await _db.HandoverRepairChecks.AsNoTracking().Where(c => c.HandoverRepairResultId == repairId && !c.IsVoided)
                .Select(c => c.QtyOk + c.QtyNg).ToListAsync();
            var waiting = rep.QtyPass - done.Sum();
            if (qtyOk + qtyNg > waiting)
                return (false, $"Còn chờ KCS xác nhận {Math.Max(0, waiting):0.##} chiếc — không thể xác nhận {qtyOk + qtyNg:0.##}.");

            _db.HandoverRepairChecks.Add(new HandoverRepairCheck
            {
                HandoverRepairResultId = repairId,
                QtyOk     = qtyOk,
                QtyNg     = qtyNg,
                Notes     = notes,
                CheckedBy = userId,
                CheckedAt = DateTime.Now,
            });
            await _db.SaveChangesAsync();
            var k8 = await CheckNoNewNegativeAsync(head.KhPlanDetailId, before);   // [GN-K8][K5]
            if (k8 != null) { _db.ChangeTracker.Clear(); return (false, k8); }
            await trx.CommitAsync();
            HandoverChangeNotifier.Notify(head.KhPlanDetailId);
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        // ----------------------------------------------------------------
        // Huỷ Kết quả sửa (chỉ khi không còn lần KCS xác nhận chưa huỷ)
        // ----------------------------------------------------------------
        public Task<(bool Ok, string Error)> VoidRepairResultAsync(long repairId, string voidReason, int userId)
            => RetryDeadlockAsync(() => VoidRepairResultOnceAsync(repairId, voidReason, userId));

        private async Task<(bool Ok, string Error)> VoidRepairResultOnceAsync(long repairId, string voidReason, int userId)
        {
            if (string.IsNullOrWhiteSpace(voidReason) || voidReason.Trim().Length < 3)
                return (false, "Lý do huỷ phải có ít nhất 3 ký tự.");
            var head = await _db.HandoverRepairResults.AsNoTracking().Where(x => x.HandoverRepairResultId == repairId && !x.IsVoided)
                .Select(x => new { x.KhPlanDetailId, x.CreatedBy, x.GroupCode }).FirstOrDefaultAsync();
            if (head == null) return (false, "Kết quả sửa không tồn tại hoặc đã huỷ.");
            var rights = await VoidRightsAsync(userId);
            if (rights == null) return (false, VoidInactiveMsg);
            if (!CanVoidRepair(head.CreatedBy, head.GroupCode, userId, rights))
                return (false, $"Chỉ người đã ghi hoặc nhóm {HandoverLedgerService.GroupLabel(head.GroupCode)} mới huỷ được Kết quả sửa này.");

            using var trx = await _db.Database.BeginTransactionAsync();
            var lockErr = await LockPoAsync(head.KhPlanDetailId);
            if (lockErr != null) return (false, lockErr);
            // [N17-KCS-BO] đọc sổ dạng đầu vào để xét K5 theo thời gian khi chứng từ có dòng tự xác nhận (= huỷ chứng từ nguồn, như huỷ lần KCS xác nhận)
            var beforeIn = await new HandoverLedgerService(_db).GetInputForDetailAsync(head.KhPlanDetailId);
            var before = beforeIn == null ? null : HandoverLedgerService.Compute(beforeIn);
            var rep = await _db.HandoverRepairResults.FirstOrDefaultAsync(x => x.HandoverRepairResultId == repairId && !x.IsVoided);
            if (rep == null) return (false, "Kết quả sửa không tồn tại hoặc đã huỷ.");
            // [XXN-KH 2026-12-13] "chỉ XXN sau gia công" mà KCS đã bấm Kết quả XXN cho chiếc đó: huỷ Kết quả XXN trước (cả Workflow OFF — như trần bù).
            // [XXN-KH rà độc lập T2] tính thử sổ bỏ lần bấm này: chờ XXN âm ở cuối HOẶC theo thứ tự thời gian (KCS đã bấm cho chiếc của lần này, dù sau đó có chiếc 3b khác)
            if (HandoverRepairKind.IsCho(rep.Kind) && rep.SourceCell == HandoverCell.Loi && beforeIn != null && before != null && rep.NgCaseId is long xv && before.Cases.TryGetValue(xv, out var xcs)
                && XxnVoidNeg(beforeIn, repairId, xv))
            {
                _db.ChangeTracker.Clear();
                return (false, $"Không huỷ được Kết quả sửa #{repairId} (XXN KH sau gia công): KCS đã bấm Kết quả XXN cho {xcs.No} ({xcs.XxnOk + xcs.XxnNg:0.##} chiếc), "
                             + $"huỷ lần này thì chờ XXN thiếu (KCS đã bấm cho chiếc của lần này). Huỷ Kết quả XXN của KCS trước (Lịch sử phiếu) rồi thử lại.");
            }
            var liveChecks = await _db.HandoverRepairChecks.Where(c => c.HandoverRepairResultId == repairId && !c.IsVoided).ToListAsync();
            // [N17-KCS-BO 2026-11-23] dòng tự xác nhận huỷ cùng Kết quả sửa; lần KCS bấm thật (chứng từ cũ) vẫn phải huỷ trước như cũ
            var autoChecks = liveChecks.Where(c => IsAutoCheck(c.CheckedBy, rep.CreatedBy, c.Notes)).ToList();
            var nCheck = liveChecks.Count - autoChecks.Count;
            if (nCheck > 0)
                return (false, $"Kết quả sửa #{repairId} đã có {nCheck} lần KCS xác nhận — huỷ các lần xác nhận đó trước (Lịch sử phiếu).");
            var reasonT = voidReason.Trim().Length > 200 ? voidReason.Trim()[..200] : voidReason.Trim();
            var nowV = DateTime.Now;
            rep.IsVoided   = true;
            rep.VoidReason = reasonT;
            rep.VoidedBy   = userId;
            rep.VoidedAt   = nowV;
            foreach (var ac in autoChecks)
            {   // [N17-KCS-BO] cùng giao dịch, chỉ ghi thêm cờ huỷ (không xoá dòng)
                ac.IsVoided   = true;
                ac.VoidReason = reasonT;
                ac.VoidedBy   = userId;
                ac.VoidedAt   = nowV;
            }
            await _db.SaveChangesAsync();
            if (before != null)
            {
                // [K5] vd hàng không đạt đã đem đi / huỷ · [N17-KCS-BO] + có dòng tự xác nhận: hàng đạt đã vào ô đạt → xét thêm theo thời gian ([K5-VONG-SUA])
                var hasAuto = autoChecks.Count > 0;
                var k5 = await CheckNoNewNegativeAsync(head.KhPlanDetailId, before, hasAuto ? beforeIn : null);
                if (k5 != null)
                {
                    _db.ChangeTracker.Clear();
                    await trx.RollbackAsync();
                    await trx.DisposeAsync();   // [WHY-TRAN-DB] trả giao dịch ngay trước khi tìm gốc rễ
                    var whyTxt = await HandoverWhy.ExplainAsync(_db, head.KhPlanDetailId, HandoverWhy.OpVoidRepair(repairId),
                        new HashSet<string> { "K:" + repairId }, new[] { $"Huỷ Kết quả sửa #{repairId}" }, loopOp: hasAuto);
                    return (false, k5 + whyTxt);
                }
            }
            await trx.CommitAsync();
            HandoverChangeNotifier.Notify(head.KhPlanDetailId);
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        // ----------------------------------------------------------------
        // Huỷ 1 lần KCS xác nhận
        // ----------------------------------------------------------------
        public Task<(bool Ok, string Error)> VoidRepairCheckAsync(long checkId, string voidReason, int userId)
            => RetryDeadlockAsync(() => VoidRepairCheckOnceAsync(checkId, voidReason, userId));

        private async Task<(bool Ok, string Error)> VoidRepairCheckOnceAsync(long checkId, string voidReason, int userId)
        {
            if (string.IsNullOrWhiteSpace(voidReason) || voidReason.Trim().Length < 3)
                return (false, "Lý do huỷ phải có ít nhất 3 ký tự.");
            var head = await _db.HandoverRepairChecks.AsNoTracking().Where(c => c.HandoverRepairCheckId == checkId && !c.IsVoided)
                .Select(c => new { c.CheckedBy, c.RepairResult.KhPlanDetailId, c.HandoverRepairResultId, c.Notes, RepBy = c.RepairResult.CreatedBy }).FirstOrDefaultAsync();
            if (head == null) return (false, "Lần KCS xác nhận không tồn tại hoặc đã huỷ.");
            // [N17-KCS-BO 2026-11-23] dòng tự xác nhận không huỷ riêng (huỷ riêng = đưa chứng từ mới về "chờ KCS" — luật cũ đã bỏ)
            if (IsAutoCheck(head.CheckedBy, head.RepBy, head.Notes))
                return (false, $"Kết quả sửa #{head.HandoverRepairResultId}: phần sửa đạt không qua KCS (luật N17) — không huỷ riêng. Ghi nhầm thì huỷ Kết quả sửa #{head.HandoverRepairResultId} ở Lịch sử phiếu.");
            var rights = await VoidRightsAsync(userId);
            if (rights == null) return (false, VoidInactiveMsg);
            if (!CanVoidRepairCheck(head.CheckedBy, userId, rights))
                return (false, "Chỉ người đã xác nhận hoặc nhóm KCS mới huỷ được lần xác nhận này.");

            using var trx = await _db.Database.BeginTransactionAsync();
            var lockErr = await LockPoAsync(head.KhPlanDetailId);
            if (lockErr != null) return (false, lockErr);
            var beforeIn = await new HandoverLedgerService(_db).GetInputForDetailAsync(head.KhPlanDetailId);   // [K5-VONG-SUA] huỷ chứng từ nguồn: xét thêm theo thời gian hàng sửa trả về
            var before = beforeIn == null ? null : HandoverLedgerService.Compute(beforeIn);
            var chk = await _db.HandoverRepairChecks.FirstOrDefaultAsync(c => c.HandoverRepairCheckId == checkId && !c.IsVoided);
            if (chk == null) return (false, "Lần KCS xác nhận không tồn tại hoặc đã huỷ.");
            chk.IsVoided   = true;
            chk.VoidReason = voidReason.Trim().Length > 200 ? voidReason.Trim()[..200] : voidReason.Trim();
            chk.VoidedBy   = userId;
            chk.VoidedAt   = DateTime.Now;
            await _db.SaveChangesAsync();
            if (before != null)
            {
                var k5 = await CheckNoNewNegativeAsync(head.KhPlanDetailId, before, beforeIn);   // [K5] hàng đạt đã nhập WTS / đã giao đi thì không huỷ được
                if (k5 != null)
                {
                    _db.ChangeTracker.Clear();
                    await trx.RollbackAsync();
                    await trx.DisposeAsync();   // [WHY-TRAN-DB]
                    var whyTxt = await HandoverWhy.ExplainAsync(_db, head.KhPlanDetailId, HandoverWhy.OpVoidRepairCheck(checkId),
                        new HashSet<string> { "X:" + checkId }, new[] { $"Huỷ lần KCS xác nhận #{checkId}" }, loopOp: true);
                    return (false, k5 + whyTxt);
                }
            }
            await trx.CommitAsync();
            HandoverChangeNotifier.Notify(head.KhPlanDetailId);
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        // ----------------------------------------------------------------
        // Đọc: Lịch sử / modal KCS
        // ----------------------------------------------------------------
        public async Task<List<HandoverRepairItem>> GetRepairsAsync(int khPlanDetailId)
        {
            var list = await _db.HandoverRepairResults.AsNoTracking()
                .Where(x => x.KhPlanDetailId == khPlanDetailId)
                .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.HandoverRepairResultId)
                .Select(x => new HandoverRepairItem
                {
                    Id = x.HandoverRepairResultId, KhPlanDetailId = x.KhPlanDetailId, GroupCode = x.GroupCode, SourceCell = x.SourceCell,
                    NgCaseId = x.NgCaseId, QtyPass = x.QtyPass, QtyFail = x.QtyFail, ToNC = x.ToNC, Notes = x.Notes,
                    Kind = x.Kind,   // [XXN-KH]
                    CreatedBy = x.CreatedBy,
                    CreatedByName = x.CreatedByUser != null ? (x.CreatedByUser.FullName ?? x.CreatedByUser.Username) : "",
                    CreatedAt = x.CreatedAt, IsVoided = x.IsVoided, VoidReason = x.VoidReason,
                    VoidedByName = x.VoidedByUser != null ? (x.VoidedByUser.FullName ?? x.VoidedByUser.Username) : "",
                    VoidedAt = x.VoidedAt
                })
                .ToListAsync();
            if (list.Count == 0) return list;
            var ids = list.Select(x => x.Id).ToList();
            var checks = await _db.HandoverRepairChecks.AsNoTracking()
                .Where(c => ids.Contains(c.HandoverRepairResultId))
                .OrderBy(c => c.CheckedAt).ThenBy(c => c.HandoverRepairCheckId)
                .Select(c => new
                {
                    c.HandoverRepairResultId,
                    Item = new HandoverRepairCheckItem
                    {
                        Id = c.HandoverRepairCheckId, QtyOk = c.QtyOk, QtyNg = c.QtyNg, Notes = c.Notes, CheckedBy = c.CheckedBy,   // [N17-KCS-BO] Auto tính sau
                        CheckedByName = c.CheckedByUser != null ? (c.CheckedByUser.FullName ?? c.CheckedByUser.Username) : "",
                        CheckedAt = c.CheckedAt, IsVoided = c.IsVoided, VoidReason = c.VoidReason,
                        VoidedByName = c.VoidedByUser != null ? (c.VoidedByUser.FullName ?? c.VoidedByUser.Username) : "",
                        VoidedAt = c.VoidedAt
                    }
                })
                .ToListAsync();
            foreach (var r in list)
            {
                r.Checks = checks.Where(c => c.HandoverRepairResultId == r.Id).Select(c => c.Item).ToList();
                foreach (var c in r.Checks) c.Auto = IsAutoCheck(c.CheckedBy, r.CreatedBy, c.Notes);   // [N17-KCS-BO]
            }
            var caseLbl = await NgCaseService.GetCaseLabelsAsync(_db, list.Select(x => x.NgCaseId));
            foreach (var r in list)
                r.CaseLabel = r.NgCaseId is long v && v > 0
                    ? NgCaseNo.Format(v) + (caseLbl.TryGetValue(v, out var l) ? " · " + l : "")
                    : "Hàng lỗi cũ (chưa có mã vụ)";
            return list;
        }

        // =====================================================================
        // [XXN-KH 2026-12-13] KẾT QUẢ XXN (KCS kết thúc xin xác nhận khách hàng cho chiếc "chờ XXN")
        //   Nguồn: HÙNG 12/12 16:06 (tách mục XXN: 3 lựa chọn, 3 = XXN sau gia công); KHÁCH 12/12 20:09 Câu hỏi 8: 8.3 A (NG cuối công đoạn → hàng lỗi ở KCS
        //   cùng mã vụ → KCS trả khách xin phôi), 8.4 A (chỉ KCS bấm "Kết quả XXN"). Bảng HandoverXxn (SQL 28).
        //   OK = khép mã vụ (chờ XXN → đã xử lý), không đổi số hàng. NG = chiếc thành hàng lỗi ở ô Hàng lỗi của KCS, cùng vụ — lấy từ Chưa kiểm / Đã kiểm xong chưa giao.
        //   Trần: ≤ chờ XXN của vụ (cả Workflow OFF — như trần bù); NG còn ≤ ô KCS chọn (ON; OFF theo luật N7: K5 không chặn). Khoá PO + K5, giờ máy chủ, chỉ ghi thêm.
        // =====================================================================
        /// <summary>[XXN-KH rà độc lập T2] Bỏ Kết quả sửa <paramref name="repairId"/> thì chờ XXN của vụ có âm (cuối hoặc theo thời gian) không — chặn cả Workflow OFF.</summary>
        static bool XxnVoidNeg(LedgerInput beforeIn, long repairId, long vu)
        {
            var sim = beforeIn.ShallowCopy();
            sim.Repairs = beforeIn.Repairs.Where(r => r.Id != repairId).ToList();
            var a = HandoverLedgerService.Compute(sim);
            return a.Cases.TryGetValue(vu, out var c) && Math.Min(c.ChoXxn, c.MinChoXxn) < 0;
        }

        /// <summary>[XXN-KH] Nhóm bấm Kết quả XXN (8.4 A).</summary>
        public const string XxnGroup = "KCS";
        /// <summary>[XXN-3A 2026-12-13] a.1 ô Hàng sửa: chỉ nhập Số lượng sửa xong (không có số đạt — chiếc vẫn là hàng lỗi tới khi KCS XXN).</summary>
        public const string XxnSuaA1Msg = "3a · Sửa xong — chờ XXN: chỉ nhập Số lượng sửa xong (chiếc vẫn là hàng lỗi, chưa tính sửa đạt).";
        /// <summary>[XXN-3A] a.1 (ô Hàng sửa) dùng được với vụ này không: null = được (chiếc tự trả nơi báo lỗi), còn lại = lý do.</summary>
        public static string? XxnSuaA1Why(LedgerRow row, long? caseId, string g)
        {
            if (caseId is not long v || v <= 0 || !row.Cases.TryGetValue(v, out var c)) return "chọn mã vụ (hàng lỗi cũ chưa có mã vụ không XXN được)";
            if (c.IsLamHo) return $"{c.LamHoTen} (chiếc của chuỗi Gia công) — không tự trả nơi báo lỗi; theo luật làm hộ: Gia công sửa tại bộ phận mình hoặc XXN chọn 1 / 2";
            if (string.IsNullOrEmpty(c.DetectGroup) || !HandoverLedgerService.GroupCodes.Contains(c.DetectGroup)) return "vụ chưa ghi nơi báo lỗi";
            if (c.DetectGroup == g) return "nơi báo lỗi là chính bộ phận mình (vụ mình phát hiện: XXN ở ô Hàng lỗi)";
            return null;
        }
        public const string XxnChoGroupMsg = "\"3b · XXN sau gia công — không sửa\" chỉ cho Kho / Gia công / HTSP (chiếc lấy từ ô Hàng lỗi của mình, đi tiếp như hàng mới; KCS XXN ở cuối công đoạn).";
        public const string XxnChoCaseMsg = "\"3b · XXN sau gia công — không sửa\" chỉ cho chiếc bộ phận mình phát hiện lỗi (đi tiếp như hàng mới ở chính bộ phận mình). Chiếc bộ phận khác phát hiện: XXN ở nơi phát hiện (mục 1 / 2) hoặc trả về.";
        /// <summary>[XXN-KH] 3b "XXN sau gia công — không sửa": bộ phận đứng trước KCS (Gia công, HTSP).</summary>
        public static bool XxnChoGroup(string g) => g is "GC" or "HTSP";
        /// <summary>[XXN-KHO 2026-12-14] 3b "XXN sau gia công — không sửa": Kho, Gia công, HTSP (chiếc mình phát hiện, đi tiếp như hàng mới).
        ///   3a lỗi mới (a.2 — sửa xong đi tiếp) vẫn chỉ Gia công / HTSP (<see cref="XxnChoGroup"/>). Nguồn: KHÁCH 14/12 14:33 (ô 3 mockup 13/12 "áp dụng cho cả kho"); HÙNG 14/12 14:36.</summary>
        public static bool XxnSauBGroup(string g) => g is "KHO" or "GC" or "HTSP";
        /// <summary>[XXN-KHO] Nhóm được chọn loại "chờ XXN" theo loại: 3b (XXNCHO) Kho / Gia công / HTSP · 3a ở ô Hàng lỗi (SUACHO a.2) Gia công / HTSP.</summary>
        public static bool XxnChoGroupOf(string? kind, string g) => kind == HandoverRepairKind.XxnCho ? XxnSauBGroup(g) : XxnChoGroup(g);
        public static string XxnChoGroupMsgOf(string? kind) => kind == HandoverRepairKind.XxnCho ? XxnChoGroupMsg : XxnSauAGroupMsg;
        public const string XxnSauAGroupMsg = "\"3a · Sửa xong rồi XXN\" với chiếc mình phát hiện lỗi (sửa xong đi tiếp như hàng mới) chỉ cho Gia công / HTSP; chiếc bộ phận khác gửi sửa (ô Hàng sửa) thì phần mềm tự trả nơi báo lỗi.";

        /// <summary>[XXN-KH] Huỷ Kết quả XXN: người bấm, hoặc người có quyền Sửa nhóm KCS.</summary>
        public static bool CanVoidXxn(int createdBy, int userId, IReadOnlyCollection<string> editGroups)
            => createdBy == userId || editGroups.Contains(XxnGroup);

        /// <summary>[XXN-KH] Trần Kết quả XXN của 1 vụ (cùng hàm trang + máy chủ): ≤ chờ XXN; NG còn ≤ ô KCS (Chưa kiểm / Đã kiểm xong chưa giao) khi Workflow ON.</summary>
        public static (decimal Max, string Why) XxnCap(LedgerRow row, long caseId, string kind, string? source)
        {
            if (!row.Cases.TryGetValue(caseId, out var cs) || cs.ChoXxn <= 0) return (0, $"{NgCaseNo.Format(caseId)} không có chiếc chờ XXN");
            if (kind != HandoverRepairKind.KqNg) return (cs.ChoXxn, $"chờ XXN {cs.ChoXxn:0.##}");
            if (!row.Groups.ContainsKey(XxnGroup)) return (0, "PO không có công đoạn KCS");
            var g = row.G(XxnGroup);
            var cell = source == HandoverRepairKind.SrcChua ? g.ChuaLam : source == HandoverRepairKind.SrcDa ? g.ConGiao : 0m;
            var cellTxt = source == HandoverRepairKind.SrcChua ? $"KCS chưa kiểm {g.ChuaLam:0.##}" : source == HandoverRepairKind.SrcDa ? $"KCS đã kiểm xong chưa giao {g.ConGiao:0.##}" : "chọn chiếc đang ở đâu";
            if (!row.ApplyWorkflow) return (cs.ChoXxn, $"chờ XXN {cs.ChoXxn:0.##} · {cellTxt} (Workflow tắt: không chặn theo ô)");
            return (Math.Max(0, Math.Min(cs.ChoXxn, cell)), $"chờ XXN {cs.ChoXxn:0.##} · {cellTxt}");
        }

        public Task<(bool Ok, string Error)> SaveXxnResultAsync(int khPlanDetailId, long caseId, string kind, decimal qty, string? source, string? notes, int userId)
            => RetryDeadlockAsync(() => SaveXxnResultOnceAsync(khPlanDetailId, caseId, kind, qty, source, notes, userId));

        private async Task<(bool Ok, string Error)> SaveXxnResultOnceAsync(int khPlanDetailId, long caseId, string kind, decimal qty, string? source, string? notes, int userId)
        {
            if (kind is not (HandoverRepairKind.KqOk or HandoverRepairKind.KqNg)) return (false, "Chọn kết quả XXN: OK (khách nhận) hoặc NG (khách không nhận).");
            if (qty <= 0) return (false, "Số lượng phải lớn hơn 0.");
            if (QtyRule.CheckWhole(qty) is string eWhole) return (false, eWhole);
            if (kind == HandoverRepairKind.KqNg && source is not (HandoverRepairKind.SrcChua or HandoverRepairKind.SrcDa))
                return (false, "Khách NG: chọn chiếc đang ở đâu — Chưa kiểm hay Đã kiểm xong chưa giao.");
            if (kind == HandoverRepairKind.KqOk) source = null;
            var deny = await DenyGroupAsync(userId, XxnGroup, "bấm Kết quả XXN (chỉ KCS — khách chốt Câu hỏi 8.4)");
            if (deny != null) return (false, deny);
            notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (notes != null && notes.Length > 500) notes = notes[..500];

            using var trx = await _db.Database.BeginTransactionAsync();
            var lockErr = await LockPoAsync(khPlanDetailId);
            if (lockErr != null) return (false, lockErr);
            var before = await new HandoverLedgerService(_db).GetLedgerForDetailAsync(khPlanDetailId);
            if (before == null) return (false, "Không tìm thấy PO.");
            if (caseId <= 0 || !before.Cases.ContainsKey(caseId)) return (false, $"{NgCaseNo.Format(Math.Max(0, caseId))} không thuộc PO này.");
            var (max, why) = XxnCap(before, caseId, kind, source);
            if (qty > max) return (false, $"Kết quả XXN: tối đa {max:0.##} ({why}). Không thể ghi {qty:0.##}.");
            _db.HandoverXxns.Add(new HandoverXxn
            {
                KhPlanDetailId = khPlanDetailId,
                NgCaseId       = caseId,
                GroupCode      = XxnGroup,
                Kind           = kind,
                Qty            = qty,
                SourceCell     = source,
                Notes          = notes,
                CreatedBy      = userId,
                CreatedAt      = DateTime.Now,
            });
            await _db.SaveChangesAsync();
            var k5 = await CheckNoNewNegativeAsync(khPlanDetailId, before);   // [K5]
            if (k5 != null) { _db.ChangeTracker.Clear(); return (false, k5); }
            await trx.CommitAsync();
            HandoverChangeNotifier.Notify(khPlanDetailId);
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        public Task<(bool Ok, string Error)> VoidXxnResultAsync(long xxnId, string voidReason, int userId)
            => RetryDeadlockAsync(() => VoidXxnResultOnceAsync(xxnId, voidReason, userId));

        private async Task<(bool Ok, string Error)> VoidXxnResultOnceAsync(long xxnId, string voidReason, int userId)
        {
            if (string.IsNullOrWhiteSpace(voidReason) || voidReason.Trim().Length < 3)
                return (false, "Lý do huỷ phải có ít nhất 3 ký tự.");
            var head = await _db.HandoverXxns.AsNoTracking().Where(x => x.HandoverXxnId == xxnId && !x.IsVoided)
                .Select(x => new { x.KhPlanDetailId, x.CreatedBy }).FirstOrDefaultAsync();
            if (head == null) return (false, "Kết quả XXN không tồn tại hoặc đã huỷ.");
            var rights = await VoidRightsAsync(userId);
            if (rights == null) return (false, VoidInactiveMsg);
            if (!CanVoidXxn(head.CreatedBy, userId, rights))
                return (false, "Chỉ người đã bấm hoặc nhóm KCS mới huỷ được Kết quả XXN này.");

            using var trx = await _db.Database.BeginTransactionAsync();
            var lockErr = await LockPoAsync(head.KhPlanDetailId);
            if (lockErr != null) return (false, lockErr);
            var beforeIn = await new HandoverLedgerService(_db).GetInputForDetailAsync(head.KhPlanDetailId);
            var before = beforeIn == null ? null : HandoverLedgerService.Compute(beforeIn);
            var x = await _db.HandoverXxns.FirstOrDefaultAsync(r => r.HandoverXxnId == xxnId && !r.IsVoided);
            if (x == null) return (false, "Kết quả XXN không tồn tại hoặc đã huỷ.");
            x.IsVoided   = true;
            x.VoidReason = voidReason.Trim().Length > 200 ? voidReason.Trim()[..200] : voidReason.Trim();
            x.VoidedBy   = userId;
            x.VoidedAt   = DateTime.Now;
            await _db.SaveChangesAsync();
            if (before != null)
            {
                var k5 = await CheckNoNewNegativeAsync(head.KhPlanDetailId, before, beforeIn);   // [K5] chiếc NG đã trả khách / huỷ thì không huỷ được
                if (k5 != null) { _db.ChangeTracker.Clear(); return (false, k5 + $" Huỷ phiếu đã lấy chiếc này (vd Trả khách) trước rồi huỷ Kết quả XXN #{xxnId}."); }
            }
            await trx.CommitAsync();
            HandoverChangeNotifier.Notify(head.KhPlanDetailId);
            _db.ChangeTracker.Clear();
            return (true, string.Empty);
        }

        /// <summary>[XXN-KH] 1 lần Kết quả XXN cho Lịch sử phiếu.</summary>
        public class HandoverXxnItem
        {
            public long      Id            { get; set; }
            public long      NgCaseId      { get; set; }
            public string    Kind          { get; set; } = "";
            public decimal   Qty           { get; set; }
            public string?   SourceCell    { get; set; }
            public string?   Notes         { get; set; }
            public int       CreatedBy     { get; set; }
            public string    CreatedByName { get; set; } = "";
            public DateTime  CreatedAt     { get; set; }
            public bool      IsVoided      { get; set; }
            public string?   VoidReason    { get; set; }
            public string    VoidedByName  { get; set; } = "";
            public DateTime? VoidedAt      { get; set; }
            public string    Text => (Kind == HandoverRepairKind.KqOk ? $"Kết quả XXN · khách OK {Qty:0.##} (khép mã vụ)"
                                       : $"Kết quả XXN · khách NG {Qty:0.##} → ô Hàng lỗi KCS (lấy từ {(SourceCell == HandoverRepairKind.SrcChua ? "hàng chưa kiểm" : "hàng đã kiểm xong chưa giao")})")
                                      + $" · {NgCaseNo.Format(NgCaseId)}";
        }

        public async Task<List<HandoverXxnItem>> GetXxnsAsync(int khPlanDetailId)
            => await _db.HandoverXxns.AsNoTracking()
                .Where(x => x.KhPlanDetailId == khPlanDetailId)
                .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.HandoverXxnId)
                .Select(x => new HandoverXxnItem
                {
                    Id = x.HandoverXxnId, NgCaseId = x.NgCaseId, Kind = x.Kind, Qty = x.Qty, SourceCell = x.SourceCell, Notes = x.Notes,
                    CreatedBy = x.CreatedBy, CreatedByName = x.CreatedByUser != null ? (x.CreatedByUser.FullName ?? x.CreatedByUser.Username) : "",
                    CreatedAt = x.CreatedAt, IsVoided = x.IsVoided, VoidReason = x.VoidReason,
                    VoidedByName = x.VoidedByUser != null ? (x.VoidedByUser.FullName ?? x.VoidedByUser.Username) : "",
                    VoidedAt = x.VoidedAt
                })
                .ToListAsync();

        /// <summary>[GC-SUA-TAI-CHO] Số Kết quả sửa còn chờ KCS xác nhận theo PO (số trên nút Nhận của người có quyền KCS).</summary>
        public async Task<Dictionary<int, int>> GetRepairPendingCountPerDetailAsync(IEnumerable<int> detailIds)
        {
            var ids = detailIds.Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<int, int>();
            var reps = await _db.HandoverRepairResults.AsNoTracking()
                .Where(x => ids.Contains(x.KhPlanDetailId) && !x.IsVoided && x.QtyPass > 0)
                .Select(x => new { x.HandoverRepairResultId, x.KhPlanDetailId, x.QtyPass })
                .ToListAsync();
            if (reps.Count == 0) return new Dictionary<int, int>();
            var rIds = reps.Select(x => x.HandoverRepairResultId).ToList();
            var done = (await _db.HandoverRepairChecks.AsNoTracking()
                    .Where(c => rIds.Contains(c.HandoverRepairResultId) && !c.IsVoided)
                    .Select(c => new { c.HandoverRepairResultId, Q = c.QtyOk + c.QtyNg })
                    .ToListAsync())
                .GroupBy(c => c.HandoverRepairResultId).ToDictionary(g => g.Key, g => g.Sum(x => x.Q));
            return reps.Where(r => r.QtyPass - (done.TryGetValue(r.HandoverRepairResultId, out var d) ? d : 0m) > 0)
                       .GroupBy(r => r.KhPlanDetailId).ToDictionary(g => g.Key, g => g.Count());
        }
    }
}
