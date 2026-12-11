// [TH23-SCEN 2026-12-11] Kịch bản cố định "th23": gói TH2 / TH3 (phản hồi test khách 11/12).
//   Nguồn: KHÁCH 11/12 (sheet "test giao nhận" cột I: TH2 + TH3 lỗi; trả lời 3 ảnh "như mình gửi" — TH3 cách (2): 17 là hàng mới, 3 chiếc lỗi lúc nhận ở lại Kho;
//   TH2: lỗi phần mềm, sửa theo mockup đã duyệt) + 23/11 (mockup TH3, TH2, Sơ đồ chung — "lỗi lúc nhận ở lại bên giao", mọi bộ phận); HÙNG 11/12 14:30 OK bản em hiểu 5 ý.
//   Đáp án độc lập = bảng giao nhận của mockup (PH1112_TH3 "Đề xuất — sau bước 5", TH3 23/11 "Sau bước 4" / "Sau bước 5", PH1112_TH2 "Sau khi sửa") + luật:
//     [TH23-KN] bên nhận không nhận chiếc lỗi: không phiếu trả, chiếc lỗi ở lại ô Hàng lỗi bên giao (mã vụ mới), Nhận / Giao chỉ tính số đạt;
//     bên giao tự sửa đạt → Hàng mới; bên nhận sửa giúp chiếc chưa từng nhận đạt → Hàng mới cả 2 bên, không phiếu;
//     [TH23-KHO-NHO] Kho tự phát hiện, nhờ bộ phận khác sửa đạt → giao đến Kho ô Hàng lỗi đã xử lý, Kho có lại phôi.
//   Sau MỖI bước ghi: Check() chung (cân PO, không ô âm, vụ cân, khung lỗi, dòng B cuối = sổ, Đang ở đâu, HienCheck sổ + mọi dòng B).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static partial class SuaScen
{
    static string Kn(LedgerGroup g) => $"{g.Code}: Nhận Mới {g.HienNhanMoi} (gốc {g.NhanMoi}) · Nhận Lỗi {g.HienNhanLoi} (gốc {g.NhanLoi}) · Nhận Sửa {g.HienNhanSua} (gốc {g.NhanSua})"
        + $" · Nhận XL {g.HienNhanLoiXl} (gốc {g.NhanLoiXl}) · Giao Mới {g.HienGiaoMoi} (gốc {g.GiaoMoi}) · Giao Lỗi {g.HienGiaoLoi} (gốc {g.GiaoLoi}) · Giao Sửa {g.HienGiaoSua} (gốc {g.GiaoSua})"
        + $" · Giao XL {g.HienGiaoLoiXl} · Tồn {g.Ton} · Tồn lỗi {g.LoiGiu} · Tồn sửa {g.SuaGiu} · Còn giao {g.ConGiao} · Chưa làm {g.ChuaLam}";

    static int AutoBacks(AppDbContext db) => db.HandoverTransactions.List.Count(t => t.SourceReceiveId != null && !t.IsVoided);

    /// <summary>PH1112_TH3 / TH3: Kho → GC <paramref name="n"/> Hàng mới; GC nhận đạt n − <paramref name="ng"/>, lỗi (không nhận) <paramref name="ng"/>. Trả mã vụ.</summary>
    static async Task<long> PreKn(AppDbContext db, HandoverService svc, decimal n, decimal ng, string tag)
    {
        var g = await svc.IssueByCellAsync(1, "KHO", "GC", n, 1, "MOI", false, "MOI");
        var k = await svc.ReceiveAsync(LastTx(db), n - ng, ng, null, Gc, ngCategoryId: 1);
        Ok(g.Ok && k.Ok, $"{tag} bước 1–2: Kho giao {n}, Gia công nhận đạt {n - ng} · lỗi (không nhận) {ng}", g.Error + " | " + k.Error);
        var rc = db.HandoverReceives.List.Last();
        return rc.NgCaseId ?? 0;
    }

    public static async Task<int> RunTh23()
    {
        fails = 0;
        HandoverService.TuXacNhanSuaDat = true;
        HandoverService.TuLapPhieuTraNg = false;

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K1] PH1112_TH3 (PO 0003854274): Kho giao 20 → GC nhận 17, lỗi 3 không nhận → Kho tự sửa đạt 2 giao luôn → Kho nhờ GC sửa 1 → GC sửa đạt 1");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreKn(db, svc, 20, 3, "K1");
            var a = await Check(db, "K1 sau bước 2");
            var K = a.G("KHO"); var G = a.G("GC");
            var cs = db.NgCases.List.Single(x => x.NgCaseId == vu);
            Ok(AutoBacks(db) == 0 && db.HandoverTransactions.List.Count == 1, "Bước 2: KHÔNG lập phiếu trả tự lập (Kho không phải bấm Nhận)", $"phiếu {db.HandoverTransactions.List.Count} · tự lập {AutoBacks(db)}");
            Ok(cs.OriginKind == NgOrigin.Nhan && cs.DetectGroupCode == "GC" && cs.CauseGroupCode == "KHO" && a.Cases[vu].HeldAt("KHO", HandoverCell.Loi) == 3,
               "Mã vụ mới: NG lúc nhận, nơi phát hiện Gia công, nơi làm lỗi Kho — 3 chiếc đang giữ ở ô Hàng lỗi Kho", $"{cs.OriginKind} {cs.DetectGroupCode} {cs.CauseGroupCode} held {a.Cases[vu].HeldAt("KHO", HandoverCell.Loi)}");
            Ok(K.HienGiaoMoi == 17 && K.HienNhanLoi == 0 && K.LoiGiu == 3 && K.Ton == 3 && K.ConGiao == 0,
               "Mockup bước 2: Kho Giao · Hàng mới tính 17, Kho Nhận · Hàng lỗi 0, Kho đang giữ 3 chiếc lỗi (Tồn hàng lỗi 3)", Kn(K));
            Ok(G.HienNhanMoi == 17 && G.HienGiaoLoi == 0 && G.ChuaLam == 17 && G.Ton == 17, "Mockup bước 2: Gia công Nhận · Hàng mới 17, Giao · Hàng lỗi 0, Chưa làm 17", Kn(G));
            Ok(K.GiaoMoi == 20 && K.NhanLoi == 3 && G.NhanMoi == 20 && G.GiaoLoi == 3, "Sổ gốc như lần nhận không phiếu trả cũ (Kho Giao Mới 20 · Nhận Lỗi 3; GC Nhận Mới 20 · Giao Lỗi 3) — chỉ phần hiển thị đổi", Kn(K) + " | " + Kn(G));
            var eK = K.Explains["GiaoMoi"];
            Ok(eK.Result == 17 && eK.Terms.Any(t => t.Sign == -1 && t.Value == 3 && t.Label.Contains("không nhận")) && eK.Terms.Sum(t => t.Sign * t.Value) == 17,
               "Diễn giải Kho · Giao · Hàng mới: phiếu 20 − bên nhận không nhận 3 (lỗi lúc nhận) = 17", string.Join(" ; ", eK.Terms.Select(t => $"{(t.Sign < 0 ? "−" : "+")}{t.Value} {t.Label}")));
            var st = HandoverLedgerService.ComputeSteps((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            var sN = st.Last(x => x.Kind == "NHAN");
            Ok(sN.Text.Contains("nhận 17") && sN.Text.Contains("không nhận, ở lại ô Hàng lỗi Kho") && !sN.Text.Contains("trả ngay") && !sN.Text.Contains("→ phiếu trả"),
               "Dòng B lần nhận: \"Gia công nhận 17 · ô Hàng mới · lỗi lúc nhận 3 — không nhận, ở lại ô Hàng lỗi Kho\"", sN.Text);
            var tr = HandoverNgTrace.Build((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            Ok(a.Cases[vu].Hops.Any(h => h.Kind == "KN" && h.Group == "KHO" && h.Other == "GC" && h.Qty == 3) && HandoverNgTrace.HopLabel(a.Cases[vu].Hops.First(h => h.Kind == "KN")).Contains("không nhận"),
               "Đường đi vụ: chặng \"Lỗi lúc nhận — bên nhận không nhận, ở lại bên giao\" (Kho giữ)", string.Join(" | ", a.Cases[vu].Hops.Select(h => h.Kind + ":" + h.Group + "/" + h.Other + "=" + h.Qty)));

            // bước 3: Kho tự sửa đạt 2 — giao luôn Gia công Hàng mới
            Ok(HandoverForm.SuaGive(a, "KHO", a.Cases[vu]) is { Dest: "GC", Cell: HandoverCell.Moi }, "Bước 3: ô \"Đạt → giao đến\" mặc định Gia công, vào ô Hàng mới (Gia công chưa nhận 2 chiếc này)");
            var f3 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "GC"; });
            var t3 = Tx(db);
            Ok(f3.Ok && t3.FromGroupCode == "KHO" && t3.ToGroupCode == "GC" && t3.FromCell == HandoverCell.Moi && t3.ToCell == HandoverCell.Moi && t3.QtyIssued == 2,
               "Bước 3: Kết quả sửa Kho đạt 2 + phiếu Kho → Gia công Hàng mới 2 (1 lần lưu)", f3.Error + $" | {t3.FromGroupCode}→{t3.ToGroupCode} {t3.FromCell}→{t3.ToCell} {t3.QtyIssued}");
            var b = await Check(db, "K1 sau bước 3 (chưa nhận)");
            K = b.G("KHO");
            Ok(K.HienGiaoMoi == 19 && K.HienGiaoLoi == 0 && K.HienNhanLoiXl == 0 && K.HienNhanLoi == 0 && K.LoiGiu == 1 && K.ConGiao == 0,
               "Kho: Giao · Hàng mới 19 (17 + 2), Giao · Hàng lỗi 0, Nhận · Hàng lỗi đã xử lý 0 (tự sửa chiếc không nhận — về hàng tốt, không hiện), còn giữ 1 lỗi", Kn(K));
            Ok(K.GiaoLoi == 2 && K.NhanLoiXl == 2, "Sổ gốc Kho: Kết quả sửa vẫn ghi Giao · Hàng lỗi (tự sửa) 2 + Nhận · Hàng lỗi đã xử lý 2", Kn(K));
            await svc.ReceiveAsync(t3.HandoverTxId, 2, 0, null, Gc);
            var c = await Check(db, "K1 GC nhận 2");
            Ok(c.G("GC").HienNhanMoi == 19 && c.G("GC").ChuaLam == 19, "Gia công nhận 2 vào ô Hàng mới (như phôi): Nhận · Hàng mới 19", Kn(c.G("GC")));

            // bước 4: Kho nhờ GC sửa 1
            var f4 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            var t4 = Tx(db);
            Ok(f4.Ok && t4.FromCell == HandoverCell.Loi && t4.ToCell == HandoverCell.Sua && t4.NgCaseId == vu, "Bước 4: phiếu Kho → Gia công ô Hàng sửa 1, cùng mã vụ", f4.Error);
            await svc.ReceiveAsync(t4.HandoverTxId, 1, 0, null, Gc);
            var d = await Check(db, "K1 sau bước 4");
            K = d.G("KHO"); G = d.G("GC");
            Ok(K.HienGiaoMoi == 19 && K.HienGiaoLoi == 1 && K.HienNhanLoi == 0 && K.LoiGiu == 0 && G.HienNhanMoi == 19 && G.HienNhanSua == 1 && G.HienGiaoLoi == 0,
               "Mockup TH3 \"Sau bước 4\" (số PO này): Kho Giao Mới 19 · Giao Lỗi 1 · Nhận Lỗi 0; Gia công Nhận Mới 19 · Nhận Sửa 1 · Giao Lỗi 0", Kn(K) + " | " + Kn(G));

            // bước 5: GC sửa đạt 1 → Hàng mới của GC, không phiếu
            Ok(HandoverForm.SuaGive(d, "GC", d.Cases[vu]) == null, "Bước 5: không có ô \"Sửa đạt → giao đến\" (không lập phiếu — mockup)");
            var nTx = db.HandoverTransactions.List.Count;
            var f5 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var e = await Check(db, "K1 sau bước 5");
            K = e.G("KHO"); G = e.G("GC");
            Ok(f5.Ok && db.HandoverTransactions.List.Count == nTx, "Bước 5: Kết quả sửa Gia công đạt 1 — không lập phiếu", f5.Error);
            Ok(K.HienGiaoMoi == 20 && K.HienNhanLoi == 0 && K.HienGiaoLoi == 0 && K.Ton == 0 && K.LoiGiu == 0,
               "Mockup PH1112_TH3 \"Đề xuất — sau bước 5\": Kho Giao · Hàng mới 20 (= 17 + 2 + 1) · Nhận · Hàng lỗi 0 · Giao · Hàng lỗi 0", Kn(K));
            Ok(G.HienNhanMoi == 20 && G.HienNhanSua == 0 && G.HienNhanLoiXl == 0 && G.HienGiaoLoi == 0 && G.HienGiaoSua == 0 && G.ChuaLam == 20 && G.Ton == 20,
               "Mockup: Gia công Nhận · Hàng mới 20 = 17 + 2 + 1 · Nhận · Hàng sửa / Hàng lỗi đã xử lý 0 / 0 · Giao · Hàng lỗi 0 · Chưa làm 20", Kn(G));
            var nc1 = G.Steps.FirstOrDefault(s => s.Code == "NC1");
            Ok(nc1 != null && nc1.Waiting == 20, "Chiếc sửa đạt làm từ NC 1 (NC1 chờ làm 20)", nc1 == null ? "không có NC1" : $"NC1 chờ {nc1.Waiting}");
            Ok(e.Cases[vu].Lech == 0 && e.Cases[vu].HeldAt("KHO", HandoverCell.Loi) == 0 && e.Cases[vu].HeldAt("GC", HandoverCell.Sua) == 0, "Vụ cân, không còn giữ ở đâu", $"lệch {e.Cases[vu].Lech}");
            var eG = G.Explains["NhanMoi"];
            Ok(eG.Result == 20 && eG.Terms.Any(t => t.Sign == 1 && t.Value == 1 && t.Label.Contains("Hàng mới")) && eG.Terms.Sum(t => t.Sign * t.Value) == 20,
               "Diễn giải Gia công · Nhận · Hàng mới: 22 − 3 (không nhận) + 1 (sửa giúp đạt → Hàng mới) = 20", string.Join(" ; ", eG.Terms.Select(t => $"{(t.Sign < 0 ? "−" : "+")}{t.Value} {t.Label}")));
        }

        Console.WriteLine("[K2] TH3 23/11 (số mockup): Kho giao 9 → GC nhận 6 lỗi 3 → Kho sửa 2 giao → nhờ GC sửa 1 → 9 / 9 / 0");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreKn(db, svc, 9, 3, "K2");
            await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "GC"; });
            await svc.ReceiveAsync(LastTx(db), 2, 0, null, Gc);
            await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, Gc);
            var a = await Check(db, "K2 sau bước 4");
            var K = a.G("KHO"); var G = a.G("GC");
            Ok(K.HienGiaoMoi == 8 && K.HienGiaoLoi == 1 && K.HienNhanLoi == 0 && G.HienNhanMoi == 8 && G.HienNhanSua == 1 && G.HienGiaoLoi == 0,
               "Mockup TH3 \"Sau bước 4\": Kho Giao Mới 8 · Giao Lỗi 1 · Nhận Lỗi 0 · GC Nhận Mới 8 · Nhận Sửa 1 · Giao Lỗi 0", Kn(K) + " | " + Kn(G));
            await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var b = await Check(db, "K2 sau bước 5");
            K = b.G("KHO"); G = b.G("GC");
            Ok(K.HienGiaoMoi == 9 && K.HienGiaoLoi == 0 && K.HienNhanLoi == 0 && G.HienNhanMoi == 9 && G.HienNhanSua == 0 && G.HienGiaoLoi == 0,
               "Mockup TH3 \"Sau bước 5\": 9 / 9 / 0 — Kho Giao Mới 9 · Giao Lỗi 0 · GC Nhận Mới 9 · Nhận Sửa 0 · Giao Lỗi 0", Kn(K) + " | " + Kn(G));
            // dòng B: bước Kết quả sửa (bước 5) tính lại Hàng mới
            var st = HandoverLedgerService.ComputeSteps((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            var sK = st.Last(x => x.Kind == "KQSUA");
            Ok(sK.Row.G("GC").HienNhanMoi == 9 && sK.Row.G("KHO").HienGiaoMoi == 9 && st[st.IndexOf(sK) - 1].Row.G("GC").HienNhanMoi == 8,
               "Dòng B: bước Kết quả sửa Gia công mới đổi Hàng sửa → Hàng mới (8 → 9)", $"B{sK.Index}");
        }

        Console.WriteLine("[K3] Huỷ lần nhận kiểu mới: về như chưa nhận; Kho đã xử lý chiếc lỗi → chặn (K5)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            var b0 = await Check(db, "K3 trước nhận");
            var sig0 = Sig(b0);
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, Gc, ngCategoryId: 1);
            var rc = db.HandoverReceives.List.Last();
            var v = await svc.VoidReceiveAsync(rc.ReceiveId, "nhap sai", Gc, new[] { "GC" });
            var a = await Check(db, "K3 huỷ lần nhận");
            Ok(v.Ok && AutoBacks(db) == 0 && Sig(a) == sig0 && a.G("KHO").LoiGiu == 0 && a.G("GC").ChoNhan == 10, "Huỷ lần nhận: Kho hết giữ 2 lỗi, phiếu về chờ nhận 10 — sổ như chưa nhận", v.Error + " | " + Kn(a.G("KHO")));
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, Gc, ngCategoryId: 1);
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var f = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AHuy; r.Qty = 1; });
            Ok(f.Ok, "Kho huỷ 1 chiếc lỗi đang giữ", f.Error);
            var sigB = Sig((await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!);
            var v2 = await svc.VoidReceiveAsync(db.HandoverReceives.List.Last().ReceiveId, "nhap sai", Gc, new[] { "GC" });
            var c = await Check(db, "K3 huỷ lần nhận sau khi Kho đã huỷ chiếc lỗi");
            Ok(!v2.Ok && Sig(c) == sigB, "Huỷ lần nhận bị chặn (Kho đã xử lý chiếc lỗi đó — K5), không ghi gì", v2.Error);
            var c2 = await Check(db, "K3 hiển thị sau huỷ chiếc lỗi");
            Ok(c2.G("KHO").HienGiaoMoi == 8 && c2.G("KHO").HienGiaoLoi == 1 && c2.G("KHO").HienNhanLoi == 0 && c2.G("KHO").LoiGiu == 1,
               "Kho: Giao · Hàng mới 8, Giao · Hàng lỗi (huỷ) 1, Nhận · Hàng lỗi 0, còn giữ 1", Kn(c2.G("KHO")));
        }

        Console.WriteLine("[K4] Sửa lần nhận kiểu mới (N22): 8 + 2 → 7 + 3 → 9 + 1 — không phiếu trả, chiếc lỗi ở lại ô Hàng lỗi bên giao");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, Gc, ngCategoryId: 1);
            var r1 = await svc.EditReceiveAsync(db.HandoverReceives.List.Last().ReceiveId, 7, 3, null, "dem lai", Gc);
            var a = await Check(db, "K4 sửa 7 + 3");
            var act = db.HandoverReceives.List.Where(x => !x.IsVoided).ToList();
            Ok(r1.Ok && AutoBacks(db) == 0 && act.Count == 1 && act[0].QtyNg == 3 && a.G("KHO").LoiGiu == 3 && a.G("KHO").HienGiaoMoi == 7 && a.G("GC").HienNhanMoi == 7,
               "Sửa lần nhận tăng NG: 1 dòng 7 + 3, không phiếu trả; Kho giữ 3, Giao · Hàng mới 7; GC Nhận · Hàng mới 7", r1.Error + " | " + Kn(a.G("KHO")));
            var r2 = await svc.EditReceiveAsync(act[0].ReceiveId, 9, 1, null, "dem lai", Gc);
            var b = await Check(db, "K4 sửa 9 + 1");
            Ok(r2.Ok && AutoBacks(db) == 0 && b.G("KHO").LoiGiu == 1 && b.G("KHO").HienGiaoMoi == 9 && b.G("GC").HienNhanMoi == 9,
               "Sửa lần nhận giảm NG (Kho chưa xử lý chiếc lỗi): Kho giữ 1, Giao · Hàng mới 9", r2.Error + " | " + Kn(b.G("KHO")));
        }

        Console.WriteLine("[K5] Bộ phận khác: Gia công giao HTSP 10, HTSP nhận 8 lỗi 2 → 2 chiếc ở lại ô Hàng lỗi Gia công (không phiếu trả)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Gc);
            foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            var g = await svc.IssueByCellAsync(1, "GC", "HTSP", 10, Gc, "MOI", false, "MOI");
            var k = await svc.ReceiveAsync(LastTx(db), 8, 2, null, 1, ngCategoryId: 2);
            var a = await Check(db, "K5 HTSP nhận 8 + 2");
            var G = a.G("GC"); var H = a.G("HTSP");
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            Ok(g.Ok && k.Ok && AutoBacks(db) == 0 && G.LoiGiu == 2 && G.HienGiaoMoi == 8 && G.HienNhanLoi == 0 && H.HienNhanMoi == 8 && H.HienGiaoLoi == 0 && H.ChuaLam == 8,
               "GC: Giao · Hàng mới 8, giữ 2 lỗi, Nhận · Hàng lỗi 0; HTSP: Nhận · Hàng mới 8, Giao · Hàng lỗi 0, Chưa làm 8", g.Error + k.Error + " | " + Kn(G) + " | " + Kn(H));
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AHuy; r.Qty = 1; });
            var b = await Check(db, "K5 GC huỷ 1 chiếc lỗi");
            Ok(f.Ok && b.G("GC").LoiGiu == 1 && b.G("GC").HienGiaoLoi == 1 && b.G("GC").HienGiaoMoi == 8, "GC huỷ 1 chiếc lỗi đang giữ: Giao · Hàng lỗi (huỷ) 1", f.Error + " | " + Kn(b.G("GC")));
        }

        Console.WriteLine("[K6] PH1112_TH2 (PO 0003822957): Kho tự phát hiện 1 phôi lỗi → nhờ HTSP sửa → HTSP sửa đạt 1 giao Kho (ô Hàng lỗi đã xử lý) → Kho nhận = có lại phôi");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var f1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho;
                                            r.ToGroup = "HTSP"; r.Qty = 1; r.CatId = 1; });
            var t1 = Tx(db); var vu = t1.NgCaseId ?? 0;
            Ok(f1.Ok && t1.ToGroupCode == "HTSP" && t1.ToCell == HandoverCell.Sua && db.NgCases.List.Single(x => x.NgCaseId == vu).DetectGroupCode == "KHO",
               "Bước 1: phiếu Kho → HTSP ô Hàng sửa 1, mã vụ mới (nơi phát hiện Kho)", f1.Error);
            await svc.ReceiveAsync(t1.HandoverTxId, 1, 0, null, 1);
            var a = await Check(db, "K6 HTSP giữ 1 hàng sửa");
            var kCon0 = a.G("KHO").ConGiao;
            Ok(HandoverForm.SuaGive(a, "HTSP", a.Cases[vu]) is { Dest: "KHO", Cell: HandoverCell.Xl } && HandoverForm.RepairTarget(a, vu, "HTSP") == HandoverLedgerService.RepXong,
               "Bước 2: ô \"Sửa đạt → giao đến\" có sẵn Kho (nơi báo lỗi), vào ô Hàng lỗi đã xử lý");
            var f2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; r.SuaTo = "KHO"; });
            var t2 = Tx(db);
            Ok(f2.Ok && t2.FromGroupCode == "HTSP" && t2.ToGroupCode == "KHO" && t2.FromCell == HandoverCell.Xl && t2.ToCell == HandoverCell.Xl && t2.NgCaseId == vu,
               "Bước 2: Kết quả sửa HTSP đạt 1 + phiếu HTSP → Kho ô Hàng lỗi đã xử lý 1 (1 lần lưu)", f2.Error + $" | {t2.FromGroupCode}→{t2.ToGroupCode} {t2.FromCell}→{t2.ToCell}");
            var b = await Check(db, "K6 HTSP sửa đạt giao Kho");
            var H = b.G("HTSP");
            Ok(H.HienNhanLoiXl == 0 && H.ChuaLam == 0 && H.Ton == 0 && H.HienGiaoSua == 1 && H.DaLam == 0,
               "Mockup PH1112_TH2 \"Sau khi sửa\": HTSP Nhận · Hàng lỗi đã xử lý 0 · Chưa làm 0 · Tồn 0 · Giao · Hàng sửa 1 (không tính như việc của HTSP)", Kn(H));
            await svc.ReceiveAsync(t2.HandoverTxId, 1, 0, null, 1);
            var c = await Check(db, "K6 Kho nhận");
            Ok(c.G("KHO").HienNhanLoiXl == a.G("KHO").HienNhanLoiXl + 1 && c.G("KHO").ConGiao == kCon0 + 1 && c.Cases[vu].Lech == 0,
               "Bước 3: Kho Nhận · Hàng lỗi đã xử lý +1 → có lại 1 phôi dùng được (Phôi còn +1)", Kn(c.G("KHO")));
            var g3 = await svc.IssueByCellAsync(1, "KHO", "GC", kCon0 + 1, 1, "MOI", false, "MOI");
            await Check(db, "K6 Kho giao hết phôi còn cho GC");
            Ok(g3.Ok, "Kho giao Gia công Hàng mới hết phôi còn (gồm chiếc đã sửa)", g3.Error);
        }

        Console.WriteLine("[K7] Kho tự phát hiện, nhờ Gia công sửa: đạt giữ chờ trả Kho (không vào Chưa làm Gia công); Workflow ON không giao đi nơi khác");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 2; r.CatId = 1; });
            var vu = Tx(db).NgCaseId ?? 0;
            await svc.ReceiveAsync(LastTx(db), 2, 0, null, Gc);
            var x = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            Ok(!x.Ok, "Sửa đạt → giao đến HTSP (không phải nơi báo lỗi Kho) — Workflow ON chặn", x.Error);
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "KHO"; });
            var a = await Check(db, "K7 GC sửa đạt 2 giao Kho");
            var G = a.G("GC");
            Ok(f.Ok && G.ChuaLam == 0 && G.Ton == 0 && Tx(db).ToGroupCode == "KHO" && Tx(db).ToCell == HandoverCell.Xl && G.HienNhanLoiXl == 0 && G.HienGiaoSua == 2,
               "Gia công: Chưa làm 0, Tồn 0 — phiếu về Kho ô Hàng lỗi đã xử lý; bảng chỉ Giao · Hàng sửa 2", f.Error + " | " + Kn(G));
        }

        Console.WriteLine("[K8] Lỗi lúc nhận phiếu hàng đã sửa (ô Hàng lỗi đã xử lý): Kho không nhận 1 → ở lại ô Hàng lỗi HTSP, cùng vụ");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "HTSP"; r.Qty = 2; r.CatId = 1; });
            var vu = Tx(db).NgCaseId ?? 0;
            await svc.ReceiveAsync(LastTx(db), 2, 0, null, 1);
            await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "KHO"; });
            var k = await svc.ReceiveAsync(LastTx(db), 1, 1, null, 1);
            var a = await Check(db, "K8 Kho nhận 1, lỗi 1");
            var H = a.G("HTSP"); var K = a.G("KHO");
            Ok(k.Ok && AutoBacks(db) == 0 && a.Cases[vu].HeldAt("HTSP", HandoverCell.Loi) == 1 && H.LoiGiu == 1 && H.HienGiaoSua == 1 && H.HienNhanLoi == 0 && H.HienGiaoLoiXl == 0,
               "HTSP giữ lại 1 lỗi cùng vụ; bảng HTSP Giao · Hàng sửa 1 (chiếc Kho nhận), Nhận · Hàng lỗi 0", k.Error + " | " + Kn(H));
            Ok(K.HienNhanLoiXl == 1 && K.HienGiaoLoi == 2 && K.HienNhanLoi == 0, "Kho Nhận · Hàng lỗi đã xử lý 1 (chỉ chiếc nhận), Giao · Hàng lỗi 2 (gửi sửa), Nhận · Hàng lỗi 0", Kn(K));
        }

        Console.WriteLine("[K9] Dữ liệu cũ giữ nghĩa cũ: lần nhận có phiếu trả tự lập (bản trước) hiện như cũ; lần nhận mới cùng PO theo luật mới");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            HandoverService.TuLapPhieuTraNg = true;
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, Gc, ngCategoryId: 1);
            HandoverService.TuLapPhieuTraNg = false;
            var back = db.HandoverTransactions.List.Single(x => x.SourceReceiveId != null);
            await svc.ReceiveAsync(back.HandoverTxId, 0, 2, null, 1);
            var a = await Check(db, "K9 kiểu cũ");
            Ok(a.G("KHO").HienGiaoMoi == 10 && a.G("KHO").HienNhanLoi == 2 && a.G("GC").HienNhanMoi == 10 && a.G("GC").HienGiaoLoi == 2,
               "Kiểu cũ: Kho Giao Mới 10 · Nhận Lỗi 2; GC Nhận Mới 10 · Giao Lỗi 2 (như trước 11/12)", Kn(a.G("KHO")) + " | " + Kn(a.G("GC")));
            await svc.IssueByCellAsync(1, "KHO", "GC", 5, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 4, 1, null, Gc, ngCategoryId: 1);
            var b = await Check(db, "K9 thêm lần nhận kiểu mới");
            Ok(AutoBacks(db) == 1 && b.G("KHO").HienGiaoMoi == 14 && b.G("KHO").HienNhanLoi == 2 && b.G("GC").HienNhanMoi == 14 && b.G("GC").HienGiaoLoi == 2 && b.G("KHO").LoiGiu == 3,
               "Lần nhận mới: không phiếu trả; Kho Giao Mới 14 (10 + 4) · Nhận Lỗi 2 (chỉ phần cũ) · giữ 3; GC Nhận Mới 14", Kn(b.G("KHO")) + " | " + Kn(b.G("GC")));
            // lần nhận không phiếu trả trước mốc (dữ liệu rất cũ, trước 23/10) giữ cách hiện cũ
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            var t5 = inp.Txs.First(x => x.Issued == 5 && x.From == "KHO"); var r5 = t5.Receives[0];
            t5.Receives[0] = r5 with { At = HandoverLedgerService.KnFrom.AddDays(-50) };
            var old = HandoverLedgerService.Compute(inp);
            Ok(old.G("KHO").HienNhanLoi == 3 && old.G("KHO").HienGiaoMoi == 15 && old.G("GC").HienNhanMoi == 15 && old.G("GC").HienGiaoLoi == 3 && old.G("KHO").LoiGiu == 3,
               "Lần nhận không phiếu trả TRƯỚC mốc (dữ liệu rất cũ, trước 23/10) hiện như cũ: NG vào Nhận · Hàng lỗi Kho, GC Nhận Mới gồm cả NG", Kn(old.G("KHO")) + " | " + Kn(old.G("GC")));
        }

        Console.WriteLine("[K10] Workflow OFF: lỗi lúc nhận cũng ở lại bên giao (luật khách — mọi bộ phận, ON / OFF như nhau)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(workflow: false); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            var k = await svc.ReceiveAsync(LastTx(db), 7, 3, null, Gc, ngCategoryId: 1);
            var a = await Check(db, "K10 OFF");
            Ok(k.Ok && AutoBacks(db) == 0 && a.G("KHO").LoiGiu == 3 && a.G("KHO").HienGiaoMoi == 7 && a.G("GC").HienNhanMoi == 7, "OFF: không phiếu trả, Kho giữ 3, Giao / Nhận · Hàng mới 7", k.Error + " | " + Kn(a.G("KHO")));
        }

        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }
}
