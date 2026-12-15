// [XXN-KH-SCEN 2026-12-13] Kịch bản cố định "xxn": mục "Xin xác nhận KH (XXN)" tách khỏi nút Sửa + mã vụ "chờ XXN" + KCS bấm Kết quả XXN.
//   Nguồn: HÙNG 12/12 16:06 (3 lựa chọn: 1 OK · 2 NG trả khách · 3 XXN sau gia công a / b); KHÁCH 12/12 20:09 Câu hỏi 8: 8.2 A (b.1 KCS giữ chiếc),
//   8.3 A (XXN NG cuối công đoạn → hàng lỗi ở KCS cùng mã vụ → trả khách), 8.4 A (chỉ KCS bấm Kết quả XXN). Nhánh 3a chờ khách tích lại 8.1 → chỉ kiểm bị chặn.
//   Bằng hàm thật HandoverService.SaveFormAsync / SaveXxnResultAsync / VoidXxnResultAsync / VoidRepairResultAsync + sổ chung. Đáp án tính tay theo luật
//   (chiếc 3b đi như sửa đạt — cùng đích; Kết quả XXN NG như báo lỗi lấy từ Chưa kiểm / Đã kiểm xong nhưng KHÔNG sinh vụ), không đọc lại công thức sổ.
//   Sau MỖI bước ghi: Check() chung của kịch bản sua (cân PO, không ô âm, vụ cân, khung lỗi, dòng B cuối = sổ, Đang ở đâu, HienCheck).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static partial class SuaScen
{
    /// <summary>Chữ ký chỉ các ô của các nhóm (không gồm vụ) — Kết quả XXN OK không đổi số hàng.</summary>
    static string SigG(LedgerRow r) => string.Join(";", r.Groups.Values.OrderBy(x => x.Code).Select(g => $"{g.Code}:{g.ChuaLam}/{g.DaLam}/{g.ConGiao}/{g.LoiGiu}/{g.SuaGiu}/{g.XlGiu}/{g.ChoNhan}/{g.Ton}"
        + string.Concat(g.Steps.Select(s => $"|{s.Code}={s.Waiting}/{s.Ok}"))));
    static string Vc(LedgerCase c) => $"{c.No}: sinh {c.SinhRa} · giữ [{string.Join(",", c.Held.Where(x => x.Value != 0).Select(x => x.Key + "=" + x.Value))}] · chuyển {c.Transit} · chờ XXN {c.ChoXxn} · xử lý [{string.Join(",", c.DaXuLy.Select(x => x.Key + "=" + x.Value))}] · OK {c.XxnOk} NG {c.XxnNg} · khách {c.TraKhach} · lệch {c.Lech}";

    /// <summary>Kho → Gia công 10 · NC1 OK 10 (người Gia công). Trả svc.</summary>
    static async Task<(AppDbContext Db, HandoverService Svc)> PreGcNc1(bool workflow = true)
    {
        WtsSvcHelp.Reset();
        var db = Seed(workflow: workflow); var svc = new HandoverService(db);
        await svc.IssueByCellAsync(1, "KHO", "GC", 10, 1, "MOI", false, "MOI");
        await svc.ReceiveAsync(LastTx(db), 10, 0, null, Gc);
        await VuHelp.Wts(db, "GC", "NC1", null, 10, 0, Gc, 0);
        return (db, svc);
    }

    /// <summary>Chuỗi tới KCS: Kho → GC 10 · NC1–NC3 10 · GC → KCS 10 · KCS nhận 10.</summary>
    static async Task<(AppDbContext Db, HandoverService Svc)> PreKcs10()
    {
        var (db, svc) = await PreGcNc1();
        foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
        await svc.IssueByCellAsync(1, "GC", "KCS", 10, Gc, "MOI", false, "MOI");
        await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
        return (db, svc);
    }

    public static async Task<int> RunXxn()
    {
        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X1] (b.1 — 8.2 A) KCS kiểm, báo lỗi 1 chiếc, KCS giữ (không bàn giao) → mục XXN chọn 1 · OK");
        {
            var (db, svc) = await PreKcs10();
            var f0 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "GC"; r.Action = HandoverForm.AGiu; r.Qty = 1; r.CatId = 1; });
            var a = await Check(db, "X1 KCS báo lỗi 1, giữ lại");
            var vu = db.NgCases.List.Last().NgCaseId;
            Ok(f0.Ok && a.G("KCS").ChuaLam == 9 && a.G("KCS").LoiGiu == 1 && a.Cases[vu].HeldAt("KCS", HandoverCell.Loi) == 1, "KCS giữ 1 chiếc lỗi ở ô Hàng lỗi (Chưa kiểm 9)", f0.Error + " | " + Vc(a.Cases[vu]));
            var pos = HandoverForm.FormPositions(a, "KCS", false).First(p => p.Id == "TONLOI");
            var bs = HandoverForm.FormButtons(a, "KCS", pos, a.Cases[vu], null, false);
            Ok(bs.Count == 7 && bs.Last().Code == HandoverForm.AXxn && bs.Last().Label == "Xin xác nhận KH (XXN)" && bs.Last().On
               && bs.First(b => b.Code == HandoverForm.ASua).Label == "Sửa tại bộ phận mình",
               "Mockup Câu hỏi 8: 7 nút — nút Sửa đổi tên \"Sửa tại bộ phận mình\", nút thứ 7 \"Xin xác nhận KH (XXN)\" bấm được", Btn(bs));
            Ok(HandoverForm.XxnSauBWhy(a, "KCS", pos, a.Cases[vu]) != null, "KCS: lựa chọn 3b xám (KCS là nơi XXN — b.1 PA A chọn 1 / 2 ngay)");
            var b3 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; });
            Ok(!b3.Ok && b3.Error == HandoverService.XxnChoGroupMsg && b3.Error.Contains("chỉ cho Kho / Gia công / HTSP"), "Máy chủ chặn 3b ở KCS [XXN-KHO: chữ + Kho]", b3.Error);
            var nRep = db.HandoverRepairResults.List.Count;
            var f = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnOk; r.Qty = 1; });
            var b = await Check(db, "X1 XXN OK 1");
            var kq = db.HandoverRepairResults.List.Last();
            Ok(f.Ok && db.HandoverRepairResults.List.Count == nRep + 1 && kq.Kind == HandoverRepairKind.Xxn && kq.QtyPass == 1 && kq.QtyFail == 0 && kq.NgCaseId == vu && kq.SourceCell == HandoverCell.Loi,
               "Lưu: Kết quả sửa loại XXN (khách OK) 1 chiếc, ô Hàng lỗi, đúng vụ", f.Error + $" | {kq.Kind} {kq.QtyPass}/{kq.QtyFail} {kq.SourceCell} vụ {kq.NgCaseId}");
            var c = b.Cases[vu];
            Ok(b.G("KCS").LoiGiu == 0 && b.G("KCS").ChuaLam == 10 && c.HeldTotal == 0 && c.ChoXxn == 0 && c.DaXuLy.GetValueOrDefault("KCS") == 1 && c.Lech == 0,
               "Đi như sửa đạt ở nơi phát hiện: KCS về Chưa kiểm 10, ô Hàng lỗi 0; vụ đã xử lý 1 (không chờ XXN)", Kn(b.G("KCS")) + " | " + Vc(c));
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            var st = HandoverLedgerService.ComputeSteps(inp);
            Ok(st.Any(x => x.Kind == "KQSUA" && x.Text.Contains("XXN KH — khách OK")) && !st.Any(x => x.Kind == "KQSUA" && x.RefId == kq.HandoverRepairResultId && x.Text.Contains("Kết quả sửa 1")),
               "Dòng B ghi \"XXN KH — khách OK\" (không ghi \"ghi Kết quả sửa\")", string.Join(" | ", st.Where(x => x.Kind == "KQSUA").Select(x => x.Text)));
            var rl = await svc.GetRepairsAsync(1);
            Ok(rl.First().Kind == HandoverRepairKind.Xxn, "Lịch sử: Kết quả sửa có loại XXN", rl.First().Kind);
            Ok(HandoverLedgerService.RepairText(inp.Repairs.Last()).Contains("XXN KH — khách OK"), "Chữ chứng từ (diễn giải ô) ghi XXN KH", HandoverLedgerService.RepairText(inp.Repairs.Last()));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X2] Gia công giữ chiếc KCS báo lỗi trả về (vụ KCS phát hiện) → mục XXN 1 · OK + giao đến KCS (nơi báo lỗi) · 3b bị chặn");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var vu = await PreTh10(db, svc);
            var a = await Check(db, "X2 Gia công giữ 5 chiếc lỗi KCS trả");
            var pos = HandoverForm.FormPositions(a, "GC", false).First(p => p.Id == "TONLOI");
            Ok(HandoverForm.XxnSauBWhy(a, "GC", pos, a.Cases[vu]) is string w && w.Contains("bộ phận mình phát hiện"), "3b xám: chiếc bộ phận khác (KCS) phát hiện", HandoverForm.XxnSauBWhy(a, "GC", pos, a.Cases[vu]));
            var b3 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; });
            Ok(!b3.Ok && b3.Error == HandoverService.XxnChoCaseMsg, "Máy chủ chặn 3b (vụ KCS phát hiện)", b3.Error);
            var give = HandoverForm.SuaGive(a, "GC", a.Cases[vu]);
            Ok(give is { Dest: "KCS", Cell: HandoverCell.Xl }, "Giao đến mặc định KCS (nơi báo lỗi), ô Hàng lỗi đã xử lý — như Sửa đạt", give?.ToString());
            var nTx = db.HandoverTransactions.List.Count;
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnOk; r.Qty = 2; r.SuaTo = "KCS"; });
            var b = await Check(db, "X2 XXN OK 2 + giao KCS");
            var t = Tx(db); var kq = db.HandoverRepairResults.List.Last();
            Ok(f.Ok && db.HandoverTransactions.List.Count == nTx + 1 && kq.Kind == HandoverRepairKind.Xxn && kq.QtyPass == 2
               && t.FromGroupCode == "GC" && t.ToGroupCode == "KCS" && t.Purpose == HandoverPurpose.RepairReturn && t.FromCell == HandoverCell.Xl && t.ToCell == HandoverCell.Xl && t.QtyIssued == 2 && t.NgCaseId == vu,
               "1 lần lưu: Kết quả sửa XXN 2 + phiếu Gia công → KCS ô Hàng lỗi đã xử lý 2, cùng vụ (như \"Sửa đạt → giao đến\")",
               f.Error + $" | {kq.Kind} {kq.QtyPass} · {t.Purpose} {t.FromCell}→{t.ToCell} {t.QtyIssued} vụ {t.NgCaseId}");
            Ok(b.G("GC").LoiGiu == 3 && b.G("GC").XlGiu == 0 && b.G("KCS").ChoNhan == 2 && b.Cases[vu].Transit == 2 && b.Cases[vu].ChoXxn == 0,
               "Gia công còn giữ 3 chiếc lỗi, KCS chờ nhận 2 (không có chờ XXN)", Kn(b.G("GC")) + " | " + Vc(b.Cases[vu]));
            var k = await svc.ReceiveAsync(t.HandoverTxId, 2, 0, null, Kcs);
            var c = await Check(db, "X2 KCS nhận 2");
            Ok(k.Ok && c.G("KCS").ConGiao == 2 && c.G("KCS").ChuaLam == 5 && c.Cases[vu].DaXuLy.GetValueOrDefault("KCS") == 2 && c.Cases[vu].Lech == 0,
               "KCS nhận 2 (nơi phát hiện, ô Hàng lỗi đã xử lý → tính là đã kiểm xong): Đã kiểm xong chưa giao 2, Chưa kiểm vẫn 5 (như Sửa đạt TH10)", k.Error + " | " + Kn(c.G("KCS")) + " | " + Vc(c.Cases[vu]));
            // Hàng bộ phận khác gửi sửa (ô Hàng sửa): chỉ 1 OK; 3b chặn
            var g1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "HTSP"; r.Qty = 1; });
            var k1 = await svc.ReceiveAsync(Tx(db).HandoverTxId, 1, 0, null, 1);
            var d = await Check(db, "X2 Gia công gửi HTSP sửa 1");
            Ok(g1.Ok && k1.Ok && d.Cases[vu].HeldAt("HTSP", HandoverCell.Sua) == 1, "HTSP giữ 1 chiếc ở ô Hàng sửa", g1.Error + " | " + k1.Error + " | " + Vc(d.Cases[vu]));
            var s3 = await Form(svc, r => { r.UserId = 1; r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; });
            Ok(!s3.Ok && s3.Error == HandoverService.XxnChoGroupMsg, "Ô Hàng sửa: 3b chặn", s3.Error);
            var s1 = await Form(svc, r => { r.UserId = 1; r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnOk; r.Qty = 1; });
            var e = await Check(db, "X2 HTSP XXN OK 1 (ô Hàng sửa)");
            Ok(s1.Ok && db.HandoverRepairResults.List.Last().Kind == HandoverRepairKind.Xxn && db.HandoverRepairResults.List.Last().SourceCell == HandoverCell.Sua
               && e.Cases[vu].HeldAt("HTSP", HandoverCell.Sua) == 0 && e.Cases[vu].HeldAt("HTSP", HandoverCell.Xl) == 1,
               "Ô Hàng sửa · 1 OK: đi như sửa đạt (HTSP đứng trước nơi phát hiện → giữ ô Tồn hàng lỗi đã xử lý chờ trả KCS)", s1.Error + " | " + Vc(e.Cases[vu]));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X3] Kiểm lựa chọn: 3a kèm giao đến · thiếu lựa chọn · nhập Đạt / Chưa đạt · 3b kèm giao đến · lỗi → không ghi gì");
        {
            var (db, svc) = await PreGcNc1();
            int nRep = db.HandoverNgReports.List.Count, nKq = db.HandoverRepairResults.List.Count, nCase = db.NgCases.List.Count;
            (bool Ok, string Error) T(Action<FormGiaoRequest> extra) => Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.Qty = 1; r.CatId = 1; extra(r); }).GetAwaiter().GetResult();
            var e1 = T(r => { r.XxnOpt = HandoverForm.XxnSauA; r.SuaTo = "KCS"; });   // [XXN-3A] 3a dùng được (khách 13/12) — kèm "giao đến" thì chặn
            Ok(!e1.Ok && e1.Error == HandoverService.XxnChoNoGiveMsg, "3a (Sửa xong — chờ XXN) kèm \"giao đến\" → chặn", e1.Error);
            var e2 = T(r => r.XxnOpt = null);
            Ok(!e2.Ok && e2.Error.Contains("Chọn kết quả xin xác nhận"), "Chưa chọn lựa chọn XXN → chặn", e2.Error);
            var e3 = T(r => { r.XxnOpt = HandoverForm.XxnOk; r.Pass = 1; });
            Ok(!e3.Ok && e3.Error.Contains("không có số đạt"), "XXN gửi kèm số Đạt → chặn (chỉ Số lượng)", e3.Error);
            var e4 = T(r => { r.XxnOpt = HandoverForm.XxnSauB; r.SuaTo = "KCS"; });
            Ok(!e4.Ok && e4.Error == HandoverService.XxnChoNoGiveMsg, "3b kèm \"giao đến\" → chặn", e4.Error);
            var e5 = T(r => { r.XxnOpt = HandoverForm.XxnOk; r.SuaTo = "KCS"; });
            Ok(!e5.Ok && e5.Error == HandoverService.SuaToFreshMsg, "Lỗi mới bộ phận mình phát hiện · 1 OK kèm giao đến → chặn (như Sửa)", e5.Error);
            Ok(db.HandoverNgReports.List.Count == nRep && db.HandoverRepairResults.List.Count == nKq && db.NgCases.List.Count == nCase,
               "Các lần bị chặn không ghi gì (không báo lỗi, không mã vụ, không Kết quả sửa)", $"{db.HandoverNgReports.List.Count}/{nRep} · {db.HandoverRepairResults.List.Count}/{nKq} · {db.NgCases.List.Count}/{nCase}");
            await Check(db, "X3 sau các lần chặn");
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X4] (b.2) Gia công làm xong NC1, phát hiện lỗi 1 chiếc → mục XXN 3b → chiếc làm tiếp NC2 như hàng mới → KCS cuối công đoạn: Kết quả XXN");
        {
            var (db, svc) = await PreGcNc1();
            var a0 = await Check(db, "X4 Gia công xong NC1 10");
            Ok(a0.G("GC").Steps.First(s => s.Code == "NC2").Waiting == 10, "NC2 chờ làm 10", Kn(a0.G("GC")));
            var pos = HandoverForm.FormPositions(a0, "GC", false).First(p => p.Id == "NC:NC2");
            Ok(HandoverForm.XxnSauBWhy(a0, "GC", pos, null) == null, "Lỗi mới Gia công phát hiện: lựa chọn 3b bấm được");
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; r.Notes = "KCS anh A cho làm tiếp"; });
            var a = await Check(db, "X4 báo lỗi + 3b");
            var vu = db.NgCases.List.Last().NgCaseId; var kq = db.HandoverRepairResults.List.Last();
            Ok(f.Ok && db.HandoverNgReports.List.Count == 1 && kq.Kind == HandoverRepairKind.XxnCho && kq.QtyPass == 1 && kq.NgCaseId == vu && kq.Notes == "KCS anh A cho làm tiếp",
               "1 lần lưu: báo lỗi (mã vụ mới) + Kết quả sửa loại XXNCHO 1", f.Error + $" | {kq.Kind} {kq.QtyPass} vụ {kq.NgCaseId}");
            var c = a.Cases[vu];
            Ok(c.SinhRa == 1 && c.HeldTotal == 0 && c.Transit == 0 && c.ChoXxn == 1 && c.DaXuLyTotal == 0 && c.Lech == 0,
               "Vụ: sinh 1 · không ai giữ · chờ XXN 1 · đã xử lý 0 · cân", Vc(c));
            Ok(a.G("GC").Steps.First(s => s.Code == "NC2").Waiting == 10 && a.G("GC").LoiGiu == 0 && a.G("GC").ChuaLam == 10,
               "Chiếc lỗi làm tiếp như hàng mới: NC2 vẫn chờ làm 10, Gia công ô Hàng lỗi 0", Kn(a.G("GC")));
            Ok(!a.Cases.Values.Any(x => x.Id > 0 && x.ChoXxn > 0 && x.HeldTotal > 0), "Chiếc chờ XXN không nằm ở ô giữ nào (đi cùng hàng mới)");
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
            var b = await Check(db, "X4 Gia công xong, KCS nhận 10");
            Ok(b.Cases[vu].ChoXxn == 1 && b.G("KCS").ChuaLam == 10, "KCS nhận 10 (gồm chiếc chờ XXN): Chưa kiểm 10, vụ vẫn chờ XXN 1", Vc(b.Cases[vu]));
            Ok(HandoverService.XxnCap(b, vu, HandoverRepairKind.KqOk, null).Max == 1 && HandoverService.XxnCap(b, vu, HandoverRepairKind.KqNg, HandoverRepairKind.SrcChua).Max == 1
               && HandoverService.XxnCap(b, vu, HandoverRepairKind.KqNg, HandoverRepairKind.SrcDa).Max == 0, "Trần: OK 1 · NG từ Chưa kiểm 1 · NG từ Đã kiểm xong 0 (chưa kiểm xong chiếc nào)");
            var u9 = FuzzPerm.GcOnlyUser(db);
            var d1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, u9);
            Ok(!d1.Ok && d1.Error.Contains("không có quyền"), "8.4 A: người chỉ có quyền Gia công không bấm được Kết quả XXN", d1.Error);
            var d2 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 2, null, null, Kcs);
            Ok(!d2.Ok && d2.Error.Contains("tối đa 1"), "OK 2 > chờ XXN 1 → chặn", d2.Error);
            var d3 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, HandoverRepairKind.SrcDa, null, Kcs);
            Ok(!d3.Ok && d3.Error.Contains("tối đa 0"), "NG lấy từ Đã kiểm xong (đang 0) → chặn", d3.Error);
            var d4 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, null, null, Kcs);
            Ok(!d4.Ok && d4.Error.Contains("chiếc đang ở đâu"), "NG không chọn chiếc đang ở đâu → chặn", d4.Error);
            Ok(db.HandoverXxns.List.Count == 0, "Các lần chặn không ghi gì");
            var sigB = SigG(b);
            {   // [rà đột biến X19] lỗi mới KCS phát hiện chọn 3b → chặn trước khi ghi báo lỗi (3b chỉ Gia công / HTSP)
                var pK = HandoverForm.FormPositions(b, "KCS", false).First(p => p.Fresh && p.NgSource != null);
                int nRep = db.HandoverNgReports.List.Count, nKq = db.HandoverRepairResults.List.Count;
                var fk = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = pK.Id; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; });
                Ok(!fk.Ok && fk.Error == HandoverService.XxnChoGroupMsg && db.HandoverNgReports.List.Count == nRep && db.HandoverRepairResults.List.Count == nKq,
                   $"Lỗi mới KCS phát hiện ({pK.Id}) chọn 3b → chặn, không ghi báo lỗi", fk.Error);
            }
            // NG (8.3 A)
            var n1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, HandoverRepairKind.SrcChua, "khách không nhận", Kcs);
            var c1 = await Check(db, "X4 Kết quả XXN NG 1 (từ Chưa kiểm)");
            {   // sổ cắt theo giờ (K5 theo thời gian hàng sửa trả về dùng): cắt sau mọi chứng từ = sổ hiện tại; cắt trước lần bấm NG = chưa có NG
                var inpS = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
                var xAt = inpS.Xxns.Single().At;
                var full = HandoverLedgerService.Compute(HandoverLedgerService.SnapshotBefore(inpS, DateTime.Now.AddMinutes(5)));
                var pre = HandoverLedgerService.Compute(HandoverLedgerService.SnapshotBefore(inpS, xAt));
                Ok(SigG(full) == SigG(c1) && full.Cases[vu].ChoXxn == 0 && pre.Cases[vu].ChoXxn == 1 && pre.G("KCS").LoiGiu == 0,
                   "Sổ cắt theo giờ có Kết quả XXN (sau lần bấm: như sổ hiện tại; trước lần bấm: chờ XXN 1, KCS chưa có hàng lỗi)", $"{full.Cases[vu].ChoXxn} / {pre.Cases[vu].ChoXxn} / {pre.G("KCS").LoiGiu}");
            }
            var cv = c1.Cases[vu]; var K = c1.G("KCS");
            Ok(n1.Ok && K.ChuaLam == 9 && K.LoiGiu == 1 && K.Ton == 10 && K.Steps.First(s => s.Code == "K1").Waiting == 9,
               "8.3 A: chiếc thành hàng lỗi ở KCS — Chưa kiểm 9 (mã K1 chờ 9), ô Hàng lỗi 1, Tồn KCS vẫn 10", n1.Error + " | " + Kn(K));
            Ok(cv.SinhRa == 1 && cv.HeldAt("KCS", HandoverCell.Loi) == 1 && cv.ChoXxn == 0 && cv.XxnNg == 1 && cv.NhanLoi.GetValueOrDefault("KCS") == 1 && cv.Lech == 0,
               "Cùng mã vụ (không sinh vụ mới, sinh vẫn 1): KCS giữ 1, chờ XXN 0", Vc(cv));
            Ok(db.NgCases.List.Count == 1, "Không có mã vụ mới");
            var bk = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AKhach; r.Qty = 1; });
            var c2 = await Check(db, "X4 KCS trả khách 1");
            var txK = Tx(db);
            Ok(bk.Ok && c2.Cases[vu].TraKhach == 1 && c2.Cases[vu].HeldTotal == 0 && HandoverLedgerService.BuCases(c2).Any(x => x.Id == vu),
               "Trả khách xin phôi (2 · NG = nút Trả khách): vụ trả khách 1, Kho nhận phôi bù được cho vụ này", bk.Error + " | " + Vc(c2.Cases[vu]));
            var xNg = db.HandoverXxns.List.Last();
            var v1 = await svc.VoidXxnResultAsync(xNg.HandoverXxnId, "bấm nhầm", Kcs);
            Ok(!v1.Ok && v1.Error.Contains("Không lưu"), "Huỷ Kết quả XXN NG khi chiếc đã trả khách → chặn (K5)", v1.Error);
            var v2 = await svc.VoidIssueAsync(txK.HandoverTxId, "bấm nhầm", Kcs, new List<string> { "KCS" });
            var v3 = await svc.VoidXxnResultAsync(xNg.HandoverXxnId, "bấm nhầm", Kcs);
            var c3 = await Check(db, "X4 huỷ trả khách rồi huỷ XXN NG");
            Ok(v2.Ok && v3.Ok && SigG(c3) == sigB && c3.Cases[vu].ChoXxn == 1 && c3.Cases[vu].HeldTotal == 0,
               "Huỷ phiếu Trả khách rồi huỷ Kết quả XXN NG → về như trước (chờ XXN 1, các ô như trước)", v2.Error + " | " + v3.Error + " | " + Vc(c3.Cases[vu]));
            // OK
            var o1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, "khách OK qua mail", Kcs);
            var c4 = await Check(db, "X4 Kết quả XXN OK 1");
            Ok(o1.Ok && SigG(c4) == sigB && c4.Cases[vu].ChoXxn == 0 && c4.Cases[vu].XxnOk == 1 && c4.Cases[vu].DaXuLy.GetValueOrDefault("KCS") == 1 && c4.Cases[vu].Lech == 0,
               "OK: khép mã vụ (chờ XXN 0, đã xử lý 1), không đổi số hàng ô nào", o1.Error + " | " + Vc(c4.Cases[vu]));
            {   // K5 khoá "XXN|<vụ>": Kết quả XXN nhiều hơn chờ XXN (vd huỷ lần bấm 3b lọt qua) → sổ báo ô âm (lớp chặn thứ 2 sau chặn ở VoidRepairResult)
                var inpK = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
                inpK.Xxns = inpK.Xxns.Concat(new[] { new InXxn(-1, DateTime.Now, vu, "KCS", HandoverRepairKind.KqOk, 1, null, null, null) }).ToList();
                var negK = HandoverLedgerService.NegativeCells(HandoverLedgerService.Compute(inpK));
                Ok(negK.ContainsKey("XXN|" + vu) && negK["XXN|" + vu].Value == -1, "K5: Kết quả XXN vượt chờ XXN → ô âm \"XXN|vụ\" (chặn khi lưu / huỷ)", string.Join(", ", negK.Keys));
            }
            var o2 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, Kcs);
            Ok(!o2.Ok && o2.Error.Contains("không có chiếc chờ XXN"), "Bấm OK lần 2 → chặn (hết chờ XXN)", o2.Error);
            var vr = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử huỷ", Gc);
            Ok(!vr.Ok && vr.Error.Contains("Huỷ Kết quả XXN của KCS trước"), "Huỷ lần bấm 3b khi KCS đã kết thúc XXN → chặn, chỉ cách gỡ", vr.Error);
            var p = db.KhPlans.List.Single(); p.ApplyWorkflow = false;
            var vrOff = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử huỷ", Gc);
            p.ApplyWorkflow = true;
            Ok(!vrOff.Ok && vrOff.Error.Contains("Huỷ Kết quả XXN của KCS trước"), "Workflow OFF cũng chặn (chờ XXN không được âm)", vrOff.Error);
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            var st = HandoverLedgerService.ComputeSteps(inp);
            Ok(st.Count(x => x.Kind == "XXN") == 1 && st.Any(x => x.Kind == "XXN" && x.Text.Contains("khách OK 1"))
               && st.Any(x => x.Kind == "KQSUA" && x.Text.Contains("XXN KH sau gia công")), "Dòng B: \"XXN KH sau gia công\" + \"Kết quả XXN … khách OK 1\" (lần NG đã huỷ không hiện)",
               string.Join(" | ", st.Where(x => x.Kind is "XXN" or "KQSUA").Select(x => x.Text)));
            var tr = HandoverNgTrace.BuildCases(c4).Single(x => x.Id == vu);
            Ok(tr.ChoXxn == 0 && tr.XxnText.Contains("khách OK 1") && tr.Done && tr.Balanced && tr.Hops.Any(h => h.Kind == "XXN" && HandoverNgTrace.HopLabel(h) == "Kết quả XXN — khách OK"),
               "Khung lỗi (mã vụ): XXN KH khách OK 1, vụ xong, chặng \"Kết quả XXN — khách OK\"", $"{tr.ChoXxn} {tr.XxnText} {tr.Done}");
            var xl = await svc.GetXxnsAsync(1);
            Ok(xl.Count == 2 && xl.Count(x => x.IsVoided) == 1 && xl.First().Kind == HandoverRepairKind.KqOk && xl.First().Text.Contains("khách OK"), "Lịch sử Kết quả XXN: 2 lần (NG đã huỷ, OK)", string.Join(" | ", xl.Select(x => x.Text + (x.IsVoided ? " (huỷ)" : ""))));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X5] HTSP phát hiện lỗi (chưa làm) → 3b: chiếc làm tiếp như hàng mới ở HTSP → KCS XXN NG lấy từ Đã kiểm xong");
        {
            var (db, svc) = await PreGcNc1();
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "HTSP", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, 1);
            var f = await Form(svc, r => { r.UserId = 1; r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 2; r.CatId = 1; });
            var a = await Check(db, "X5 HTSP báo lỗi 2 + 3b");
            var vu = db.NgCases.List.Last().NgCaseId;
            Ok(f.Ok && a.Cases[vu].ChoXxn == 2 && a.G("HTSP").ChuaLam == 10 && a.G("HTSP").LoiGiu == 0, "HTSP: chiếc lỗi làm tiếp như hàng mới (Chưa làm 10), vụ chờ XXN 2", f.Error + " | " + Vc(a.Cases[vu]));
            await VuHelp.Wts(db, "TARO", null, "T1", 10, 0, 1, 0);
            await svc.IssueByCellAsync(1, "HTSP", "KCS", 10, 1, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
            await VuHelp.Wts(db, "KCS", null, "K1", 10, 0, Kcs, 0);
            var b = await Check(db, "X5 KCS kiểm xong 10");
            Ok(b.G("KCS").ConGiao == 10 && HandoverService.XxnCap(b, vu, HandoverRepairKind.KqNg, HandoverRepairKind.SrcDa).Max == 2, "KCS đã kiểm xong 10: NG lấy từ Đã kiểm xong tối đa 2", Kn(b.G("KCS")));
            var n = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, HandoverRepairKind.SrcDa, null, Kcs);
            var o = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, Kcs);
            var c = await Check(db, "X5 NG 1 (Đã kiểm xong) + OK 1");
            Ok(n.Ok && o.Ok && c.G("KCS").ConGiao == 9 && c.G("KCS").LoiGiu == 1 && c.Cases[vu].ChoXxn == 0 && c.Cases[vu].HeldAt("KCS", HandoverCell.Loi) == 1
               && c.Cases[vu].DaXuLy.GetValueOrDefault("KCS") == 1 && c.Cases[vu].Lech == 0,
               "Đã kiểm xong chưa giao 9, KCS ô Hàng lỗi 1; vụ: KCS giữ 1, đã xử lý 1, chờ XXN 0", n.Error + " | " + o.Error + " | " + Kn(c.G("KCS")) + " | " + Vc(c.Cases[vu]));
            var x9 = await svc.VoidXxnResultAsync(db.HandoverXxns.List.First().HandoverXxnId, "nhầm", FuzzPerm.GcOnlyUser(db));
            Ok(!x9.Ok && x9.Error.Contains("Chỉ người đã bấm hoặc nhóm KCS"), "Huỷ Kết quả XXN: người không phải người bấm / không có quyền KCS → chặn", x9.Error);
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X6] (rà độc lập T2) chờ XXN theo thời gian: 3b #1 → KCS OK → 3b #2 → huỷ 3b #1 phải chặn (chiếc #2 chưa được khách trả lời)");
        {
            var (db, svc) = await PreGcNc1();
            var g0 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AGiu; r.Qty = 2; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            var b1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; });
            var kq1 = db.HandoverRepairResults.List.Last().HandoverRepairResultId;
            await Task.Delay(20);
            var o1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, Kcs);
            await Task.Delay(20);
            var b2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; });
            var a = await Check(db, "X6 3b #1, OK, 3b #2");
            Ok(g0.Ok && b1.Ok && o1.Ok && b2.Ok && a.Cases[vu].ChoXxn == 1 && a.Cases[vu].MinChoXxn == 0, "Dựng: vụ 2 chiếc giữ ô Hàng lỗi, 3b 1 → OK 1 → 3b 1 (chờ XXN 1)",
               $"{g0.Error}|{b1.Error}|{o1.Error}|{b2.Error} | {Vc(a.Cases[vu])} min {a.Cases[vu].MinChoXxn}");
            var v = await svc.VoidRepairResultAsync(kq1, "thử", Gc);
            Ok(!v.Ok && v.Error.Contains("Huỷ Kết quả XXN của KCS trước"), "Huỷ 3b #1 (KCS đã bấm cho chiếc đó) → chặn dù số cuối chờ XXN vẫn 0", v.Error);
            var inpT = (await new HandoverLedgerService(db).GetInputForDetailAsync(1))!;
            inpT.Repairs = inpT.Repairs.Where(x => x.Id != kq1).ToList();
            var nt = HandoverLedgerService.NegativeCells(HandoverLedgerService.Compute(inpT));
            Ok(nt.ContainsKey("XXN|" + vu), "K5 theo thời gian: bỏ 3b #1 → ô \"XXN|vụ\" âm (KCS bấm trước khi có chiếc chờ XXN)", string.Join(", ", nt.Keys));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X7] (a.1 — khách 13/12 14:36) KCS báo lỗi 1, gửi Gia công sửa → Gia công 3a \"Sửa xong — chờ XXN\" → phần mềm tự trả KCS ô \"Hàng sửa trả về chưa đạt\" → KCS XXN");
        {
            var (db, svc) = await PreKcs10();
            var f0 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "GC"; r.Action = HandoverForm.AGiu; r.Qty = 2; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            var g1 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 2; });
            var k1 = await svc.ReceiveAsync(Tx(db).HandoverTxId, 2, 0, null, Gc);
            var a = await Check(db, "X7 KCS báo lỗi 2, gửi Gia công sửa 2");
            Ok(f0.Ok && g1.Ok && k1.Ok && a.Cases[vu].HeldAt("GC", HandoverCell.Sua) == 2, "Gia công giữ 2 chiếc ở ô Hàng sửa", f0.Error + " | " + g1.Error + " | " + k1.Error + " | " + Vc(a.Cases[vu]));
            var posS = HandoverForm.FormPositions(a, "GC", false).First(p => p.Id == "TONSUA");
            Ok(HandoverForm.XxnSauAWhy(a, "GC", posS, a.Cases[vu]) == null && HandoverForm.XxnSauATo(a, "GC", posS, a.Cases[vu]) == "KCS",
               "Ô Hàng sửa: lựa chọn 3a bấm được, nơi tự trả = KCS (nơi báo lỗi)", HandoverForm.XxnSauAWhy(a, "GC", posS, a.Cases[vu]));
            Ok(HandoverForm.XxnSauBWhy(a, "GC", posS, a.Cases[vu]) != null, "Ô Hàng sửa: 3b vẫn xám");
            var bad = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 3; });
            Ok(!bad.Ok && db.HandoverRepairResults.List.Count == 0 && db.HandoverTransactions.List.Count(t => HandoverCell.IsTraVe(t.ToCell)) == 0, "3a số lượng 3 > đang giữ 2 → chặn, không ghi gì", bad.Error);
            int nTx = db.HandoverTransactions.List.Count;
            var s1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; r.Notes = "sửa xong chờ khách"; });
            var kq = db.HandoverRepairResults.List.Last();
            var tv = db.HandoverTransactions.List.Last();
            var b = await Check(db, "X7 Gia công 3a 1 (ô Hàng sửa)");
            Ok(s1.Ok && kq.Kind == HandoverRepairKind.SuaCho && kq.SourceCell == HandoverCell.Sua && kq.QtyPass == 0 && kq.QtyFail == 1 && kq.NgCaseId == vu,
               "Kết quả sửa loại SUACHO, ô Hàng sửa, số sửa xong ghi ở cột chưa đạt (không tính sửa đạt)", s1.Error + $" | {kq.Kind} {kq.SourceCell} {kq.QtyPass}/{kq.QtyFail}");
            Ok(db.HandoverTransactions.List.Count == nTx + 1 && tv.FromGroupCode == "GC" && tv.ToGroupCode == "KCS" && HandoverCell.IsTraVe(tv.ToCell) && tv.FromCell == HandoverCell.Loi
               && tv.NgCaseId == vu && tv.QtyIssued == 1 && tv.Purpose == HandoverPurpose.RepairSend,
               "Phần mềm tự lập phiếu Gia công → KCS (nơi báo lỗi), ô chỉ định \"Hàng sửa trả về chưa đạt\", cùng vụ", $"{tv.FromGroupCode}->{tv.ToGroupCode} {tv.ToCell} {tv.QtyIssued}");
            Ok(b.Cases[vu].HeldAt("GC", HandoverCell.Sua) == 1 && b.Cases[vu].HeldAt("GC", HandoverCell.Loi) == 0 && b.Cases[vu].Transit == 1 && b.Cases[vu].DaXuLyTotal == 0
               && b.Cases[vu].ChoXxn == 0 && b.Cases[vu].Lech == 0 && b.G("GC").NhanLoi == 0,
               "Sổ: Gia công còn 1 ô Hàng sửa, 1 đang chuyển về KCS; không Đã xử lý, không chờ XXN kiểu 3b; Gia công không có Nhận · Hàng lỗi", Vc(b.Cases[vu]) + " | " + Kn(b.G("GC")));
            var st = HandoverLedgerService.ComputeSteps((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            Ok(st.Any(x => x.Kind == "KQSUA" && x.RefId == kq.HandoverRepairResultId && x.Text.Contains("Sửa xong — chờ XXN") && x.Text.Contains("1 chiếc") && x.TraVeTxIds.Contains(tv.HandoverTxId)),
               "Dòng B: Kết quả sửa ghi \"Sửa xong — chờ XXN · 1 chiếc\", phiếu tự trả gộp cùng dòng", string.Join(" | ", st.Where(x => x.Kind == "KQSUA").Select(x => x.Text)));
            var k2 = await svc.ReceiveAsync(tv.HandoverTxId, 0, 1, null, Kcs);
            var c = await Check(db, "X7 KCS nhận phiếu tự trả 1");
            var K = c.G("KCS");
            Ok(k2.Ok && c.Cases[vu].HeldAt("KCS", HandoverCell.Loi) == 1 && K.NhanLoiVe == 1 && K.LoiGiu == 1 && c.Cases[vu].Lech == 0 && c.Cases[vu].SuaChoA1 == 1
               && HandoverForm.SuaChoWait(c.Cases[vu], "KCS") == 1 && HandoverForm.SuaChoWait(c.Cases[vu], "GC") == 0,
               "KCS nhận vào ô Hàng lỗi, đếm cột \"Hàng sửa trả về chưa đạt\" 1; nhãn \"sửa xong, chờ XXN 1\" ở KCS", k2.Error + " | " + Kn(K) + " | " + Vc(c.Cases[vu]));
            var tr = HandoverNgTrace.Build((await new HandoverLedgerService(db).GetInputForDetailAsync(1))!);
            Ok(tr.Events.Any(x => x.Text.Contains("sửa xong 1 — chờ XXN") && x.Text.Contains("nơi báo lỗi")) && tr.Balanced,
               "Khung lỗi: bước \"sửa xong 1 — chờ XXN, phần mềm tự trả KCS (nơi báo lỗi)\"", string.Join(" | ", tr.Events.Select(x => x.Text)));
            var pos2 = HandoverForm.FormPositions(c, "KCS", false).First(p => p.Id == "TONLOI");
            Ok(HandoverForm.XxnSauAWhy(c, "KCS", pos2, c.Cases[vu]) != null && HandoverForm.XxnSauBWhy(c, "KCS", pos2, c.Cases[vu]) != null,
               "KCS ô Hàng lỗi: 3a / 3b xám (KCS chọn 1 / 2 ngay)");
            var o1 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnOk; r.Qty = 1; });
            var d = await Check(db, "X7 KCS XXN 1 · OK (chiếc sửa xong)");
            Ok(o1.Ok && d.Cases[vu].HeldAt("KCS", HandoverCell.Loi) == 0 && d.Cases[vu].DaXuLy.GetValueOrDefault("KCS") == 1 && d.Cases[vu].Lech == 0 && HandoverForm.SuaChoWait(d.Cases[vu], "KCS") == 0,
               "KCS 1 · OK: chiếc thành hàng đã xử lý ở KCS, hết nhãn chờ XXN", o1.Error + " | " + Vc(d.Cases[vu]));
            // chiếc thứ 2: 3a rồi KCS 2 · NG (Trả khách)
            var s2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; });
            var tv2 = db.HandoverTransactions.List.Last();
            var k3 = await svc.ReceiveAsync(tv2.HandoverTxId, 0, 1, null, Kcs);
            var n2 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AKhach; r.Qty = 1; });
            var e = await Check(db, "X7 chiếc 2: 3a → KCS Trả khách");
            Ok(s2.Ok && k3.Ok && n2.Ok && e.Cases[vu].TraKhach == 1 && e.Cases[vu].HeldTotal == 0 && e.Cases[vu].Transit == 0 && e.Cases[vu].Lech == 0 && e.G("KCS").NhanLoiVe == 2,
               "Chiếc 2: 3a → KCS nhận (cột Hàng sửa trả về chưa đạt 2) → 2 · NG Trả khách: vụ khép, cân", s2.Error + "|" + k3.Error + "|" + n2.Error + " | " + Vc(e.Cases[vu]));
            // huỷ: Kết quả sửa 3a khi phiếu tự trả đã nhận → chặn (K5); huỷ lần nhận + phiếu rồi huỷ Kết quả sửa → được
            var v1 = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử", Gc);
            Ok(!v1.Ok, "Huỷ Kết quả sửa 3a khi chiếc đã về KCS và đã XXN → chặn", v1.Error);
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X8] (a.2) Gia công làm xong NC1, phát hiện lỗi 1 chiếc → 3a sửa xong, chiếc làm tiếp NC2 như hàng mới, vụ chờ XXN → KCS Kết quả XXN");
        {
            var (db, svc) = await PreGcNc1();
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            var kq = db.HandoverRepairResults.List.Last();
            var a = await Check(db, "X8 Gia công lỗi mới 1 · 3a");
            Ok(f.Ok && kq.Kind == HandoverRepairKind.SuaCho && kq.SourceCell == HandoverCell.Loi && kq.QtyPass == 1 && a.Cases[vu].ChoXxn == 1 && a.Cases[vu].HeldTotal == 0
               && a.G("GC").Steps.First(s => s.Code == "NC2").Waiting == 10 && a.Cases[vu].Lech == 0 && a.Cases[vu].SuaChoA1 == 0,
               "3a ở lỗi mới Gia công: như 3b (chiếc chờ NC2 cùng hàng mới, vụ chờ XXN 1) nhưng loại SUACHO", f.Error + " | " + Vc(a.Cases[vu]));
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
            var o = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, Kcs);
            var b = await Check(db, "X8 KCS Kết quả XXN OK");
            Ok(o.Ok && b.Cases[vu].ChoXxn == 0 && b.Cases[vu].XxnOk == 1 && b.Cases[vu].Lech == 0, "KCS Kết quả XXN OK: khép vụ", o.Error + " | " + Vc(b.Cases[vu]));
            var vr = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử", Gc);
            Ok(!vr.Ok && vr.Error.Contains("Huỷ Kết quả XXN của KCS trước"), "Huỷ 3a (a.2) khi KCS đã kết thúc XXN → chặn như 3b", vr.Error);
            var bad = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; r.CatId = 1; });
            Ok(!bad.Ok && bad.Error == HandoverService.XxnSauAGroupMsg, "KCS lỗi mới chọn 3a → chặn (chỉ Gia công / HTSP) [XXN-KHO: câu báo riêng của 3a]", bad.Error);
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X9] (a.1 chặn) hàng chuyển tiếp nhờ sửa về chính nơi báo lỗi · vụ chưa có mã · Workflow OFF");
        {
            var (db, svc) = await PreKcs10();
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "GC"; r.Action = HandoverForm.AGiu; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 1, 0, null, Gc);
            var fw = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "KCS"; r.Qty = 1; });
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 1, 0, null, Kcs);
            var a = await Check(db, "X9 Gia công chuyển tiếp nhờ KCS sửa");
            int nKq = db.HandoverRepairResults.List.Count, nTx = db.HandoverTransactions.List.Count;
            var x = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; });
            Ok(fw.Ok && a.Cases[vu].HeldAt("KCS", HandoverCell.Sua) == 1 && !x.Ok && x.Error.Contains("nơi báo lỗi là chính bộ phận mình")
               && db.HandoverRepairResults.List.Count == nKq && db.HandoverTransactions.List.Count == nTx,
               "KCS (nơi báo lỗi) sửa giúp ở ô Hàng sửa chọn 3a → chặn, không ghi gì", fw.Error + " | " + x.Error);
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X10] (a.1 huỷ) 3a rồi huỷ: Kết quả sửa trước khi huỷ phiếu tự trả → chặn; huỷ phiếu tự trả rồi Kết quả sửa → về như trước");
        {
            var (db, svc) = await PreKcs10();
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "GC"; r.Action = HandoverForm.AGiu; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 1, 0, null, Gc);
            var a = await Check(db, "X10 dựng: Gia công giữ 1 ô Hàng sửa");
            var sig0 = SigG(a);
            var s1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; });
            var kq = db.HandoverRepairResults.List.Last(); var tv = db.HandoverTransactions.List.Last();
            var v1 = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử", Gc);
            Ok(s1.Ok && !v1.Ok, "Huỷ Kết quả sửa 3a khi phiếu tự trả còn → chặn (huỷ phiếu trước)", s1.Error + " | " + v1.Error);
            var v2 = await svc.VoidIssueAsync(tv.HandoverTxId, "thử", Gc, new List<string> { "GC" });
            var v3 = await svc.VoidRepairResultAsync(kq.HandoverRepairResultId, "thử", Gc);
            var b = await Check(db, "X10 huỷ phiếu tự trả + Kết quả sửa 3a");
            Ok(v2.Ok && v3.Ok && SigG(b) == sig0 && b.Cases[vu].HeldAt("GC", HandoverCell.Sua) == 1 && b.Cases[vu].SuaChoA1 == 0,
               "Huỷ phiếu tự trả rồi huỷ Kết quả sửa 3a → sổ về như trước (Gia công giữ 1 ô Hàng sửa)", v2.Error + " | " + v3.Error + " | " + Vc(b.Cases[vu]));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X11] (rà đột biến Y1 Y7 Y9) nơi làm lỗi HTSP ≠ nơi sửa Gia công ≠ nơi báo lỗi KCS: 3a trả KCS (không trả HTSP) · Gia công 3a ở ô Hàng lỗi vụ KCS phát hiện → chặn · nhãn chỉ ở nơi báo lỗi");
        {
            var (db, svc) = await PreKcs10();
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "CHUA"; r.Prev = true; r.Cause = "HTSP"; r.Action = HandoverForm.AGiu; r.Qty = 2; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 2; });
            await svc.ReceiveAsync(Tx(db).HandoverTxId, 2, 0, null, Gc);
            var s1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; });
            var tv = db.HandoverTransactions.List.Last();
            var a = await Check(db, "X11 Gia công 3a 1 (vụ KCS báo, nơi làm lỗi HTSP)");
            Ok(s1.Ok && tv.ToGroupCode == "KCS" && HandoverCell.IsTraVe(tv.ToCell), "3a trả KCS (nơi báo lỗi) — không trả HTSP (nơi làm lỗi)", s1.Error + $" | → {tv.ToGroupCode} {tv.ToCell}");
            await svc.ReceiveAsync(tv.HandoverTxId, 0, 1, null, Kcs);
            // KCS trả nơi làm lỗi... dùng phiếu trả chiếc còn lại về Gia công ô Hàng lỗi (Gia công giữ vụ KCS phát hiện ở ô Hàng lỗi)
            var t2 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 0; r.Fail = 1; });
            var b = await Check(db, "X11 Gia công ghi chưa đạt 1 (về ô Hàng lỗi Gia công / trả nơi làm lỗi)");
            if (b.Cases[vu].HeldAt("GC", HandoverCell.Loi) > 0)
            {
                var x = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; });
                Ok(!x.Ok && x.Error == HandoverService.XxnChoCaseMsg, "Gia công 3a ở ô Hàng lỗi vụ KCS phát hiện → chặn (a.2 chỉ vụ mình phát hiện)", x.Error);
                Ok(HandoverForm.SuaChoWait(b.Cases[vu], "GC") == 0 && HandoverForm.SuaChoWait(b.Cases[vu], "KCS") == 1, "Nhãn \"sửa xong, chờ XXN\" chỉ ở KCS (nơi báo lỗi), không ở Gia công dù đang giữ ô Hàng lỗi", Vc(b.Cases[vu]));
            }
            else Ok(false, "Dựng: Gia công giữ 1 chiếc ô Hàng lỗi của vụ", t2.Error + " | " + Vc(b.Cases[vu]));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X12] (XXN-KHO — khách 14/12 ô 3 \"áp dụng cho cả kho\") Kho phát hiện phôi lỗi 1 → 3b → phôi đi tiếp như phôi tốt → … → KCS Kết quả XXN OK · Kho 3a lỗi mới vẫn chặn");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            var a0 = await Check(db, "X12 Kho 20 phôi");
            var posP = HandoverForm.FormPositions(a0, "KHO", false).First(p => p.Id == "PHOI");
            Ok(HandoverForm.XxnSauBWhy(a0, "KHO", posP, null) == null, "Kho phôi lỗi mới: 3b chọn được", HandoverForm.XxnSauBWhy(a0, "KHO", posP, null));
            Ok(HandoverForm.XxnSauAWhy(a0, "KHO", posP, null) is string wa && wa.Contains("chỉ Gia công / HTSP"), "Kho phôi lỗi mới: 3a không chọn được (khách chỉ nói 3b)", HandoverForm.XxnSauAWhy(a0, "KHO", posP, null));
            var nNg = db.HandoverNgReports.List.Count;
            var fa = await Form(svc, r => { r.UserId = 1; r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauA; r.Qty = 1; r.CatId = 1; });
            Ok(!fa.Ok && fa.Error == HandoverService.XxnSauAGroupMsg && db.HandoverNgReports.List.Count == nNg, "Máy chủ chặn Kho 3a lỗi mới, không ghi báo lỗi", fa.Error);
            var f = await Form(svc, r => { r.UserId = 1; r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; r.Notes = "KCS anh B cho dùng tiếp"; });
            var a = await Check(db, "X12 Kho báo lỗi + 3b");
            var vu = db.NgCases.List.Last().NgCaseId; var kq = db.HandoverRepairResults.List.Last();
            Ok(f.Ok && kq.Kind == HandoverRepairKind.XxnCho && kq.QtyPass == 1 && kq.NgCaseId == vu && kq.GroupCode == "KHO",
               "1 lần lưu: báo lỗi (mã vụ mới) + Kết quả sửa loại XXNCHO 1 ở Kho", f.Error + $" | {kq.Kind} {kq.QtyPass} {kq.GroupCode}");
            var cv = a.Cases[vu];
            Ok(cv.SinhRa == 1 && cv.HeldTotal == 0 && cv.Transit == 0 && cv.ChoXxn == 1 && cv.Lech == 0 && a.G("KHO").LoiGiu == 0 && a.G("KHO").ConGiao == 20,
               "Vụ: sinh 1 · không ai giữ · chờ XXN 1 · cân; Kho phôi còn giao 20 (phôi lỗi đi tiếp như phôi tốt), ô Hàng lỗi 0", Vc(cv) + " | " + Kn(a.G("KHO")));
            Ok(HandoverForm.XxnAt(a, cv) == "KHO" && HandoverForm.XxnCasesAt(a, "KCS").Count == 0, "[XXN-VITRI] dòng chờ XXN hiện ở Kho (chiếc còn ở Kho)", HandoverForm.XxnAt(a, cv));
            await svc.IssueByCellAsync(1, "KHO", "GC", 20, 1, "MOI", false, "MOI");
            var b0 = await Check(db, "X12 Kho giao GC 20 (chưa nhận)");
            Ok(HandoverForm.XxnAt(b0, b0.Cases[vu]) == "GC", "[XXN-VITRI] Kho giao hết, Gia công chưa nhận: chờ XXN hiện ở Gia công (chờ nhận)", HandoverForm.XxnAt(b0, b0.Cases[vu]));
            await svc.ReceiveAsync(LastTx(db), 20, 0, null, Gc);
            foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 20, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 20, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 20, 0, null, Kcs);
            var b = await Check(db, "X12 tới KCS 20");
            Ok(b.Cases[vu].ChoXxn == 1 && HandoverForm.XxnAt(b, b.Cases[vu]) == "KCS" && b.G("KCS").ChuaLam == 20, "Tới KCS: chờ XXN 1 hiện ở KCS, KCS Chưa kiểm 20", Vc(b.Cases[vu]));
            var o = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqOk, 1, null, null, Kcs);
            var c = await Check(db, "X12 KCS Kết quả XXN OK");
            Ok(o.Ok && c.Cases[vu].ChoXxn == 0 && c.Cases[vu].XxnOk == 1 && c.Cases[vu].Lech == 0 && SigG(c) == SigG(b), "KCS OK: khép vụ, số các ô không đổi", o.Error + " | " + Vc(c.Cases[vu]));
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X13] (XXN-VITRI — khách 14/12 ô 4) chờ XXN hiện ở bộ phận đang giữ chiếc: Gia công 3b ở NC2 → giao KCS 5 (Gia công còn 5: vẫn ở Gia công) → giao nốt 5 → KCS");
        {
            var (db, svc) = await PreGcNc1();
            var f = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            var a = await Check(db, "X13 Gia công 3b");
            Ok(f.Ok && HandoverForm.XxnAt(a, a.Cases[vu]) == "GC" && HandoverForm.XxnCasesAt(a, "GC").Count == 1 && HandoverForm.XxnCasesAt(a, "KCS").Count == 0,
               "Sau 3b: chờ XXN hiện ở Gia công (mockup ô 4 — khách kéo sang cột Gia công), không ở KCS", f.Error + " | " + HandoverForm.XxnAt(a, a.Cases[vu]));
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 5, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 5, 0, null, Kcs);
            var b = await Check(db, "X13 Gia công giao KCS 5");
            Ok(HandoverForm.XxnAt(b, b.Cases[vu]) == "GC" && b.G("GC").ConGiao == 5, "Gia công còn 5: chờ XXN vẫn hiện ở Gia công (chiếc lỗi tính là rời sau cùng)", Kn(b.G("GC")));
            await svc.IssueByCellAsync(1, "GC", "KCS", 5, Gc, "MOI", false, "MOI");
            var c0 = await Check(db, "X13 giao nốt 5 (KCS chưa nhận)");
            Ok(HandoverForm.XxnAt(c0, c0.Cases[vu]) == "KCS", "Gia công giao hết: chờ XXN hiện ở KCS (kể cả khi KCS chưa bấm nhận)", HandoverForm.XxnAt(c0, c0.Cases[vu]));
            Ok(HandoverService.XxnCap(b, vu, HandoverRepairKind.KqOk, null).Max == 1, "OK vẫn bấm được khi chiếc còn ở Gia công (ô 5 — làm theo đề xuất)");
            {   // [XXN-VITRI] hàm vị trí thuần: Gia công giao cả lô theo NC sang HTSP (Taro làm NC — hàng làm hộ) → chiếc đang ở HTSP; Kho còn phôi không tính (nằm trước nơi báo lỗi)
                var rr = new LedgerRow();
                foreach (var gc0 in new[] { "KHO", "GC", "HTSP", "KCS" }) rr.Groups[gc0] = new LedgerGroup { Code = gc0 };
                rr.Groups["KHO"].ConGiao = 5; rr.Groups["HTSP"].LamHoGiu = 10;
                var c9 = new LedgerCase { Id = 9, DetectGroup = "GC", ChoXxn = 1 };
                Ok(HandoverForm.XxnAt(rr, c9) == "HTSP", "Gia công 0, HTSP giữ 10 hàng theo NC: chờ XXN hiện ở HTSP (Kho trước nơi báo lỗi không tính)", HandoverForm.XxnAt(rr, c9));
                rr.Groups["HTSP"].LamHoGiu = 0;
                Ok(HandoverForm.XxnAt(rr, c9) == "KCS", "Không bộ phận nào sau nơi báo lỗi còn hàng: KCS", HandoverForm.XxnAt(rr, c9));
                rr.Groups["PKG"] = new LedgerGroup { Code = "PKG", ConGiao = 4 };
                Ok(HandoverForm.XxnAt(rr, c9) == "KCS", "[rà đột biến V5] KCS đã giao hết sang Đóng gói mà vụ chưa XXN: vẫn hiện ở KCS (không đi tiếp Đóng gói — KCS là nơi kết thúc XXN)", HandoverForm.XxnAt(rr, c9));
                rr.Groups.Remove("PKG");
                rr.Groups.Remove("HTSP"); rr.Groups["GC"].ChuaLam = 3;
                Ok(HandoverForm.XxnAt(rr, c9) == "GC", "PO không qua HTSP, Gia công còn chưa làm 3: Gia công", HandoverForm.XxnAt(rr, c9));
            }
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X14] (XXN-T3 — Hùng 14/12 16:43) chiếc khách trả lời NG (Kết quả XXN NG) ở ô Hàng lỗi KCS: chỉ Trả khách (Giữ lại không ghi gì); Sửa / Gửi sửa / Trả nơi làm lỗi / Huỷ / XXN bị chặn");
        {
            var (db, svc) = await PreGcNc1();
            await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
            var n1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, HandoverRepairKind.SrcChua, null, Kcs);
            var a = await Check(db, "X14 KCS Kết quả XXN NG 1");
            var cv = a.Cases[vu];
            Ok(n1.Ok && cv.HeldAt("KCS", HandoverCell.Loi) == 1 && HandoverForm.XxnNgLeft(cv, "KCS") == 1, "Chiếc NG nằm ô Hàng lỗi KCS: còn 1 chiếc chỉ được Trả khách", n1.Error + " | " + Vc(cv));
            var pos = HandoverForm.FormPositions(a, "KCS", false).First(p => p.Id == "TONLOI");
            var bs = HandoverForm.FormButtons(a, "KCS", pos, cv, null, false);
            Ok(bs.Where(b => b.On).Select(b => b.Code).OrderBy(x => x).SequenceEqual(new[] { HandoverForm.AGiu, HandoverForm.AKhach }.OrderBy(x => x))
               && bs.Where(b => !b.On).All(b => b.Why == HandoverForm.XxnNgOnlyKhachMsg),
               "Form: chỉ Trả khách (+ Giữ lại) bấm được; 5 nút còn lại không chọn được, ghi lý do 8.3 A", Btn(bs));
            var sig = await FullSig(db);
            var e1 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; });
            var e2 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PTra; r.ToGroup = "GC"; r.Qty = 1; });
            var e3 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AHuy; r.Qty = 1; });
            var e4 = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnOk; r.Qty = 1; });
            Ok(new[] { e1, e2, e3, e4 }.All(e => !e.Ok && e.Error.StartsWith(HandoverForm.XxnNgOnlyKhachMsg)) && await FullSig(db) == sig,
               "Máy chủ chặn Sửa / Trả nơi làm lỗi / Huỷ / XXN OK cho chiếc NG — không ghi gì", string.Join(" | ", new[] { e1, e2, e3, e4 }.Select(e => e.Error)));
            var k = await Form(svc, r => { r.UserId = Kcs; r.Group = "KCS"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AKhach; r.Qty = 1; });
            var b = await Check(db, "X14 KCS trả khách 1");
            Ok(k.Ok && b.Cases[vu].TraKhach == 1 && b.Cases[vu].HeldTotal == 0 && HandoverForm.XxnNgLeft(b.Cases[vu], "KCS") == 0, "Trả khách được; hết chiếc NG chờ trả", k.Error + " | " + Vc(b.Cases[vu]));
            {   // [rà đột biến T2] hàm thuần: NG 1 đã trả khách, KCS còn giữ 1 chiếc KHÁC của vụ ở ô Hàng lỗi → chiếc đó không bị khoá
                var c9 = new LedgerCase { Id = 9, XxnNg = 1 };
                c9.Held["KCS|" + HandoverCell.Loi] = 1;
                c9.Hops.Add(new LedgerCaseHop { Kind = "KHACH", Group = "KCS", Qty = 1 });
                Ok(HandoverForm.XxnNgLeft(c9, "KCS") == 0, "NG đã trả khách thì chiếc khác của vụ ở ô Hàng lỗi KCS không bị khoá", HandoverForm.XxnNgLeft(c9, "KCS").ToString());
                c9.Hops.Clear();
                Ok(HandoverForm.XxnNgLeft(c9, "KCS") == 1 && HandoverForm.XxnNgLeft(c9, "GC") == 0, "Chưa trả khách: 1 chiếc chỉ Trả khách; bộ phận khác KCS không áp", HandoverForm.XxnNgLeft(c9, "KCS").ToString());
            }
        }

        // ═════════════════════════════════════════════════════════════════
        Console.WriteLine("[X15] (XL-TRA-NHOMSUA-TUSUA — Hùng 14/12 16:43) Kho phát hiện phôi lỗi 5, nhờ Gia công sửa 1 (đã trả Kho) + HTSP sửa 4 (giữ ô Hàng lỗi đã xử lý) → 4 chiếc HTSP sửa hỏng lại: trả về Kho (nơi phát hiện, lỗi do khách) — không bắt trả Gia công");
        {
            WtsSvcHelp.Reset();
            var db = Seed(); var svc = new HandoverService(db);
            await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "PHOI"; r.Prev = true; r.Action = HandoverForm.AGiu; r.Qty = 5; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            var g1 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "GC"; r.Qty = 1; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, Gc);
            var s1 = await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 1; r.SuaTo = "KHO"; });
            await svc.ReceiveAsync(LastTx(db), 1, 0, null, 1);
            var g2 = await Form(svc, r => { r.Group = "KHO"; r.Kind = HandoverForm.Loi; r.Pos = "TONLOI"; r.CaseId = vu; r.Action = HandoverForm.AGiao; r.Purpose = HandoverForm.PNho; r.ToGroup = "HTSP"; r.Qty = 4; });
            await svc.ReceiveAsync(LastTx(db), 4, 0, null, Htsp);
            var s2 = await Form(svc, r => { r.UserId = Htsp; r.Group = "HTSP"; r.Kind = HandoverForm.Loi; r.Pos = "TONSUA"; r.CaseId = vu; r.Action = HandoverForm.ASua; r.Pass = 4; });
            var a = await Check(db, "X15 GC sửa 1 trả Kho, HTSP sửa 4 giữ");
            var cv = a.Cases[vu];
            Ok(g1.Ok && s1.Ok && g2.Ok && s2.Ok && cv.HeldAt("HTSP", HandoverCell.Xl) == 4 && cv.SuaDatBy.SetEquals(new[] { "GC", "HTSP" }),
               "Dựng: HTSP giữ 4 chiếc mình sửa ở ô Hàng lỗi đã xử lý; nhóm đã sửa đạt của vụ = Gia công + HTSP", $"{g1.Error}|{s1.Error}|{g2.Error}|{s2.Error} · {Vc(cv)}");
            Ok(HandoverForm.XlTraLaiGroups(cv, "HTSP").SequenceEqual(new[] { "KHO" }) && FormHelp.XlNhomSua(db, vu, "HTSP").SequenceEqual(new[] { "KHO" }),
               "Trả lại được: Kho (trước: chỉ Gia công — Gia công không sửa 4 chiếc này)", string.Join(",", HandoverForm.XlTraLaiGroups(cv, "HTSP")) + " / " + string.Join(",", FormHelp.XlNhomSua(db, vu, "HTSP")));
            var tGc = await svc.IssueByCellAsync(1, "HTSP", "GC", 1, Htsp, HandoverCell.Xl, false, HandoverCell.Loi, ngCaseId: vu);
            var tKho = await svc.IssueByCellAsync(1, "HTSP", "KHO", 1, Htsp, HandoverCell.Xl, false, HandoverCell.Loi, ngCaseId: vu);
            var b = await Check(db, "X15 HTSP trả lại Kho 1");
            Ok(!tGc.Ok && tKho.Ok && b.Cases[vu].HeldAt("HTSP", HandoverCell.Xl) == 3, "HTSP trả lại Gia công bị chặn; trả lại Kho được (ô Hàng lỗi Kho, cùng vụ)", $"{tGc.Error} | {tKho.Error}");
            {   // [rà đột biến L3 / L5] hàm thuần XlTraLaiGroups
                var c1 = new LedgerCase { Id = 1, Cause = "GC", DetectGroup = "KCS" };
                c1.SuaDatBy.Add("GC"); c1.SuaDatBy.Add("HTSP");
                c1.Hops.Add(new LedgerCaseHop { Kind = "NHAN", Group = "GC", Other = "HTSP", Cell = HandoverCell.Xl, Qty = 1 });
                Ok(HandoverForm.XlTraLaiGroups(c1, "GC").Count == 0, "L3: Gia công tự sửa (lỗi do chính Gia công) + nhận hàng HTSP sửa → không giới hạn (chiếc mình sửa không có nơi hợp hơn)",
                   string.Join(",", HandoverForm.XlTraLaiGroups(c1, "GC")));
                var c2 = new LedgerCase { Id = 2, Cause = "KHACH", DetectGroup = "KCS" };
                c2.SuaDatBy.Add("GC");
                c2.Hops.Add(new LedgerCaseHop { Kind = "NHAN", Group = "HTSP", Other = "GC", Cell = HandoverCell.Xl, Qty = 2 });
                c2.Hops.Add(new LedgerCaseHop { Kind = "NHAN", Group = "KCS", Other = "HTSP", Cell = HandoverCell.Xl, Qty = 2 });
                Ok(HandoverForm.XlTraLaiGroups(c2, "KCS").SequenceEqual(new[] { "GC" }), "L5: Gia công sửa → giao HTSP → HTSP giao KCS: KCS trả lại Gia công (lần ngược 2 chặng; HTSP chỉ chuyển tiếp)",
                   string.Join(",", HandoverForm.XlTraLaiGroups(c2, "KCS")));
            }
        }

        Console.WriteLine();
        // [XXN-GHI-NHO 2026-12-14] (1) gợi ý gỡ chặn (GN-WHY) có bước "huỷ Kết quả XXN" khi Kết quả XXN NG đang dùng Chưa kiểm của KCS; (4) Sửa lần nhận
        //   coi Kết quả XXN của bên nhận là "đã dùng sau lần nhận". Nguồn: CLAUDE rà độc lập XXN-KH 13/12 (sổ XXN-GHI-NHO); HÙNG 14/12 22:26 "làm tiếp cho hết".
        Console.WriteLine("[X16] (XXN-GHI-NHO) huỷ lần KCS nhận khi Kết quả XXN NG đã lấy chiếc từ Chưa kiểm → gợi ý có bước huỷ Kết quả XXN; làm theo gợi ý thì huỷ được");
        {
            var (db, svc) = await PreGcNc1();
            await Form(svc, r => { r.UserId = Gc; r.Group = "GC"; r.Kind = HandoverForm.Loi; r.Pos = "NC:NC2"; r.Action = HandoverForm.AXxn; r.XxnOpt = HandoverForm.XxnSauB; r.Qty = 1; r.CatId = 1; });
            var vu = db.NgCases.List.Last().NgCaseId;
            foreach (var nc in new[] { "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, 10, 0, Gc, 0);
            await svc.IssueByCellAsync(1, "GC", "KCS", 10, Gc, "MOI", false, "MOI");
            await svc.ReceiveAsync(LastTx(db), 10, 0, null, Kcs);
            var rid = db.HandoverReceives.List.Last().ReceiveId;
            var n1 = await svc.SaveXxnResultAsync(1, vu, HandoverRepairKind.KqNg, 1, HandoverRepairKind.SrcChua, null, Kcs);
            var xid = db.HandoverXxns.List.Last().HandoverXxnId;
            db.HandoverXxns.List.Last().CreatedAt = db.HandoverReceives.List.Single(r => r.ReceiveId == rid).ReceivedAt.AddSeconds(5);
            var info = await svc.GetEditInfoAsync(1);
            Ok(info.RecvUsed.TryGetValue(rid, out var used) && used.Contains($"Kết quả XXN #{xid}"), "(4) Lịch sử: lần KCS nhận đã dùng sau (Kết quả XXN) → nút Sửa lần nhận xám + lý do", used);
            var sig = await FullSig(db);
            var v1 = await svc.VoidReceiveAsync(rid, "nhận nhầm", 1, new[] { "KHO", "GC", "HTSP", "KCS", "PKG" });
            Ok(n1.Ok && !v1.Ok && v1.Error.Contains($"Kết quả XXN #{xid}") && v1.Error.Contains("huỷ Kết quả XXN này") && await FullSig(db) == sig,
               "Huỷ lần KCS nhận bị K5 chặn; gợi ý có bước 'Kết quả XXN #… — nếu bấm nhầm thì huỷ Kết quả XXN này'; không ghi gì", n1.Error + " | " + v1.Error);
            var vx = await svc.VoidXxnResultAsync(xid, "bấm nhầm", 1);
            var v2 = await svc.VoidReceiveAsync(rid, "nhận nhầm", 1, new[] { "KHO", "GC", "HTSP", "KCS", "PKG" });
            Ok(vx.Ok && v2.Ok, "Làm theo gợi ý: huỷ Kết quả XXN rồi huỷ lần nhận được", vx.Error + " | " + v2.Error);
        }

        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }
}
