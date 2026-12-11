// [XLTU-SCEN 2026-12-11] Kịch bản cố định "xltu": số HIỂN THỊ bảng giao nhận khi bộ phận sửa đạt rồi giao về nơi báo lỗi ([XL-TU-SUA-HIEN]).
//   Nguồn: KHÁCH 11/12 (PO 0003795450: GC làm xong NC1, NC2 phát hiện 5 lỗi BM → nhờ HTSP sửa hộ, 3 đạt — "PM giao cả ô hàng sửa + ô hàng đã xử lý ở HTSP
//   + ô nhận Hàng sửa đã xử lý … số vẫn cân nhưng sinh SL ảo"); HÙNG 11/12 13:46 "sửa luôn".
//   Đáp án độc lập = bảng giao nhận của mockup khách đã duyệt: TH5 / TH7 (HTSP chỉ Nhận / Giao · Hàng sửa), TH4 (Kho · Giao · Hàng lỗi 2, không ô Hàng lỗi đã xử lý),
//   TH10 (Gia công · Giao · Hàng lỗi 5; HTSP trung gian Nhận / Giao · Hàng lỗi đã xử lý 5 — giữ nguyên). Bằng hàm thật HandoverService.SaveFormAsync + sổ chung.
//   Sổ gốc (G.NhanLoiXl, G.GiaoLoiXl, G.GiaoSua, G.GiaoLoi, Tồn, SuaGiu, XlGiu) KHÔNG đổi — kiểm cả số gốc để chứng minh chỉ phần hiển thị đổi.
//   Sau MỖI bước ghi: Check() chung (cân PO, không ô âm, vụ cân, khung lỗi, dòng B cuối = sổ, Đang ở đâu + HienCheck cho sổ và mọi dòng B).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static partial class SuaScen
{
    /// <summary>Dựng ca khách 11/12: Kho → GC 10 · GC NC1 OK 10 · GC phát hiện 5 lỗi ở "đã làm xong NC1, chưa làm NC2" (lỗi do mình) → Gửi HTSP sửa → HTSP nhận ô Hàng sửa 5.</summary>
    static async Task<long> PreHtspSuaHo(AppDbContext db, HandoverService svc)
    {
        await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
        await svc.ReceiveAsync(LastTx(db), 10, 0, null, Gc);
        await VuHelp.Wts(db, "GC", "NC1", null, 10, 0, Gc, 0);
        var g = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho;
                                       r.ToGroup = "HTSP"; r.Qty = 5; r.CatId = 1; });
        var tx = Tx(db);
        Ok(g.Ok && tx.ToGroupCode == "HTSP" && tx.ToCell == HandoverCell.Sua && tx.QtyIssued == 5 && tx.NgCaseId != null,
           "Gia công phát hiện 5 lỗi ở NC2, Gửi bộ phận khác sửa → phiếu GC → HTSP ô Hàng sửa 5, mã vụ mới", g.Error + $" | {tx.ToGroupCode} {tx.ToCell} {tx.QtyIssued} vụ {tx.NgCaseId}");
        var k = await svc.ReceiveAsync(tx.HandoverTxId, 5, 0, null, 1);
        Ok(k.Ok, "HTSP nhận 5 vào ô Hàng sửa", k.Error);
        return tx.NgCaseId!.Value;
    }

    static string Hien(LedgerGroup g) => $"{g.Code}: Nhận Sửa {g.NhanSua} · Giao Sửa hiện {g.HienGiaoSua} (gốc {g.GiaoSua}) · Giao Lỗi hiện {g.HienGiaoLoi} (gốc {g.GiaoLoi}) · Nhận XL hiện {g.HienNhanLoiXl} (gốc {g.NhanLoiXl}) · Giao XL hiện {g.HienGiaoLoiXl} (gốc {g.GiaoLoiXl}) · Tồn {g.Ton} · SuaGiu {g.SuaGiu} · XlGiu {g.XlGiu}";

    public static async Task<int> RunXlTu()
    {
        fails = 0;
        HandoverService.TuXacNhanSuaDat = true;

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[H1] Ca khách 11/12 (PO 0003795450): HTSP sửa hộ 5 chiếc Gia công báo lỗi — đạt 1 giao GC · đạt 0 chưa đạt 1 · đạt 2 chưa đạt 1 giao GC");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreHtspSuaHo(db, svc);
            var b = await Check(db, "H1 HTSP giữ ô Hàng sửa 5");
            var f1 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; r.SuaTo = "GC"; });
            var a = await Check(db, "H1 lần 1: đạt 1 giao GC");
            var H = a.G("HTSP");
            Ok(f1.Ok && H.HienGiaoSua == 1 && H.HienNhanLoiXl == 0 && H.HienGiaoLoiXl == 0 && H.SuaGiu == 4 && H.XlGiu == 0 && H.Ton == b.G("HTSP").Ton - 1,
               "HTSP: Giao · Hàng sửa 1, KHÔNG có Nhận / Giao · Hàng lỗi đã xử lý; ô Hàng sửa còn 4, Tồn 4", f1.Error + " | " + Hien(H));
            Ok(H.GiaoSua == 1 && H.NhanLoiXl == 1 && H.GiaoLoiXl == 1, "Sổ gốc không đổi (Giao Sửa 1 · Nhận XL 1 · Giao XL 1 — chỉ phần hiển thị tách)", Hien(H));

            var f2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; r.SuaFailTra = true; });
            var c = await Check(db, "H1 lần 2: đạt 0 chưa đạt 1 (tự trả GC)");
            H = c.G("HTSP");
            Ok(f2.Ok && H.HienGiaoSua == 2 && H.HienNhanLoiXl == 0 && H.HienGiaoLoiXl == 0 && H.NhanLoi == 0 && H.HienGiaoLoi == 0 && H.SuaGiu == 3,
               "HTSP: Giao · Hàng sửa 2 (Cách Y: chiếc chưa đạt không qua ô Hàng lỗi HTSP)", f2.Error + " | " + Hien(H));

            var f3 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.Fail = 1; r.SuaFailTra = true; r.SuaTo = "GC"; });
            var d = await Check(db, "H1 lần 3: đạt 2 giao GC, chưa đạt 1 tự trả GC");
            H = d.G("HTSP");
            Ok(f3.Ok && H.NhanSua == 5 && H.HienGiaoSua == 5 && H.HienNhanLoiXl == 0 && H.HienGiaoLoiXl == 0 && H.HienGiaoLoi == 0 && H.SuaGiu == 0 && H.XlGiu == 0 && H.LoiGiu == 0 && H.Ton == 0,
               "Mockup TH5 / TH7: HTSP chỉ Nhận · Hàng sửa 5 / Giao · Hàng sửa 5, Tồn 0 — hết \"SL ảo\" 3 ở 2 ô Hàng lỗi đã xử lý", f3.Error + " | " + Hien(H));
            Ok(H.NhanLoiXl == 3 && H.GiaoLoiXl == 3 && H.GiaoSua == 5, "Sổ gốc HTSP như trước bản sửa (Nhận XL 3 · Giao XL 3 · Giao Sửa 5)", Hien(H));

            foreach (var t in db.HandoverTransactions.List.Where(t => t.Status == "PENDING" && t.ToGroupCode == "GC").ToList())
            {
                var lo = HandoverCell.DesigOf(t.ToCell) == HandoverCell.Loi;
                await svc.ReceiveAsync(t.HandoverTxId, lo ? 0 : t.QtyIssued, lo ? t.QtyIssued : 0, null, Gc);
            }
            var e = await Check(db, "H1 Gia công nhận đủ");
            var G = e.G("GC");
            Ok(G.HienNhanLoiXl == 3 && G.NhanLoiXl == 3 && G.NhanLoiVe == 2 && G.HienGiaoSua == 0 && e.G("HTSP").HienNhanLoiXl == 0,
               "Gia công: Nhận · Hàng lỗi đã xử lý 3 · Hàng sửa trả về chưa đạt 2 (nơi nhận hàng đã sửa vẫn hiện như cũ)", Hien(G) + $" · nlv {G.NhanLoiVe}");
            var bH = e.G("HTSP").Explains["GiaoSua"];
            Ok(bH.Result == 5 && bH.Terms.Any(t => t.Sign == -1 && t.Value == 3 && t.Label.StartsWith("Phần sửa đạt vào giữ"))
               && bH.Terms.Any(t => t.Sign == 1 && t.Value == 3 && t.Label.StartsWith("Phần sửa đạt đã giao đi") && t.Docs.Count > 0 && t.Docs.All(x => x.Kind == "PHIEU"))
               && bH.Terms.Where(t => t.Label.StartsWith("Phần sửa đạt")).All(t => bH.Formula.Contains(t.Label)),   // [rà độc lập] chữ dòng = chữ công thức
               "Diễn giải HTSP · Giao · Hàng sửa: Kết quả sửa 5 − phần đạt chưa tính lúc ghi 3 + phần đạt đã giao về nơi báo lỗi 3 (chứng từ = phiếu) = 5",
               string.Join(" ; ", bH.Terms.Select(t => $"{(t.Sign < 0 ? "−" : "+")}{t.Value} {t.Label}")));
        }

        Console.WriteLine("[H2] \"Sửa đạt → giao đến\" = Chưa giao: HTSP sửa đạt 2 giữ chờ trả → chưa tính giao; giao sau từ \"Hàng đã sửa chờ trả\" → tính Giao · Hàng sửa");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreHtspSuaHo(db, svc);
            var b = await Check(db, "H2 trước");
            var f = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; });
            var a = await Check(db, "H2 sửa đạt 2, chưa giao");
            var H = a.G("HTSP");
            Ok(f.Ok && H.XlGiu == 2 && H.SuaGiu == 3 && H.Ton == 5 && H.HienGiaoSua == 0 && H.HienNhanLoiXl == 0 && H.HienGiaoLoiXl == 0,
               "HTSP: Tồn 5 (ô Hàng sửa 3 + đã sửa chờ trả 2), chưa tính Giao · Hàng sửa, không hiện Nhận · Hàng lỗi đã xử lý", f.Error + " | " + Hien(H));
            Ok(H.GiaoSua == 2 && H.NhanLoiXl == 2 && H.Ton == b.G("HTSP").Ton, "Sổ gốc: Giao Sửa 2 · Nhận XL 2 · Tồn không đổi", Hien(H));
            var g2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Tot; r.Pos = "TONXL"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.ToGroup = "GC"; r.Qty = 2; });
            var c = await Check(db, "H2 giao sau 2 về GC");
            H = c.G("HTSP");
            Ok(g2.Ok && H.XlGiu == 0 && H.Ton == 3 && H.HienGiaoSua == 2 && H.HienGiaoLoiXl == 0 && H.HienNhanLoiXl == 0,
               "Phiếu rời đi → HTSP · Giao · Hàng sửa 2, Tồn 3, không hiện Giao · Hàng lỗi đã xử lý", g2.Error + " | " + Hien(H));
            var st = HandoverLedgerService.ComputeSteps((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            var sK = st.LastOrDefault(x => x.Kind == "KQSUA");
            var sP = st.Last();
            Ok(sK != null && sK.Row.G("HTSP").HienGiaoSua == 0 && sP.Row.G("HTSP").HienGiaoSua == 2,
               "Dòng B: bước Kết quả sửa chưa tính giao, bước phiếu mới tính Giao · Hàng sửa 2", sK == null ? "không thấy dòng B Kết quả sửa" : $"B{sK.Index} {sK.Row.G("HTSP").HienGiaoSua} · B{sP.Index} {sP.Row.G("HTSP").HienGiaoSua}");
            // [rà độc lập] huỷ phiếu giao hàng đã sửa (chưa nhận) → về như lúc chưa giao
            var vx = await svc.VoidIssueAsync(Tx(db).HandoverTxId, "thu", 1, new[] { "HTSP" });
            var v = await Check(db, "H2 huỷ phiếu giao hàng đã sửa");
            H = v.G("HTSP");
            Ok(vx.Ok && H.XlGiu == 2 && H.Ton == 5 && H.HienGiaoSua == 0 && H.HienGiaoLoiXl == 0 && H.XlTuGS == 0,
               "Huỷ phiếu: HTSP lại giữ 2 chờ trả, Giao · Hàng sửa về 0, không hiện Giao · Hàng lỗi đã xử lý", vx.Error + " | " + Hien(H));
        }

        Console.WriteLine("[H3] TH4: Kho sửa đạt 2 (ô Hàng lỗi) giao về Gia công → mockup: Kho · Giao · Hàng lỗi 2, không ô Hàng lỗi đã xử lý; Gia công · Nhận · Hàng lỗi đã xử lý 2");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreTh4(db, svc);
            var b = await Check(db, "H3 Kho giữ 2 lỗi");
            var f = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "GC"; });
            var a = await Check(db, "H3 Kho sửa đạt + giao GC");
            var K = a.G("KHO");
            Ok(f.Ok && K.HienGiaoLoi == b.G("KHO").HienGiaoLoi + 2 && K.HienNhanLoiXl == 0 && K.HienGiaoLoiXl == 0 && K.NhanLoiXl == 2 && K.GiaoLoiXl == 2,
               "Kho: Giao · Hàng lỗi +2; Nhận / Giao · Hàng lỗi đã xử lý không hiện (sổ gốc vẫn 2 / 2)", f.Error + " | " + Hien(K));
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 2, 0, null, Gc);
            var c = await Check(db, "H3 GC nhận");
            Ok(c.G("GC").HienNhanLoiXl == 2 && c.G("KHO").HienNhanLoiXl == 0, "Gia công · Nhận · Hàng lỗi đã xử lý 2 (mockup TH4)", Hien(c.G("GC")));
        }

        Console.WriteLine("[H4] TH10: Gia công sửa đạt 5 giao HTSP → HTSP trả KCS: Gia công · Giao · Hàng lỗi 5 (không ô XL) · HTSP trung gian Nhận / Giao · Hàng lỗi đã xử lý 5 (giữ nguyên)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreTh10(db, svc);
            var b = await Check(db, "H4 GC giữ 5 lỗi");
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 5; r.SuaTo = "HTSP"; });
            var a = await Check(db, "H4 GC sửa đạt + giao HTSP");
            var G = a.G("GC");
            Ok(f.Ok && G.HienGiaoLoi == b.G("GC").HienGiaoLoi + 5 && G.HienNhanLoiXl == 0 && G.HienGiaoLoiXl == 0, "Gia công · Giao · Hàng lỗi 5, không hiện ô Hàng lỗi đã xử lý (mockup TH10)", f.Error + " | " + Hien(G));
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 5, 0, null, 1);
            var g2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Tot; r.Pos = "TONXL"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.ToGroup = "KCS"; r.Qty = 5; });
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 5, 0, null, Kcs);
            var d = await Check(db, "H4 HTSP giao KCS, KCS nhận");
            var H = d.G("HTSP");
            Ok(g2.Ok && H.HienNhanLoiXl == 5 && H.HienGiaoLoiXl == 5 && H.HienGiaoSua == 0 && d.G("KCS").HienNhanLoiXl == 5,
               "HTSP trung gian · Nhận / Giao · Hàng lỗi đã xử lý 5 · KCS · Nhận · Hàng lỗi đã xử lý 5 (mockup TH10 — không đổi)", g2.Error + " | " + Hien(H));
        }

        Console.WriteLine("[H5] Chữ dòng Lịch sử: Kết quả sửa đạt 0 không ghi \"chờ KCS xác nhận\" (khách 11/12 PO 0003795450 B11)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreHtspSuaHo(db, svc);
            var f = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; r.SuaFailTra = true; });
            await Check(db, "H5 đạt 0 chưa đạt 1");
            var tr = HandoverNgTrace.Build((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            var txt = string.Join(" | ", tr.Events.Where(x => x.Type == "KQ_SUA").Select(x => x.Text));
            Ok(f.Ok && txt.Contains("đạt 0") && !txt.Contains("chờ KCS"), "Dòng Kết quả sửa: \"đạt 0\", không có \"chờ KCS xác nhận\"", txt);
        }

        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }
}
