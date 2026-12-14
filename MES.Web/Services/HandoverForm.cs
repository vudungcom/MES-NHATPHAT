using MES.Web.Data.Entities;

namespace MES.Web.Services
{
    // =====================================================================
    // [GN-FORM1 2026-11-05] FORM "GIAO / XỬ LÝ HÀNG" — 1 FORM 4 BƯỚC (khách anh Ngọc duyệt mockup 05/11, Hùng OK kế hoạch 17:35)
    //   Nguồn: KHÁCH 05/11 15:43 (K1 gộp 1 form) · 15:39 (K2 Gia công chọn theo "đã làm xong NC nào", sửa xong làm tiếp đúng NC kế)
    //          · HÙNG 16:43 (K3 chữ bước 2 theo nhóm, N5 giữ) · HÙNG 17:35 (a)–(d).
    //   File này CHỈ ĐỌC các ô sổ đã tính trong HandoverLedgerService.Compute (không công thức số riêng — L6):
    //     - FormPositions: các dòng bước 2 "hàng / chiếc lỗi đang ở đâu", mỗi dòng = 1 ô sổ, số = trần của chứng từ sẽ lập từ ô đó.
    //     - GcStageText: chữ bước Gia công "Đã làm xong NC k · chưa làm NC k+1".
    //     - CaseNextNc: NC làm tiếp mặc định của hàng sửa đạt ở Gia công + các NC được chọn (chỉ lùi, không tiến).
    //   Máy chủ (HandoverService.SaveFormAsync) dùng đúng các hàm này để ánh xạ lựa chọn → chứng từ, trang dùng để hiện.
    // =====================================================================

    /// <summary>[GN-FORM1] 1 dòng bước 2 của form.</summary>
    public class FormPos
    {
        /// <summary>Mã dòng: PHOI | CHUA | DA | NC:&lt;mã&gt; (GC: chiếc đang chờ NC này) | HELP:&lt;mã&gt; (GC: giao theo NC từ NC này) | LAMHO | TONLOI | TONSUA.</summary>
        public string  Id     { get; set; } = "";
        public string  Label  { get; set; } = "";
        /// <summary>Dòng nhỏ chỉ để xem (HTSP: còn mã nào).</summary>
        public string  Sub    { get; set; } = "";
        /// <summary>Số đang có ở ô = trần của chứng từ lập từ dòng này.</summary>
        public decimal Have   { get; set; }
        /// <summary>Hàng lỗi mới phát hiện (chưa có vụ): báo lỗi lấy từ ô này.</summary>
        public bool    Fresh  { get; set; }
        /// <summary>Báo lỗi: nguồn (PHOI / CHUA / DA) + NC (GC).</summary>
        public string? NgSource { get; set; }
        public string? NgNc   { get; set; }
        /// <summary>Chiếc chưa làm (CHUA / GC chờ NC): tích "Lỗi công đoạn trước" + trả đúng nơi gây lỗi = 1 phiếu Hàng lỗi công đoạn trước.</summary>
        public bool    Unworked { get; set; }
        /// <summary>[GC-LOI-TRUOC-NCDAU 2026-11-10] Dòng này được tích "Lỗi công đoạn trước" (Gia công, Workflow ON: chỉ hàng chưa gia công — xem GcPrevStageOk).</summary>
        public bool    PrevOk { get; set; } = true;
        /// <summary>[N19-KHACH-SAUGC 2026-11-26] Gia công (Workflow ON), hàng ĐÃ gia công: tích "Lỗi công đoạn trước" được nhưng chỉ nơi làm lỗi Khách hàng (phôi khách lỗi
        ///   lộ ra sau gia công — mockup TH1b bước 1). Lỗi do bộ phận trước vẫn chỉ tích ở hàng chưa gia công (GC-LOI-TRUOC-NCDAU). Nguồn: KHÁCH 23/11 (mockup TH1b
        ///   "Đã làm xong NC 1 · chưa làm NC 2" + "☑ Lỗi công đoạn trước · Nơi làm lỗi: Khách hàng", tích Đúng); HÙNG 26/11 04:03 OK.</summary>
        public bool    PrevKhach { get; set; }
        /// <summary>Đã làm xong NC cuối của Gia công (sửa đạt: làm lại NC cuối — câu chờ khách).</summary>
        public bool    IsLast { get; set; }
        /// <summary>Ô đang giữ theo vụ: LOI | SUA | XL ([SUA-XL-GIU] hàng đã sửa chờ trả nơi phát hiện).</summary>
        public string? HeldCell { get; set; }
        /// <summary>Hàng tốt: giao theo NC (làm hộ) từ NC này.</summary>
        public string? HelpFrom { get; set; }
        /// <summary>[N20-O-NC] Chữ NC giao (NC kế tiếp + máy) của dòng giao theo NC — ô "Giao làm NC" ở form.</summary>
        public string  HelpTo { get; set; } = "";
        /// <summary>Hàng tốt: hàng Gia công giao theo NC đang giữ → trả về Gia công.</summary>
        public bool    LamHo  { get; set; }
        /// <summary>[KTT-PHOILOI 2026-11-12] HTSP hàng lỗi: phôi lỗi Taro phát hiện khi đang làm hàng đoạn đầu chuỗi (Kho giao thẳng) → chỉ trả Kho.</summary>
        public bool    TaroPhoi { get; set; }
        /// <summary>[N21-NGW 2026-11-25] Số HIỆN ở bước 2 ("có n") khi khác trần: dòng "NG ở WTS chưa báo lỗi" hiện NG chưa báo; Have = trần báo lỗi
        ///   (NG chưa báo + hàng đã làm xong chưa giao — báo dư lấy từ đây). null = hiện Have.</summary>
        public decimal? Show { get; set; }
        /// <summary>[N21-NGW] Dòng NG ở WTS Taro làm hộ chưa báo lỗi (hàng Gia công giao theo NC): báo lỗi rồi chỉ trả Gia công ô Hàng lỗi.</summary>
        public bool    LamHoNgW { get; set; }
    }

    public static class HandoverForm
    {
        public const string Tot = "TOT";
        public const string Loi = "LOI";

        // Bước 3 — làm gì
        public const string AGiao   = "GIAO";     // giao nhóm khác
        public const string ASua    = "SUA";      // sửa tại nhóm (Kết quả sửa)
        public const string AGiu    = "GIU";      // chỉ báo lỗi, giữ lại
        public const string AHuy    = "HUY";      // huỷ
        public const string AKhach  = "KHACH";    // trả khách
        public const string ATraLai = "TRALAI";   // Tồn hàng sửa: trả lại nơi gửi (chưa sửa được) → ô Hàng lỗi bên kia
        public const string ASuaXong = "SUAXONG"; // Tồn hàng sửa: sửa xong, trả nơi gửi → ô Hàng lỗi đã xử lý bên kia ((a) Hùng 17:35)
        public const string AXxn    = "XXN";      // [XXN-KH 2026-12-13] nút "Xin xác nhận KH (XXN)" — tách khỏi nút Sửa (Hùng 12/12 16:06, khách Câu hỏi 8)
        /// <summary>[XXN-KH] Lựa chọn mục XXN gửi máy chủ (FormGiaoRequest.XxnOpt): 1 OK · 3a sửa xong rồi XXN (chờ khách 8.1) · 3b không sửa, chỉ XXN sau gia công.
        ///   "2 · NG" = nút Trả khách (trang gửi Action KHACH).</summary>
        public const string XxnOk = "OK", XxnNg = "NG", XxnSauA = "SAU_A", XxnSauB = "SAU_B";

        // Bước 4 — giao hàng lỗi: trả nơi gây lỗi (ô Hàng lỗi) / gửi nhờ sửa (ô Hàng sửa)
        public const string PTra = "TRA";
        public const string PNho = "NHO";

        public const int NcReasonMin = 3;

        // ================================================================
        // Chuỗi NC Gia công (đúng thứ tự sổ: dòng ảo @VAO + NC chính, NC máy loại trừ giữ để ghi chữ)
        // ================================================================
        public record GcNode(string Code, bool Excluded, string? Machine);

        /// <summary>Chuỗi Gia công từ sổ đã tính (row.G("GC").Steps — đã có @VAO khi NC đầu là máy loại trừ).</summary>
        public static List<GcNode> GcChain(LedgerRow row)
            => row.G("GC").Steps.Select(s => new GcNode(s.Code, s.IsExcluded, s.Machine)).ToList();

        /// <summary>Chuỗi Gia công từ đầu vào sổ (cùng luật BuildGcSteps: NC chính theo StepOrder, @VAO khi NC đầu là máy loại trừ).</summary>
        public static List<GcNode> GcChain(LedgerInput inp)
        {
            var all = inp.GcSteps.Where(s => !s.IsBackup).OrderBy(s => s.StepOrder).ToList();
            var list = new List<GcNode>();
            if (all.Count > 0 && all[0].IsExcluded && all.Any(s => !s.IsExcluded))
                list.Add(new GcNode(HandoverLedgerService.VaoCode, false, null));
            list.AddRange(all.Select(s => new GcNode(s.NC, s.IsExcluded, s.Machine)));
            return list;
        }

        static string Nc(string code) => HandoverLedgerService.NcName(code);

        static string ExclText(GcNode n) => Nc(n.Code) + " (máy loại trừ" + (string.IsNullOrEmpty(n.Machine) ? "" : " " + n.Machine) + ", làm hộ)";

