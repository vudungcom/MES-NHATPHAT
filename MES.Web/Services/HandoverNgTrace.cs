// =====================================================================
// [GN-NG-TRACE 2026-10-28] ĐƯỜNG ĐI HÀNG LỖI CỦA 1 PO — chỉ đọc, không ghi DB, không đổi sổ.
//
// Tra theo TỪNG LẦN (WTS NG, NG đếm lúc nhận, báo lỗi sau khi nhận, phiếu giao / lần nhận hàng lỗi,
// huỷ, trả khách) — không tra từng chiếc (phiếu chuyển hàng lỗi không ghi lấy từ lần lỗi nào).
//
// Không công thức số riêng:
//   - Mỗi việc đọc từ chứng từ của sổ (LedgerInput) theo đúng thứ tự dòng B (HandoverLedgerService.ComputeSteps).
//   - Ô bên giao lấy hàng = đúng ô Compute() đã dùng (LedgerRow.TxFromCell).
//   - Số "đang giữ" = ô Tồn hàng lỗi + Tồn hàng sửa của sổ sau từng bước.
// Tự kiểm ở MỖI bước (cân hàng lỗi):
//   Σ phát sinh − Σ sửa xong về sản xuất − Σ huỷ − Σ trả khách = Σ đang giữ (sổ) + Σ đang chuyển (phiếu hàng lỗi chưa nhận)
//   Lệch ở bước nào thì đánh dấu bước đó + ghi vào Problems (bộ kiểm tools/GiaoNhanFuzz canh điều này).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using MES.Web.Data.Entities;   // [XXN-KH] HandoverRepairKind

namespace MES.Web.Services
{
    /// <summary>[GN-NG-TRACE] Thông tin phụ không có trong sổ: lý do lỗi trên WTS, người lập phiếu, người nhận.</summary>
    public class NgTraceExtra
    {
        public Dictionary<long, string?> WtsReason { get; set; } = new();
        public Dictionary<long, string?> TxWho     { get; set; } = new();
        public Dictionary<long, string?> RecvWho   { get; set; } = new();
    }

    /// <summary>[GN-NG-TRACE] Một lần dính hàng lỗi (một dòng tra cứu).</summary>
    public class NgTraceEvent
    {
        public int       Step   { get; set; }          // số dòng B của sổ theo bước
        public DateTime? At     { get; set; }
        /// <summary>WTS_NG | NHAN_NG | BAO_LOI | TRA_TRUOC | NHAN_VAO_LOI | GIAO_LOI | NHAN_LOI | VE_SX | NHAN_TRA | DONG | HUY | TRA_KHACH</summary>
        public string    Type   { get; set; } = "";
        public string    Group  { get; set; } = "";    // nơi làm việc này
        public string?   Other  { get; set; }          // nơi kia (giao tới / nhận từ)
        public string?   Code   { get; set; }          // NC (Gia công) / mã CV
        public decimal   Qty    { get; set; }
        public string?   Reason { get; set; }
        public string?   Who    { get; set; }
        public string?   DetectedAt { get; set; }      // nơi phát hiện lỗi (chỉ việc phát sinh)
        public string?   CausedBy   { get; set; }      // nơi gây lỗi (chỉ việc phát sinh)
        public string?   OriginText { get; set; }      // đầu vào / đầu ra (báo lỗi sau khi nhận)
        public string    Doc    { get; set; } = "";    // chứng từ: "Phiếu #12", "WTS #5", "Báo lỗi #3"
        public long      RefId  { get; set; }
        public string    Text   { get; set; } = "";
        public decimal   PhatSinh { get; set; }        // phần làm tăng tổng hàng lỗi
        public decimal   VeSx     { get; set; }        // phần sửa xong quay về hàng tốt
        public decimal   Ra       { get; set; }        // phần ra khỏi PO (huỷ / trả khách)
        // Sau bước này
        public decimal   DangGiu    { get; set; }
        public decimal   DangChuyen { get; set; }
        public List<(string Group, decimal Loi, decimal Sua, decimal Xl)> GiuSau { get; set; } = new();   // [XL-HIEN-LOI 2026-11-10] rà độc lập Gói 15 (Thấp 4): trang Hàng lỗi / bộ lọc tính cả hàng đã sửa chờ trả (Tồn hàng lỗi đã xử lý). Nguồn: CLAUDE
        public bool      Lech   { get; set; }

        public string Category => PhatSinh > 0 ? "PS" : PhatSinh < 0 ? "PS_BOT" : VeSx > 0 ? "XL" : Ra > 0 ? "RA" : "CHUYEN";
    }

    /// <summary>[GN-NG-TRACE] Tóm tắt 1 nơi.</summary>
    public class NgTraceGroup
    {
        public string  Code  { get; set; } = "";
        public string  Label { get; set; } = "";
        public decimal PhatHien { get; set; }   // lỗi phát hiện tại nơi này
        public decimal GayRa    { get; set; }   // lỗi do nơi này gây ra (theo chứng từ)
        public decimal LoiGiu   { get; set; }   // ô Tồn hàng lỗi của sổ
        public decimal SuaGiu   { get; set; }   // ô Tồn hàng sửa của sổ
        public decimal XlGiu    { get; set; }   // [XL-HIEN-LOI] ô Tồn hàng lỗi đã xử lý (hàng đã sửa chờ trả nơi phát hiện)
        public LedgerExplain? XlExplain { get; set; }
        public decimal DaHuy    { get; set; }
        public decimal TraKhach { get; set; }
        public Dictionary<string, decimal> PhatHienTheoLoai { get; set; } = new();
        public LedgerExplain? LoiExplain { get; set; }
        public LedgerExplain? SuaExplain { get; set; }
    }

    public class NgTrace
    {
        public int     KhPlanDetailId { get; set; }
        public List<NgTraceEvent> Events { get; set; } = new();
        public List<NgTraceGroup> Groups { get; set; } = new();
        public decimal PhatSinh   { get; set; }
        public decimal VeSx       { get; set; }
        public decimal DaHuy      { get; set; }
        public decimal TraKhach   { get; set; }
        public decimal DangGiu    { get; set; }
        public decimal DangChuyen { get; set; }
        public bool    Balanced => PhatSinh - VeSx - DaHuy - TraKhach == DangGiu + DangChuyen && Problems.Count == 0;
        public bool    HasAny => Events.Count > 0;
        /// <summary>[ML16-ACT 2026-10-30] Tổng phút "Việc không ra sản phẩm" ghi PO này (giờ sửa, có / không gắn vụ) — chỉ hiển thị.</summary>
        public int     GioSuaPo   { get; set; }
        public int     GioSuaKhongVu { get; set; }
        /// <summary>Chỗ khung lỗi không khớp sổ (không được xảy ra — báo lại để kiểm).</summary>
        public List<string> Problems { get; set; } = new();
        /// <summary>[VULOI 2026-10-28] Bảng theo từng vụ lỗi (mỗi dòng 1 vụ, cột = chặng). Đọc từ LedgerRow.Cases của sổ.</summary>
        public List<NgCaseTrace> Cases { get; set; } = new();
    }

