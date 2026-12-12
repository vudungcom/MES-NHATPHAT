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

            {   // [PH1112C-NGTRACE-KN 2026-12-11] chữ bảng "Theo từng vụ lỗi" cột Nhận lỗi
                var ct = HandoverNgTrace.BuildCases(a).Single(x => x.Id == vu);
                Ok(ct.NhanLoi == "Kho giữ 3 (không nhận lúc nhận)", "Bảng theo mã vụ, cột Nhận lỗi: \"Kho giữ 3 (không nhận lúc nhận)\" (trước: \"Kho 3\")", ct.NhanLoi);
            }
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
            {   // [PH1112C-LS-GOP 2026-12-11] Lịch sử phiếu: Kết quả sửa Kho + phiếu Hàng mới cùng lần lưu → 1 thẻ
                var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), await svc.GetRepairsAsync(1));
                var kq = db.HandoverRepairResults.List.Single();
                Ok(mg.Count == 1 && mg.TryGetValue(t3.HandoverTxId, out var rid) && rid == kq.HandoverRepairResultId,
                   "Lịch sử phiếu: phiếu Kho → Gia công Hàng mới 2 gộp cùng thẻ với Kết quả sửa Kho (1 lần lưu \"Sửa đạt → giao đến\")", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
                var lg6 = await svc.GetLogsAsync(1);
                foreach (var x in lg6) x.IssuedAt = x.IssuedAt.AddSeconds(6);   // bản sao hiển thị: phiếu lập 6 s sau Kết quả sửa = lần lưu khác
                Ok(HandoverForm.LogRepairMerge(lg6, await svc.GetRepairsAsync(1)).Count == 0, "Lịch sử phiếu: phiếu lập quá 5 s sau Kết quả sửa (lần lưu khác) → không gộp (rà độc lập L4)");
            }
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
            {   // [PH1112C-LS-GOP] Kết quả sửa Gia công bước 5 (không lập phiếu) và phiếu nhờ sửa bước 4 không gộp — vẫn chỉ 1 cặp
                var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), await svc.GetRepairsAsync(1));
                Ok(mg.Count == 1 && mg.ContainsKey(t3.HandoverTxId), "Lịch sử phiếu: chỉ cặp bước 3 gộp; Kết quả sửa không lập phiếu (bước 5) và phiếu nhờ sửa (bước 4) giữ thẻ riêng",
                   string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
            {   // [PH1112C-NGTRACE-KN] sau khi Kho tự sửa 2 + gửi sửa 1: vẫn ghi "giữ … (không nhận lúc nhận, tự xử lý)"
                var ct = HandoverNgTrace.BuildCases(e).Single(x => x.Id == vu);
                Ok(ct.NhanLoi == "Kho 3 (không nhận lúc nhận, ở lại Kho rồi tự xử lý)", "Bảng theo mã vụ, cột Nhận lỗi sau khi Kho tự sửa: \"Kho 3 (không nhận lúc nhận, ở lại Kho rồi tự xử lý)\" — không ghi \"giữ\" (rà độc lập L7)", ct.NhanLoi);
            }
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
            {   // [PH1112C-LS-GOP] Lịch sử phiếu: Kết quả sửa HTSP + phiếu HTSP → Kho ô Hàng lỗi đã xử lý cùng lần lưu → 1 thẻ
                var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), await svc.GetRepairsAsync(1));
                Ok(mg.Count == 1 && mg.TryGetValue(t2.HandoverTxId, out var rid) && rid == db.HandoverRepairResults.List.Single().HandoverRepairResultId,
                   "Lịch sử phiếu: phiếu HTSP → Kho ô Hàng lỗi đã xử lý gộp cùng thẻ Kết quả sửa HTSP (mockup D6: 1 dòng \"Sửa đạt — trả nơi báo lỗi\")", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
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
            {   // [PH1112C-NGTRACE-KN] dữ liệu cũ (có phiếu trả tự lập — Kho nhận lại thật): giữ chữ cũ
                var ct = HandoverNgTrace.BuildCases(a).Single(x => x.Id == back.NgCaseId);
                Ok(ct.NhanLoi == "Kho 2", "Bảng theo mã vụ kiểu cũ (Kho đã nhận lại phiếu trả): cột Nhận lỗi giữ \"Kho 2\"", ct.NhanLoi);
            }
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


        // ═════════════════════════════════════════════════════════════════
        // [PH1112C-SCEN 2026-12-11] Gói PH1112c ý 1 — đáp án CỐ ĐỊNH cho các nhánh "lỗi lúc nhận — bên nhận không nhận" mà trước chỉ fuzz ngẫu nhiên phủ
        //   (rà độc lập TH23 11/12). Số mong đợi tính tay theo luật [TH23-KN] / mockup (ghi ở từng ca), KHÔNG đọc lại công thức sổ.
        //   Nguồn: CLAUDE (rà độc lập TH23 11/12); HÙNG 11/12 19:08 "ok chạy luôn" gói PH1112c.
        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K11] (đáp án chờ khách Câu hỏi 1 — cách A hiện tại) Gia công giao HTSP 10, HTSP nhận 8 lỗi 2 (không nhận) → Gia công tự sửa đạt 2 → giao HTSP ô Hàng lỗi đã xử lý");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Gc);
            foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "HTSP", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, 1, ngCategoryId: 2);
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K11 HTSP nhận 8 + lỗi 2");
            Ok(HandoverForm.RepairTarget(a, vu, "GC") == HandoverLedgerService.RepXong && HandoverForm.SuaGive(a, "GC", a.Cases[vu]) is { Dest: "HTSP", Cell: HandoverCell.Xl },
               "Cách A: Gia công sửa đạt chiếc HTSP không nhận → giữ ô Tồn hàng lỗi đã xử lý (@XONG), \"Đạt → giao đến\" HTSP ô Hàng lỗi đã xử lý");
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var t = Tx(db);
            Ok(f.Ok && t.FromGroupCode == "GC" && t.ToGroupCode == "HTSP" && t.FromCell == HandoverCell.Xl && t.ToCell == HandoverCell.Xl && t.QtyIssued == 2 && t.NgCaseId == vu,
               "Kết quả sửa Gia công đạt 2 + phiếu Gia công → HTSP ô Hàng lỗi đã xử lý 2, cùng vụ (1 lần lưu)", f.Error + $" | {t.FromCell}→{t.ToCell} {t.QtyIssued}");
            var k = await svc.ReceiveAsync(t.HandoverTxId, 2, 0, null, 1);
            var b = await Check(db, "K11 HTSP nhận 2 hàng đã sửa");
            var G = b.G("GC"); var H = b.G("HTSP");
            // tính tay (chạy thử 11/12): GC Giao Mới 10 − 2 không nhận = 8 · Giao Lỗi 2 (chiếc mình sửa, tính khi phiếu rời đi — XL-TU-SUA-HIEN) · Nhận Lỗi 2 − 2 = 0;
            //   HTSP Nhận Mới 10 − 2 = 8 · Nhận XL 2 · Giao Lỗi 2 − 2 = 0 · Chưa làm 8 + 2 = 10 · Tồn 10
            Ok(k.Ok && G.HienGiaoMoi == 8 && G.HienGiaoLoi == 2 && G.HienGiaoLoiXl == 0 && G.HienNhanLoi == 0 && G.HienNhanLoiXl == 0 && G.Ton == 0 && G.LoiGiu == 0 && G.XlGiu == 0,
               "Gia công (chạy thử 11/12): Giao · Hàng mới 8 · Giao · Hàng lỗi 2 · Giao · Hàng lỗi đã xử lý 0 · Nhận · Hàng lỗi 0 · Tồn 0", k.Error + " | " + Kn(G));
            Ok(H.HienNhanMoi == 8 && H.HienNhanLoiXl == 2 && H.HienGiaoLoi == 0 && H.ChuaLam == 10 && H.Ton == 10,
               "HTSP (chạy thử 11/12): Nhận · Hàng mới 8 · Nhận · Hàng lỗi đã xử lý 2 · Giao · Hàng lỗi 0 · Chưa làm 10 · Tồn 10", Kn(H));
            Ok(b.Cases[vu].Lech == 0 && b.Cases[vu].HeldAt("GC", HandoverCell.Loi) == 0 && b.Cases[vu].Transit == 0, "Vụ cân, không còn giữ / đang chuyển");
        }

        Console.WriteLine("[K12] Kho giao thẳng Taro (NC đầu Taro) 10, Taro nhận 9 lỗi 1 (không nhận) → Kho nhờ HTSP sửa → HTSP sửa đạt: KHÔNG tính lại Hàng mới");
        {
            WtsSvcHelp.Reset();
            var db = Seed(firstExcluded: true);
            db.KhPlanRouteSnapshotTaro.List.Add(new KhPlanRouteSnapshotTaro { SnapshotId = 2, KhPlanDetailId = 1, StepOrder = 2, NC = "NC1", WtsTaskCode = "T0" });
            db.Fixup();
            var svc = new HandoverService(db);
            var a0 = await Check(db, "K12 dựng");
            Ok(HandoverLedgerService.KhoTaroRun(a0) != null, "PO có đoạn Taro đầu chuỗi (NC1 máy loại trừ, Taro ở NC1)");
            var g = await svc.IssueSpecialAsync(1, "KHO", "HTSP", 10, 1, HandoverPurpose.HelpSend, HandoverLedgerService.VaoCode, null, null);
            var k = await svc.ReceiveAsync(LastTx(db), 9, 1, null, 1, ngCategoryId: 1);
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K12 Taro nhận 9 + lỗi 1");
            var K = a.G("KHO"); var G = a.G("GC"); var H = a.G("HTSP");
            Ok(g.Ok && k.Ok && AutoBacks(db) == 0 && a.Cases[vu].HeldAt("KHO", HandoverCell.Loi) == 1 && K.LoiGiu == 1,
               "Không phiếu trả: phôi lỗi ở lại ô Hàng lỗi Kho (vụ mới)", g.Error + k.Error + " | " + Kn(K));
            // tính tay: Kho Giao · Hàng mới 10 − 1 = 9 · Nhận · Hàng lỗi 1 − 1 = 0; Gia công "Nhận vào" + giao theo NC cùng số (10) − 1 không nhận = 9 / 9;
            //   HTSP Nhận · Giao theo NC 10 − 1 = 9 · Giao · Hàng lỗi 1 − 1 = 0 · đang giữ hàng theo NC 9
            Ok(K.HienGiaoMoi == 9 && K.HienNhanLoi == 0 && K.GiaoMoi == 10 && K.NhanLoi == 1, "Kho: Giao · Hàng mới 9 (sổ gốc 10) · Nhận · Hàng lỗi 0 (sổ gốc 1)", Kn(K));
            Ok(G.HienNhanMoi == 9 && G.HienGiaoLamHo == 9 && G.NhanMoi == 10 && G.GiaoLamHo == 10 && G.ChuaLam == 0,
               "Gia công: Nhận · Hàng mới 9 · Giao · Giao theo NC 9 (sổ gốc 10 / 10) · Chưa làm 0", Kn(G) + $" · gh {G.HienGiaoLamHo}/{G.GiaoLamHo}");
            Ok(H.HienNhanLamHo == 9 && H.HienGiaoLoi == 0 && H.NhanLamHo == 10 && H.LamHoGiu == 9,
               "HTSP: Nhận · Giao theo NC 9 (sổ gốc 10) · Giao · Hàng lỗi 0 · đang giữ hàng theo NC 9", Kn(H) + $" · nh {H.HienNhanLamHo}/{H.NhanLamHo} giữ {H.LamHoGiu}");
            var e1 = G.Explains["NhanMoi"]; var e2 = H.Explains["NhanLamHo"];
            Ok(e1.Result == 9 && e1.Terms.Any(x => x.Sign < 0 && x.Value == 1 && x.Label.Contains("Taro không nhận")) && e2.Result == 9 && e2.Terms.Any(x => x.Sign < 0 && x.Value == 1),
               "Diễn giải: Gia công Nhận · Hàng mới 10 − 1 \"phôi lỗi Taro không nhận\" = 9; HTSP Nhận · Giao theo NC 10 − 1 = 9",
               string.Join(" ; ", e1.Terms.Select(x => $"{x.Sign * x.Value} {x.Label}")) + " || " + string.Join(" ; ", e2.Terms.Select(x => $"{x.Sign * x.Value} {x.Label}")));
            // Kho nhờ HTSP sửa phôi lỗi đó → HTSP sửa đạt
            var f1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "HTSP"; r.Qty = 1; });
            var t1 = Tx(db);
            var k1 = await svc.ReceiveAsync(t1.HandoverTxId, 1, 0, null, 1);
            var f2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var c = await Check(db, "K12 HTSP sửa đạt phôi lỗi Kho nhờ");
            K = c.G("KHO"); H = c.G("HTSP");
            // tính tay: lần không nhận đến từ phiếu giao theo NC (không phải phiếu Hàng mới thường) → sửa đạt KHÔNG chuyển sang Hàng mới:
            //   Kho Giao · Hàng mới vẫn 9, Giao · Hàng lỗi 1 (gửi sửa); HTSP Nhận · Hàng sửa 1, Nhận · Hàng mới 0
            Ok(f1.Ok && k1.Ok && f2.Ok && t1.ToCell == HandoverCell.Sua, "Kho gửi HTSP sửa 1 (ô Hàng sửa), HTSP nhận, ghi Kết quả sửa đạt 1", f1.Error + k1.Error + f2.Error);
            Ok(K.HienGiaoMoi == 9 && K.HienGiaoLoi == 1 && H.HienNhanSua == 1 && H.HienNhanMoi == 0,
               "Không tính lại Hàng mới (lần không nhận từ phiếu giao theo NC): Kho Giao · Hàng mới 9 · Giao · Hàng lỗi 1; HTSP Nhận · Hàng sửa 1 · Nhận · Hàng mới 0", Kn(K) + " | " + Kn(H));
        }

        Console.WriteLine("[K13] Giao theo NC (Taro làm hộ NC2) + lỗi lúc nhận ở cả 2 chiều: HTSP không nhận 1 (ở lại Gia công) · Gia công không nhận 1 lúc HTSP trả về (ở lại HTSP)");
        {
            WtsSvcHelp.Reset();
            var db = SeedExclMid(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 5, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 5, 0, null, Gc);
            var w = await WtsSvcHelp.SaveAsync(db, 1, "GC", "NC1", null, 5, 0, Gc);
            var hs = await svc.IssueSpecialAsync(1, "GC", "HTSP", 5, Gc, HandoverPurpose.HelpSend, "NC1", null, "lam ho taro");
            var k = await svc.ReceiveAsync(LastTx(db), 4, 1, null, 1, ngCategoryId: 2);
            var v1 = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K13 HTSP nhận theo NC 4 + lỗi 1");
            var G = a.G("GC"); var H = a.G("HTSP");
            // tính tay: GC Giao theo NC 5 − 1 = 4 · Nhận · Hàng lỗi 1 − 1 = 0 · giữ 1 lỗi; HTSP Nhận theo NC 5 − 1 = 4 · Giao · Hàng lỗi 1 − 1 = 0 · giữ theo NC 4
            Ok(w.Ok && hs.Ok && k.Ok && AutoBacks(db) == 0 && G.HienGiaoLamHo == 4 && G.GiaoLamHo == 5 && G.HienNhanLoi == 0 && G.LoiGiu == 1 && a.Cases[v1].HeldAt("GC", HandoverCell.Loi) == 1,
               "Gia công: Giao theo NC 4 (sổ gốc 5) · Nhận · Hàng lỗi 0 · giữ 1 chiếc lỗi (ô Hàng lỗi Gia công)", w.Err + hs.Error + k.Error + " | " + Kn(G) + $" · gh {G.HienGiaoLamHo}/{G.GiaoLamHo}");
            Ok(H.HienNhanLamHo == 4 && H.NhanLamHo == 5 && H.HienGiaoLoi == 0 && H.LamHoGiu == 4, "HTSP: Nhận theo NC 4 (sổ gốc 5) · Giao · Hàng lỗi 0 · giữ theo NC 4", Kn(H) + $" · nh {H.HienNhanLamHo}/{H.NhanLamHo} giữ {H.LamHoGiu}");
            var wt = await WtsSvcHelp.SaveAsync(db, 1, "TARO", null, "T2", 4, 0, 1, stepNc: "NC2");
            var hr = await svc.IssueSpecialAsync(1, "HTSP", "GC", 4, 1, HandoverPurpose.HelpReturn, null, "NC3", "tra ve");
            var k2 = await svc.ReceiveAsync(LastTx(db), 3, 1, null, Gc, ngCategoryId: 2);
            var v2 = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var b = await Check(db, "K13 Gia công nhận trả về 3 + lỗi 1");
            G = b.G("GC"); H = b.G("HTSP");
            // tính tay: HTSP Giao theo NC 4 − 1 = 3 · Nhận · Hàng lỗi 1 − 1 = 0 · giữ 1 lỗi; GC Nhận theo NC 4 − 1 = 3 · Giao · Hàng lỗi (trả nơi gây) 1 − 1 = 0 · NC3 chờ 3
            Ok(wt.Ok && hr.Ok && k2.Ok && AutoBacks(db) == 0 && H.HienGiaoLamHo == 3 && H.GiaoLamHo == 4 && H.HienNhanLoi == 0 && H.LoiGiu == 1 && b.Cases[v2].HeldAt("HTSP", HandoverCell.Loi) == 1,
               "HTSP: Giao theo NC 3 (sổ gốc 4) · Nhận · Hàng lỗi 0 · giữ 1 lỗi", wt.Err + hr.Error + k2.Error + " | " + Kn(H) + $" · gh {H.HienGiaoLamHo}/{H.GiaoLamHo}");
            var nc3 = G.Steps.FirstOrDefault(s => s.Code == "NC3");
            Ok(G.HienNhanLamHo == 3 && G.NhanLamHo == 4 && G.HienGiaoLoi == 0 && G.LoiGiu == 1 && nc3 != null && nc3.Waiting == 3,
               "Gia công: Nhận theo NC 3 (sổ gốc 4) · Giao · Hàng lỗi 0 · vẫn giữ 1 lỗi (vụ trước) · NC3 chờ 3", Kn(G) + $" · nh {G.HienNhanLamHo}/{G.NhanLamHo} NC3 {nc3?.Waiting}");
        }

        Console.WriteLine("[K14] Đóng gói giao Kho thành phẩm 10, Kho nhận 9 lỗi 1 (không nhận): Kho không ghi ô nào, chiếc lỗi ở lại ô Hàng lỗi Đóng gói");
        {
            WtsSvcHelp.Reset();
            var db = SeedN19(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI", toNC: "NC1");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
            foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await WtsSvcHelp.SaveAsync(db, 1, "GC", nc, null, 10, 0, 1);
            await svc.IssueByCellAsync(1, "GC", "PKG", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
            await WtsSvcHelp.SaveAsync(db, 1, "PKG", null, "P1", 10, 0, 1);
            var gk = await svc.IssueByCellAsync(1, "PKG", "KHO", 10, 1, "MOI", false, "MOI");
            var b0 = await Check(db, "K14 trước Kho nhận");
            var kB = b0.G("KHO");
            var nk = await svc.ReceiveAsync(LastTx(db), 9, 1, null, 1, ngCategoryId: 1);
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K14 Kho nhận thành phẩm 9 + lỗi 1");
            var P = a.G("PKG"); var K = a.G("KHO");
            // tính tay: PKG Giao · Hàng mới 10 − 1 = 9 · Nhận · Hàng lỗi 1 − 1 = 0 · giữ 1 lỗi; Kho: thành phẩm nhập 9, không ô nào của Kho đổi (không giữ thành phẩm)
            Ok(gk.Ok && nk.Ok && AutoBacks(db) == 0 && P.HienGiaoMoi == 9 && P.GiaoMoi == 10 && P.HienNhanLoi == 0 && P.NhanLoi == 1 && P.LoiGiu == 1 && a.Cases[vu].HeldAt("PKG", HandoverCell.Loi) == 1,
               "Đóng gói: Giao · Hàng mới 9 (sổ gốc 10) · Nhận · Hàng lỗi 0 (sổ gốc 1) · giữ 1 lỗi", gk.Error + nk.Error + " | " + Kn(P));
            Ok(K.HienNhanTong == kB.HienNhanTong && K.HienGiaoTong == kB.HienGiaoTong && K.KnNhanTong == 0 && K.KnGiaoTong == 0 && K.Ton == kB.Ton && a.TpNhap == 9,
               "Kho: Tổng Nhận / Giao / Tồn không đổi, không khoản \"không nhận\" nào ở Kho · thành phẩm nhập 9", Kn(K) + $" · tp {a.TpNhap}");
        }

        Console.WriteLine("[K15] Phôi bù theo mã vụ (XLBU): Gia công nhận 0, lỗi 1 (không nhận) → phôi bù lỗi ở lại ô Hàng lỗi Kho; Gia công Nhận · Hàng lỗi đã xử lý 0");
        {
            WtsSvcHelp.Reset();
            var db = SeedN19(); var svc = new HandoverService(db);
            var vu = await PreTh1b(db, svc);
            var bu = await svc.ReceiveReplacementAsync(1, vu, 1, null, 1);
            var gb = await KhoGiao(svc, 1, vu);
            var t = Tx(db);
            var b0 = await Check(db, "K15 Kho giao bù theo vụ");
            var k = await svc.ReceiveAsync(t.HandoverTxId, 0, 1, null, Gc, ngCategoryId: 1);
            var v2 = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K15 Gia công nhận bù: lỗi 1");
            var K = a.G("KHO"); var G = a.G("GC");
            // tính tay: Kho Giao · Hàng mới 11 − 1 = 10 · Nhận · Hàng lỗi 1 − 1 = 0 · giữ 1 phôi bù lỗi; GC Nhận · Hàng lỗi đã xử lý 1 − 1 = 0 ·
            //   Giao · Hàng lỗi 2 (trả khách 1 lúc dựng + trả lỗi lúc nhận 1) − 1 = 1 (chỉ chiếc trả khách)
            Ok(bu.Ok && gb.Ok && t.ToCell == HandoverCell.BuVu && k.Ok && AutoBacks(db) == 0 && v2 != vu && a.Cases[v2].HeldAt("KHO", HandoverCell.Loi) == 1 && K.LoiGiu == 1,
               "Phôi bù lỗi lúc nhận: vụ mới, ở lại ô Hàng lỗi Kho (không phiếu trả)", bu.Error + gb.Error + k.Error + " | " + Kn(K));
            Ok(K.HienGiaoMoi == 10 && K.GiaoMoi == 11 && K.HienNhanLoi == 0 && G.HienNhanLoiXl == 0 && G.NhanLoiXl == 1 && G.HienGiaoLoi == 1 && G.GiaoLoi == 2 && G.HienNhanMoi == 10,
               "Kho Giao · Hàng mới 10 (sổ gốc 11) · Nhận · Hàng lỗi 0; Gia công Nhận · Hàng lỗi đã xử lý 0 (sổ gốc 1) · Giao · Hàng lỗi 1 (chỉ trả khách; sổ gốc 2) · Nhận · Hàng mới 10", Kn(K) + " | " + Kn(G));
            Ok(a.Cases[vu].BuVao == 1 && a.Cases[vu].Lech == 0 && a.Cases[v2].Lech == 0, "Vụ cũ: Bù vào 1 (phiếu đã nhận hết) · 2 vụ cân", $"bù vào {a.Cases[vu].BuVao}");
        }

        Console.WriteLine("[K16] Phiếu từ ô Hàng lỗi đã xử lý gồm 1 chiếc tự sửa (ô Hàng lỗi) + 1 chiếc sửa giúp (ô Hàng sửa) cùng vụ; HTSP nhận 1 lỗi 1 (không nhận) → trừ đúng cột");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Gc);
            foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "HTSP", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
            // HTSP phát hiện 2 chiếc lỗi do Gia công (hàng chưa làm): trả Gia công 1 (ô Hàng lỗi) + nhờ Gia công sửa 1 (ô Hàng sửa)
            var f0 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "GC"; r.Action = HandoverForm.AGiu; r.Qty = 2; r.CatId = 2; });
            var vu = db.NgCases.List.Max(x => x.NgCaseId);
            var f1 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PTra; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(LastTx(db), 0, 1, null, Gc, null, HandoverCell.Loi);
            var f2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, Gc);
            var s1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var s2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var a = await Check(db, "K16 Gia công giữ 2 hàng đã sửa (1 tự sửa + 1 sửa giúp)");
            Ok(f0.Ok && f1.Ok && f2.Ok && s1.Ok && s2.Ok && a.G("GC").XlGiu == 2 && a.G("GC").XlTuL == 1 && a.G("GC").XlTuS == 1,
               "Dựng: Gia công giữ ô Tồn hàng lỗi đã xử lý 2 (1 từ ô Hàng lỗi, 1 từ ô Hàng sửa)", $"{f0.Error}|{f1.Error}|{f2.Error}|{s1.Error}|{s2.Error} · xl {a.G("GC").XlGiu} L {a.G("GC").XlTuL} S {a.G("GC").XlTuS}");
            var gB = a.G("GC");
            var g = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Tot; r.Pos = "TONXL"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.ToGroup = "HTSP"; r.Qty = 2; });
            var t = Tx(db);
            var k = await svc.ReceiveAsync(t.HandoverTxId, 1, 1, null, 1);
            var b = await Check(db, "K16 HTSP nhận 1 + lỗi 1 phiếu hàng đã sửa");
            var G = b.G("GC"); var H = b.G("HTSP");
            // tính tay: phiếu 2 = FIFO 1 chiếc tự sửa (L, ghi trước) + 1 chiếc sửa giúp (S). Gia công Giao (Hàng sửa + Hàng lỗi + Hàng lỗi đã xử lý) chỉ tăng 1 (chiếc HTSP nhận);
            //   chiếc không nhận trừ theo thứ tự cột phần mềm chọn (phần nhận vào giữ → Hàng sửa → Hàng lỗi) → Giao · Hàng sửa +1 − 1 = 0, Giao · Hàng lỗi +1;
            //   chiếc không nhận ở lại ô Hàng lỗi Gia công cùng vụ (giữ 1), ô Tồn hàng lỗi đã xử lý hết
            Ok(g.Ok && k.Ok && t.FromCell == HandoverCell.Xl && b.Cases[vu].HeldAt("GC", HandoverCell.Loi) == 1 && G.LoiGiu == 1 && G.XlGiu == 0,
               "Chiếc không nhận ở lại ô Hàng lỗi Gia công, cùng vụ", g.Error + k.Error + " | " + Kn(G));
            var dS = G.HienGiaoSua - gB.HienGiaoSua; var dL = G.HienGiaoLoi - gB.HienGiaoLoi; var dX = G.HienGiaoLoiXl - gB.HienGiaoLoiXl;
            Ok(dS + dL + dX == 1 && dS == 0 && dL == 1 && dX == 0,
               "Phiếu hàng đã sửa 2, HTSP nhận 1: Gia công Giao (Hàng sửa + Hàng lỗi + Hàng lỗi đã xử lý) tăng đúng 1 — chiếc không nhận trừ ở cột Hàng sửa (phần sửa giúp), còn Giao · Hàng lỗi +1",
               $"Δ gs {dS} · gl {dL} · gx {dX} | " + Kn(G));
            Ok(H.HienNhanLoiXl == 1 && H.HienGiaoLoi == 2, "HTSP: Nhận · Hàng lỗi đã xử lý 1 · Giao · Hàng lỗi 2 (trả + gửi sửa)", Kn(H));
            {   // [PH1112C-LS-GOP] phiếu giao từ ô Tồn hàng lỗi đã xử lý ở lần lưu riêng (2 Kết quả sửa, mỗi cái đạt 1) → không gộp
                var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), await svc.GetRepairsAsync(1));
                Ok(mg.Count == 0, "Lịch sử phiếu: phiếu hàng đã sửa giao ở lần lưu riêng (không phải \"Sửa đạt → giao đến\") giữ thẻ riêng", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
        }

        Console.WriteLine("[K17] Workflow OFF: phiếu tự trả \"Sửa chưa đạt\" (LOIV) bị bên nhận đếm lỗi lúc nhận (nhận vào ô Hàng mới) → không ghi vụ \"không nhận\" cho phần sửa sau");
        {
            WtsSvcHelp.Reset();
            var db = Seed(workflow: false); var svc = new HandoverService(db);
            var f1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; r.CatId = 1; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, Gc);
            var vu = Tx(db).NgCaseId ?? 0;
            var f2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; r.SuaFailTra = true; });
            var tv = Tx(db);
            var k = await svc.ReceiveAsync(tv.HandoverTxId, 0, 1, null, 1, null, HandoverCell.Moi, "thu nhan o hang moi", 1);
            var a = await Check(db, "K17 Kho nhận phiếu tự trả: lỗi lúc nhận 1 (ô Hàng mới)");
            var G = a.G("GC");
            Ok(f1.Ok && f2.Ok && HandoverCell.IsTraVe(tv.ToCell) && k.Ok && AutoBacks(db) == 0 && G.LoiGiu == 1,
               "Dựng: phiếu tự trả LOIV Gia công → Kho; Kho (OFF) nhận vào ô Hàng mới, lỗi lúc nhận 1 → chiếc ở lại ô Hàng lỗi Gia công", $"{f1.Error}|{f2.Error}|{k.Error} · {tv.ToCell} · " + Kn(G));
            // tính tay: bên giao là phiếu tự trả (Gia công đã trừ ở Nhận · Hàng lỗi — N18) → không chỉnh cột bên giao; bên nhận Kho Nhận · Hàng mới 20 + 1 − 1 = 20
            Ok(G.KnGiaoTong == 0 && G.KnNhanTong == 0 && a.G("KHO").HienNhanMoi == 20 && a.G("KHO").HienGiaoLoi == a.G("KHO").GiaoLoi - 1,
               "Gia công: không khoản \"không nhận\" nào (phiếu tự trả giữ như sổ); Kho: Nhận · Hàng mới 20 (20 phôi + 1 − 1 không nhận) · Giao · Hàng lỗi − 1", Kn(G) + " | " + Kn(a.G("KHO")));
            var vk = a.Cases.Values.Single(c => c.HeldAt("GC", HandoverCell.Loi) > 0).Id;   // phiếu tự trả mang sẵn vụ → lỗi lúc nhận vẫn vụ đó (N12)
            Ok(vk == vu, "Chiếc Kho không nhận ở lại ô Hàng lỗi Gia công, CÙNG vụ của phiếu tự trả (N12)", $"vụ giữ {vk} · vụ phiếu {vu}");
            var f3 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vk; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var b = await Check(db, "K17 Gia công tự sửa đạt chiếc Kho không nhận");
            G = b.G("GC");
            Ok(f3.Ok && G.KnGiaoLoi == 0 && G.KnNhanLoiXl == 0 && G.HienGiaoLoi == G.GiaoLoi - G.XlTuL + G.XlTuGL && G.HienNhanLoiXl == G.NhanLoiXl - G.XlTuS - G.XlTuL,
               "Gia công tự sửa đạt chiếc đó: hiện như sửa thường (không có khoản \"tự sửa chiếc bên nhận không nhận\" — rà độc lập Thấp 2)", f3.Error + " | " + Kn(G) + $" · knGL {G.KnGiaoLoi} knNX {G.KnNhanLoiXl}");
            {   // mức sổ: bỏ dấu đích (@XONG) của Kết quả sửa trong BẢN SAO đầu vào → nhánh "bên giao tự sửa đạt về hàng tốt" (đích "") được xét;
                //   lần không nhận của phiếu tự trả không ghi vụ "không nhận" → vẫn không có khoản tự sửa (trước rà Thấp 2: có −1). Không ghi DB.
                var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
                foreach (var rp in inp.Repairs.Where(x => x.Group == "GC" && x.Cell == HandoverCell.Loi)) rp.ToNC = null;
                var cmp = HandoverLedgerService.Compute(inp).G("GC");
                Ok(cmp.KnGiaoLoi == 0 && cmp.KnNhanLoiXl == 0, "Sổ (đích \"\"): lần nhận phiếu tự trả không ghi vụ \"không nhận\" → không có khoản tự sửa về hàng tốt", $"knGL {cmp.KnGiaoLoi} knNX {cmp.KnNhanLoiXl}");
            }
        }

        Console.WriteLine("[K18] Huỷ lần nhận kiểu mới bị K5 chặn (Kho đã huỷ 1 chiếc lỗi đang giữ): lời báo + gợi ý gỡ chỉ đúng phiếu huỷ hàng lỗi; gỡ theo gợi ý được");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            var sig0 = Sig(await Check(db, "K18 trước nhận"));
            await svc.ReceiveAsync(LastTx(db), 8, 2, null, Gc, ngCategoryId: 1);
            var rc = db.HandoverReceives.List.Last();
            var vu = rc.NgCaseId!.Value;
            var f = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AHuy; r.Qty = 1; });
            var huy = Tx(db).HandoverTxId;
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            var plan = HandoverWhy.Plan(inp, HandoverWhy.OpVoidReceive(rc.ReceiveId), new HashSet<string> { "R:" + rc.ReceiveId }, loopOp: true);
            Ok(f.Ok && plan.Complete && plan.Steps.Count == 1 && plan.Steps[0].Id == huy,
               $"Gợi ý gỡ: đúng 1 bước — phiếu huỷ hàng lỗi #{huy} (chiếc lỗi bên nhận không nhận đã được Kho xử lý)", f.Error + " | " + string.Join(" → ", plan.Steps.Select(s => s.Kind + "#" + s.Id)));
            var v = await svc.VoidReceiveAsync(rc.ReceiveId, "nhap sai", Gc, new[] { "GC" });
            Ok(!v.Ok && v.Error.Contains($"#{huy}"), $"Lời báo chặn huỷ lần nhận có nhắc phiếu #{huy}", v.Error);
            var vh = await svc.VoidIssueAsync(huy, "huy nham", 1, new[] { "KHO" });
            var v2 = await svc.VoidReceiveAsync(rc.ReceiveId, "nhap sai", Gc, new[] { "GC" });
            var c = await Check(db, "K18 gỡ theo gợi ý");
            Ok(vh.Ok && v2.Ok && Sig(c) == sig0 && c.G("KHO").LoiGiu == 0, "Huỷ phiếu huỷ hàng lỗi rồi huỷ lần nhận: được, sổ như trước khi nhận", vh.Error + "|" + v2.Error);
        }

        Console.WriteLine("[K19] Một phiếu Kho → Gia công 20, 2 lần nhận có lỗi (2 vụ): vụ A — nhờ Gia công sửa 1 chưa đạt (tự trả về Kho) rồi Kho tự sửa đạt 2 giao lại; vụ B — nhờ Gia công sửa 3 đạt");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 20, 1, "MOI", false, "MOI");
            var tx = LastTx(db);
            var r1 = await svc.ReceiveAsync(tx, 8, 2, null, Gc, ngCategoryId: 1);
            var vA = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var r2 = await svc.ReceiveAsync(tx, 7, 3, null, Gc, ngCategoryId: 1);
            var vB = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var a = await Check(db, "K19 sau 2 lần nhận");
            // tính tay: Kho Giao · Hàng mới 20 − 2 − 3 = 15 · giữ 5 lỗi (2 vụ); Gia công Nhận · Hàng mới 15 · Chưa làm 15
            Ok(r1.Ok && r2.Ok && vA != vB && AutoBacks(db) == 0 && a.G("KHO").HienGiaoMoi == 15 && a.G("KHO").LoiGiu == 5 && a.G("GC").HienNhanMoi == 15 && a.G("GC").ChuaLam == 15
               && a.Cases[vA].HeldAt("KHO", HandoverCell.Loi) == 2 && a.Cases[vB].HeldAt("KHO", HandoverCell.Loi) == 3,
               "2 lần nhận cùng phiếu, 2 vụ: Kho Giao · Hàng mới 15 · giữ 2 + 3 lỗi; Gia công Nhận · Hàng mới 15 · Chưa làm 15", r1.Error + r2.Error + " | " + Kn(a.G("KHO")) + " | " + Kn(a.G("GC")));
            // vụ A: nhờ Gia công sửa 1 → chưa đạt, tự trả Kho → Kho nhận lại (ô Hàng lỗi)
            var fA1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vA; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, Gc);
            var fA2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vA; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; r.SuaFailTra = true; });
            var tv = Tx(db);
            var kA = await svc.ReceiveAsync(tv.HandoverTxId, 0, 1, null, 1, null, HandoverCell.Loi);
            // Kho tự sửa đạt cả 2 chiếc vụ A (1 chưa từng ra khỏi Kho + 1 vừa quay về sau sửa chưa đạt) → giao Gia công Hàng mới 2
            var fA3 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vA; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "GC"; });
            await svc.ReceiveAsync(LastTx(db), 2, 0, null, Gc);
            // vụ B: nhờ Gia công sửa 3 → đạt 3
            var fB1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vB; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 3; });
            await svc.ReceiveAsync(LastTx(db), 3, 0, null, Gc);
            var fB2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vB; r.Action = HandoverForm.ASua; r.Pass = 3; });
            var b = await Check(db, "K19 cuối");
            var K = b.G("KHO"); var G = b.G("GC");
            Ok(fA1.Ok && fA2.Ok && HandoverCell.IsTraVe(tv.ToCell) && kA.Ok && fA3.Ok && fB1.Ok && fB2.Ok, "Dựng các bước được", $"{fA1.Error}|{fA2.Error}|{kA.Error}|{fA3.Error}|{fB1.Error}|{fB2.Error}");
            // tính tay Kho: Giao · Hàng mới 22 (20 + 2 tự sửa giao) − 5 không nhận + 3 (vụ B sửa giúp đạt → Hàng mới) = 20;
            //   Giao · Hàng lỗi 6 (gửi sửa A 1 + tự sửa A 2 + gửi sửa B 3) − 1 (tự sửa chiếc chưa từng rời Kho — trần 2 không nhận − 1 đã rời bằng phiếu) − 3 (vụ B → Hàng mới) = 2;
            //   Nhận · Hàng lỗi đã xử lý 2 − 1 = 1 (chiếc quay về là chiếc "thường"); Nhận · Hàng lỗi 5 − 5 = 0; Nhận · Hàng sửa trả về chưa đạt 1; Tồn 0
            Ok(K.HienGiaoMoi == 20 && K.HienGiaoLoi == 2 && K.HienNhanLoiXl == 1 && K.HienNhanLoi == 0 && K.NhanLoiVe == 1 && K.LoiGiu == 0 && K.Ton == 0,
               "Kho: Giao · Hàng mới 20 · Giao · Hàng lỗi 2 · Nhận · Hàng lỗi đã xử lý 1 · Nhận · Hàng lỗi 0 · Nhận · Hàng sửa trả về chưa đạt 1 · Tồn 0", Kn(K) + $" · nlv {K.NhanLoiVe}");
            // tính tay Gia công: Nhận · Hàng mới 22 − 5 + 3 = 20 · Nhận · Hàng sửa 4 − 3 = 1 · Giao · Hàng sửa 4 − 3 = 1 (chiếc sửa chưa đạt tự trả) · Nhận · Hàng lỗi đã xử lý 3 − 3 = 0 · Giao · Hàng lỗi 0 · Chưa làm 20
            Ok(G.HienNhanMoi == 20 && G.HienNhanSua == 1 && G.HienGiaoSua == 1 && G.HienNhanLoiXl == 0 && G.HienGiaoLoi == 0 && G.ChuaLam == 20 && G.Ton == 20,
               "Gia công: Nhận · Hàng mới 20 · Nhận · Hàng sửa 1 · Giao · Hàng sửa 1 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng lỗi 0 · Chưa làm 20", Kn(G));
            Ok(b.Cases[vA].Lech == 0 && b.Cases[vB].Lech == 0 && b.Cases[vA].HeldAt("KHO", HandoverCell.Loi) == 0 && b.Cases[vB].HeldAt("GC", HandoverCell.Sua) == 0, "2 vụ cân, không còn giữ");
            {   // [PH1112C-LS-GOP] chỉ cặp Kho tự sửa đạt 2 + phiếu Hàng mới 2; phiếu tự trả LOIV (Sửa chưa đạt) giữ thẻ riêng (mockup D6 dòng riêng)
                var logs = await svc.GetLogsAsync(1);
                var mg = HandoverForm.LogRepairMerge(logs, await svc.GetRepairsAsync(1));
                var pA = logs.Single(x => x.FromGroupCode == "KHO" && x.Purpose == HandoverPurpose.New && x.QtyIssued == 2);
                Ok(mg.Count == 1 && mg.ContainsKey(pA.HandoverTxId) && !mg.ContainsKey(tv.HandoverTxId), "Lịch sử phiếu: chỉ gộp Kết quả sửa Kho + phiếu Hàng mới 2; phiếu tự trả chưa đạt giữ thẻ riêng",
                   string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
        }

        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }
}