        /// <summary>
        /// [K3] Chữ bước của chiếc đang CHỜ NC <paramref name="code"/> ở Gia công:
        /// "Vừa nhận, chưa làm NC1" · "Đã làm xong NC1 · chưa làm NC2" · "Nhận vào (chưa qua NC)".
        /// </summary>
        public static string GcStageText(List<GcNode> chain, string? code)
        {
            if (string.IsNullOrEmpty(code)) return "Gia công";
            if (HandoverLedgerService.IsVao(code)) return HandoverLedgerService.VaoLabel;
            var i = chain.FindIndex(n => string.Equals(n.Code, code, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return "chưa làm " + Nc(code);
            var p = i > 0 ? chain[i - 1] : null;
            if (p == null || HandoverLedgerService.IsVao(p.Code)) return "Vừa nhận, chưa làm " + Nc(chain[i].Code);
            return "Đã làm xong " + (p.Excluded ? ExclText(p) : Nc(p.Code)) + " · chưa làm " + Nc(chain[i].Code);
        }

        /// <summary>[K3] "Đã làm xong NC3 (NC cuối) · chưa giao".</summary>
        public static string GcDoneText(List<GcNode> chain)
        {
            var last = chain.LastOrDefault(n => !n.Excluded && !HandoverLedgerService.IsVao(n.Code));
            return last == null ? "Đã làm xong · chưa giao" : "Đã làm xong " + Nc(last.Code) + " (NC cuối) · chưa giao";
        }

        /// <summary>Dòng hàng tốt giao theo NC từ NC <paramref name="code"/>: chữ theo chiếc đang nằm sau NC đó.</summary>
        // [N20-O-NC 2026-11-23] Dòng giao theo NC ghi rõ NC giao + máy ("Đã làm xong NC2 · giao làm NC3 trên máy H01 (máy loại trừ)");
        //   ô "Giao làm NC" ở Chi tiết (GiaoXuLyModal) đọc chữ HelpToText — cùng 1 nguồn, không thêm luật. Trước: "· chờ giao làm NC3 (máy loại trừ H01)" /
        //   "· chưa làm NC3" — khách TH8 báo "chưa có phần chọn NC giao". Nguồn: KHÁCH 23/11 (mockup TH8 "muốn thêm ô chọn NC giao riêng"); HÙNG 23/11 16:24 (N20).
        static string HelpText(List<GcNode> chain, string code)
        {
            var head = HandoverLedgerService.IsVao(code) ? HandoverLedgerService.VaoLabel : "Đã làm xong " + Nc(code);
            var to = HelpToText(chain, code);
            return to == "" ? head : head + " · giao làm " + to;
        }

        /// <summary>[N20-O-NC] NC giao của dòng giao theo NC từ <paramref name="code"/> (NC kế tiếp): "NC3 trên máy H01 (máy loại trừ)" · "NC3 (nhóm khác làm)" · "" (không có NC sau).</summary>
        public static string HelpToText(List<GcNode> chain, string code)
        {
            var i = chain.FindIndex(n => n.Code == code);
            var next = i >= 0 && i + 1 < chain.Count ? chain[i + 1] : null;
            if (next == null) return "";
            return next.Excluded ? Nc(next.Code) + (string.IsNullOrEmpty(next.Machine) ? "" : " trên máy " + next.Machine) + " (máy loại trừ)"
                                 : Nc(next.Code) + " (nhóm khác làm)";
        }

        /// <summary>[K3] Chữ 2 dòng chính của nhóm không phải Gia công: (chưa xong, đã xong).</summary>
        public static (string Chua, string Da) GroupStageText(string group) => group switch
        {
            "HTSP" => ("Chưa làm xong (gồm cả đang làm dở)", "Đã làm xong · chưa giao"),
            "KCS"  => ("Chưa kiểm xong", "Đã kiểm xong · chưa giao"),
            "PKG"  => ("Chưa đóng gói xong", "Đã đóng gói · chưa giao"),
            "GC"   => ("Chưa gia công xong", "Đã làm xong · chưa giao"),   // Gia công chưa có snapshot NC
            _      => ("Chưa làm xong", "Đã làm xong · chưa giao")
        };

        public const string TonLoiText = "Đang ở Tồn hàng lỗi (đã có vụ)";
        public const string TonSuaText = "Đang ở Tồn hàng sửa (nhóm khác gửi nhờ sửa)";
        public const string LamHoText  = "Đang giữ hàng Gia công giao theo NC (làm hộ)";
        public const string LamHoLoiText = "Hàng làm hộ bị lỗi (Taro làm hộ NG, đã có vụ)";   // [TARO-LAMHO-NC]
        public const string TonXlText   = "Hàng đã sửa — chờ trả nơi phát hiện lỗi";          // [SUA-XL-GIU]
        public const string TonXlLoiText = "Hàng đã sửa bị hỏng lại (đang giữ chờ trả)";       // [XL-TRA-LAI]
        public const string NgWText     = "NG ở WTS chưa báo lỗi";                             // [N21-NGW] chữ mockup TH10 bước 2

        static decimal Pos0(decimal v) => Math.Max(0, v);

        /// <summary>
        /// [GN-FORM1] Các dòng bước 2. <paramref name="good"/> = Hàng tốt (bước 1). Số = trần chứng từ lập từ dòng đó (đúng hàm trần của sổ).
        /// Không đổi: dòng nào có số 0 vẫn hiện (khoá) cho người dùng thấy hàng đang không ở đó.
        /// </summary>
        public static List<FormPos> FormPositions(LedgerRow row, string group, bool good)
        {
            var G = row.G(group);
            var list = new List<FormPos>();
            if (good)
            {
                if (group == "KHO")
                    list.Add(new FormPos { Id = "PHOI", Label = "Phôi còn (chưa giao)", Have = Pos0(G.ConGiao) });
                else if (group == "GC" && G.Steps.Any(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code)))
                {
                    var chain = GcChain(row);
                    var normals = G.Steps.Where(s => !s.IsExcluded).ToList();
                    var lastNormal = normals.Last(s => !HandoverLedgerService.IsVao(s.Code));
                    // (a) Hùng 17:35: giữ giao theo NC (làm hộ) — chiếc đã làm xong NC k, giao nhóm khác làm hộ NC sau (trần = IssueCap HelpSend, N3/N4)
                    foreach (var s in normals.Where(s => s.Code != lastNormal.Code))
                    {
                        var cap = HandoverLedgerService.IssueCap(row, "GC", HandoverPurpose.HelpSend, s.Code).Max;
                        list.Add(new FormPos { Id = "HELP:" + s.Code, Label = HelpText(chain, s.Code), Sub = "giao theo NC cho nhóm khác làm hộ",   // [N20-GHICHU] bỏ "(ghi chú bắt buộc)"
                                               Have = Pos0(cap), HelpFrom = s.Code, HelpTo = HelpToText(chain, s.Code) });
                    }
                    list.Add(new FormPos { Id = "DA", Label = GcDoneText(chain), Have = Pos0(G.ConGiao), IsLast = true });
                }
                else
                    list.Add(new FormPos { Id = "DA", Label = GroupStageText(group).Da, Have = Pos0(G.ConGiao) });
                if (group != "GC" && G.LamHoGiu != 0)
                {
                    // [TARO-LAMHO-NC] số = trần trả hàng tốt (trừ chiếc làm hộ bị lỗi; câu 1: ≤ OK bộ Taro đoạn, NC nhận mặc định = NC sau đoạn)
                    var taroRuns = row.LamHoRuns.Where(r => r.HasTaro).ToList();
                    var defNc = group == "HTSP" && taroRuns.Count == 1 ? taroRuns[0].NextNc : null;
                    // nhiều đoạn Taro: số lớn nhất trả được vào 1 NC thường (mỗi NC có trần riêng — rà vòng 2 L2)
                    // PO có Taro làm hộ: số lớn nhất trả được vào 1 NC thường (mỗi NC có trần riêng; hàng đoạn khác / không thuộc đoạn — rà vòng 2 L2, vòng 3 T1)
                    var cap = taroRuns.Count == 0 ? HandoverLedgerService.IssueCap(row, group, HandoverPurpose.HelpReturn, null, null, defNc).Max
                            : row.G("GC").Steps.Where(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code))
                                 .Select(s => HandoverLedgerService.IssueCap(row, group, HandoverPurpose.HelpReturn, null, null, s.Code).Max).DefaultIfEmpty(0).Max();
                    list.Add(new FormPos { Id = "LAMHO", Label = LamHoText, Sub = "trả về Gia công, chọn NC nhận vào" + (defNc != null ? $" (Taro làm hộ xong bộ → {HandoverLedgerService.NcName(defNc)})" : ""),
                                           Have = Pos0(cap), LamHo = true });
                }
                if (G.XlGiu != 0)   // [SUA-XL-GIU] hàng đã sửa đạt giữ vụ → giao tiếp về nơi phát hiện, vào ô Hàng lỗi đã xử lý
                    list.Add(new FormPos { Id = "TONXL", Label = TonXlText, Sub = "không ghi WTS số lượng — giao về nơi phát hiện (hoặc nhóm cần làm lại công đoạn trước đó)",
                                           Have = Pos0(G.XlGiu), HeldCell = HandoverCell.Xl });
                return list;
            }

            // Hàng lỗi
            if (group == "KHO")
                list.Add(new FormPos { Id = "PHOI", Label = "Phôi còn (chưa giao)", Have = Pos0(G.ConGiao), Fresh = true, NgSource = HandoverNgSource.Phoi });
            else if (group == "GC" && G.Steps.Any(s => !s.IsExcluded))
            {
                var chain = GcChain(row);
                foreach (var s in G.Steps.Where(s => !s.IsExcluded && s.Waiting != null))
                {
                    var cap = HandoverLedgerService.NgReportCap(row, "GC", HandoverNgSource.Chua, s.Code).Max;
                    var unw = !row.ApplyWorkflow || GcPrevStageOk(row, s.Code);   // [GC-LOI-TRUOC-NCDAU] Workflow ON: chỉ hàng chưa gia công
                    list.Add(new FormPos { Id = "NC:" + s.Code, Label = GcStageText(chain, s.Code), Have = Pos0(cap),
                                           Fresh = true, NgSource = HandoverNgSource.Chua, NgNc = s.Code, Unworked = unw, PrevOk = true, PrevKhach = !unw });   // [N19-KHACH-SAUGC] trước: PrevOk = unw
                }
                list.Add(new FormPos { Id = "DA", Label = GcDoneText(chain), Have = Pos0(G.ConGiao), Fresh = true, NgSource = HandoverNgSource.Da, IsLast = true,
                                       PrevOk = true, PrevKhach = row.ApplyWorkflow });   // [GC-LOI-TRUOC-NCDAU] đã làm xong NC cuối: lỗi là của Gia công · [N19-KHACH-SAUGC] trừ phôi khách lỗi (nơi làm lỗi Khách hàng) — trước: PrevOk = !row.ApplyWorkflow
            }
            else
            {
                var (chua, da) = GroupStageText(group);
                list.Add(new FormPos { Id = "CHUA", Label = chua, Sub = group == "HTSP" ? HtspSub(G) : "", Have = Pos0(G.ChuaLam),
                                       Fresh = true, NgSource = HandoverNgSource.Chua, Unworked = true });
                list.Add(new FormPos { Id = "DA", Label = da, Have = Pos0(G.ConGiao), Fresh = true, NgSource = HandoverNgSource.Da, IsLast = group == "GC" });
            }
            // [N21-NGW 2026-11-25] "NG ở WTS chưa báo lỗi" (WTS không tự sinh mã vụ): báo lỗi ở đây (chọn nơi làm lỗi + loại lỗi → mã vụ) rồi 6 nút như mọi hàng lỗi mới.
            //   Gia công: mỗi NC có NG chưa báo 1 dòng (NC đã gia công → Workflow ON không tích "Lỗi công đoạn trước", như "đã làm xong"); nhóm khác 1 dòng;
            //   HTSP hàng Taro làm hộ: mỗi đoạn 1 dòng. Số hiện = NG chưa báo; trần (Have) = + hàng đã làm xong chưa giao (báo dư). Chỉ hiện khi còn NG chưa báo.
            //   Nguồn: KHÁCH 23/11 (mockup TH10 bước 2 "NG ở WTS chưa báo lỗi · có 5"; chat 16:19 câu 2); HÙNG 23/11 16:24 (N21) + 25/11 16:27.
            if (group != "KHO")
            {
                var lastN = group == "GC" ? G.Steps.LastOrDefault(x => !x.IsExcluded && !HandoverLedgerService.IsVao(x.Code))?.Code : null;
                foreach (var kv in row.NgPend.Where(x => x.Key.StartsWith(group + "|", StringComparison.OrdinalIgnoreCase) && x.Value > 0)
                                             .OrderBy(x => group == "GC" ? G.Steps.FindIndex(st => string.Equals(st.Code, x.Key[(group.Length + 1)..], StringComparison.OrdinalIgnoreCase)) : 0))
                {
                    var nk = kv.Key[(group.Length + 1)..];
                    var cap = HandoverLedgerService.NgWCap(row, group, nk == "" ? null : nk).Max;
                    list.Add(new FormPos
                    {
                        Id = "NGW:" + nk, Label = NgWText + (nk == "" ? "" : " · " + Nc(nk)), Show = kv.Value, Have = Pos0(cap),
                        Sub = cap > kv.Value ? $"báo thêm thì trừ vào hàng đã làm xong chưa giao (báo được tối đa {cap:0.##})" : "",
                        Fresh = true, NgSource = HandoverNgSource.NgW, NgNc = nk == "" ? null : nk, Unworked = false,
                        PrevOk = group != "GC" || !row.ApplyWorkflow, IsLast = group == "GC" && (nk == "" || string.Equals(nk, lastN, StringComparison.OrdinalIgnoreCase)),
                    });
                }
                if (group == "HTSP")
                    foreach (var r in row.LamHoRuns.Where(r => row.LamHoNgPend.TryGetValue(r.Key, out var v) && v > 0))
                    {
                        var cap = HandoverLedgerService.NgWCap(row, group, r.Key).Max;
                        list.Add(new FormPos
                        {
                            Id = "NGWLH:" + r.Key, Label = $"NG ở WTS Taro làm hộ {string.Join(", ", r.Ncs.Select(Nc))} chưa báo lỗi", Show = row.LamHoNgPend[r.Key], Have = Pos0(cap),
                            Sub = "hàng Gia công giao theo NC — báo lỗi rồi trả Gia công ô Hàng lỗi", Fresh = true, NgSource = HandoverNgSource.NgW, NgNc = r.Key,
                            Unworked = false, PrevOk = true, LamHoNgW = true,
                        });
                    }
            }
            // [KTT-PHOILOI 2026-11-12] HTSP, PO có đoạn Taro đầu chuỗi (Kho giao thẳng Taro): phôi lỗi Taro phát hiện khi đang làm (chưa xong bộ Taro)
            //   → tích "Lỗi công đoạn trước" (nơi gây lỗi Khách hàng, tự điền) → 1 phiếu trả thẳng Kho ô Hàng lỗi. Chiếc Taro làm hỏng: ghi NG ở WTS Taro (như cũ).
            //   Nguồn: KHÁCH 12/11 (3.3 a = A); HÙNG 12/11 14:00 (B2: chỉ trả Kho).
            if (group == "HTSP" && HandoverLedgerService.KhoTaroRun(row) is { } kr)
                list.Add(new FormPos { Id = "LHKHO", Label = TaroPhoiText(row, kr), Sub = "phôi lỗi (lỗi có sẵn) — trả thẳng Kho ô Hàng lỗi, nơi gây lỗi Khách hàng; chiếc Taro làm hỏng ghi NG ở WTS Taro",
                                       Have = Pos0(HandoverLedgerService.IssueCap(row, "HTSP", HandoverPurpose.NgReturn, HandoverLedgerService.VaoCode).Max),
                                       Unworked = true, PrevOk = true, TaroPhoi = true });
            list.Add(new FormPos { Id = "TONLOI", Label = TonLoiText, Have = Pos0(G.LoiGiu), HeldCell = HandoverCell.Loi });
            list.Add(new FormPos { Id = "TONSUA", Label = TonSuaText, Have = Pos0(G.SuaGiu), HeldCell = HandoverCell.Sua });
            if (G.XlGiu != 0)   // [XL-TRA-LAI] hàng đã sửa bị hỏng lại khi làm lại công đoạn: trả lại vào ô Hàng lỗi (cùng vụ) để sửa lại
                list.Add(new FormPos { Id = "TONXL", Label = TonXlLoiText, Sub = "trả lại vào ô Hàng lỗi của nhóm sửa (cùng vụ)", Have = Pos0(G.XlGiu), HeldCell = HandoverCell.Xl });
            // [TARO-LAMHO-NC] chiếc làm hộ bị lỗi (vụ do nhóm làm hộ gây) nằm trong Tồn hàng giao theo NC → trả Gia công vào ô Hàng lỗi
            var lhNg = row.LamHoNgHeld(group);
            if (group != "GC" && lhNg != 0)
                list.Add(new FormPos { Id = "LAMHOLOI", Label = LamHoLoiText, Sub = "nằm trong Tồn hàng giao theo NC — trả về Gia công vào ô Hàng lỗi", Have = Pos0(lhNg), HeldCell = HandoverCell.LamHo });
            return list;
        }

        /// <summary>[K3] HTSP: "còn Taro 1T: 2 · Bavia 2V: 3 · Rửa 1R: 5" — chỉ xem (N5: thứ tự tự do, không đếm theo bước).</summary>
        static string HtspSub(LedgerGroup G)
        {
            var parts = G.Steps.Where(s => !s.IsPrep && !s.IsExcluded && s.Waiting != null && s.LamHoNc == null)   // [TARO-LAMHO-NC] mã Taro làm hộ không thuộc hàng HTSP
                               .Select(s => $"{s.SubGroup} {s.Code}: {s.Waiting!.Value:0.##}").ToList();
            return parts.Count == 0 ? "" : "còn " + string.Join(" · ", parts);
        }