    /// <summary>
    /// [VULOI 2026-10-28] Một dòng bảng "Theo từng vụ lỗi": Phát hiện → Nhận lỗi (+ tự xử lý) → Sửa → Hàng đã xử lý / Huỷ / Trả khách.
    /// Vụ nhiều chiếc tách nhánh vẫn 1 dòng, mỗi ô ghi số theo nhánh. Cân: Sinh ra = đã xử lý + huỷ + trả khách + đang giữ + đang chuyển.
    /// </summary>
    public class NgCaseTrace
    {
        public long     Id        { get; set; }
        public string   No        { get; set; } = "";
        public string   Loai      { get; set; } = "";
        public string   Nguon     { get; set; } = "";   // NG (WTS) / NG lúc nhận / Báo lỗi sau khi nhận / Hàng lỗi công đoạn trước / Nhận vào ô Hàng lỗi
        public DateTime? At       { get; set; }
        public string?  Who       { get; set; }
        public decimal  SinhRa    { get; set; }
        public string   PhatHien  { get; set; } = "";   // "Gia công NC1"
        public string   GayLoi    { get; set; } = "";   // nơi gây lỗi
        public string   NhanLoi   { get; set; } = "";   // "Kho 2 (tự xử lý)"
        public string   Sua       { get; set; } = "";   // "HTSP 3"
        public string   DaXuLy    { get; set; } = "";   // "Gia công 3"
        public decimal  DaXuLyQty { get; set; }
        public decimal  Huy       { get; set; }
        public string   HuyText   { get; set; } = "";
        public decimal  TraKhach  { get; set; }
        public string   KhachText { get; set; } = "";
        /// <summary>[KHACH-GUI-LAI 2026-11-11] Phôi khách đã gửi bù cho vụ (LedgerCase.DaBu) — chỉ hiện, không vào cân vụ.</summary>
        public decimal  DaBu      { get; set; }
        public string   DaBuText  { get; set; } = "";
        /// <summary>[N19-BU-VU 2026-11-26] Phôi bù Kho đã giao Gia công theo mã vụ (LedgerCase.BuVao) — vào cân vụ: Sinh ra + Bù vào = đã xử lý + huỷ + trả khách + giữ + chuyển.</summary>
        public decimal  BuVao     { get; set; }
        public string   DangGiu   { get; set; } = "";   // "Gia công 1" / "HTSP 2 (hàng sửa)"
        public decimal  DangGiuQty { get; set; }
        public decimal  DangChuyen { get; set; }
        /// <summary>[XXN-KH 2026-12-13] Chiếc của vụ đang đi như hàng mới, chờ KCS kết thúc XXN (LedgerCase.ChoXxn) + chữ kết quả đã có.</summary>
        public decimal  ChoXxn    { get; set; }
        public string   XxnText   { get; set; } = "";
        public bool     Balanced  { get; set; }
        public bool     Done      => DangGiuQty == 0 && DangChuyen == 0 && ChoXxn == 0;   // [XXN-KH] còn chờ XXN = chưa xong
        /// <summary>Các chặng theo thời gian (dòng chi tiết khi mở vụ).</summary>
        public List<LedgerCaseHop> Hops { get; set; } = new();
        /// <summary>Mọi nơi vụ đi qua (để lọc theo nơi).</summary>
        public HashSet<string> Places { get; set; } = new();
        /// <summary>[ML16-ACT 2026-10-30] Phút "Việc không ra sản phẩm" ghi vụ này (giờ sửa) — chỉ hiển thị, không vào cân số lượng.</summary>
        public int      GioSua     { get; set; }
        public string   GioSuaText { get; set; } = "";
    }

    public static class HandoverNgTrace
    {
        static string GL(string? g) => HandoverLedgerService.GroupLabel(g ?? "");

        public static string TypeLabel(string t) => t switch
        {
            "WTS_NG"       => "NG (WTS)",
            "NHAN_NG"      => "NG lúc nhận",
            "BAO_LOI"      => "Báo lỗi sau khi nhận",
            "TRA_TRUOC"    => "Hàng lỗi công đoạn trước",
            "NHAN_VAO_LOI" => "Nhận vào ô Hàng lỗi / Hàng sửa",
            "GIAO_LOI"     => "Giao hàng lỗi",
            "NHAN_LOI"     => "Nhận hàng lỗi",
            "VE_SX"        => "Hàng lỗi đã xử lý",
            "NHAN_TRA"     => "Nhận lại hàng lỗi bị trả",
            "DONG"         => "Huỷ phần chưa nhận",
            "HUY"          => "Huỷ hàng lỗi",
            "TRA_KHACH"    => "Trả khách hàng lỗi",
            "KQ_SUA"       => "Kết quả sửa",   // [GC-SUA-TAI-CHO] · [N17-KCS-BO 2026-11-23] bỏ "(đạt chờ KCS)" — chứng từ mới đạt vào thẳng ô đạt
            "KCS_XN"       => "KCS xác nhận hàng sửa",       // [GC-SUA-TAI-CHO]
            "NHAN_XL"      => "Nhận hàng đã sửa (chờ trả nơi phát hiện)",   // [SUA-XL-GIU]
            "XXN_OK"       => "Kết quả XXN — khách OK",                       // [XXN-KH 2026-12-13]
            "XXN_NG"       => "Kết quả XXN — khách NG (thành hàng lỗi)",      // [XXN-KH]
            _ => t
        };

        /// <summary>[GN-NG-TRACE] PO từng có hàng lỗi (kể cả đã xử lý xong) — đọc thẳng các ô của sổ, dùng cho lọc trang Kế hoạch.</summary>
        public static bool EverHadNg(LedgerRow r)
        {
            if (r.DaHuy > 0 || r.TraKhach > 0) return true;
            // [EVER-NG-TP 2026-10-29] Kho đếm NG lúc nhận THÀNH PHẨM (Đóng gói → Kho) mà phiếu trả tự lập chưa được Đóng gói bấm Nhận:
            //   Kho không giữ ô thành phẩm, bên giao mới chỉ có "Chờ nhận" → không ô NG nào > 0 → lọc "có phát sinh lỗi" ở trang Kế hoạch
            //   bỏ sót PO trong khi khung hàng lỗi (PoLoi) đã hiện vụ. Bộ kiểm nặng bắt được (seed 84 LOI=1 PHOI=8, có từ trước bản này).
            //   Sổ vụ đã ghi số sinh ra → dùng làm dấu hiệu chung.
            if (r.Cases.Values.Any(c => c.SinhRa > 0)) return true;
            // [N21-NGW 2026-11-25] NG ở WTS Taro làm hộ chưa báo lỗi (WTS không tự sinh vụ): không nằm trong NgCuoi nhóm nào (giữ ở số dư đoạn làm hộ)
            //   → trước khi thêm, lọc "có phát sinh lỗi" bỏ sót PO chỉ có NG này. Bộ kiểm nặng bắt được (seed 2104 CHUOI LOI TARO LAMHO, PO22 op2).
            if (r.LamHoNgPend.Values.Any(v => v > 0)) return true;
            foreach (var g in r.Groups.Values)
            {
                if (g.NgCuoi > 0 || g.NgDau > 0 || g.NhanLoi > 0 || g.NhanSua > 0 || g.GiaoLoi > 0 || g.GiaoSua > 0 || g.LoiGiu > 0 || g.SuaGiu > 0) return true;
                if (g.Explains.TryGetValue("LoiGiu", out var e) && e.Terms.Any(t => t.Sign > 0 && t.Value > 0)) return true;
            }
            return false;
        }

