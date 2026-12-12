// [PH1112D-SCEN 2026-12-12] Kịch bản cố định (chạy trong "th23", sau K19): luật PH1112d [PH1112D-TU-SUA-MOI] — bên giao là bộ phận sản xuất
//   (Gia công / HTSP / KCS / Đóng gói) TỰ sửa đạt chiếc bên nhận KHÔNG nhận lúc nhận → hàng tốt của bên giao (Đã làm chưa giao), "Sửa đạt → giao đến"
//   = phiếu Hàng mới, bảng không hiện chiếc lỗi (như Kho — TH3). Đáp án = bảng số mockup PH1112_TuSua cách B (khách chọn 11/12 20:00) + tính tay theo
//   luật Kho (K1 / K19 — "giống Kho"), KHÔNG đọc lại công thức sổ. Sau mỗi bước ghi: Check() chung (cân PO, không ô âm, vụ cân, khung lỗi, dòng B, Đang ở đâu, HienCheck).
//   Nguồn: KHÁCH 11/12 20:00 (mockup PH1112_TuSua chọn cách B "giống Kho cho đồng bộ"); HÙNG 12/12 07:57 OK kế hoạch.
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static partial class SuaScen
{
    /// <summary>Dựng chuỗi Kho → GC 10 → … tới bên giao <paramref name="s"/>, rồi <paramref name="s"/> giao bộ phận kế tiếp 10 Hàng mới, bên nhận nhận 8 + lỗi 2 (không nhận).
    ///   Trả (mã vụ, bên nhận). WTS người 1 (admin). PO SuaScen.Seed: GC NC1–NC3 · HTSP Taro T1 · KCS K1 · Đóng gói P1.</summary>
    static async Task<(long Vu, string R)> PreTu(AppDbContext db, HandoverService svc, string s, string tag)
    {
        var chain = new[] { "GC", "HTSP", "KCS", "PKG", "KHO" };
        await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
        await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
        foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await WtsSvcHelp.SaveAsync(db, 1, "GC", nc, null, 10, 0, 1);
        for (int i = 0; ; i++)
        {
            var g = chain[i]; var r = chain[i + 1];
            if (g != "GC")
            {
                var w = await WtsSvcHelp.SaveAsync(db, 1, g == "HTSP" ? "TARO" : g, null, g == "HTSP" ? "T1" : g == "KCS" ? "K1" : "P1", 10, 0, 1);
                Ok(w.Ok, $"{tag} dựng: WTS {g} 10", w.Err);
            }
            var gi = await svc.IssueByCellAsync(1, g, r, 10, 1, "MOI", false, "MOI");
            if (g == s)
            {
                var k = await svc.ReceiveAsync(LastTx(db), 8, 2, null, 1, ngCategoryId: 1);
                Ok(gi.Ok && k.Ok && AutoBacks(db) == 0, $"{tag} dựng: {g} giao {r} 10 Hàng mới, {r} nhận 8 · lỗi (không nhận) 2", gi.Error + " | " + k.Error);
                return (db.HandoverReceives.List.Last().NgCaseId!.Value, r);
            }
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
        }
    }

    static async Task RunTh23d()
    {
        // ═════════════════════════════════════════════════════════════════
        // K11 (đáp án ĐỔI 12/12 — cách A → cách B): số đúng bảng mockup PH1112_TuSua "Cách B — Giống Kho ở TH3"
        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K11] (PH1112d — khách chọn cách B 11/12) Gia công giao HTSP 10, HTSP nhận 8 lỗi 2 (không nhận) → Gia công tự sửa đạt 2 → giao HTSP ô Hàng mới");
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
            Ok(HandoverForm.RepairTarget(a, vu, "GC") == HandoverLedgerService.RepTot && HandoverForm.SuaGive(a, "GC", a.Cases[vu]) is { Dest: "HTSP", Cell: HandoverCell.Moi },
               "Cách B: Gia công sửa đạt chiếc HTSP không nhận → hàng tốt của Gia công (dấu @TOT), \"Sửa đạt → giao đến\" HTSP ô Hàng mới",
               $"{HandoverForm.RepairTarget(a, vu, "GC")} · {HandoverForm.SuaGive(a, "GC", a.Cases[vu])}");
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var t = Tx(db); var kq = db.HandoverRepairResults.List.Last();
            Ok(f.Ok && t.FromGroupCode == "GC" && t.ToGroupCode == "HTSP" && t.Purpose == HandoverPurpose.New && t.FromCell == HandoverCell.Moi && t.ToCell == HandoverCell.Moi
               && t.QtyIssued == 2 && t.NgCaseId == null && kq.ToNC == HandoverLedgerService.RepTot && kq.QtyPass == 2 && kq.NgCaseId == vu,
               "Mockup cách B \"Sẽ ghi: sửa đạt 2 + phiếu Gia công → HTSP, ô Hàng mới 2\" — Kết quả sửa @TOT + phiếu Hàng mới (không mang vụ), 1 lần lưu",
               f.Error + $" | {t.Purpose} {t.FromCell}→{t.ToCell} {t.QtyIssued} vụ {t.NgCaseId} · KQ {kq.ToNC} {kq.QtyPass}");
            var b0 = await Check(db, "K11 chờ HTSP nhận");
            Ok(b0.G("GC").ConGiao == 0 && b0.G("GC").XlGiu == 0 && b0.G("GC").LoiGiu == 0 && b0.G("HTSP").ChoNhan == 2,
               "Chờ nhận: Gia công không còn giữ (Đã làm chưa giao 0 · Tồn hàng lỗi đã xử lý 0 · Tồn hàng lỗi 0), HTSP chờ nhận 2", Kn(b0.G("GC")) + $" · HTSP chờ {b0.G("HTSP").ChoNhan}");
            var k = await svc.ReceiveAsync(t.HandoverTxId, 2, 0, null, 1);
            var b = await Check(db, "K11 HTSP nhận 2 hàng đã sửa");
            var G = b.G("GC"); var H = b.G("HTSP");
            // mockup cách B (bảng "Ô trên bảng (sau khi HTSP nhận)"): Gia công Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng mới 10 · Giao · Hàng lỗi 0 · Chưa làm 0 · Tồn 0;
            //   HTSP Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng mới 0 · Giao · Hàng lỗi 0 · Chưa làm 10 · Tồn 10
            Ok(k.Ok && G.HienNhanMoi == 10 && G.HienNhanLoiXl == 0 && G.HienGiaoMoi == 10 && G.HienGiaoLoi == 0 && G.ChuaLam == 0 && G.Ton == 0,
               "Mockup cách B — Gia công: Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng mới 10 · Giao · Hàng lỗi 0 · Chưa làm 0 · Tồn 0", k.Error + " | " + Kn(G));
            Ok(H.HienNhanMoi == 10 && H.HienNhanLoiXl == 0 && H.HienGiaoMoi == 0 && H.HienGiaoLoi == 0 && H.ChuaLam == 10 && H.Ton == 10,
               "Mockup cách B — HTSP: Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng mới 0 · Giao · Hàng lỗi 0 · Chưa làm 10 · Tồn 10", Kn(H));
            Ok(G.HienNhanLoi == 0 && G.HienGiaoLoiXl == 0 && G.LoiGiu == 0 && G.XlGiu == 0 && G.ConGiao == 0, "Gia công: Nhận · Hàng lỗi 0 · Giao · Hàng lỗi đã xử lý 0 · không còn giữ gì", Kn(G));
            Ok(G.GiaoLoi == 2 && G.NhanLoiXl == 2 && G.GiaoMoi == 12 && H.NhanMoi == 12,
               "Sổ gốc (truy vết): Gia công Kết quả sửa vẫn ghi Giao · Hàng lỗi (tự sửa) 2 + Nhận · Hàng lỗi đã xử lý 2; phiếu Hàng mới 10 + 2", Kn(G) + " | " + Kn(H));
            Ok(b.Cases[vu].Lech == 0 && b.Cases[vu].HeldAt("GC", HandoverCell.Loi) == 0 && b.Cases[vu].Transit == 0 && b.Cases[vu].HeldTotal == 0, "Vụ cân, không còn giữ / đang chuyển");
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            var st = HandoverLedgerService.ComputeSteps(inp);
            var sK = st.Last(x => x.Kind == "KQSUA");
            Ok(sK.Text.Contains("hàng tốt của Gia công") && sK.Text.Contains("giao lại như Hàng mới") && !sK.Text.Contains("ô Hàng lỗi đã xử lý"),
               "Dòng B Kết quả sửa: \"đạt 2 → hàng tốt của Gia công (Đã làm chưa giao — xong NC cuối; bên nhận chưa từng nhận, giao lại như Hàng mới…)\"", sK.Text);
            var tr = HandoverNgTrace.Build(inp);
            Ok(tr.Problems.Count == 0 && tr.Events.Any(e => e.Type == "KQ_SUA" && e.Text.Contains("hàng tốt của Gia công")), "Khung hàng lỗi: dòng Kết quả sửa ghi \"→ hàng tốt của Gia công (bên nhận chưa từng nhận — giao lại như Hàng mới)\"",
               string.Join(" | ", tr.Events.Where(e => e.Type == "KQ_SUA").Select(e => e.Text)));
            var ct = HandoverNgTrace.BuildCases(b).Single(x => x.Id == vu);
            Ok(ct.NhanLoi.Contains("Gia công 2 (không nhận lúc nhận, ở lại Gia công rồi tự xử lý)") && ct.DaXuLy.Contains("Gia công 2"),
               "Bảng theo mã vụ: Nhận lỗi \"Gia công 2 (không nhận lúc nhận, ở lại Gia công rồi tự xử lý)\" · Đã xử lý Gia công 2", ct.NhanLoi + " · " + ct.DaXuLy);
            var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), await svc.GetRepairsAsync(1));
            Ok(mg.Count == 1 && mg.TryGetValue(t.HandoverTxId, out var mr) && mr == kq.HandoverRepairResultId,
               "Lịch sử phiếu: phiếu Hàng mới Gia công → HTSP 2 gộp cùng thẻ với Kết quả sửa (1 lần lưu \"Sửa đạt → giao đến\" — như Kho)", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            {   // chứng từ cũ (dấu @XONG, cách A chạy thử 11/12) GIỮ NGHĨA CŨ: đổi dấu trong BẢN SAO đầu vào (không ghi DB), bỏ phiếu Hàng mới → hàng đạt giữ ô Tồn hàng lỗi đã xử lý như cách A
                var inp2 = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
                foreach (var rp in inp2.Repairs.Where(x => x.Id == kq.HandoverRepairResultId)) rp.ToNC = HandoverLedgerService.RepXong;
                inp2.Txs.RemoveAll(x => x.Id == t.HandoverTxId);
                var o = HandoverLedgerService.Compute(inp2).G("GC");
                Ok(o.XlGiu == 2 && o.ConGiao == 0 && o.Ton == 2 && o.HienGiaoLoi == 0 && o.HienNhanLoiXl == 0, "Chứng từ cũ @XONG (cách A 11/12): vẫn giữ ô Tồn hàng lỗi đã xử lý 2 của Gia công (Tồn 2, chưa phiếu) — nghĩa cũ, không đổi", Kn(o) + $" · xl {o.XlGiu}");
            }
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K20] Cách B cho HTSP / KCS / Đóng gói là bên giao (tự chốt: áp dụng mọi bộ phận sản xuất — ghi claude/tu-chot-bao-khach.md)");
        foreach (var s in new[] { "HTSP", "KCS", "PKG" })
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, s, "K20 " + s);
            var a = await Check(db, $"K20 {s} → {rg}: nhận 8 + lỗi 2");
            Ok(HandoverForm.RepairTarget(a, vu, s) == HandoverLedgerService.RepTot && HandoverForm.SuaGive(a, s, a.Cases[vu]) is var sg && sg?.Dest == rg && sg?.Cell == HandoverCell.Moi,
               $"{s}: đích @TOT, \"Sửa đạt → giao đến\" mặc định {rg} ô Hàng mới", $"{HandoverForm.RepairTarget(a, vu, s)} · {HandoverForm.SuaGive(a, s, a.Cases[vu])}");
            var f = await Form(svc, r => { r.Group = s; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = rg; });
            var t = Tx(db);
            Ok(f.Ok && t.FromGroupCode == s && t.ToGroupCode == rg && t.Purpose == HandoverPurpose.New && t.FromCell == HandoverCell.Moi && t.ToCell == HandoverCell.Moi && t.QtyIssued == 2 && t.NgCaseId == null
               && db.HandoverRepairResults.List.Last().ToNC == HandoverLedgerService.RepTot,
               $"{s} tự sửa đạt 2 + phiếu {s} → {rg} Hàng mới 2 (1 lần lưu)", f.Error + $" | {t.FromGroupCode}→{t.ToGroupCode} {t.Purpose} {t.FromCell}→{t.ToCell} {t.QtyIssued}");
            var tp0 = a.TpNhap;
            var k = await svc.ReceiveAsync(t.HandoverTxId, 2, 0, null, 1);
            var b = await Check(db, $"K20 {rg} nhận 2");
            var S = b.G(s);
            // tính tay (luật Kho TH3 — chiếc bên nhận chưa từng nhận): bên giao Giao · Hàng mới 10 − 2 + 2 = 10, Giao · Hàng lỗi 0, Nhận · Hàng lỗi 0, Nhận · Hàng lỗi đã xử lý 0, Tồn 0
            Ok(k.Ok && S.HienGiaoMoi == 10 && S.HienGiaoLoi == 0 && S.HienNhanLoi == 0 && S.HienNhanLoiXl == 0 && S.Ton == 0 && S.LoiGiu == 0 && S.XlGiu == 0 && S.ConGiao == 0,
               $"{s}: Giao · Hàng mới 10 · Giao · Hàng lỗi 0 · Nhận · Hàng lỗi 0 · Nhận · Hàng lỗi đã xử lý 0 · Tồn 0", k.Error + " | " + Kn(S));
            if (rg == "KHO")   // Đóng gói → Kho thành phẩm: Kho không giữ thành phẩm — thành phẩm nhập 8 + 2 = 10
                Ok(b.TpNhap == 10 && tp0 == 8, "Kho thành phẩm nhập 8 + 2 = 10 (Kho không ghi ô nào)", $"tp {tp0} → {b.TpNhap}");
            else
            {
                var R = b.G(rg);
                Ok(R.HienNhanMoi == 10 && R.HienNhanLoiXl == 0 && R.HienGiaoLoi == 0 && R.ChuaLam == 10 && R.Ton == 10,
                   $"{rg}: Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Giao · Hàng lỗi 0 · Chưa làm 10 · Tồn 10", Kn(R));
            }
            Ok(b.Cases[vu].Lech == 0 && b.Cases[vu].HeldTotal == 0 && b.Cases[vu].Transit == 0, "Vụ cân, không còn giữ / đang chuyển");
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K21] Chưa giao: Gia công tự sửa đạt 2 (không chọn giao đến) → vào Đã làm chưa giao (xong NC cuối) · giao sau bằng phiếu Hàng mới thường");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, "GC", "K21");
            var a = await Check(db, "K21 HTSP nhận 8 + lỗi 2");
            var nTx = db.HandoverTransactions.List.Count;
            var f = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; });
            var b = await Check(db, "K21 Gia công tự sửa đạt 2, chưa giao");
            var G = b.G("GC");
            var nc3 = G.Steps.First(x => x.Code == "NC3");
            // tính tay: Gia công Đã làm chưa giao 0 + 2 = 2 · NC3 OK 10 + 2 = 12 · Tồn 2 · Giao · Hàng lỗi 0 · Nhận · Hàng lỗi đã xử lý 0 · không giữ ô Hàng lỗi / Tồn hàng lỗi đã xử lý
            Ok(f.Ok && db.HandoverTransactions.List.Count == nTx && db.HandoverRepairResults.List.Last().ToNC == HandoverLedgerService.RepTot && G.ConGiao == 2 && G.Ton == 2 && G.LoiGiu == 0 && G.XlGiu == 0 && G.HienGiaoLoi == 0 && G.HienNhanLoiXl == 0,
               "Gia công: Đã làm chưa giao 2 · Tồn 2 · Giao · Hàng lỗi 0 · Nhận · Hàng lỗi đã xử lý 0 · không lập phiếu", f.Error + " | " + Kn(G));
            Ok(nc3.Ok == 10 && nc3.OkSua == 2, "Gia công NC3 (NC cuối): OK WTS 10 + sửa đạt tính là xong NC cuối 2 (không ghi WTS)", $"NC3 OK {nc3.Ok} · sửa {nc3.OkSua}");
            var gi = await svc.IssueByCellAsync(1, "GC", "HTSP", 2, 1, "MOI", false, "MOI");
            var k = await svc.ReceiveAsync(LastTx(db), 2, 0, null, 1);
            var c = await Check(db, "K21 giao sau 2 Hàng mới");
            Ok(gi.Ok && k.Ok && c.G("GC").HienGiaoMoi == 10 && c.G("GC").Ton == 0 && c.G("HTSP").HienNhanMoi == 10 && c.G("HTSP").ChuaLam == 10,
               "Giao sau: Gia công Giao · Hàng mới 10 · Tồn 0; HTSP Nhận · Hàng mới 10 · Chưa làm 10 (như cách B giao ngay)", gi.Error + k.Error + " | " + Kn(c.G("GC")) + " | " + Kn(c.G("HTSP")));
            {   // phiếu giao ở lần lưu khác (người dùng mở form lại — thực tế > 5 s sau Kết quả sửa; DB giả ghi sát giờ nên lùi giờ phiếu 60 s): thẻ riêng
                var logs = await svc.GetLogsAsync(1);
                foreach (var l in logs.Where(x => x.HandoverTxId == LastTx(db))) l.IssuedAt = l.IssuedAt.AddSeconds(60);
                var mg = HandoverForm.LogRepairMerge(logs, await svc.GetRepairsAsync(1));
                Ok(mg.Count == 0, "Lịch sử phiếu: phiếu giao ở lần lưu khác giữ thẻ riêng (không gộp với Kết quả sửa)", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
            {   // (mutation M12) Kết quả sửa KHÔNG phải hàng tốt (dấu khác @TOT) sát giờ phiếu Hàng mới thường của bộ phận sản xuất: không gộp thẻ (chỉ Kho mới ghép theo ô Hàng lỗi)
                var rps = await svc.GetRepairsAsync(1);
                foreach (var x in rps) x.ToNC = HandoverLedgerService.RepXong;
                var mg = HandoverForm.LogRepairMerge(await svc.GetLogsAsync(1), rps);
                Ok(mg.Count == 0, "Lịch sử phiếu: phiếu Hàng mới thường của Gia công sát giờ một Kết quả sửa @XONG (không phải hàng tốt) → không gộp thẻ", string.Join(",", mg.Select(x => x.Key + "→" + x.Value)));
            }
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K22] Chặn: HTSP (bên giao) tự sửa đạt rồi \"giao đến\" Gia công (ngược) — Workflow ON chặn phiếu Hàng mới ngược (GN-NGUOC-CHAN), không ghi dở");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, "HTSP", "K22");
            var a = await Check(db, "K22 dựng");
            var d0 = FormHelp.Docs(db, 1); var s0 = Sig(a);
            var f = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "GC"; });
            var b = await Check(db, "K22 sau khi bị chặn");
            Ok(!f.Ok && f.Error == HandoverForm.BackwardMsg("HTSP", "GC") && FormHelp.Docs(db, 1) == d0 && Sig(b) == s0,
               "Bị chặn đúng lời \"không giao ngược Hàng mới\", không ghi Kết quả sửa / phiếu nào", f.Error);
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K23] Workflow OFF: Gia công mặc định như ON (@TOT); chọn làm lại NC (OFF cho chọn) thì hàng không vào Đã làm → không giao kèm được (báo, không ghi dở)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(workflow: false); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, "GC", "K23");
            var a = await Check(db, "K23 dựng (OFF)");
            var d0 = FormHelp.Docs(db, 1);
            var f1 = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; r.SuaTo = "HTSP"; r.NcNext = "NC3"; r.NcReason = "lam lai NC3"; });
            Ok(!f1.Ok && f1.Error == HandoverService.SuaToNoGiuMsg && FormHelp.Docs(db, 1) == d0, "OFF chọn làm lại NC3 + giao đến HTSP: bị chặn (SuaToNoGiuMsg), không ghi dở", f1.Error);
            var f2 = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var t = Tx(db);
            var k = await svc.ReceiveAsync(t.HandoverTxId, 2, 0, null, 1);
            var b = await Check(db, "K23 OFF mặc định");
            Ok(f2.Ok && k.Ok && db.HandoverRepairResults.List.Last().ToNC == HandoverLedgerService.RepTot && t.Purpose == HandoverPurpose.New && t.ToCell == HandoverCell.Moi
               && b.G("GC").HienGiaoMoi == 10 && b.G("GC").HienGiaoLoi == 0 && b.G("HTSP").HienNhanMoi == 10 && b.G("HTSP").HienNhanLoiXl == 0,
               "OFF mặc định: như ON (@TOT, phiếu Hàng mới; Gia công Giao · Hàng mới 10 · Giao · Hàng lỗi 0; HTSP Nhận · Hàng mới 10)", f2.Error + k.Error + " | " + Kn(b.G("GC")));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K24] Gia công nhờ KCS sửa 1 chiếc HTSP không nhận → KCS sửa chưa đạt (tự trả Gia công) → Gia công tự sửa đạt 2 → giao HTSP Hàng mới 2 (như Kho K19)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, "GC", "K24");
            var n1 = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "KCS"; r.Qty = 1; });
            var kn = await svc.ReceiveAsync(LastTx(db), 1, 0, null, 1);
            var a = await Check(db, "K24 KCS nhận nhờ sửa 1");
            Ok(HandoverForm.RepairTarget(a, vu, "KCS") != HandoverLedgerService.RepTot, "KCS (không phải bên giao) sửa chiếc của vụ: KHÔNG phải @TOT (luật sửa giúp như cũ)", HandoverForm.RepairTarget(a, vu, "KCS"));
            var s1 = await Form(svc, r => { r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; r.SuaFailTra = true; });
            var tv = Tx(db);
            var kv = await svc.ReceiveAsync(tv.HandoverTxId, 0, 1, null, 1, null, HandoverCell.Loi);
            var s2 = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var kh = await svc.ReceiveAsync(LastTx(db), 2, 0, null, 1);
            var b = await Check(db, "K24 cuối");
            var G = b.G("GC"); var H = b.G("HTSP");
            Ok(n1.Ok && kn.Ok && s1.Ok && HandoverCell.IsTraVe(tv.ToCell) && tv.ToGroupCode == "GC" && kv.Ok && s2.Ok && kh.Ok, "Dựng các bước được", $"{n1.Error}|{kn.Error}|{s1.Error}|{kv.Error}|{s2.Error}|{kh.Error}");
            // tính tay (như Kho K19 vụ A): Gia công Giao · Hàng lỗi = gửi sửa 1 + tự sửa 2 − 1 (tự sửa chiếc chưa từng rời Gia công — trần 2 không nhận − 1 đã rời bằng phiếu) = 2;
            //   Nhận · Hàng lỗi đã xử lý 2 − 1 = 1 (chiếc quay về là chiếc "thường") · Nhận · Hàng sửa trả về chưa đạt 1 · Nhận · Hàng lỗi 0 · Giao · Hàng mới 10 − 2 + 2 = 10 · Tồn 0;
            //   HTSP Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Chưa làm 10
            Ok(G.HienGiaoLoi == 2 && G.HienNhanLoiXl == 1 && G.NhanLoiVe == 1 && G.HienNhanLoi == 0 && G.HienGiaoMoi == 10 && G.Ton == 0 && G.LoiGiu == 0,
               "Gia công: Giao · Hàng lỗi 2 · Nhận · Hàng lỗi đã xử lý 1 · Nhận · Hàng sửa trả về chưa đạt 1 · Nhận · Hàng lỗi 0 · Giao · Hàng mới 10 · Tồn 0", Kn(G) + $" · nlv {G.NhanLoiVe}");
            Ok(H.HienNhanMoi == 10 && H.HienNhanLoiXl == 0 && H.ChuaLam == 10 && H.Ton == 10, "HTSP: Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Chưa làm 10 · Tồn 10", Kn(H));
            Ok(b.Cases[vu].Lech == 0 && b.Cases[vu].HeldTotal == 0 && b.Cases[vu].Transit == 0, "Vụ cân, không còn giữ");
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K26] (rà độc lập T-1) Nhóm SỬA GIÚP có phiếu hàng đã sửa bị bên nhận không nhận: KHÔNG phải @TOT (chỉ bên giao của PHIẾU SINH VỤ)");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 9, 1, null, Gc, ngCategoryId: 1);
            var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
            var n1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "HTSP"; r.Qty = 1; });
            var k1 = await svc.ReceiveAsync(LastTx(db), 1, 0, null, 1);
            var s1 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; r.SuaTo = "GC"; });
            var tx = Tx(db);
            var k2 = await svc.ReceiveAsync(tx.HandoverTxId, 0, 1, null, Gc);   // Gia công không nhận chiếc HTSP đã sửa (lỗi lúc nhận phiếu ô Hàng lỗi đã xử lý, cùng vụ)
            var a = await Check(db, "K26 Gia công không nhận phiếu hàng đã sửa của HTSP");
            Ok(n1.Ok && k1.Ok && s1.Ok && tx.FromCell == HandoverCell.Xl && tx.NgCaseId == vu && k2.Ok && a.Cases[vu].HeldAt("HTSP", HandoverCell.Loi) == 1
               && a.Cases[vu].Hops.Any(h => h.Kind == "KN" && h.Group == "HTSP"),
               "Dựng: Kho nhờ HTSP sửa 1 chiếc Gia công không nhận lúc nhận → HTSP sửa đạt giao Gia công ô Hàng lỗi đã xử lý → Gia công không nhận (chiếc ở lại ô Hàng lỗi HTSP)",
               $"{n1.Error}|{k1.Error}|{s1.Error}|{k2.Error} · {tx.FromCell} vụ {tx.NgCaseId}");
            var tg = HandoverForm.RepairTarget(a, vu, "HTSP");
            Ok(tg == HandoverLedgerService.RepXong && HandoverForm.SuaGive(a, "HTSP", a.Cases[vu]) is { Cell: HandoverCell.Xl }
               && FormHelp.ExpectRepairTarget(db, 1, vu, "HTSP", false) == HandoverLedgerService.RepXong,
               "HTSP sửa lại chiếc đó: vẫn @XONG (giữ ô Tồn hàng lỗi đã xử lý, trả Gia công) — KHÔNG thành hàng tốt của HTSP (chiếc chưa qua NC Gia công); đáp án độc lập cùng",
               $"{tg} · {HandoverForm.SuaGive(a, "HTSP", a.Cases[vu])} · đáp án {FormHelp.ExpectRepairTarget(db, 1, vu, "HTSP", false)}");
            Ok(HandoverForm.RepairTarget(a, vu, "KHO") != HandoverLedgerService.RepTot && !HandoverForm.TuSuaMoi(a, a.Cases[vu], "KHO"),
               "(mutation M5) Kho là bên giao của phiếu sinh vụ: vẫn luật Kho (không dấu @TOT — Kho không có Đã làm chưa giao)", HandoverForm.RepairTarget(a, vu, "KHO") ?? "null");
            var s2 = await Form(svc, r => { r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var b = await Check(db, "K26 HTSP sửa lại đạt 1");
            Ok(s2.Ok && db.HandoverRepairResults.List.Last().ToNC == HandoverLedgerService.RepXong && b.G("HTSP").XlGiu == 1 && b.G("HTSP").ConGiao == a.G("HTSP").ConGiao && b.G("HTSP").DaLam == a.G("HTSP").DaLam,
               "HTSP sửa lại đạt: dấu @XONG, giữ ô Tồn hàng lỗi đã xử lý 1, Đã làm / Đã làm chưa giao HTSP không đổi", s2.Error + " | " + Kn(b.G("HTSP")));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K27] Huỷ trên chuỗi @TOT: huỷ Kết quả sửa khi đã giao phiếu Hàng mới → K5 chặn (gợi ý phiếu); huỷ phiếu rồi huỷ Kết quả sửa → về như trước; huỷ lần nhận gốc khi đã tự sửa → chặn");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var (vu, rg) = await PreTu(db, svc, "GC", "K27");
            var a = await Check(db, "K27 HTSP nhận 8 + lỗi 2");
            var sig0 = Sig(a);
            var rcGoc = db.HandoverReceives.List.Last().ReceiveId;
            var f = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var t = Tx(db); var kq = db.HandoverRepairResults.List.Last();
            var v1 = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "nhap sai", 1);
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            Ok(f.Ok && !v1.Ok && v1.Error.Contains($"#{t.HandoverTxId}"), $"Huỷ Kết quả sửa @TOT khi phiếu Hàng mới #{t.HandoverTxId} đã lập: bị chặn (ô Đã làm chưa giao Gia công sẽ âm), lời báo nhắc phiếu đó", f.Error + " | " + v1.Error);
            var v2 = await svc.VoidReceiveAsync(rcGoc, "nhap sai", 1, new[] { "HTSP", "GC" });
            Ok(!v2.Ok, "Huỷ lần nhận gốc (HTSP nhận 8 + lỗi 2) khi Gia công đã tự sửa đạt 2 chiếc lỗi đó: bị chặn (K5)", v2.Error);
            var v3 = await svc.VoidIssueAsync(t.HandoverTxId, "huy", 1, new[] { "GC" });
            var v4 = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "nhap sai", 1);
            var b = await Check(db, "K27 huỷ phiếu rồi huỷ Kết quả sửa");
            Ok(v3.Ok && v4.Ok && Sig(b) == sig0 && b.G("GC").LoiGiu == 2 && b.G("GC").ConGiao == 0, "Huỷ phiếu Hàng mới rồi huỷ Kết quả sửa: được, sổ như trước khi sửa (Gia công giữ lại 2 lỗi)", v3.Error + "|" + v4.Error + " | " + Kn(b.G("GC")));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K25] Lỗi lúc nhận KIỂU CŨ (phiếu trả tự lập — chiếc đã về bên giao bằng phiếu): Gia công tự sửa vẫn như cũ (@XONG, ô Hàng lỗi đã xử lý)");
        {
            WtsSvcHelp.Reset();
            HandoverService.TuLapPhieuTraNg = true;
            try
            {
                var db = Seed(); var svc = new HandoverService(db);
                await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
                await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
                foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await WtsSvcHelp.SaveAsync(db, 1, "GC", nc, null, 10, 0, 1);
                await svc.IssueByCellAsync(1, "GC", "HTSP", 10, 1, "MOI", false, "MOI");
                await svc.ReceiveAsync(LastTx(db), 8, 2, null, 1, ngCategoryId: 1);
                var vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
                await svc.ReceiveAsync(LastTx(db), 0, 2, null, 1, null, HandoverCell.Loi);   // Gia công nhận phiếu trả tự lập
                var a = await Check(db, "K25 kiểu cũ: phiếu trả tự lập đã nhận");
                Ok(AutoBacks(db) == 1 && !a.Cases[vu].Hops.Any(h => h.Kind == "KN") && HandoverForm.RepairTarget(a, vu, "GC") == HandoverLedgerService.RepXong
                   && HandoverForm.SuaGive(a, "GC", a.Cases[vu]) is { Dest: "HTSP", Cell: HandoverCell.Xl },
                   "Vụ kiểu cũ (không có chặng \"không nhận\"): đích @XONG, giao đến HTSP ô Hàng lỗi đã xử lý — như trước", $"{HandoverForm.RepairTarget(a, vu, "GC")} · {HandoverForm.SuaGive(a, "GC", a.Cases[vu])}");
            }
            finally { HandoverService.TuLapPhieuTraNg = false; }
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[K28] (mutation M19) Vụ kiểu cũ: Gia công sửa đạt giao HTSP ô Hàng lỗi đã xử lý → HTSP không nhận (luật mới): Gia công sửa lại vẫn @XONG — chặng \"không nhận\" phải trên CHÍNH phiếu sinh vụ");
        {
            WtsSvcHelp.Reset();
            HandoverService.TuLapPhieuTraNg = true;
            var db = Seed(); var svc = new HandoverService(db);
            long vu;
            try
            {
                await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
                await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
                foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await WtsSvcHelp.SaveAsync(db, 1, "GC", nc, null, 10, 0, 1);
                await svc.IssueByCellAsync(1, "GC", "HTSP", 10, 1, "MOI", false, "MOI");
                await svc.ReceiveAsync(LastTx(db), 8, 2, null, 1, ngCategoryId: 1);
                vu = db.HandoverReceives.List.Last().NgCaseId!.Value;
                await svc.ReceiveAsync(LastTx(db), 0, 2, null, 1, null, HandoverCell.Loi);   // Gia công nhận phiếu trả tự lập (kiểu cũ)
            }
            finally { HandoverService.TuLapPhieuTraNg = false; }
            var s1 = await Form(svc, r => { r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 2; r.SuaTo = "HTSP"; });
            var tx = Tx(db);
            var k2 = await svc.ReceiveAsync(tx.HandoverTxId, 0, 2, null, 1);   // HTSP không nhận 2 chiếc đã sửa (luật mới: ở lại Gia công)
            var a = await Check(db, "K28 HTSP không nhận phiếu hàng đã sửa của Gia công");
            var cs = a.Cases[vu];
            Ok(s1.Ok && tx.FromCell == HandoverCell.Xl && tx.NgCaseId == vu && k2.Ok && cs.HeldAt("GC", HandoverCell.Loi) == 2
               && cs.Hops.Any(h => h.Kind == "PS" && h.Other == "GC") && cs.Hops.Any(h => h.Kind == "KN" && h.Group == "GC" && h.RefId == tx.HandoverTxId)
               && !cs.Hops.Any(h => h.Kind == "KN" && h.Group == "GC" && h.RefId != tx.HandoverTxId),
               "Dựng: vụ kiểu cũ có chặng phát sinh (bên giao Gia công) + chặng \"không nhận\" của Gia công trên phiếu KHÁC (phiếu hàng đã sửa)",
               $"{s1.Error}|{k2.Error} · {tx.FromCell} vụ {tx.NgCaseId} · giữ GC {cs.HeldAt("GC", HandoverCell.Loi)}");
            var tg = HandoverForm.RepairTarget(a, vu, "GC");
            Ok(tg == HandoverLedgerService.RepXong && FormHelp.ExpectRepairTarget(db, 1, vu, "GC", false) == HandoverLedgerService.RepXong,
               "Gia công sửa lại: vẫn @XONG (vụ không sinh từ lần \"không nhận\" trên phiếu Hàng mới của Gia công) — đáp án độc lập cùng",
               $"{tg} · đáp án {FormHelp.ExpectRepairTarget(db, 1, vu, "GC", false)}");
        }
    }
}