        // ================================================================
        // [K2] NC làm tiếp của hàng sửa đạt ở Gia công (khách 15:39 "NC2 chứ không phải NC1 hay NC3")
        //   Mặc định = NC của vụ: chiếc lỗi đang chờ NC nào (vụ phát hiện ở Gia công: DetectNC = NC đang chờ / NC chạy hỏng)
        //   thì sửa xong làm tiếp đúng NC đó. Vụ phát hiện ở Gia công lúc đã làm xong NC cuối, hoặc phát hiện SAU Gia công
        //   (HTSP / KCS / Đóng gói) → làm lại NC cuối ((d), chờ khách chốt). Vụ phát hiện ở Kho / phôi / không rõ → như hàng mới (null).
        //   Chỉ cho đổi sang NC ĐỨNG TRƯỚC (làm lại) + bắt lý do; NC sau bị chặn (máy chủ kiểm).
        // ================================================================
        public record NcOpt(string? Code, string Label, bool Default, bool Earlier);

        /// <summary>Các NC thường (không máy loại trừ, không @VAO) của Gia công theo thứ tự.</summary>
        internal static List<string> NormalNcs(LedgerRow row)   // [N19-BU-VU] internal: sổ dùng (BuQuaGc / KhoBuNc)
            => row.G("GC").Steps.Where(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code)).Select(s => s.Code).ToList();

        internal static bool HasVao(LedgerRow row) => row.G("GC").Steps.Any(s => HandoverLedgerService.IsVao(s.Code));

        // ================================================================
        // [GC-LOI-TRUOC-NCDAU 2026-11-10] "Lỗi công đoạn trước" ở Gia công chỉ cho hàng CHƯA gia công.
        //   Nguồn: KHÁCH 10/11 (vòng 1 hỏi tiếp, câu 5a: "hàng lỗi trả về bộ phận trước chỉ phát sinh ở NC đầu / chưa thực hiện cv … hàng đã GC
        //   mà phát sinh lỗi thì là lỗi do BP tự làm ra → cần chọn NC phát sinh lỗi"); HÙNG 10/11 14:02 "khách chốt rồi … làm đi".
        //   Dòng được tích = chờ NC thường đầu tiên của chuỗi (hoặc dòng "Nhận vào" @VAO khi NC đầu là máy loại trừ) và chờ NC ngay SAU máy loại trừ
        //   (hàng làm hộ vừa trả về, Gia công chưa động vào — cùng nguyên tắc "chưa thực hiện cv"). Các NC khác / "đã làm xong NC cuối":
        //   lỗi là của Gia công (đầu ra, ghi NG ở NC phát sinh). Chỉ Workflow ON (OFF họ tự kiểm soát — N7). Không đổi phép tính số.
        // ================================================================
        /// <summary>[N19-KHACH-SAUGC] Lời chặn: hàng đã gia công tích "Lỗi công đoạn trước" mà nơi làm lỗi không phải Khách hàng (Workflow ON).</summary>
        public const string GcPrevKhachMsg = "Gia công, hàng đã gia công: \"Lỗi công đoạn trước\" chỉ chọn nơi làm lỗi Khách hàng (phôi khách lỗi lộ ra sau khi gia công). "
            + "Lỗi do bộ phận trước chỉ tích được ở hàng chưa gia công (chờ NC đầu); không thì để trống (lỗi Gia công).";
        public const string GcPrevMsg = "Gia công: \"Lỗi công đoạn trước\" chỉ dùng cho hàng chưa gia công (chờ NC đầu, hoặc hàng làm hộ trả về chưa làm NC đó). "
                                      + "Hàng đã qua NC mà lỗi là lỗi của Gia công — bỏ tích, báo lỗi ở NC phát sinh.";

        /// <summary>[GC-LOI-TRUOC-NCDAU] Chờ NC <paramref name="nc"/> của Gia công là hàng chưa gia công: NC (không máy loại trừ) đầu tiên của chuỗi
        ///   (gồm @VAO) hoặc NC đứng ngay sau 1 NC máy loại trừ. nc trống / không có trong chuỗi → false.</summary>
        public static bool GcPrevStageOk(LedgerRow row, string? nc)
        {
            if (string.IsNullOrWhiteSpace(nc)) return false;
            var steps = row.G("GC").Steps;
            var i = steps.FindIndex(s => string.Equals(s.Code, nc.Trim(), StringComparison.OrdinalIgnoreCase));
            if (i < 0 || steps[i].IsExcluded) return false;
            var firstNormal = steps.FindIndex(s => !s.IsExcluded);
            return i == firstNormal || (i > 0 && steps[i - 1].IsExcluded);
        }

        // ================================================================
        // [GN-NGUOC-CHAN 2026-11-10] Không giao ngược Hàng mới về bộ phận trước — giao ngược chỉ cho hàng lỗi.
        //   Nguồn: KHÁCH 10/11 (vòng 1 hỏi lại, câu 5: "bộ phận sau giao ngược bộ phận trước thì chỉ có hàng lỗi mới trả ngược lại, chứ hàng mới
        //   ko trả lại"); HÙNG 10/11 14:02. Thứ tự Kho → Gia công → HTSP → KCS → Đóng gói; Đóng gói → Kho (thành phẩm) không phải ngược.
        //   Chỉ Workflow ON (N7). Trước: [GN-ROUTE-FREE] cho giao Hàng mới tới nhóm bất kỳ. Không đổi phép tính số.
        // ================================================================
        public static bool IsBackward(string from, string to)
        {
            if (from == "PKG" && to == "KHO") return false;
            var o = HandoverLedgerService.GroupCodes;
            int a = Array.IndexOf(o, from), b = Array.IndexOf(o, to);
            return a >= 0 && b >= 0 && b < a;
        }

        public static string BackwardMsg(string from, string to)
            => $"Không giao ngược Hàng mới: {HandoverLedgerService.GroupLabel(to)} đứng trước {HandoverLedgerService.GroupLabel(from)} — giao ngược chỉ dùng cho hàng lỗi "
             + "(Lỗi công đoạn trước / gửi nhờ sửa / trả nơi gây lỗi).";

        // ================================================================
        // [KHO-NC-DAU 2026-11-10] Phôi Kho giao Gia công luôn vào NC đầu theo Part Master (không chọn NC khác).
        //   Nguồn: KHÁCH 10/11 (vòng 1 câu 5 chọn A + hỏi lại câu 5 "Kho giao luôn là NC đầu"); HÙNG 10/11 14:02.
        //   NC đầu = NC thường đầu tiên; NC đầu là máy loại trừ (có dòng @VAO) → không chọn NC (hàng tự nằm ở "Nhận vào").
        //   Áp cho hàng "như hàng mới" (phôi, vụ của phôi / Kho / không rõ — CaseNextNc = null); hàng của vụ đã qua Gia công (CaseNextNc có NC)
        //   giữ luật NC làm tiếp K2. Chỉ Workflow ON (N7). Không đổi phép tính số.
        // ================================================================
        /// <summary>[N19-BU-VU 2026-11-26] NC nhận của phiếu Kho → Gia công phôi bù theo mã vụ: như phôi (KHO-NC-DAU) — NC đầu; NC đầu là máy loại trừ → không NC
        ///   (hàng nằm ở dòng "Nhận vào"); PO không có NC → không NC. Mockup TH1b bước 4 "Làm từ NC 1". Nguồn: KHÁCH 23/11 (TH1b Cách A); HÙNG 26/11 03:49 OK.</summary>
        public static string? KhoBuNc(LedgerRow row) => HasVao(row) ? null : NormalNcs(row).FirstOrDefault();

        /// <summary>[N19-BU-VU] Lời chặn phiếu Hàng mới thường của Kho lấy vào phần phôi bù chờ giao theo mã vụ (Workflow ON). Dùng chung máy chủ + form.</summary>
        /// <summary>[N19-BU-VU] Chữ chung của BuVuHoldMsg (form sửa Kho nhận ra lời giữ chỗ).</summary>
        public const string BuVuHoldKey = "phải giao Gia công theo mã vụ";