        static decimal Held(LedgerRow r) => r.Groups.Values.Sum(g => g.LoiGiu + g.SuaGiu + r.LamHoNgHeld(g.Code)   // [TARO-LAMHO-NC] + hàng làm hộ bị lỗi (nằm trong Tồn hàng giao theo NC)
                                                                     + g.XlGiu);   // [SUA-XL-GIU 2026-11-10] + hàng đã sửa chưa về nơi phát hiện (vụ chưa xong) — Nguồn: KHÁCH 10/11 2.1 A / 2.2 A; HÙNG 10/11 19:22

        /// <summary>[VULOI] Tên chặng của 1 vụ (Kind của LedgerCaseHop).</summary>
        public static string HopLabel(LedgerCaseHop h) => h.Kind switch
        {
            "PS"    => "Phát sinh",
            "GIAO"  => "Giao",
            "NHAN"  => h.TraVe ? "Nhận lại (sửa chưa đạt trả về)" : "Nhận",   // [N18-TRAVE]
            "TRA"   => "NG lúc nhận, trả bên giao",
            "KN"    => "Lỗi lúc nhận — bên nhận không nhận, ở lại bên giao",   // [TH23-KN 2026-12-11]
            "HUY"   => "Huỷ",
            "KHACH" => "Trả khách",
            "SUA"   => "Kết quả sửa",     // [GC-SUA-TAI-CHO] nhóm sửa tại chỗ ghi đạt (chờ KCS) / không đạt
            "XN"    => h.Other == null ? "Sửa đạt (không cần KCS)" : "KCS xác nhận",    // [GC-SUA-TAI-CHO] · [N17-KCS-BO] dòng tự xác nhận không có nơi "KCS"
            "BUGIAO" => "Kho giao phôi khách gửi bù theo mã vụ",   // [N19-BU-VU 2026-11-26]
            "BUNHAN" => "Nhận phôi bù theo mã vụ (làm từ NC đầu)",   // [N19-BU-VU]
            "XXN"    => h.Cell == null ? "Kết quả XXN — khách OK" : "Kết quả XXN — khách NG (thành hàng lỗi)",   // [XXN-KH 2026-12-13]
            _ => h.Kind
        };

        /// <summary>
        /// [VULOI 2026-10-28] Bảng theo từng vụ lỗi — chỉ đọc LedgerRow.Cases (sổ đã tính), không công thức riêng.
        /// Nơi trong mỗi chặng xếp theo lần đầu vụ tới nơi đó.
        /// </summary>
        public static List<NgCaseTrace> BuildCases(LedgerRow row)
        {
            var list = new List<NgCaseTrace>();
            foreach (var cs in row.Cases.Values.OrderBy(x => x.Id == 0 ? 1 : 0).ThenBy(x => x.At ?? DateTime.MinValue).ThenBy(x => x.Id))
            {
                // thứ tự nơi theo chặng đầu tiên vụ tới nơi đó
                var order = new List<string>();
                foreach (var h in cs.Hops) { if (!order.Contains(h.Group)) order.Add(h.Group); if (h.Other != null && !order.Contains(h.Other)) order.Add(h.Other); }
                string Join(Dictionary<string, decimal> d, Func<string, string>? suffix = null)
                    => string.Join(" → ", d.Where(x => x.Value != 0).OrderBy(x => order.IndexOf(x.Key) < 0 ? 99 : order.IndexOf(x.Key))
                                           .Select(x => $"{GL(x.Key)} {x.Value:0.##}" + (suffix?.Invoke(x.Key) ?? "")));
                // [PH1112C-NGTRACE-KN 2026-12-11] CHỈ CHỮ — cột "Nhận lỗi": phần chiếc lỗi lúc nhận mà bên nhận không nhận (chặng "KN" — cùng điều kiện sổ
                //   HandoverLedgerService.IsKn, ghi ở NgBack) đang ở ô Hàng lỗi bên giao → ghi "Kho giữ 3 (không nhận lúc nhận)" thay "Kho 3" (người xem tưởng Kho nhận lại 3).
                //   Số không đổi (cs.NhanLoi). Nguồn: CLAUDE (rà độc lập TH23 11/12 Thấp 5); HÙNG 11/12 19:08 OK gói PH1112c.
                string NhanLoiText()
                {
                    var knBy = cs.Hops.Where(h => h.Kind == "KN").GroupBy(h => h.Group).ToDictionary(x => x.Key, x => x.Sum(h => h.Qty));
                    return string.Join(" → ", cs.NhanLoi.Where(x => x.Value != 0).OrderBy(x => order.IndexOf(x.Key) < 0 ? 99 : order.IndexOf(x.Key)).Select(x =>
                    {
                        var tu = cs.TuXuLy.Contains(x.Key);
                        var kn = Math.Min(Math.Max(0, x.Value), knBy.TryGetValue(x.Key, out var q) ? q : 0m);
                        var rest = x.Value - kn;
                        var parts = new List<string>();
                        // [PH1112C-NGTRACE-KN rà độc lập L7] đã tự xử lý thì không ghi "giữ" (chiếc có thể đã đi) — "Kho 3 (không nhận lúc nhận, ở lại Kho rồi tự xử lý)"
                        if (kn > 0) parts.Add(tu ? $"{GL(x.Key)} {kn:0.##} (không nhận lúc nhận, ở lại {GL(x.Key)} rồi tự xử lý)" : $"{GL(x.Key)} giữ {kn:0.##} (không nhận lúc nhận)");
                        if (rest != 0) parts.Add($"{GL(x.Key)} {rest:0.##}" + (tu ? " (tự xử lý)" : ""));
                        return string.Join(" + ", parts);
                    }));
                }
                var held = cs.Held.Where(x => x.Value != 0).OrderBy(x => order.IndexOf(x.Key.Split('|')[0]))
                    .Select(x => { var p = x.Key.Split('|'); return $"{GL(p[0])} {x.Value:0.##}" + (p[1] == HandoverCell.Sua ? " (hàng sửa)" : p[1] == HandoverCell.Xl ? " (đã sửa, chờ trả)" : ""); });   // [SUA-XL-GIU]
                var t = new NgCaseTrace
                {
                    Id = cs.Id, No = cs.Id == 0 ? "—" : cs.No, Loai = cs.CatLabel,
                    Nguon = cs.Id == 0 ? "Dữ liệu trước khi có mã vụ" : NgOrigin.Label(cs.Origin),
                    At = cs.At, Who = cs.Who, SinhRa = cs.SinhRa,
                    PhatHien = cs.DetectGroup == null ? "—" : GL(cs.DetectGroup) + (string.IsNullOrEmpty(cs.DetectNc) ? "" : " " + (cs.DetectGroup == "GC" ? HandoverLedgerService.NcName(cs.DetectNc) : cs.DetectNc)),
                    GayLoi = cs.Cause == null ? "" : HandoverNgSource.CauseLabel(cs.Cause),
                    NhanLoi = string.Join(" · ", new[] { NhanLoiText(),   // [PH1112C-NGTRACE-KN] trước: Join(cs.NhanLoi, …) — chiếc bên nhận không nhận ghi như "Kho 3"
                                                         cs.NhanVe.Values.Any(v => v != 0) ? "sửa chưa đạt trả về: " + Join(cs.NhanVe) : "" }.Where(x => x != "")),   // [N18-TRAVE] chiếc lỗi cũ quay về — không cộng vào Nhận lỗi
                    Sua = Join(cs.NhanSua),
                    DaXuLy = Join(cs.DaXuLy), DaXuLyQty = cs.DaXuLyTotal,
                    Huy = cs.Huy, HuyText = Join(cs.HuyBy),
                    TraKhach = cs.TraKhach, KhachText = Join(cs.KhachBy),
                    DaBu = cs.DaBu, DaBuText = string.Join(", ", cs.BuDocs.Select(b => $"phiếu bù #{b.Id}: {b.Qty:0.##}"))   // [KHACH-GUI-LAI]
                        + (cs.BuVao != 0 ? $" · giao Gia công theo mã vụ {cs.BuVao:0.##}" : ""),   // [N19-BU-VU] (mockup TH1b — phần này vào cân vụ: Bù vào → Đã xử lý ở Gia công)
                    BuVao = cs.BuVao,   // [N19-BU-VU]
                    DangGiu = string.Join(" · ", held), DangGiuQty = cs.HeldTotal, DangChuyen = cs.Transit,
                    ChoXxn = cs.ChoXxn,   // [XXN-KH]
                    XxnText = cs.ChoXxn == 0 && cs.XxnOk + cs.XxnNg == 0 ? ""
                        : string.Join(" · ", new[] { cs.ChoXxn != 0 ? $"chờ XXN {cs.ChoXxn:0.##}" : "", cs.XxnOk != 0 ? $"khách OK {cs.XxnOk:0.##}" : "", cs.XxnNg != 0 ? $"khách NG {cs.XxnNg:0.##}" : "" }.Where(x => x != "")),
                    Balanced = cs.Lech == 0,
                    Hops = cs.Hops.ToList(),
                };
                foreach (var g in order) t.Places.Add(g);
                list.Add(t);
            }
            return list;
        }

        /// <summary>
        /// Dựng đường đi hàng lỗi. steps: dòng B đã tính sẵn (truyền vào để khỏi tính lại); null thì tự tính.
        /// </summary>
        public static NgTrace Build(LedgerInput inp, NgTraceExtra? extra = null, List<LedgerStepRow>? steps = null)
        {
            extra ??= new NgTraceExtra();
            steps ??= HandoverLedgerService.ComputeSteps(inp);
            var final = HandoverLedgerService.Compute(inp);
            var tr = new NgTrace { KhPlanDetailId = inp.KhPlanDetailId };
            var gcLastNc = inp.GcSteps.Where(s => !s.IsBackup && !s.IsExcluded).OrderBy(s => s.StepOrder).LastOrDefault()?.NC;

            var txById = new Dictionary<long, InTx>();
            foreach (var t in inp.Txs) txById[t.Id] = t;
            var recvById = new Dictionary<long, (InTx t, InRecv r)>();
            foreach (var t in inp.Txs) foreach (var r in t.Receives) recvById[r.Id] = (t, r);
            var wtsById = new Dictionary<long, InWts>();
            foreach (var w in inp.Wts) wtsById[w.Id] = w;
            var repById = new Dictionary<long, InNgRep>();
            foreach (var b in inp.NgReps) repById[b.Id] = b;
            // [GC-SUA-TAI-CHO] Kết quả sửa + lần KCS xác nhận
            var kqById = new Dictionary<long, InRepair>();
            var xnById = new Dictionary<long, (InRepair r, InRepairCheck c)>();
            foreach (var r in inp.Repairs) { kqById[r.Id] = r; foreach (var c in r.Checks) xnById[c.Id] = (r, c); }
            var xxById = inp.Xxns.ToDictionary(x => x.Id);   // [XXN-KH 2026-12-13] Kết quả XXN của KCS
            // Phiếu trả hàng lỗi phần mềm tự lập khi bên nhận đếm NG (giống Compute)
            var autoBySrc = new Dictionary<long, InTx>();
            foreach (var a in inp.Txs.Where(x => x.SourceReceiveId != null && !HandoverPurpose.IsOut(x.Purpose)))
                autoBySrc.TryAdd(a.SourceReceiveId!.Value, a);
            var recvIds = recvById.Keys.ToHashSet();

            string? FromCell(InTx t) => final.TxFromCell.TryGetValue(t.Id, out var c) ? c : null;
            static bool IsLoiCell(string? c) => c is HandoverCell.Loi or HandoverCell.Sua;
            static bool IsCarry(string? c) => c is HandoverCell.Loi or HandoverCell.Sua or HandoverCell.Xl;   // [SUA-XL-GIU] phiếu mang vụ (gồm hàng đã sửa)
            var fromDaCs = HandoverLedgerService.FromDaCases(inp);

            decimal transit = 0, pool = 0;
            foreach (var st in steps)
            {
                var evs = new List<NgTraceEvent>();
                NgTraceEvent New(string type, string group, string? other, decimal qty, string doc, long refId, string text)
                {
                    var e = new NgTraceEvent { Step = st.Index, At = st.At, Type = type, Group = group, Other = other, Qty = qty, Doc = doc, RefId = refId, Text = text };
                    evs.Add(e);
                    return e;
                }
                // NG đếm lúc nhận (không vào ô Hàng lỗi): phần mềm trả bên giao — có phiếu trả tự lập thì hàng lỗi "đang chuyển"
                void NgBackTransit(InRecv r)
                {
                    if (autoBySrc.ContainsKey(r.Id)) transit += r.Ng;
                }
                string AutoNote(InRecv r, string? cell = null) => autoBySrc.TryGetValue(r.Id, out var b) ? $" → phiếu trả #{b.Id}"
                    : HandoverLedgerService.IsKn(r, false, cell) ? " — không nhận, ở lại ô Hàng lỗi bên giao"   // [TH23-KN rà độc lập 11/12 Thấp 3] lần nhận kiểu mới: không có phiếu trả (chỉ chữ; cùng điều kiện sổ)
                    : " → trả ngay";

                switch (st.Kind)
                {
                    case "WTS":
                    {
                        if (!wtsById.TryGetValue(st.RefId, out var w)) { tr.Problems.Add($"B{st.Index}: không thấy WTS #{st.RefId}"); break; }
                        if (w.Ng == 0) break;
                        // [N21-NGW 2026-11-25] WTS theo luật N21 (NG không tự sinh vụ): NG chưa là hàng lỗi — chỉ thành hàng lỗi khi báo lỗi (phiếu báo lỗi nguồn
                        //   "NG ở WTS chưa báo lỗi", phát sinh đủ số báo). Không tính phát sinh ở đây (tránh đếm 2 lần). Nguồn: KHÁCH 23/11 (mockup TH10); HÙNG 23/11 16:24 (N21).
                        if (HandoverLedgerService.IsNgMoi(w)) break;
                        var g = st.Group;
                        var code = w.WtsCode ?? w.NC;
                        var e = New("WTS_NG", g, null, w.Ng, $"WTS #{w.Id}", w.Id,
                            $"{GL(g)} làm hỏng {w.Ng:0.##}" + (string.IsNullOrEmpty(code) ? "" : (g == "GC" ? $" ở NC {code}" : $" ở mã {code}")) + $" (OK {w.Ok:0.##})");
                        e.Code = code; e.Who = w.Worker; e.PhatSinh = w.Ng; e.DetectedAt = g; e.CausedBy = g;
                        e.Reason = extra.WtsReason.TryGetValue(w.Id, out var rs) ? rs : null;
                        break;
                    }
                    case "BAOLOI":
                    {
                        if (!repById.TryGetValue(st.RefId, out var b)) { tr.Problems.Add($"B{st.Index}: không thấy báo lỗi #{st.RefId}"); break; }
                        var dauVao = b.Origin == HandoverNgSource.DauVao;
                        var e = New("BAO_LOI", b.Group, null, b.Qty, $"Báo lỗi #{b.Id}", b.Id,
                            $"{GL(b.Group)} phát hiện {b.Qty:0.##} lỗi sau khi nhận · lấy từ {HandoverNgSource.SourceLabel(b.Source, b.Group)}"
                            + (string.IsNullOrEmpty(b.NC) ? "" : $" {HandoverLedgerService.NcText(b.NC)}"));   // [N3-FIRST] chữ @VAO
                        e.Code = b.NC; e.Who = b.Who; e.Reason = b.Reason; e.PhatSinh = b.Qty; e.DetectedAt = b.Group;
                        e.CausedBy = dauVao ? (b.Cause ?? "?") : b.Group;
                        e.OriginText = HandoverNgSource.OriginLabel(b.Origin, b.Cause);
                        break;
                    }
                    case "GIAO":
                    {
                        if (!txById.TryGetValue(st.RefId, out var t)) { tr.Problems.Add($"B{st.Index}: không thấy phiếu #{st.RefId}"); break; }
                        var purpose = HandoverLedgerService.Classify(t, gcLastNc);
                        var who = extra.TxWho.TryGetValue(t.Id, out var tw) ? tw : null;
                        if (HandoverPurpose.IsOut(t.Purpose))
                        {
                            var isScrap = t.Purpose == HandoverPurpose.Scrap;
                            var e = New(isScrap ? "HUY" : "TRA_KHACH", t.From, t.To, t.Issued, $"Phiếu #{t.Id}", t.Id,
                                $"{GL(t.From)} {(isScrap ? "huỷ" : "trả khách")} {t.Issued:0.##} hàng lỗi");
                            e.Ra = t.Issued; e.Reason = t.NgReason; e.Who = who;
                            break;
                        }
                        var fc = FromCell(t);
                        var q0 = t.Issued + t.Closed;   // số lúc lập phiếu (dòng B tính như vậy)
                        if (purpose == HandoverPurpose.NgReturn && fc == HandoverCell.Loi)
                        {
                            var e = New("TRA_TRUOC", t.From, t.To, q0, $"Phiếu #{t.Id}", t.Id,
                                $"{GL(t.From)} phát hiện {q0:0.##} lỗi công đoạn trước" + (string.IsNullOrEmpty(t.FromNC) ? ""
                                    : HandoverLedgerService.IsTaroPhoiLoi(t, purpose) ? " (phôi lỗi — Taro phát hiện khi đang làm hàng giao theo NC)"   // [KTT-PHOILOI]
                                    : $" ở {HandoverLedgerService.NcText(t.FromNC)}")   // [N3-FIRST] chữ @VAO
                                + $" → giao trả {GL(t.To)} ô {HandoverCell.Label(HandoverLedgerService.DesigCellOf(t, purpose))}");
                            e.Code = t.FromNC; e.Reason = t.NgReason; e.Who = who; e.PhatSinh = q0; e.DetectedAt = t.From;
                            e.CausedBy = HandoverLedgerService.IsTaroPhoiLoi(t, purpose) ? "KHACH" : t.To;   // [KTT-PHOILOI 2026-11-12] phôi lỗi: nơi gây lỗi Khách hàng (như vụ — khách 12/11 a = A)
                            transit += q0;
                        }
                        else if (IsCarry(fc))
                        {
                            var desig = HandoverLedgerService.DesigCellOf(t, purpose);
                            var viec = fc == HandoverCell.Xl ? (desig == HandoverCell.Loi ? "hàng đã sửa bị hỏng lại, trả lại" : "hàng đã sửa, trả tiếp nơi phát hiện")   // [SUA-XL-GIU]
                                     : fc == HandoverCell.Sua ? "sửa hộ xong, trả"
                                     : desig == HandoverCell.Sua ? "gửi nhờ sửa"
                                     : desig == HandoverCell.Loi ? "chuyển hàng lỗi"
                                     : "tự sửa xong, trả";
                            var e = New("GIAO_LOI", t.From, t.To, q0, $"Phiếu #{t.Id}", t.Id,
                                $"{GL(t.From)} giao {q0:0.##} {HandoverCell.Label(fc)} ({viec}) → {GL(t.To)} ô {HandoverCell.Label(desig)}");
                            e.Reason = t.NgReason; e.Who = who;
                            transit += q0;
                        }
                        break;
                    }
                    case "KQSUA":   // [GC-SUA-TAI-CHO] hàng lỗi vẫn ở nhóm: phần đạt chờ KCS = đang chuyển; không đạt sang ô Hàng lỗi (vẫn đang giữ)
                    {
                        if (!kqById.TryGetValue(st.RefId, out var r)) { tr.Problems.Add($"B{st.Index}: không thấy Kết quả sửa #{st.RefId}"); break; }
                        // [N17-KCS-BO 2026-11-23] chứng từ mới: phần đạt tự xác nhận nằm cùng dòng B (sổ gộp) → về hàng tốt ngay như KCS xác nhận đạt
                        var okA = r.Checks.Where(c => c.Auto).Sum(c => c.Ok);
                        var e = New("KQ_SUA", r.Group, null, r.Pass + r.Fail, $"Kết quả sửa #{r.Id}", r.Id,
                            $"{GL(r.Group)} sửa {r.Pass + r.Fail:0.##} (ô {HandoverCell.Label(r.Cell)}): đạt {r.Pass:0.##}"
                            + (r.Pass == 0 ? "" : r.Checks.Any(c => c.Auto) ? " (không cần KCS xác nhận)" : " chờ KCS xác nhận")   // [XL-TU-SUA-HIEN 2026-12-11] chữ: đạt 0 không ghi "chờ KCS xác nhận" (khách 11/12 PO 0003795450 B11)
                            + (r.Fail != 0 && st.TraVeTxIds.Count == 0 ? $", không đạt {r.Fail:0.##} → ô Hàng lỗi" : ""));   // [N18-TRAVE rà độc lập L4a] có phiếu tự trả: chữ ở dòng GIAO_LOI ngay dưới
                        e.Who = r.Who; e.Code = r.ToNC;
                        if (HandoverRepairKind.IsXxn(r.Kind))   // [XXN-KH 2026-12-13] mục XXN: không phải sửa — chỉ chữ
                            e.Text = $"{GL(r.Group)} {HandoverLedgerService.RepKindText(r.Kind)}: {r.Pass + r.Fail:0.##} chiếc (ô {HandoverCell.Label(r.Cell)})";   // [XXN-3A] a.1 ghi ở số chưa đạt
                        if (okA != 0)
                        {
                            e.VeSx = HandoverLedgerService.RepairDest(inp, r) == "GIU" ? 0 : okA;   // như KCS xác nhận đạt ([SUA-XL-GIU])
                            if (e.VeSx == 0) e.Text += $" → Tồn hàng lỗi đã xử lý {GL(r.Group)} (chờ trả nơi phát hiện)";
                            else if (r.ToNC == HandoverLedgerService.RepTot && HandoverLedgerService.RepairDest(inp, r) == "XONG")   // [PH1112D-TU-SUA-MOI] chỉ chữ
                                e.Text += $" → hàng tốt của {GL(r.Group)} (bên nhận chưa từng nhận — giao lại như Hàng mới)";
                        }
                        transit += r.Pass - okA;
                        // [N18-TRAVE 2026-11-25] phiếu tự trả chiếc "Sửa chưa đạt" gộp cùng dòng B (ComputeSteps): hàng lỗi đang chuyển về nơi làm lỗi
                        foreach (var tvId in st.TraVeTxIds)
                        {
                            if (!txById.TryGetValue(tvId, out var tv)) { tr.Problems.Add($"B{st.Index}: không thấy phiếu #{tvId}"); continue; }
                            var tq = tv.Issued + tv.Closed;
                            var te = New("GIAO_LOI", tv.From, tv.To, tq, $"Phiếu #{tv.Id}", tv.Id,
                                r.Kind == HandoverRepairKind.SuaCho   // [XXN-3A] a.1: sửa xong — chờ XXN, về nơi báo lỗi
                                ? $"{GL(tv.From)} sửa xong {tq:0.##} — chờ XXN, phần mềm tự trả {GL(tv.To)} (nơi báo lỗi) ô Hàng lỗi (Hàng sửa trả về chưa đạt)"
                                : $"{GL(tv.From)} sửa chưa đạt {tq:0.##} — phần mềm tự trả {GL(tv.To)} ô Hàng lỗi (Hàng sửa trả về chưa đạt)");
                            te.Reason = tv.NgReason; te.Who = r.Who;
                            transit += tq;
                        }
                        break;
                    }
                    case "XNSUA":   // [GC-SUA-TAI-CHO] KCS xác nhận: đạt = đã xử lý (về hàng tốt), loại = về ô Hàng lỗi nhóm sửa
                    {
                        if (!xnById.TryGetValue(st.RefId, out var rc)) { tr.Problems.Add($"B{st.Index}: không thấy KCS xác nhận #{st.RefId}"); break; }
                        var (r, c) = rc;
                        var e = New("KCS_XN", r.Group, "KCS", c.Ok + c.Ng, $"Kết quả sửa #{r.Id}", c.Id,
                            $"KCS xác nhận hàng {GL(r.Group)} sửa: đạt {c.Ok:0.##} (làm tiếp)" + (c.Ng != 0 ? $", loại {c.Ng:0.##} → ô Hàng lỗi {GL(r.Group)}" : ""));
                        e.Who = c.Who; e.Code = r.ToNC;
                        e.VeSx = HandoverLedgerService.RepairDest(inp, r) == "GIU" ? 0 : c.Ok;   // [SUA-XL-GIU] chưa về nơi phát hiện: vẫn là hàng của vụ (Tồn hàng lỗi đã xử lý)
                        if (e.VeSx == 0 && c.Ok != 0) e.Text += $" → Tồn hàng lỗi đã xử lý {GL(r.Group)} (chờ trả nơi phát hiện)";
                        transit -= c.Ok + c.Ng;
                        break;
                    }
                    case "XXN":   // [XXN-KH 2026-12-13] KCS kết thúc XXN: OK không đổi hàng lỗi; NG = chiếc chờ XXN (đã tính "về sản xuất" lúc bấm 3b) quay lại hàng lỗi ở KCS
                    {
                        if (!xxById.TryGetValue(st.RefId, out var x)) { tr.Problems.Add($"B{st.Index}: không thấy Kết quả XXN #{st.RefId}"); break; }
                        var ng = x.Kind == HandoverRepairKind.KqNg;
                        var e = New(ng ? "XXN_NG" : "XXN_OK", x.Group, null, x.Qty, $"Kết quả XXN #{x.Id}", x.Id,
                            ng ? $"{GL(x.Group)}: khách NG {x.Qty:0.##} chiếc chờ XXN → ô Hàng lỗi {GL(x.Group)} (cùng mã vụ)"
                               : $"{GL(x.Group)}: khách OK {x.Qty:0.##} chiếc chờ XXN (khép mã vụ)");
                        e.Who = x.Who; e.Reason = x.Notes;
                        if (ng) e.VeSx = -x.Qty;
                        break;
                    }
                    case "DONG":
                    {
                        if (!txById.TryGetValue(st.RefId, out var t)) { tr.Problems.Add($"B{st.Index}: không thấy phiếu #{st.RefId}"); break; }
                        var fc = FromCell(t);
                        if (!IsCarry(fc) || HandoverPurpose.IsOut(t.Purpose)) break;   // [SUA-XL-GIU] + phiếu hàng đã sửa
                        var purpose = HandoverLedgerService.Classify(t, gcLastNc);
                        var cq = -st.Qty;   // [K5-CLOSE-NHIEU 2026-11-06] số của LẦN huỷ này (mỗi lần 1 bước); trước: t.Closed = tổng mọi lần → 2 lần huỷ trừ đôi
                        transit -= cq;
                        var prev = purpose == HandoverPurpose.NgReturn;
                        var e = New("DONG", t.From, t.To, cq, $"Phiếu #{t.Id}", t.Id,
                            $"{GL(t.From)} huỷ phần chưa nhận {cq:0.##} của phiếu hàng lỗi #{t.Id} → "
                            + (prev ? (HandoverLedgerService.IsTaroPhoiLoi(t, purpose) ? "hàng về lại Tồn hàng giao theo NC (Taro chưa làm — không còn tính là lỗi)"   // [KTT-PHOILOI] rà độc lập Gói 18 Thấp 2 (chỉ chữ)
                                     : "hàng về lại chưa làm (không còn tính là lỗi)") : $"hàng lỗi về lại {GL(t.From)}"));
                        if (prev) { e.PhatSinh = -cq; e.DetectedAt = t.From; e.CausedBy = HandoverLedgerService.IsTaroPhoiLoi(t, purpose) ? "KHACH" : t.To; }   // [KTT-PHOILOI] cùng nơi gây lỗi lúc phát sinh
                        break;
                    }
                    case "NHAN":
                    {
                        if (!recvById.TryGetValue(st.RefId, out var tr0)) { tr.Problems.Add($"B{st.Index}: không thấy lần nhận #{st.RefId}"); break; }
                        var (t, r) = tr0;
                        var who = extra.RecvWho.TryGetValue(r.Id, out var rw) ? rw : null;
                        var purpose = HandoverLedgerService.Classify(t, gcLastNc);
                        bool isAuto = t.SourceReceiveId != null && recvIds.Contains(t.SourceReceiveId.Value);
                        bool isHelp = purpose is HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn;
                        if (HandoverCell.IsLamHoLoi(purpose, t.FromCell)) isHelp = false;   // [TARO-LAMHO-NC] trả lỗi hàng làm hộ = phiếu hàng lỗi (ô Hàng lỗi → ô Hàng lỗi)
                        var doc = $"Phiếu #{t.Id}";
                        if (isAuto)
                        {
                            var q = r.Ok + r.Ng;
                            transit -= q;
                            var e = New("NHAN_TRA", t.To, t.From, q, doc, r.Id,
                                $"{GL(t.To)} nhận lại {q:0.##} hàng lỗi {GL(t.From)} trả về (NG lúc nhận phiếu"
                                + (recvById.TryGetValue(t.SourceReceiveId!.Value, out var src) ? $" #{src.t.Id})" : ")"));
                            e.Reason = t.NgReason; e.Who = who;
                            break;
                        }
                        if (isHelp)
                        {
                            if (r.Ng > 0)
                            {
                                var e = New("NHAN_NG", t.To, t.From, r.Ng, doc, r.Id,
                                    $"{GL(t.To)} nhận " + (t.From == "KHO" ? "phôi Kho giao thẳng Taro" : $"hàng giao theo NC từ {GL(t.From)}") + $", đếm thấy {r.Ng:0.##} lỗi{AutoNote(r)}");   // [KHO-TARO-THANG] chữ
                                e.Reason = r.NgReason; e.Who = who; e.PhatSinh = r.Ng; e.DetectedAt = t.To; e.CausedBy = t.From;
                                e.Code = t.FromNC ?? t.ToNC;
                                NgBackTransit(r);
                            }
                            break;
                        }
                        var fc = FromCell(t);
                        var desig = HandoverLedgerService.DesigCellOf(t, purpose);
                        var cell = HandoverCell.IsReceiveCell(r.Cell) ? r.Cell! : (desig ?? HandoverCell.Moi);   // giống Compute
                        var all = r.Ok + r.Ng;
                        if (IsCarry(fc))   // [SUA-XL-GIU] + phiếu hàng đã sửa
                        {
                            transit -= all;
                            if (fc == HandoverCell.Xl && cell == HandoverCell.Xl && HandoverLedgerService.XlRecvDest(inp, t, cell, fromDaCs) == "GIU")
                            {   // [SUA-XL-GIU] nhóm đứng trước nơi phát hiện: giữ ở Tồn hàng lỗi đã xử lý (vụ chưa xong)
                                var e = New("NHAN_XL", t.To, t.From, all, doc, r.Id,
                                    $"{GL(t.To)} nhận {r.Ok:0.##} hàng đã sửa vào Tồn hàng lỗi đã xử lý (chờ trả nơi phát hiện) · từ {GL(t.From)}"
                                    + (r.Ng > 0 ? $" · {r.Ng:0.##} vẫn lỗi{AutoNote(r, cell)}" : ""));
                                e.Who = who; e.Reason = r.Ng > 0 ? r.NgReason : null;
                            }
                            else if (IsLoiCell(cell))
                            {
                                var e = New("NHAN_LOI", t.To, t.From, all, doc, r.Id,
                                    $"{GL(t.To)} nhận {all:0.##} vào ô {HandoverCell.Label(cell)} · từ {GL(t.From)}"
                                    + (r.Ng > 0 && cell != HandoverCell.Loi ? $" · {r.Ng:0.##} không nhận{AutoNote(r, cell)}" : ""));
                                e.Who = who; e.Reason = r.Ng > 0 ? r.NgReason : null;
                            }
                            else
                            {
                                var e = New("VE_SX", t.To, t.From, r.Ok, doc, r.Id,
                                    $"{GL(t.To)} nhận {r.Ok:0.##} vào ô {HandoverCell.Label(cell)} (đã OK, làm tiếp) · từ {GL(t.From)}"
                                    + (r.Ng > 0 ? $" · {r.Ng:0.##} vẫn lỗi{AutoNote(r, cell)}" : ""));
                                e.Who = who; e.VeSx = r.Ok; e.Reason = r.Ng > 0 ? r.NgReason : null;
                                e.Code = r.ToNC ?? t.ToNC;   // [NHAN-DOI-O-NC] rà độc lập vòng 2: NC hàng đã xử lý vào (lần nhận đổi ô) — chỉ hiển thị
                            }
                            if (r.Ng > 0 && cell != HandoverCell.Loi) NgBackTransit(r);
                        }
                        else if (IsLoiCell(cell))
                        {
                            // Hàng giao từ ô Hàng mới nhưng bên nhận ghi vào ô Hàng lỗi / Hàng sửa: từ đây là hàng lỗi
                            var e = New("NHAN_VAO_LOI", t.To, t.From, all, doc, r.Id,
                                $"{GL(t.To)} nhận {all:0.##} hàng {GL(t.From)} giao (ô Hàng mới) vào ô {HandoverCell.Label(cell)}");
                            e.Who = who; e.PhatSinh = all; e.DetectedAt = t.To; e.CausedBy = t.From; e.Reason = r.NgReason;
                            if (r.Ng > 0 && cell != HandoverCell.Loi) NgBackTransit(r);
                        }
                        else if (r.Ng > 0)
                        {
                            var e = New("NHAN_NG", t.To, t.From, r.Ng, doc, r.Id,
                                $"{GL(t.To)} nhận phiếu #{t.Id} từ {GL(t.From)}, đếm thấy {r.Ng:0.##} lỗi (nhận đạt {r.Ok:0.##}){AutoNote(r, cell)}");
                            e.Who = who; e.PhatSinh = r.Ng; e.DetectedAt = t.To; e.CausedBy = t.From; e.Reason = r.NgReason; e.Code = r.ToNC ?? t.ToNC;   // [NHAN-DOI-O-NC] NC của lần nhận nếu có
                            NgBackTransit(r);
                        }
                        break;
                    }
                }
                pool += evs.Sum(e => e.PhatSinh - e.VeSx - e.Ra);
                var held = Held(st.Row);
                if (evs.Count == 0)
                {
                    // Bước không dính hàng lỗi thì tổng hàng lỗi của sổ cũng không được đổi
                    if (pool != held + transit)
                        tr.Problems.Add($"B{st.Index} ({st.Kind} #{st.RefId}): sổ đổi tồn hàng lỗi ({held:0.##} + đang chuyển {transit:0.##} ≠ {pool:0.##}) mà khung lỗi không nhận ra việc này");
                    continue;
                }
                var giu = HandoverLedgerService.GroupCodes
                    .Select(g => (g, st.Row.G(g).LoiGiu, st.Row.G(g).SuaGiu, st.Row.G(g).XlGiu))   // [XL-HIEN-LOI] + hàng đã sửa chờ trả
                    .Where(x => x.Item2 != 0 || x.Item3 != 0 || x.Item4 != 0).ToList();
                var lech = pool != held + transit;
                if (lech) tr.Problems.Add($"B{st.Index}: tổng hàng lỗi theo chứng từ {pool:0.##} ≠ đang giữ {held:0.##} + đang chuyển {transit:0.##}");
                foreach (var e in evs)
                {
                    e.DangGiu = held; e.DangChuyen = transit; e.GiuSau = giu; e.Lech = lech;
                    tr.Events.Add(e);
                }
            }

            // ── Tổng + kiểm lại với sổ hiện tại ──
            tr.PhatSinh = tr.Events.Sum(e => e.PhatSinh);
            tr.VeSx     = tr.Events.Sum(e => e.VeSx);
            tr.DaHuy    = tr.Events.Where(e => e.Type == "HUY").Sum(e => e.Ra);
            tr.TraKhach = tr.Events.Where(e => e.Type == "TRA_KHACH").Sum(e => e.Ra);
            tr.DangGiu  = Held(final);
            tr.DangChuyen = transit;
            if (tr.DaHuy != final.DaHuy || tr.TraKhach != final.TraKhach)
                tr.Problems.Add($"Huỷ / trả khách theo khung lỗi {tr.DaHuy:0.##} / {tr.TraKhach:0.##} ≠ sổ {final.DaHuy:0.##} / {final.TraKhach:0.##}");
            // Đang chuyển tính độc lập từ phiếu hàng lỗi chưa nhận đủ
            decimal transitDoc = 0;
            foreach (var t in inp.Txs)
            {
                if (HandoverPurpose.IsOut(t.Purpose) || t.Status == "COMPLETED") continue;
                if (!IsCarry(FromCell(t))) continue;   // [SUA-XL-GIU] + phiếu hàng đã sửa
                if (t.SourceReceiveId != null && !recvIds.Contains(t.SourceReceiveId.Value)) continue;
                transitDoc += Math.Max(0, t.Issued - t.Receives.Sum(x => x.Ok + x.Ng));
            }
            transitDoc += inp.Repairs.Sum(r => r.Waiting);   // [GC-SUA-TAI-CHO] hàng sửa đạt chờ KCS = đang chuyển
            if (transitDoc != transit) tr.Problems.Add($"Đang chuyển theo từng bước {transit:0.##} ≠ theo phiếu chưa nhận {transitDoc:0.##}");
            if (tr.PhatSinh - tr.VeSx - tr.DaHuy - tr.TraKhach != tr.DangGiu + tr.DangChuyen)
                tr.Problems.Add($"Cân hàng lỗi: phát sinh {tr.PhatSinh:0.##} − xử lý xong {tr.VeSx:0.##} − huỷ {tr.DaHuy:0.##} − trả khách {tr.TraKhach:0.##} ≠ đang giữ {tr.DangGiu:0.##} + đang chuyển {tr.DangChuyen:0.##}");

            // ── Tóm tắt từng nơi ──
            foreach (var code in HandoverLedgerService.GroupCodes)
            {
                var G = final.G(code);
                var ng = new NgTraceGroup
                {
                    Code = code, Label = GL(code), LoiGiu = G.LoiGiu, SuaGiu = G.SuaGiu,
                    LoiExplain = G.Explains.TryGetValue("LoiGiu", out var le) ? le : null,
                    SuaExplain = G.Explains.TryGetValue("SuaGiu", out var se) ? se : null,
                    XlGiu = G.XlGiu, XlExplain = G.Explains.TryGetValue("XlGiu", out var xe) ? xe : null,   // [XL-HIEN-LOI]
                    DaHuy    = tr.Events.Where(e => e.Type == "HUY" && e.Group == code).Sum(e => e.Ra),
                    TraKhach = tr.Events.Where(e => e.Type == "TRA_KHACH" && e.Group == code).Sum(e => e.Ra),
                };
                foreach (var e in tr.Events.Where(e => e.PhatSinh != 0))
                {
                    if (e.DetectedAt == code)
                    {
                        ng.PhatHien += e.PhatSinh;
                        var k = e.Type == "DONG" ? TypeLabel("TRA_TRUOC") : TypeLabel(e.Type);
                        ng.PhatHienTheoLoai[k] = (ng.PhatHienTheoLoai.TryGetValue(k, out var v) ? v : 0) + e.PhatSinh;
                    }
                    if (e.CausedBy == code) ng.GayRa += e.PhatSinh;
                }
                bool involved = tr.Events.Any(e => e.Group == code || e.Other == code);
                if (involved || ng.PhatHien != 0 || ng.GayRa != 0 || ng.LoiGiu != 0 || ng.SuaGiu != 0) tr.Groups.Add(ng);
            }
            // Phôi lỗi do khách (báo lỗi đầu vào ở Kho): nơi gây lỗi = khách
            var khach = tr.Events.Where(e => e.CausedBy == "KHACH").Sum(e => e.PhatSinh);
            if (khach != 0) tr.Groups.Add(new NgTraceGroup { Code = "KHACH", Label = "Phôi khách", GayRa = khach });
            tr.Cases = BuildCases(final);   // [VULOI]
            return tr;
        }
    }
}