        public static string BuVuHoldMsg(LedgerRow row)
        {
            var cs = HandoverLedgerService.BuVuCases(row);
            var hold = cs.Sum(c => HandoverLedgerService.BuVuCho(row, c));
            return $"Kho còn {hold:0.##} phôi khách gửi bù cho chiếc lỗi đã qua Gia công ({string.Join(", ", cs.Select(c => $"{c.No} {HandoverLedgerService.BuVuCho(row, c):0.##}"))}) — "
                 + $"{BuVuHoldKey} (chọn ô \"Bù cho mã vụ\"). Phôi thường còn giao tối đa {HandoverLedgerService.KhoMoiThuongCap(row):0.##}.";
        }

        public static bool KhoNcOk(LedgerRow row, string? toNc)
        {
            if (string.IsNullOrWhiteSpace(toNc)) return true;
            if (HasVao(row)) return false;
            var ncs = NormalNcs(row);
            return ncs.Count > 0 && string.Equals(ncs[0], toNc.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // ================================================================
        // [KHO-TARO-THANG 2026-11-12] NC đầu Gia công là máy loại trừ có Taro: Kho giao phôi THẲNG cho Taro (HTSP), chọn sẵn Taro NC đầu.
        //   Nguồn: KHÁCH 10/11 (hỏi lại 3.3 B) + 12/11 file Word (b = A: Kho chỉ giao Taro); HÙNG 12/11 14:00 (B1: Workflow OFF Kho vẫn giao Gia công
        //   "Nhận vào" được — form cảnh báo). Chữ chỉ để hiện; máy chủ: HandoverService [KHO-TARO-THANG][KTT-CHI-TARO].
        // ================================================================
        static string TaroRunNcs(LedgerRow row, LedgerLamHoRun kr)
            => string.Join(", ", kr.Ncs.Select(n => Nc(n) + (row.G("GC").Steps.FirstOrDefault(s => s.Code == n)?.Machine is { Length: > 0 } m ? $" (máy loại trừ {m})" : " (máy loại trừ)")));

        /// <summary>[KHO-TARO-THANG] Chữ nhóm nhận khi Kho giao thẳng Taro: "Taro — làm NC01 (máy loại trừ H04)".</summary>
        public static string KhoTaroText(LedgerRow row)
            => HandoverLedgerService.KhoTaroRun(row) is { } kr ? "Taro — làm " + TaroRunNcs(row, kr) : "Taro";

        /// <summary>[KTT-PHOILOI] Chữ dòng bước 2 của HTSP: hàng Kho giao thẳng chưa làm xong Taro.</summary>
        static string TaroPhoiText(LedgerRow row, LedgerLamHoRun kr) => "Hàng giao theo NC chưa làm xong Taro " + string.Join(", ", kr.Ncs.Select(Nc)) + " (NC đầu)";

        /// <summary>[KTT-CHI-TARO] Lời chặn Kho → Gia công / HTSP Hàng mới khi NC đầu là Taro (Workflow ON).</summary>
        public static string KhoTaroOnlyMsg(LedgerRow row)
            => "NC đầu Gia công là Taro (" + (HandoverLedgerService.KhoTaroRun(row) is { } kr ? TaroRunNcs(row, kr) : "máy loại trừ")
             + "): Kho giao phôi thẳng cho Taro (nhóm nhận HTSP — \"" + HandoverLedgerService.KhoTaroLabel + "\"), không giao Gia công / giao HTSP Hàng mới (Workflow ON).";

        /// <summary>[KHO-TARO-THANG] Cảnh báo trên form khi Workflow OFF mà Kho chọn giao Gia công (đường cũ "Nhận vào").</summary>
        public static string KhoTaroOffWarn(LedgerRow row)
            => "NC đầu Gia công là Taro: nên giao thẳng Taro (nhóm nhận HTSP). Workflow OFF vẫn lưu được — phôi vào Gia công \"" + HandoverLedgerService.VaoLabel + "\", Gia công phải giao theo NC cho Taro.";

        public static string KhoNcMsg(LedgerRow row)
            => "Kho giao phôi cho Gia công luôn vào NC đầu theo Part Master"
             + (HasVao(row) ? $" (NC đầu là máy loại trừ: hàng vào \"{HandoverLedgerService.VaoLabel}\")" : NormalNcs(row) is { Count: > 0 } n ? $" ({Nc(n[0])})" : "")
             + " — không chọn NC khác.";

        // ================================================================
        // [GC-HTSP-NC-HIEN 2026-11-10] Gia công xong (NC thường cuối) mà sau đó còn NC máy loại trừ (Taro làm ở HTSP như việc thường — câu 4):
        //   phiếu Gia công → HTSP hiện "để làm NC5 (Taro)". Chỉ hiển thị, không lưu, không đổi phép tính số.
        //   Nguồn: KHÁCH 10/11 (vòng 1 hỏi tiếp, câu 5b chọn B); HÙNG 10/11 14:02.
        // ================================================================
        public static string? TailExclText(LedgerRow row)
        {
            var steps = row.G("GC").Steps;
            var lastNormal = steps.FindLastIndex(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code));
            if (lastNormal < 0) return null;
            var tail = steps.Skip(lastNormal + 1).Where(s => s.IsExcluded).Select(s => Nc(s.Code)).ToList();
            if (tail.Count == 0) return null;
            var taro = row.G("HTSP").Steps.Any(s => s.Pg == "TARO" && !s.IsPrep);   // rà độc lập Gói 13 Thấp 4: PO cũ không có dòng Taro → không ghi "(Taro)"
            return $"để làm {string.Join(", ", tail)}" + (taro ? " (Taro)" : "");
        }

        /// <summary>Vị trí trên chuỗi: null (như hàng mới) = trước NC đầu (có @VAO) hoặc = NC đầu (không có @VAO).</summary>
        static int NcIdx(LedgerRow row, List<string> ncs, string? code)
        {
            if (string.IsNullOrEmpty(code)) return HasVao(row) ? -1 : 0;
            var i = ncs.FindIndex(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? int.MinValue : i;
        }

        /// <summary>NC chính của mã WTS (máy đồng dạng gộp về NC chính — N2).</summary>
        static string MainNc(LedgerRow row, string code)
            => row.CodeMain.TryGetValue("GC|" + code, out var m) ? m : code;

        /// <summary>[K2] NC làm tiếp mặc định cho hàng sửa đạt của vụ (Gia công). null = như hàng mới.</summary>
        /// <param name="holder">Nhóm đang giữ hàng (chỉ dùng cho hàng lỗi cũ vụ 0).</param>
        public static string? CaseNextNc(LedgerRow row, long caseId, string? holder = null)
        {
            var ncs = NormalNcs(row);
            if (ncs.Count == 0) return null;
            // [GN-FORM1] rà độc lập V2 + vòng 2 C1 + vòng 3 C1b: hàng lỗi cũ chưa có mã vụ — không có chứng từ cho biết đã qua NC nào:
            //   nhóm nào giữ cũng có thể là phôi Kho gửi sang (rà vòng 4 V1: phôi cũ Kho → HTSP → Gia công vào NC cuối) → luôn như hàng mới,
            //   và vì không có mốc nên cho chọn NC khác (kể cả NC sau) kèm lý do — xem CheckNextNc(free). Không bao giờ tự bỏ qua NC. (chờ Hùng chốt)
            //   Trước vòng 3: Gia công giữ → NC cuối → phôi lỗi cũ Kho gửi Gia công sửa, sửa đạt vào chờ NC cuối, bỏ qua mọi NC.
            //   holder giữ lại tham số (chỗ gọi đã truyền) để Hùng đổi luật theo nhóm giữ nếu muốn.
            if (caseId == 0) return null;
            if (!row.Cases.TryGetValue(caseId, out var cs) || caseId < 0) return null;
            return CaseNextNc(ncs, cs.DetectGroup, cs.DetectNc, cs.Origin, cs.Cause, cs.HelpFromNc, row);
        }

        /// <summary>[K2] Như trên, cho vụ vừa sinh trong cùng lần lưu (chưa có trong sổ đã đọc).</summary>
        public static string? CaseNextNc(LedgerRow row, string? detectGroup, string? detectNc, string? origin)
            => NormalNcs(row) is var ncs && ncs.Count > 0 ? CaseNextNc(ncs, detectGroup, detectNc, origin, null, null, row) : null;

        static string? CaseNextNc(List<string> ncs, string? detectGroup, string? detectNc, string? origin, string? cause, string? helpFrom, LedgerRow row)
        {
            // [GN-FORM1] rà độc lập V1: vụ sinh lúc nhóm làm hộ đếm NG khi nhận hàng Gia công giao theo NC từ NC k → làm tiếp NC ngay sau k
            //   (NC đó là máy loại trừ thì làm lại từ NC k — chưa có chỗ đặt hàng "chờ giao làm hộ", không bỏ qua công đoạn)
            if (!string.IsNullOrEmpty(helpFrom))
            {
                var chain = row.G("GC").Steps;
                var i = chain.FindIndex(x => string.Equals(x.Code, helpFrom, StringComparison.OrdinalIgnoreCase));
                var next = i >= 0 && i + 1 < chain.Count ? chain[i + 1] : null;
                if (next != null && !next.IsExcluded && !HandoverLedgerService.IsVao(next.Code)) return next.Code;
                if (HandoverLedgerService.IsVao(helpFrom)) return null;
                return ncs.FirstOrDefault(c => string.Equals(c, helpFrom, StringComparison.OrdinalIgnoreCase));
            }
            switch (detectGroup)
            {
                case "GC":
                    if (string.IsNullOrWhiteSpace(detectNc))
                    {
                        if (origin == NgOrigin.BaoLoi) return ncs.Last();   // báo lỗi từ "đã làm xong NC cuối" → làm lại NC cuối (d)
                        // [GN-FORM1] rà độc lập V2: NG lúc nhận / nhận vào ô Hàng lỗi hàng từ nhóm SAU Gia công (đã xong NC cuối) → NC cuối;
                        //   từ Kho / phôi / không rõ → như hàng mới
                        return cause is "HTSP" or "KCS" or "PKG" ? ncs.Last() : null;
                    }
                    if (HandoverLedgerService.IsVao(detectNc)) return null;
                    var m = MainNc(row, detectNc.Trim());
                    var hit = ncs.FirstOrDefault(c => string.Equals(c, m, StringComparison.OrdinalIgnoreCase));
                    return hit;   // NC không còn trong quy trình / máy loại trừ → như hàng mới
                case "HTSP":
                case "KCS":
                case "PKG":
                    return ncs.Last();   // (d) vụ phát hiện sau Gia công, gửi về Gia công sửa → làm lại NC cuối (chờ khách chốt)
                case "KHO":
                    // [GN-FORM1] rà độc lập vòng 2 V-a: Kho phát hiện lỗi ở hàng do Gia công / nhóm sau giao về (đã xong NC cuối) → NC cuối;
                    //   phôi / khách / không rõ → như hàng mới. Trước: luôn như hàng mới → sửa đạt chọn NC cuối bị chặn oan.
                    return cause is "GC" or "HTSP" or "KCS" or "PKG" ? ncs.Last() : null;
                default:
                    return null;         // Kho / phôi / không rõ → như hàng mới
            }
        }

        // ================================================================
        // [SUA-XL-GIU 2026-11-10] ĐÍCH HÀNG SỬA ĐẠT (Kết quả sửa) — khách: sửa xong không quay lại NC, nhóm đã làm xong chiếc thì nhận là đã làm.
        //   Nguồn: KHÁCH 10/11 vòng 1 (docx câu 2, hỏi lại 2.2 A, hỏi tiếp 2.1 A "mọi trường hợp sửa đều không quay lại NC"); HÙNG 10/11 19:22.
        //   Trả: RepXong (nhóm sửa đã làm xong chiếc trước lúc phát hiện) · RepOk (Gia công làm hỏng ở NC k — [SUA-OK-NC]) · NC (Gia công: chờ NC đó, như K2)
        //   · null (như hàng mới / nhóm khác: như cũ). Vụ làm hộ / hàng cũ chưa mã vụ / phát hiện ở Kho (N9 chưa chốt): như cũ.
        // ================================================================
        public static string? RepairTarget(LedgerRow row, long caseId, string group)
        {
            if (caseId <= 0 || !row.Cases.TryGetValue(caseId, out var cs) || cs.IsLamHo || !string.IsNullOrEmpty(cs.HelpFromNc))
                return group == "GC" ? CaseNextNc(row, caseId, group) : null;
            if (TuSuaMoi(row, cs, group)) return HandoverLedgerService.RepTot;   // [PH1112D-TU-SUA-MOI] trước khi xét @XONG
            return RepairTarget(row, group, cs.DetectGroup, cs.DetectNc, cs.Origin, cs.Cause, cs.FromDa)
                   ?? (group == "GC" ? CaseNextNc(row, caseId, group) : null);
        }

        /// <summary>[PH1112D-TU-SUA-MOI 2026-12-12] Bên giao là bộ phận sản xuất tự sửa chiếc bên nhận KHÔNG nhận lúc nhận: vụ sinh lúc nhận (NgOrigin.Nhan — phiếu không mang vụ:
        ///   Hàng mới / thành phẩm…), có chặng "KN" (lần nhận kiểu mới, không phiếu trả tự lập) mà bên giao là <paramref name="group"/>. Gia công cần có NC thường (đích = xong NC cuối).
        ///   Đạt → hàng tốt của bên giao ("@TOT": Đã làm chưa giao), giao lại bằng phiếu Hàng mới — như Kho (TH3). Kho giữ luật Kho (RepairTarget Kho: vụ lúc nhận → phôi còn).
        ///   Vụ lúc nhận kiểu cũ (có phiếu trả tự lập — chiếc đã về bên giao bằng phiếu) / vụ báo lỗi / vụ làm hộ: như cũ.
        ///   Nguồn: KHÁCH 11/12 20:00 (mockup PH1112_TuSua cách B "giống Kho cho đồng bộ"); HÙNG 12/12 07:57.</summary>
        ///   [PH1112D-TU-SUA-MOI rà độc lập T-1] chỉ chặng "không nhận" của PHIẾU SINH VỤ (chặng "PS" cùng phiếu, bên giao = group) — trước: chặng KN bất kỳ của group
        ///   → nhóm sửa giúp mà phiếu hàng đã sửa (ô Hàng lỗi đã xử lý, mang vụ) của nó bị bên nhận không nhận cũng thành @TOT (Đã làm cho chiếc chưa qua NC).
        public static bool TuSuaMoi(LedgerRow row, LedgerCase cs, string group)
            => HandoverLedgerService.ProdIdx(group) > 0 && cs.Origin == NgOrigin.Nhan && !cs.IsLamHo && string.IsNullOrEmpty(cs.HelpFromNc)
               && cs.Hops.Any(p => p.Kind == "PS" && p.Other == group && cs.Hops.Any(h => h.Kind == "KN" && h.Group == group && h.RefId == p.RefId))
               && (group != "GC" || NormalNcs(row).Count > 0);

        /// <summary>[SUA-XL-GIU] Như trên cho vụ vừa sinh trong cùng lần lưu (báo lỗi trên form): null = theo luật NC cũ (CaseNextNc).</summary>
        public static string? RepairTarget(LedgerRow row, string group, string? detectGroup, string? detectNc, string? origin, string? cause, bool fromDa)
        {
            int x = HandoverLedgerService.ProdIdx(group), d = HandoverLedgerService.ProdIdx(detectGroup);
            // [N23-KHO-SUA 2026-11-25] Kho sửa / xác nhận khách hàng của vụ do bộ phận khác phát hiện (TH4: Gia công trả Kho 2 chiếc lỗi, Kho xác nhận khách OK):
            //   đạt vào Tồn hàng lỗi đã xử lý của Kho (dấu @XONG → sổ RepairDest "GIU"), rồi giao về nơi báo lỗi từ ô đó, bên nhận vào ô Hàng lỗi đã xử lý.
            //   Trước: không dấu → đạt thành phôi còn → Kho giao Hàng mới, Gia công nhận Hàng mới (mockup TH4 đánh dấu sai). Kho tự phát hiện (phôi khách) giữ như cũ.
            //   Chứng từ Kho cũ không có dấu → giữ nghĩa cũ. Nguồn: KHÁCH 23/11 (mockup TH4 tích "Kho giao từ ô Hàng lỗi, Gia công nhận ô Hàng lỗi đã xử lý"); HÙNG 23/11 16:24 (N23).
            //   Vụ sinh lúc bên nhận đếm NG khi nhận phiếu (NgOrigin.Nhan — "chiếc bị trả ngay lúc nhận coi như chưa nhận"): như cũ, đạt thành phôi còn rồi giao
            //   Hàng mới (mockup TH3 bước 3 "Gia công chưa từng nhận 2 chiếc này → vào Hàng mới").
            //   [N23-KHO-SUA rà độc lập C1] PO có NC đầu Gia công là Taro: phôi lỗi Taro trả Kho (HTSP phát hiện, nơi gây lỗi Khách hàng — [KTT-PHOILOI]) như cũ →
            //   phôi còn, Kho giao thẳng Taro lại (không giữ ô XL rồi trả HTSP vào Chưa làm — bỏ qua Taro NC đầu). Nguồn: CLAUDE (rà độc lập G-A2 25/11).
            if (group == "KHO")
                return d > 0 && origin != NgOrigin.Nhan && !(detectGroup == "HTSP" && cause == "KHACH" && HandoverLedgerService.KhoTaroRun(row) != null)
                    ? HandoverLedgerService.RepXong : null;
            // [TH23-KHO-NHO 2026-12-11] Kho TỰ phát hiện (phôi còn / báo lỗi ở Kho — không phải chiếc bên kia không nhận lúc giao, không phải lỗi bộ phận sản xuất),
            //   nhờ bộ phận sản xuất sửa: đạt → giữ ô Tồn hàng lỗi đã xử lý của nhóm sửa (sổ RepairDest "GIU") rồi giao về Kho ô Hàng lỗi đã xử lý — Kho nhận = phôi còn.
            //   Trước: không đích → chiếc sửa đạt nằm lại Chưa làm của nhóm sửa (PO 0003822957 VL000331 — HTSP tính như việc của mình). Chứng từ cũ không dấu giữ nghĩa cũ.
            //   Nguồn: KHÁCH 23/11 (mockup TH2 "Sửa đạt → giao đến Kho") + 11/12 (PH1112_TH2 "đúng — lỗi phần mềm"); HÙNG 11/12 14:30 OK bản em hiểu ý 4.
            if (detectGroup == "KHO" && x > 0 && origin is not (NgOrigin.Nhan or NgOrigin.NhanLoi) && cause is not ("GC" or "HTSP" or "KCS" or "PKG"))
                return HandoverLedgerService.RepXong;
            if (x < 0 || d < 0) return null;   // Kho sửa / phát hiện ở Kho: như cũ
            if (group == "GC")
            {
                if (NormalNcs(row).Count == 0) return null;
                if (d > 1 || (d == 1 && string.IsNullOrWhiteSpace(detectNc) && (origin == NgOrigin.BaoLoi || cause is "HTSP" or "KCS" or "PKG")))
                    return HandoverLedgerService.RepXong;   // chiếc đã xong Gia công (phát hiện sau Gia công / ở "đã làm xong NC cuối")
                if (d == 1 && NgOrigin.IsWts(origin) && !string.IsNullOrWhiteSpace(detectNc)   // [N21-NGW] + vụ báo lỗi từ NG ở WTS
                    && NormalNcs(row).Any(c => string.Equals(c, MainNc(row, detectNc.Trim()), StringComparison.OrdinalIgnoreCase)))
                    return HandoverLedgerService.RepOk;     // [SUA-OK-NC] làm hỏng ở NC k: sửa đạt = xong NC k
                return null;
            }
            // [SUA-HO-TRA-NGUOC 2026-11-11] nhóm sửa hộ đứng SAU nơi phát hiện (vd HTSP phát hiện, KCS sửa hộ): cũng đánh dấu @XONG → KCS xác nhận đạt
            //   vào ô Tồn hàng lỗi đã xử lý của nhóm sửa (RepairDest "GIU"), rồi trả NGƯỢC đúng nơi phát hiện (XlToOk). Trước: không dấu → hàng sửa đạt
            //   vào Chưa làm của nhóm sửa (sai đường đi, số vẫn cân). Nguồn: KHÁCH 11/11 ("bộ phận khác sửa hộ xong thì chuyển trả thẳng bộ phận báo lỗi");
            //   HÙNG 11/11 15:34 OK. Chứng từ cũ không dấu giữ nghĩa cũ.
            return x < d || x > d || fromDa ? HandoverLedgerService.RepXong : null;
        }

        /// <summary>[SUA-XL-GIU] Chữ cho người dùng: hàng sửa đạt đi đâu. [N17-KCS-BO 2026-11-23] bỏ "(KCS xác nhận)" — sửa đạt không cần KCS.</summary>
        public static string RepairTargetText(LedgerRow row, string group, string? target, string? detectGroup)
        {
            if (target == HandoverLedgerService.RepOk) return "Sửa đạt tính là xong NC của chiếc lỗi — không ghi WTS lại, giờ sửa ghi \"Việc không làm ra SP\".";
            if (target == HandoverLedgerService.RepTot)   // [PH1112D-TU-SUA-MOI] chưa giao: đạt vào Đã làm chưa giao (Gia công: xong NC cuối)
                return $"Bên nhận chưa từng nhận chiếc này (lỗi lúc nhận): sửa đạt là hàng tốt của {HandoverLedgerService.GroupLabel(group)} — vào \"Đã làm chưa giao\"{(group == "GC" ? " (xong NC cuối)" : "")}, không ghi WTS số lượng; giao sau như Hàng mới.";
            if (target != HandoverLedgerService.RepXong) return "";
            if (detectGroup == group)
                return $"Sửa đạt tính là {HandoverLedgerService.GroupLabel(group)} đã làm xong — không làm lại công đoạn, không ghi WTS số lượng.";
            return $"Sửa đạt vào Tồn hàng lỗi đã xử lý của {HandoverLedgerService.GroupLabel(group)} — không làm lại công đoạn; sau đó giao về nơi phát hiện ({HandoverLedgerService.GroupLabel(detectGroup)}).";
        }

        // ================================================================
        // [SUA-QUA-KCS 2026-11-11] Workflow ON: mọi hàng sửa qua Kết quả sửa + KCS xác nhận — không giao / nhận thẳng hàng lỗi, hàng sửa vào ô hàng đạt.
        //   Nguồn: KHÁCH 11/11 ("KCS chỉ là trung gian đánh giá tạm hàng sửa" · "OK trả bộ phận báo lỗi"); HÙNG 11/11 15:21 (ẩn "Sửa xong, trả nơi gửi")
        //   + 15:34 (B1: chặn cả giao từ Tồn hàng lỗi / Tồn hàng sửa chọn ô Hàng lỗi đã xử lý / Hàng mới, và bên nhận đổi sang 2 ô đó). OFF như cũ.
        // ================================================================
        public static bool SuaQuaKcsBlocked(string? fromCell, string? toCell)
            => fromCell is HandoverCell.Loi or HandoverCell.Sua && toCell is HandoverCell.Xl or HandoverCell.Moi;

        // [N17-KCS-BO 2026-11-23] luật N17 bỏ bước KCS xác nhận, KHÔNG bỏ chặn này: sửa vẫn phải ghi Kết quả sửa (truy vết ai sửa, đạt / chưa đạt, vụ) — chỉ đổi chữ.
        public const string SuaQuaKcsMsg = "Workflow ON: hàng lỗi / hàng sửa không giao thẳng vào ô Hàng lỗi đã xử lý / Hàng mới của bên nhận. "
            + "Sửa xong thì chọn \"Sửa tại bộ phận mình / XXN KH\" (ghi Kết quả sửa, có ô \"Sửa đạt → giao đến\").";   // [N23-FORM6] chữ nút mới

        public static string SuaQuaKcsRecvMsg(string desig, string eff)
            => $"Workflow ON: không đổi ô {HandoverCell.Label(desig)} sang {HandoverCell.Label(eff)} lúc nhận (= coi như đã sửa đạt mà chưa ghi Kết quả sửa). "
             + "Nhận vào ô bên giao chỉ định (hoặc ô Hàng lỗi / Hàng sửa); sửa xong ghi Kết quả sửa.";

        // ================================================================
        // [XL-VUOT-CHAN 2026-11-10] Hàng đã sửa (ô Hàng lỗi đã xử lý) chỉ giao xuôi về nơi phát hiện: nhóm nhận đứng sau nhóm giữ và không sau nơi phát hiện.
        //   Nguồn: KHÁCH 10/11 (docx câu 2 "sửa xong trả bộ phận báo lỗi"; hỏi tiếp 2.1 A "Gia công chọn giao sang HTSP hoặc giao thẳng KCS"); HÙNG 10/11 19:22.
        //   Chỉ Workflow ON (OFF: sổ tính như hàng đã xử lý thường — vào Chưa làm bên nhận). Không đổi phép tính số.
        // ================================================================
        public static bool XlToOk(string from, string to, string? detectGroup, LedgerRow? row = null)
        {
            int f = from == "KHO" ? 0 : HandoverLedgerService.ProdIdx(from), t = HandoverLedgerService.ProdIdx(to), d = HandoverLedgerService.ProdIdx(detectGroup);   // [N23-KHO-SUA] Kho đứng đầu chuỗi (0)
            if (detectGroup == "KHO") return to == "KHO" && f > 0;   // [TH23-KHO-NHO 2026-12-11] Kho tự phát hiện, bộ phận sản xuất sửa giúp: hàng đã sửa chỉ trả về Kho
            if (f > 0 && d > 0 && f > d) return t == d;   // [SUA-HO-TRA-NGUOC 2026-11-11] nhóm sửa hộ đứng sau nơi phát hiện: chỉ trả ngược đúng nơi phát hiện
            return f >= 0 && t > f && d > 0 && t <= d && !XlHtspLamHo(to, row);
        }

        /// <summary>[XL-TRA-LAI] Nhóm đã sửa chiếc của vụ (chặng Kết quả sửa gần nhất; không có thì nơi gây lỗi) — mặc định nơi trả lại hàng đã sửa bị hỏng lại.</summary>
        ///   [XL-TRA-NOILOI 2026-11-11] mặc định = bộ phận làm lỗi (luật chung khách 11/11 "NG trả bộ phận làm lỗi"); không có thì nhóm sửa gần nhất (như trước).
        public static string? XlRepairGroup(LedgerCase c)
            => c.Cause is string cg && HandoverLedgerService.GroupCodes.Contains(cg) ? cg
             : c.Hops.LastOrDefault(h => h.Kind == "SUA")?.Group is string g && g != "" ? g : null;

        /// <summary>[XL-TRA-NHOMSUA 2026-11-10] Workflow ON: nhóm nhận được khi <paramref name="from"/> trả lại hàng đã sửa bị hỏng lại = các nhóm đã sửa ĐẠT
        ///   chiếc của vụ (KCS xác nhận), trừ chính nhóm giữ. Rỗng (vd nhóm giữ là nhóm duy nhất đã sửa) = không giới hạn (như trước — sổ không theo từng chiếc).
        ///   Rà độc lập Gói 15 vòng 1 Thấp 1 (trả sang nhóm không sửa) + vòng 2 Trung 1 (lấy 1 nhóm sửa cuối của vụ → kẹt / chặn oan khi vụ có 2 nhóm sửa
        ///   hoặc nhóm giữ tự sửa). Nguồn: KHÁCH 10/11 2.1 ("hỏng thì trả lại Gia công"); CLAUDE (rà độc lập 10/11).</summary>
        ///   Rà vòng 3 (Trung 1): chỉ nhóm sửa có hàng vào giữ ô XL (đích GIU — SuaDatBy) và đứng TRƯỚC nhóm giữ trong chuỗi (hàng đã sửa chỉ đi xuôi),
        ///   nên Kho / nơi phát hiện tự sửa / nhóm sau nhóm giữ không lọt vào; nhóm giữ tự sửa → rỗng → không giới hạn.
        ///   [XL-TRA-NOILOI 2026-11-11] + bộ phận làm lỗi của vụ (Cause là nhóm, khác nhóm giữ) — khách 11/11: "NG thì trả bộ phận làm lỗi" (câu 1 A: cùng vụ).
        ///   Nguồn: KHÁCH 11/11; HÙNG 11/11 15:34 OK. Rỗng (nơi gây lỗi là khách / chính nhóm giữ và không có nhóm sửa khác) = không giới hạn như trước.
        ///   [XL-TRA-NHOMSUA-TUSUA 2026-12-14] (Nguồn: HÙNG 14/12 16:43; CLAUDE trạm kiem 12/12 + 14/12) Viết lại theo luật "trả bộ phận đã sửa" chiếc mình đang giữ:
        ///   (1) nhóm đã sửa ĐẠT (SuaDatBy — kể cả Kho, mọi vị trí trong chuỗi) mà hàng đã sửa của nhóm đó ĐI TỚI nhóm giữ — lần ngược các lần nhận ô Hàng lỗi đã xử lý
        ///       (chặng NHAN ô XL) từ nhóm giữ về các nhóm đã giao (Gia công sửa → giao HTSP → HTSP giữ: nhóm sửa là Gia công) · (2) + bộ phận làm lỗi (nhóm, ≠ nhóm giữ) ·
        ///   (3) nhóm giữ TỰ sửa (∈ SuaDatBy): lỗi do khách (nơi làm lỗi không phải nhóm) → + nơi phát hiện (vd phôi lỗi Kho phát hiện, HTSP sửa hỏng lại → về Kho);
        ///       lỗi do chính nhóm giữ → không giới hạn (như trước — không có nơi nào hợp hơn). Rỗng = không giới hạn.
        ///   Trước: "nhóm sửa đứng TRƯỚC nhóm giữ" → vụ Kho phát hiện, Gia công sửa 1 (đã trả Kho), HTSP tự sửa 4 hỏng lại chỉ trả được Gia công — chặn oan.
        ///   Nguồn: CLAUDE (trạm kiem 12/12 11:57 + 14/12 15:54, fuzz loi_n21 — dòng sổ XL-TRA-NHOMSUA-TUSUA); HÙNG 14/12 16:43 "quyết gì cứ làm theo ý bạn".
        public static List<string> XlTraLaiGroups(LedgerCase c, string from)
        {
            bool Grp(string? g) => g != null && HandoverLedgerService.GroupCodes.Contains(g);
            var reach = new HashSet<string>();
            var todo = new Stack<string>(); todo.Push(from);
            while (todo.Count > 0)
            {
                var g = todo.Pop();
                foreach (var h in c.Hops.Where(h => h.Kind == "NHAN" && h.Group == g && h.Cell == HandoverCell.Xl && Grp(h.Other)))
                    if (h.Other != from && reach.Add(h.Other!)) todo.Push(h.Other!);
            }
            var list = new HashSet<string>(reach.Where(c.SuaDatBy.Contains));
            if (Grp(c.Cause) && c.Cause != from) list.Add(c.Cause!);
            if (c.SuaDatBy.Contains(from))
            {
                if (Grp(c.Cause)) { if (c.Cause == from) return new List<string>(); }
                else if (Grp(c.DetectGroup) && c.DetectGroup != from) list.Add(c.DetectGroup!);
            }
            return HandoverLedgerService.GroupCodes.Where(list.Contains).ToList();
        }

        /// <summary>[XL-HTSP-LAMHO 2026-11-10] Rà độc lập Gói 15 (Thấp 3): PO mà HTSP chỉ làm Taro làm hộ — HTSP không nhận được ô Hàng lỗi đã xử lý
        ///   (HandoverService.ReceiveAsync chặn) nên không cho chọn HTSP làm nhóm giữa (trước: lập phiếu được rồi kẹt chờ nhận). Nguồn: CLAUDE (rà độc lập 10/11).</summary>
        public static bool XlHtspLamHo(string to, LedgerRow? row) => row != null && to == "HTSP" && HandoverLedgerService.HtspOnlyLamHo(row);

        public static string XlToMsg(string? detectGroup, string? to = null, LedgerRow? row = null)
            => to != null && XlHtspLamHo(to, row) ? "PO này HTSP chỉ làm Taro làm hộ (không có công đoạn HTSP của mình) — hàng đã sửa giao thẳng nơi phát hiện, không qua HTSP."
             : $"Hàng đã sửa chỉ giao xuôi về nơi phát hiện lỗi ({HandoverLedgerService.GroupLabel(detectGroup)}) hoặc nhóm đứng giữa cần làm lại công đoạn — không giao ngược, không vượt qua nơi phát hiện "
             + "(nhóm sửa hộ đứng sau nơi phát hiện: trả thẳng về nơi phát hiện). "   // [SUA-HO-TRA-NGUOC]
             + "Hàng bị hỏng lại thì trả lại vào ô Hàng lỗi (Hàng lỗi → hàng đã sửa bị hỏng lại).";

        /// <summary>[K2] Các lựa chọn NC làm tiếp: mặc định + các NC đứng trước (làm lại, bắt lý do). Không có NC sau.</summary>
        /// <param name="free">[GN-FORM1] vòng 3 C1b: hàng lỗi cũ chưa có mã vụ (không có mốc) — thêm các NC sau, cũng bắt lý do.</param>
        /// <param name="allowEarlier">[SUA-KHONG-LUI 2026-11-10] false = không cho "Làm lại từ NC trước" (Workflow ON — khách 2.2 A).</param>
        public static List<NcOpt> NcOptions(LedgerRow row, string? def, bool free = false, bool allowEarlier = true)
        {
            var ncs = NormalNcs(row);
            var list = new List<NcOpt>();
            if (ncs.Count == 0) return list;
            var di = NcIdx(row, ncs, def);
            var vao = HasVao(row);
            string NewLabel() => "Như hàng mới (" + (vao ? HandoverLedgerService.VaoLabel : Nc(ncs[0])) + ")";
            // mặc định trước
            list.Add(new NcOpt(def, (def == null ? NewLabel() : Nc(def) + (def == ncs.Last() ? " (NC cuối)" : "")) + " — mặc định", true, false));
            if (allowEarlier || free)   // [SUA-KHONG-LUI] Workflow ON: không làm lại NC trước (khách 2.2 A); hàng cũ chưa mã vụ (không mốc) giữ như cũ
            {
                for (int i = Math.Min(di - 1, ncs.Count - 1); i >= 0; i--)
                    list.Add(new NcOpt(ncs[i], "Làm lại từ " + Nc(ncs[i]) + " (ghi lý do)", false, true));
                if (def != null && vao && di >= 0)   // không có @VAO: "như hàng mới" = NC đầu (đã có trong danh sách)
                    list.Add(new NcOpt(null, NewLabel() + " — làm lại từ đầu (ghi lý do)", false, true));
            }
            if (free)
                for (int i = Math.Max(di + 1, 0); i < ncs.Count; i++)
                    if (ncs[i] != def)
                        list.Add(new NcOpt(ncs[i], "Làm tiếp ở " + Nc(ncs[i]) + " (hàng lỗi cũ chưa có mã vụ — ghi lý do)", false, true));
            return list;
        }

        // [SUA-OFF-LUI 2026-11-10] Rà độc lập Gói 15 (Trung T2): Workflow OFF mà đích hàng sửa đạt là dấu (@XONG / @OK) thì form chỉ hiện chữ,
        //   không còn chọn "làm lại NC" — trái luật OFF "như cũ" (máy chủ OFF vẫn nhận NC + lý do). Nay OFF: mặc định = dấu (không làm lại NC,
        //   khách chốt), kèm các lựa chọn cũ: NC mặc định cũ của vụ (CaseNextNc) + làm lại NC trước (ghi lý do). ON: không đổi (không có ô chọn).
        //   Nguồn: KHÁCH 10/11 2.1 A / 2.2 A; HÙNG 09/11 08:21 ("off họ phải tự kiểm soát"); CLAUDE (rà độc lập 10/11).
        /// <summary>[SUA-OFF-LUI] Lựa chọn NC khi đích là dấu và Workflow OFF: đầu = dấu (khoá ""), sau = NC cũ của vụ + NC trước (ghi lý do).</summary>
        public static List<NcOpt> OffMarkOptions(LedgerRow row, string? oldDef)
        {
            var list = new List<NcOpt> { new NcOpt(null, "Không làm lại NC (mặc định — khách chốt)", true, false) };
            foreach (var o in NcOptions(row, oldDef, free: false, allowEarlier: true))
                list.Add(o.Default ? new NcOpt(o.Code, "Làm lại " + o.Label.Replace(" — mặc định", "") + " (như trước, Workflow OFF)", false, false) : o);
            return list;
        }

        /// <summary>
        /// [K2] Máy chủ kiểm NC làm tiếp: chỉ NC mặc định của vụ hoặc NC đứng trước; đứng trước thì lý do ≥ 3 ký tự.
        /// Trả (lỗi, chữ ghi kèm vào Ghi chú của Kết quả sửa).
        /// </summary>
        public static (string? Error, string? NoteAdd) CheckNextNc(LedgerRow row, string? def, string? chosen, string? reason, bool free = false, bool allowEarlier = true)
        {
            var ncs = NormalNcs(row);
            if (ncs.Count == 0) return (null, null);
            var di = NcIdx(row, ncs, def);
            var ci = NcIdx(row, ncs, chosen);
            if (ci == int.MinValue) return ($"NC {chosen} không phải NC làm tiếp của PO này. Chọn lại NC làm tiếp.", null);
            string Name(string? c) => c == null ? "như hàng mới" : Nc(c);
            if (ci > di && free)
            {   // [GN-FORM1] vòng 3 C1b: hàng lỗi cũ chưa có mã vụ — không có mốc để chặn, cho chọn NC sau kèm lý do (ghi vào Ghi chú)
                var rf = (reason ?? "").Trim();
                if (rf.Length < NcReasonMin)
                    return ($"Hàng lỗi cũ chưa có mã vụ làm tiếp ở {Name(chosen)} (mặc định {Name(def)}): ghi lý do ít nhất {NcReasonMin} ký tự (đã qua NC nào).", null);
                return (null, $"Hàng lỗi cũ chưa có mã vụ: làm tiếp ở {Name(chosen)} thay vì {Name(def)}: {rf}");
            }
            if (ci > di)
                return ($"Không cho làm tiếp ở {Name(chosen)}: hàng sửa đạt của {NgCaseNo.Term} này làm tiếp ở {Name(def)} — chỉ được chọn NC đó hoặc NC đứng trước (làm lại), không bỏ qua NC.", null);
            if (ci == di) return (null, null);
            if (!allowEarlier && !free)   // [SUA-KHONG-LUI 2026-11-10] Nguồn: KHÁCH 10/11 hỏi lại 2.2 A ("mọi trường hợp sửa đều không quay lại NC"); HÙNG 10/11 19:22. Chỉ Workflow ON.
                return (SuaKhongLuiMsg(Name(def)), null);
            var r = (reason ?? "").Trim();
            if (r.Length < NcReasonMin)
                return ($"Làm lại từ {Name(chosen)} (NC đứng trước {Name(def)}): ghi lý do ít nhất {NcReasonMin} ký tự.", null);
            return (null, $"Làm lại từ {Name(chosen)} thay vì {Name(def)}: {r}");
        }

        /// <summary>[SUA-KHONG-LUI] Lời chặn chọn "Làm lại từ NC trước" (Workflow ON).</summary>
        public static string SuaKhongLuiMsg(string def)
            => $"Không làm lại NC trước: hàng sửa đạt đi tiếp ở {def} (khách chốt: sửa xong không quay lại NC — giờ chạy lại ghi \"Việc không làm ra SP\").";

        // ================================================================
        // Vụ lỗi trên form: chữ + nơi gửi nhờ sửa
        // ================================================================

        /// <summary>"phát hiện ở Gia công · đã làm xong NC1 · chưa làm NC2 · do Kho".</summary>
        public static string CaseOriginText(LedgerRow row, LedgerCase cs)
        {
            if (cs.Id == 0) return "dữ liệu trước khi có mã vụ";
            var s = "phát hiện ở " + (cs.DetectGroup == null ? "?" : HandoverLedgerService.GroupLabel(cs.DetectGroup));
            if (cs.DetectGroup == "GC")
            {
                if (!string.IsNullOrEmpty(cs.DetectNc)) s += " · " + LowerFirst(GcStageText(GcChain(row), MainNc(row, cs.DetectNc)));
                else if (cs.Origin == NgOrigin.BaoLoi) s += " · " + LowerFirst(GcDoneText(GcChain(row)).Replace(" · chưa giao", ""));
            }
            else if (!string.IsNullOrEmpty(cs.DetectNc)) s += " " + cs.DetectNc;
            if (!string.IsNullOrEmpty(cs.Cause) && cs.Cause != cs.DetectGroup) s += " · do " + HandoverNgSource.CauseLabel(cs.Cause);
            return s;
        }

        static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s[1..];

        /// <summary>Nhóm đã gửi hàng của vụ vào ô Hàng sửa của <paramref name="group"/> (lần nhận gần nhất). null = không rõ.</summary>
        public static string? CaseSender(LedgerCase cs, string group)
        {
            var hop = cs.Hops.LastOrDefault(h => h.Kind == "NHAN" && h.Group == group && h.Cell == HandoverCell.Sua && !string.IsNullOrEmpty(h.Other));
            if (hop != null && HandoverLedgerService.GroupCodes.Contains(hop.Other!)) return hop.Other;
            return cs.DetectGroup != null && cs.DetectGroup != group && HandoverLedgerService.GroupCodes.Contains(cs.DetectGroup) ? cs.DetectGroup : null;
        }

        /// <summary>Nơi gây lỗi của vụ là 1 nhóm khác nhóm đang giữ ((b): "Trả nơi gây lỗi" chỉ khi khác nhóm mình).</summary>
        public static string? CaseCauseGroup(LedgerCase cs, string group)
            => !string.IsNullOrEmpty(cs.Cause) && cs.Cause != group && HandoverLedgerService.GroupCodes.Contains(cs.Cause) ? cs.Cause : null;

        // ================================================================
        // [N23-FORM6 2026-11-25] BƯỚC 3 "LÀM GÌ" — LUÔN ĐỦ 6 NÚT Ở MỌI BỘ PHẬN (luật N23, thay danh sách nút theo dòng của form 4 bước [GN-FORM1]).
        //   Nguồn: KHÁCH 23/11 (mockup Form chung: bảng 6 nút "Dùng khi / Xám khi", "nút xám luôn ghi lý do ngay dưới"; Bước 4 ô bộ phận nhận luôn hiện + mặc định;
        //   chat 16:03 "chỉ bỏ Trả nơi làm lỗi với hàng gửi bộ phận khác sửa"); HÙNG 23/11 16:24 (N23).
        //   Mỗi nút = chứng từ ĐÃ CÓ (máy chủ SaveFormAsync không đổi cách ánh xạ): Sửa = Kết quả sửa · Gửi bộ phận khác sửa = phiếu vào ô Hàng sửa (NHO)
        //   · Trả nơi làm lỗi = phiếu vào ô Hàng lỗi nơi làm lỗi (TRA) · Giữ lại = chỉ báo lỗi · Huỷ · Trả khách. Chỉ chọn nút + mặc định, không công thức số.
        // ================================================================
        public const string BNho = "NHO";   // nút "Gửi bộ phận khác sửa" (gửi máy chủ: Action GIAO + Purpose NHO)
        public const string BTra = "TRA";   // nút "Trả nơi làm lỗi" (gửi máy chủ: Action GIAO + Purpose TRA)
        // [XXN-KH 2026-12-13] nút Sửa chỉ còn sửa (mockup Câu hỏi 8: "đổi tên thành Sửa tại bộ phận mình"); XXN là nút riêng thứ 7.
        public const string LblXxn = "Xin xác nhận KH (XXN)";
        public const string LblSua = "Sửa tại bộ phận mình", LblNho = "Gửi bộ phận khác sửa", LblTra = "Trả nơi làm lỗi",
                            LblGiu = "Giữ lại, xử lý sau", LblHuy = "Huỷ", LblKhach = "Trả khách";

        // ── [D6-LS-VIEC 2026-11-26] Lịch sử phiếu: chữ "việc" theo tên nút mới (mockup dòng 6 — khách tích Đúng 23/11: "Ô vàng: chữ đổi theo nút mới").
        //   Chỉ hiển thị (không đổi sổ / số / luật). Phiếu không thuộc 6 nút (Hàng mới, giao / trả theo NC, Kho giao thẳng Taro, phôi bù theo mã vụ…) → null = giữ chữ cũ.
        //   Nguồn: KHÁCH 23/11 (mockup D6); HÙNG 26/11 13:20 "sửa nốt phần việc khách chốt" + 13:23 OK bản em hiểu G-G.
        public const string LblSuaDat = "Sửa đạt — trả nơi báo lỗi", LblSuaChuaDat = "Sửa chưa đạt — trả nơi làm lỗi";

        /// <summary>[D6-LS-VIEC] Chữ "việc" của 1 phiếu ở Lịch sử theo tên nút mới; null = giữ chữ cũ.
        /// <paramref name="fromCell"/> = ô bên giao (đã suy cho phiếu cũ), <paramref name="toCell"/> = ô bên giao chỉ định (ô ghi thô — LOIV / XLBU giữ nguyên; null = theo loại phiếu).</summary>
        public static string? LogViec(string? purpose, string? fromCell, string? toCell, bool autoNg = false)
        {
            // [D6-LS-VIEC rà độc lập T1 T2 L1 L2] chỉ đổi chữ khi chắc nghĩa theo nút; phiếu kiểu cũ (trả nơi gửi) / phiếu tự lập NG lúc nhận giữ chữ cũ
            if (HandoverCell.IsTraVe(toCell)) return LblSuaChuaDat;                       // phần mềm tự trả chiếc "Sửa chưa đạt" (N18)
            if (HandoverCell.IsBuVu(toCell)) return null;                                  // phôi khách gửi bù theo mã vụ (N19) — giữ chữ
            var tc = toCell ?? HandoverCell.ReceiveCellOf(purpose ?? "");
            switch (purpose)
            {
                case HandoverPurpose.NgReturn: return autoNg ? null : LblTra;              // Hàng lỗi công đoạn trước; phiếu tự lập NG lúc nhận (có thể trả nơi gửi) — giữ chữ + nhãn "tự lập"
                case HandoverPurpose.RepairSend:
                    return tc == HandoverCell.Sua ? LblNho                                 // gửi nhờ sửa: ô Hàng lỗi → ô Hàng sửa
                         : tc == HandoverCell.Loi ? LblTra                                 // Trả nơi làm lỗi từ Tồn hàng lỗi (ô Hàng lỗi → ô Hàng lỗi)
                         : null;
                case HandoverPurpose.RepairReturn:
                    if (fromCell == HandoverCell.Sua && tc == HandoverCell.Sua) return LblNho;   // chuyển tiếp nhờ bộ phận khác sửa (ô Hàng sửa → ô Hàng sửa)
                    if (fromCell == HandoverCell.Xl && tc == HandoverCell.Xl) return LblSuaDat;  // "Sửa đạt → giao đến" / giao tiếp hàng đã sửa về nơi báo lỗi
                    if (fromCell == HandoverCell.Xl && tc == HandoverCell.Loi) return LblTra;    // hàng đã sửa hỏng lại: nút "Trả nơi làm lỗi"
                    return null;                                                           // kiểu cũ: "Sửa xong, trả nơi gửi" / "chưa sửa được, trả nơi gửi" / tự sửa xong — giữ chữ
                case HandoverPurpose.Scrap:      return LblHuy;
                case HandoverPurpose.CustReturn: return LblKhach;
                default: return null;
            }
        }

        // ── [PH1112C-LS-GOP 2026-12-11] Lịch sử phiếu: 1 lần lưu "Sửa tại bộ phận mình / XXN KH" có "Sửa đạt → giao đến" ghi 2 chứng từ trong cùng giao dịch
        //   Nguồn: CLAUDE (ghi nhớ [XL-TU-SUA-HIEN] 11/12); HÙNG 11/12 19:08 OK gói PH1112c.
        //   (Kết quả sửa + phiếu giao phần đạt — HandoverService.RepairGiveInFormAsync) → trang hiện 1 thẻ (phiếu, kèm khối Kết quả sửa bên trong) thay 2 thẻ rời.
        //   Mockup D6 (khách tích Đúng 23/11): 1 dòng "Sửa đạt — trả nơi báo lỗi". Cùng cách [N18-TRAVE] gộp phiếu tự trả vào dòng Kết quả sửa (sát giờ ≤ 10 s).
        //   Ghép: phiếu không tự lập / không LOIV / không phôi bù, cùng người lập, cùng nhóm giao = nhóm sửa, cùng trạng thái huỷ, lập trong 5 s sau Kết quả sửa,
        //   số phiếu (gồm phần đã huỷ chưa nhận) ≤ số đạt còn chưa ghép, và (a) phiếu ô Hàng lỗi đã xử lý → ô Hàng lỗi đã xử lý cùng mã vụ; hoặc (b) Kho sửa đạt chiếc
        //   bên kia chưa từng nhận → phiếu Hàng mới (không mang mã vụ). Không ghép được → 2 thẻ như cũ. CHỈ HIỂN THỊ — không đổi sổ / số / luật / nút huỷ.
        /// <summary>[PH1112C-LS-GOP] Phiếu → Kết quả sửa sinh cùng lần lưu (Id phiếu → Id Kết quả sửa).</summary>
        public static Dictionary<long, long> LogRepairMerge(IEnumerable<HandoverLogItem> txs, IEnumerable<HandoverRepairItem> repairs)
        {
            var map = new Dictionary<long, long>();
            var used = new Dictionary<long, decimal>();
            var rps = repairs.ToList();
            foreach (var t in txs.OrderBy(x => x.IssuedAt).ThenBy(x => x.HandoverTxId))
            {
                if (t.SourceReceiveId != null || t.TraVe || t.BuVu) continue;
                bool xl = t.Purpose == HandoverPurpose.RepairReturn && t.FromCell == HandoverCell.Xl && t.ToCell == HandoverCell.Xl && t.NgCaseId != null;
                bool khoMoi = t.FromGroupCode is "KHO" or "GC" or "HTSP" or "KCS" or "PKG" && t.Purpose == HandoverPurpose.New && t.FromCell == HandoverCell.Moi && t.NgCaseId == null;   // [PH1112D-TU-SUA-MOI] + bộ phận sản xuất (chỉ ghép Kết quả sửa @TOT — dưới)
                if (!xl && !khoMoi) continue;
                var q = t.QtyIssued + t.QtyClosed;
                var rp = rps.Where(r => r.GroupCode == t.FromGroupCode && r.CreatedBy == t.IssuedBy && r.IsVoided == t.IsVoided
                                        && r.CreatedAt <= t.IssuedAt && (t.IssuedAt - r.CreatedAt).TotalSeconds <= 5   // [PH1112C-LS-GOP rà độc lập L4] 5 s (cùng giao dịch ~ms; N18 dùng 10 s)
                                        && (xl ? r.NgCaseId == t.NgCaseId : t.FromGroupCode == "KHO" ? r.SourceCell == HandoverCell.Loi : r.ToNC == HandoverLedgerService.RepTot)   // [PH1112D-TU-SUA-MOI] bộ phận SX: Kết quả sửa @TOT (ô Hàng lỗi hoặc Hàng sửa — rà độc lập L-5)
                                        && r.QtyPass - (used.TryGetValue(r.Id, out var u) ? u : 0m) >= q)
                            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).FirstOrDefault();
                if (rp == null) continue;
                map[t.HandoverTxId] = rp.Id;
                used[rp.Id] = (used.TryGetValue(rp.Id, out var u0) ? u0 : 0m) + q;
            }
            return map;
        }

        public record FormBtn(string Code, string Label, bool On, string Why);

        /// <summary>[XL-TRA-NOILOI] Mặc định trả lại hàng đã sửa bị hỏng lại = bộ phận làm lỗi (không trả được thì nhóm đầu trong danh sách được trả). Chuyển từ GiaoXuLyModal (N23).</summary>
        public static string XlTraLaiDefault(LedgerCase c, string group)
        {
            var rg = XlTraLaiGroups(c, group);
            var def = XlRepairGroup(c);
            if (def != null && def != group && (rg.Count == 0 || rg.Contains(def))) return def;
            return rg.FirstOrDefault() ?? "";
        }

        /// <summary>[N23-FORM6] Nơi "Trả nơi làm lỗi" (ô "Trả đến" tự điền). null = không trả được (nơi làm lỗi là mình / khách / chưa chọn).</summary>
        /// <param name="cause">Lỗi mới: nơi gây lỗi đã chọn khi tích "Lỗi công đoạn trước" (Kho: KHACH); null = không tích.</param>
        public static string? TraTarget(string group, FormPos pos, LedgerCase? cs, string? cause)
        {
            if (pos.TaroPhoi) return "KHO";   // [KTT-PHOILOI] phôi lỗi Taro: chỉ trả Kho
            if (pos.HeldCell == HandoverCell.Xl) { var d = cs == null ? "" : XlTraLaiDefault(cs, group); return d == "" ? null : d; }   // [XL-TRA-LAI][XL-TRA-NOILOI]
            if (pos.Fresh)
                return !string.IsNullOrEmpty(cause) && cause != "KHACH" && cause != group && HandoverLedgerService.GroupCodes.Contains(cause) ? cause : null;
            if (pos.HeldCell == HandoverCell.Loi && cs != null) return CaseCauseGroup(cs, group);
            return null;
        }

        /// <summary>[N23-FORM6] 6 nút + lý do xám cho dòng bước 2 đã chọn (Hàng lỗi). <paramref name="cause"/> như TraTarget.</summary>
        public static List<FormBtn> FormButtons(LedgerRow row, string group, FormPos pos, LedgerCase? cs, string? cause, bool prevTicked)
        {
            var G = HandoverLedgerService.GroupLabel(group);
            var b = new Dictionary<string, (bool On, string Why)>
            {
                [ASua] = (true, ""), [BNho] = (true, ""), [BTra] = (true, ""), [AGiu] = (true, ""), [AHuy] = (true, ""), [AKhach] = (true, ""),
                [AXxn] = (true, ""),   // [XXN-KH]
            };
            void Off(string why, params string[] codes) { foreach (var c in codes) b[c] = (false, why); }
            if (pos.TaroPhoi)
                Off("Phôi lỗi Taro phát hiện khi đang làm: chỉ trả về Kho (nơi gây lỗi Khách hàng)", ASua, BNho, AGiu, AHuy, AKhach, AXxn);
            else if (pos.HeldCell == HandoverCell.LamHo)
                Off("Hàng làm hộ bị lỗi: chỉ Gia công sửa — gửi trả Gia công (ô Hàng lỗi, cùng vụ)", ASua, BTra, AGiu, AHuy, AKhach, AXxn);
            else if (pos.LamHoNgW)   // [N21-NGW] NG ở WTS Taro làm hộ: báo lỗi (vụ làm hộ) rồi trả Gia công, hoặc chỉ báo lỗi giữ lại
                Off("Hàng làm hộ bị lỗi: chỉ Gia công sửa — gửi trả Gia công (ô Hàng lỗi, cùng vụ)", ASua, BTra, AHuy, AKhach, AXxn);
            else if (pos.HeldCell == HandoverCell.Xl)
            {
                Off("Hàng đã sửa bị hỏng lại: trả lại bộ phận làm lỗi / bộ phận đã sửa (ô Hàng lỗi, cùng vụ)", ASua, BNho, AGiu, AHuy, AKhach, AXxn);
                if (TraTarget(group, pos, cs, cause) == null) Off("Không có bộ phận nào để trả lại", BTra);
            }
            else if (pos.HeldCell == HandoverCell.Sua)
            {
                //   [N23-FORM6 rà độc lập T3] đúng mockup (Form chung bảng "Xám khi" + TH3 bước 5): ô Hàng sửa chỉ xám Trả nơi làm lỗi, Huỷ, Trả khách.
                Off("Hàng đang ở ô Hàng sửa (bộ phận khác gửi sửa): sửa không đạt nhập ô \"Sửa chưa đạt\" — phần mềm tự trả nơi làm lỗi", BTra);
                Off("Hàng bộ phận khác gửi sửa — trả về để bộ phận đó quyết", AHuy, AKhach);
            }
            else
            {
                if (row.ApplyWorkflow && !pos.Fresh && cs != null && XxnNgLeft(cs, group) is var xnl && xnl > 0 && xnl >= cs.HeldAt(group, HandoverCell.Loi))   // [XXN-T3 2026-12-14]
                    Off(XxnNgOnlyKhachMsg, ASua, BNho, BTra, AHuy, AXxn);
                if (row.ApplyWorkflow && group != "GC" && cs is { IsLamHo: true })   // [TARO-LAMHO-NC][LAMHO-OFF] vụ làm hộ: chỉ Gia công sửa (máy chủ chặn — KetQuaSua)
                    Off($"{cs.No} là {cs.LamHoTen}: chỉ Gia công sửa", ASua, AXxn);
                if (TraTarget(group, pos, cs, cause) == null)
                {
                    string why;
                    if (pos.Fresh)
                        why = group == "KHO" ? (prevTicked ? "Nơi làm lỗi là khách (phôi khách)" : "Nơi làm lỗi là chính Kho (không tích \"Lỗi có sẵn\")")   // [N23-FORM6 rà độc lập L4]
                            : !prevTicked ? $"Nơi làm lỗi là chính {G} (không tích \"Lỗi công đoạn trước\")"
                            : string.IsNullOrEmpty(cause) ? "Chọn nơi làm lỗi ở trên trước"
                            : cause == "KHACH" ? "Nơi làm lỗi là khách" : $"Nơi làm lỗi là chính {G}";
                    else
                        why = cs?.Cause == group ? $"Nơi làm lỗi là chính {G}" : cs?.Cause == "KHACH" ? "Nơi làm lỗi là khách" : "Vụ chưa ghi nơi làm lỗi là bộ phận nào";
                    Off(why, BTra);
                }
                //   [N23-FORM6 rà độc lập T3] Giữ lại không xám (mockup TH4 / TH10 bước 3): hàng đã nằm sẵn ở ô Hàng lỗi → form báo "không cần ghi gì" (GiuNoop)
            }
            return new List<FormBtn>
            {
                new(ASua, LblSua, b[ASua].On, b[ASua].Why), new(BNho, LblNho, b[BNho].On, b[BNho].Why), new(BTra, LblTra, b[BTra].On, b[BTra].Why),
                new(AGiu, LblGiu, b[AGiu].On, b[AGiu].Why), new(AHuy, LblHuy, b[AHuy].On, b[AHuy].Why), new(AKhach, LblKhach, b[AKhach].On, b[AKhach].Why),
                new(AXxn, LblXxn, b[AXxn].On, b[AXxn].Why),   // [XXN-KH 2026-12-13] nút thứ 7 (mockup Câu hỏi 8 — ô viền cam)
            };
        }

        /// <summary>[XXN-KH 2026-12-13] Mục XXN lựa chọn 3b "XXN sau gia công — không sửa" dùng được cho dòng đang chọn không (null = được, còn lại = lý do xám).
        ///   Cùng điều kiện máy chủ (HandoverService.CreateRepairResultOnceAsync): Gia công / HTSP, ô Hàng lỗi của mình (hoặc lỗi mới phát hiện), vụ mình phát hiện, không phải vụ làm hộ.</summary>
        public static string? XxnSauBWhy(LedgerRow row, string group, FormPos pos, LedgerCase? cs)
        {
            if (!HandoverService.XxnSauBGroup(group)) return "chỉ Kho / Gia công / HTSP (bộ phận đứng trước KCS)";   // [XXN-KHO 2026-12-14] + Kho (khách 14/12 ô 3)
            if (pos.Fresh) return null;
            if (pos.HeldCell != HandoverCell.Loi) return "chỉ chiếc ở ô Hàng lỗi của bộ phận mình";
            if (cs == null || cs.Id <= 0 || cs.DetectGroup != group || cs.IsLamHo) return "chỉ chiếc bộ phận mình phát hiện lỗi (vụ bộ phận khác phát hiện: XXN ở nơi phát hiện)";
            return null;
        }

        /// <summary>[XXN-3A 2026-12-13] Mục XXN lựa chọn 3a "Sửa xong rồi XXN" dùng được cho dòng đang chọn không (null = được, còn lại = lý do xám).
        ///   Ô Hàng sửa (a.1 — bộ phận khác gửi sửa): vụ có nơi báo lỗi là bộ phận khác → sửa xong phần mềm tự trả nơi báo lỗi ô "Hàng sửa trả về chưa đạt".
        ///   Ô Hàng lỗi / lỗi mới (a.2): như 3b (Gia công / HTSP, vụ mình phát hiện — sửa xong đi tiếp như hàng mới). Cùng điều kiện máy chủ.
        ///   Nguồn: KHÁCH 13/12 14:36; HÙNG 13/12 14:41.</summary>
        public static string? XxnSauAWhy(LedgerRow row, string group, FormPos pos, LedgerCase? cs)
        {
            if (!pos.Fresh && pos.HeldCell == HandoverCell.Sua) return HandoverService.XxnSuaA1Why(row, cs?.Id, group);
            if (!HandoverService.XxnChoGroup(group)) return "chỉ Gia công / HTSP (chiếc mình phát hiện lỗi, sửa xong đi tiếp như hàng mới)";   // [XXN-KHO] 3a a.2 không mở cho Kho (khách chỉ nói 3b)
            return XxnSauBWhy(row, group, pos, cs);
        }

        /// <summary>[XXN-T3 2026-12-14] Số chiếc khách trả lời NG (Kết quả XXN NG — 8.3 A) còn nằm ở ô Hàng lỗi KCS chưa trả khách: chỉ được Trả khách xin phôi.
        ///   = Kết quả XXN NG của vụ − phiếu Trả khách KCS đã lập cho vụ, ≤ đang giữ ô Hàng lỗi KCS. 0 = không giới hạn. Chiếc khác của cùng vụ ở ô đó không bị khoá
        ///   (máy chủ chặn theo số: thao tác khác ≤ đang giữ − số này). Nguồn: CLAUDE đề xuất 14/12 (dòng sổ XXN-T3); HÙNG 14/12 16:43 "quyết gì cứ làm theo ý bạn".</summary>
        public static decimal XxnNgLeft(LedgerCase c, string group)
        {
            if (group != HandoverService.XxnGroup || c.XxnNg <= 0) return 0;
            var traK = c.Hops.Where(h => h.Kind == "KHACH" && h.Group == group).Sum(h => h.Qty);
            return Math.Max(0, Math.Min(c.XxnNg - traK, c.HeldAt(group, HandoverCell.Loi)));
        }
        public const string XxnNgOnlyKhachMsg = "Chiếc khách trả lời NG (Kết quả XXN NG) chỉ Trả khách, xin phôi — anh chị đã chốt 8.3 A";

        /// <summary>[XXN-VITRI 2026-12-14] (Nguồn: KHÁCH 14/12 14:33 ô 4; HÙNG 14/12 14:36) Bộ phận hiện dòng "chờ XXN" của vụ <paramref name="c"/> (chiếc 3b / 3a ô Hàng lỗi đi tiếp như hàng mới) — CHỈ HIỂN THỊ.
        ///   Chiếc chờ XXN đi lẫn với hàng tốt (sổ không biết đích danh chiếc nào) → luật "chiếc lỗi rời bộ phận sau cùng": tính từ nơi báo lỗi trở đi theo thứ tự
        ///   Kho → Gia công → HTSP → KCS, bộ phận ĐẦU TIÊN còn giữ hàng tốt của PO (Chưa làm + Còn giao + hàng giao theo NC + chờ nhận) là chỗ hiện; tới KCS thì KCS.
        ///   Nút "Kết quả XXN" vẫn ở KCS (8.4 A). Không đổi trần / chặn Kết quả XXN (NG vẫn theo ô KCS — ô 5 mockup 13/12).
        ///   Nguồn: KHÁCH 14/12 14:33 (ô 4 mockup 13/12 — kéo "chờ XXN" sang cột Gia công đang giữ chiếc); HÙNG 14/12 14:36 "để họ có trực quan mới test được".</summary>
        public static string XxnAt(LedgerRow row, LedgerCase c)
        {
            var kcs = HandoverService.XxnGroup;
            var order = HandoverLedgerService.GroupCodes.Where(row.Groups.ContainsKey).ToList();
            var i = c.DetectGroup == null ? -1 : order.IndexOf(c.DetectGroup);
            if (i < 0) return kcs;
            for (; i < order.Count; i++)
            {
                var g = order[i];
                if (g == kcs) return kcs;
                var x = row.G(g);
                if (x.ChuaLam + x.ConGiao + x.LamHoGiu + x.ChoNhan > 0) return g;
            }
            return kcs;
        }

        /// <summary>[XXN-VITRI] Vụ còn chờ XXN đang hiện ở bộ phận <paramref name="g"/>.</summary>
        public static List<LedgerCase> XxnCasesAt(LedgerRow row, string g)
            => row.Cases.Values.Where(c => c.Id > 0 && c.ChoXxn > 0 && XxnAt(row, c) == g).OrderBy(c => c.Id).ToList();

        /// <summary>[XXN-3A] Nơi phần mềm tự trả chiếc a.1 (nơi báo lỗi của vụ) — null = không phải a.1.</summary>
        public static string? XxnSauATo(LedgerRow row, string group, FormPos pos, LedgerCase? cs)
            => !pos.Fresh && pos.HeldCell == HandoverCell.Sua && HandoverService.XxnSuaA1Why(row, cs?.Id, group) == null ? cs!.DetectGroup : null;

        /// <summary>[XXN-3A] Nhãn "sửa xong, chờ XXN n" ở nơi báo lỗi: chiếc a.1 đã quay về ô Hàng lỗi (số ≤ đang giữ ô Hàng lỗi của vụ). 0 = không có.</summary>
        public static decimal SuaChoWait(LedgerCase c, string group)
            => c.SuaChoA1 > 0 && c.DetectGroup == group ? Math.Min(c.SuaChoA1, c.HeldAt(group, HandoverCell.Loi)) : 0;

        /// <summary>[N23-SUA-GIAO] Sửa tại bộ phận mình (vụ đang giữ, nơi báo lỗi là bộ phận sản xuất khác nhóm): ô "Đạt → giao đến", mặc định nơi báo lỗi.
        ///   Cell = ô bên nhận: Hàng lỗi đã xử lý khi phần đạt giữ ô Tồn hàng lỗi đã xử lý (sổ RepairDest "GIU": dấu @XONG + nhóm sửa là bộ phận sản xuất / Kho);
        ///   Hàng mới khi Kho sửa chiếc bên kia chưa từng nhận (NG lúc nhận — đạt thành phôi còn, mockup TH3 bước 3). null = không có ô (vụ do chính nhóm phát hiện,
        ///   làm tiếp theo NC, vụ làm hộ, hàng cũ chưa mã vụ) — mockup TH3 bước 5 "Không lập phiếu".</summary>
        public static (string Dest, string Cell)? SuaGive(LedgerRow row, string group, LedgerCase? cs)
        {
            if (cs == null || cs.Id <= 0 || cs.DetectGroup == null || cs.DetectGroup == group) return null;
            if (HandoverLedgerService.ProdIdx(cs.DetectGroup) <= 0 && cs.DetectGroup != "KHO") return null;   // [TH23-KHO-NHO] + Kho là nơi báo lỗi (Kho tự phát hiện, nhờ sửa)
            if (TuSuaMoi(row, cs, group)) return (cs.DetectGroup, HandoverCell.Moi);   // [PH1112D-TU-SUA-MOI] bên nhận chưa từng nhận → ô Hàng mới (mockup PH1112_TuSua cách B; cả Đóng gói → Kho thành phẩm)
            if (cs.DetectGroup == "KHO")   // [TH23-KHO-NHO] chỉ khi phần đạt giữ ô Tồn hàng lỗi đã xử lý (RepairTarget @XONG) — giao về Kho ô Hàng lỗi đã xử lý
                return RepairTarget(row, cs.Id, group) == HandoverLedgerService.RepXong && HandoverLedgerService.ProdIdx(group) > 0 ? ("KHO", HandoverCell.Xl) : null;
            if (RepairTarget(row, cs.Id, group) == HandoverLedgerService.RepXong && (HandoverLedgerService.ProdIdx(group) > 0 || group == "KHO"))
                return (cs.DetectGroup, HandoverCell.Xl);
            return group == "KHO" ? (cs.DetectGroup, HandoverCell.Moi) : null;
        }

        /// <summary>[N23-FORM6] "Giữ lại, xử lý sau" với hàng đã đang giữ theo vụ: không có chứng từ nào để ghi (hàng vẫn nằm ở ô đó).</summary>
        public static bool GiuNoop(FormPos pos) => !pos.Fresh && pos.HeldCell != null;

        /// <summary>[N23-FORM6] Mặc định "Gửi đến" của nút Gửi bộ phận khác sửa: bộ phận kế tiếp theo quy trình (Đóng gói đứng cuối → KCS). Chọn lại được.</summary>
        public static string NhoDefault(string group, LedgerRow row) => group == "PKG" ? "KCS" : NextGroup(group, row);

        public static string NextGroup(string from) => from switch { "KHO" => "GC", "GC" => "HTSP", "HTSP" => "KCS", "KCS" => "PKG", "PKG" => "KHO", _ => "" };
        public static string PrevGroup(string from) => from switch { "GC" => "KHO", "HTSP" => "GC", "KCS" => "HTSP", "PKG" => "KCS", _ => "" };
        /// <summary>[LAMHO-L2-KCS 2026-11-07] Nhóm trước theo PO: HTSP chỉ có mã Taro làm hộ (hàng Gia công giao thẳng KCS, HTSP chỉ nhận giao theo NC)
        ///   thì nhóm trước của KCS là Gia công — nơi gây lỗi mặc định khi KCS tích "Lỗi công đoạn trước" (trước: HTSP → vụ ghi HTSP gây, hàng lỗi trả về
        ///   HTSP ô Hàng lỗi nếu người dùng không đổi). Nguồn: CLAUDE (rà độc lập Gói 6 L2, sổ dòng LAMHO-L2-KCS); Hùng 07/11 22:38 giao Gói 8.</summary>
        public static string PrevGroup(string from, LedgerRow? row)
            => from == "KCS" && row != null && HtspNoOwnWork(row) ? "GC" : PrevGroup(from);   // [GOI8-THAP-E] HtspOnlyLamHo → HtspNoOwnWork (+ PO không có công đoạn HTSP)
        /// <summary>[GOI8-THAP-E 2026-11-08] HTSP không có công đoạn của mình trong PO: không có mã chính nào ngoài mã chuẩn bị / mã Taro làm hộ — gồm PO không có
        ///   snapshot HTSP (Part không khai Taro / Bavia / Rửa) và PO HTSP chỉ làm hộ (LAMHO-L2-KCS). Trước: PO không có HTSP thì nhóm trước của KCS vẫn là HTSP
        ///   (vụ "Lỗi công đoạn trước" ở KCS mặc định ghi HTSP gây, hàng lỗi mặc định trả HTSP) và form giao Hàng mới từ Gia công mặc định HTSP.
        ///   Chỉ đổi giá trị MẶC ĐỊNH trên form (người dùng vẫn đổi được); chặn ở máy chủ giữ nguyên. Nguồn: CLAUDE (rà độc lập Gói 8, sổ GOI8-THAP (e));
        ///   Hùng 08/11 11:24 OK Gói 10.</summary>
        ///   [GOI8-THAP-E rà độc lập Gói 10 T1] PO cũ chưa có snapshot HTSP mà HTSP VẪN nhận làm hàng thật (Nhận sản xuất > 0, giao Hàng mới tự do GN-ROUTE-FREE)
        ///   thì KHÔNG coi là "không có công đoạn" (trước bản sửa: KCS lỗi công đoạn trước bỏ trống nơi gây → vụ ghi Gia công dù hàng đi HTSP → KCS).
        ///   Nguồn: CLAUDE (rà độc lập Gói 10, ca R1 → TaroScen T23c).
        public static bool HtspNoOwnWork(LedgerRow row)
            => HandoverLedgerService.HtspOnlyLamHo(row)
            || (!row.G("HTSP").Steps.Any(s => !s.IsPrep) && row.G("HTSP").NhanSanXuat <= 0);
        /// <summary>[GOI8-THAP-E 2026-11-08] Nhóm kế tiếp theo PO: Gia công → KCS khi HTSP không có công đoạn của mình (mặc định nhóm nhận Hàng mới trên form).</summary>
        public static string NextGroup(string from, LedgerRow? row)
            => from == "KHO" && row != null && HandoverLedgerService.KhoTaroRun(row) != null ? "HTSP"   // [KHO-TARO-THANG] NC đầu Taro: Kho giao thẳng Taro
             : from == "GC" && row != null && HtspNoOwnWork(row) && row.G("HTSP").ChoNhan <= 0 ? "KCS" : NextGroup(from);
        //   [GOI8-THAP-E rà độc lập Gói 10 vòng 2] HTSP đang có phiếu chờ nhận (PO chưa snapshot HTSP, Gia công vừa giao HTSP) → phiếu sau vẫn mặc định HTSP.
        //   Nguồn: CLAUDE (rà độc lập Gói 10 vòng 2, ca RV2-B → TaroScen T23d).
    }
}
