// [K3K-SCEN 2026-12-02] Kịch bản cố định "k3k": luật KCS 3K1 + 3K2 chia nhau số lượng ([KCS-3K12-CHIA]).
//   Mỗi chiếc làm 3K1 HOẶC 3K2 → OK cặp = OK 3K1 + OK 3K2; KCS Đã làm (giao được tối đa) = min(2K, 3K3, 3K1 + 3K2) — 1K mã chuẩn bị không tính;
//   trần WTS 3K1 / 3K2 dùng chung hàng KCS nhận vào; 2K mã độc lập vẫn đủ số; thiếu 1 mã của cặp trong quy trình = mã thường như cũ.
//   Nguồn: KHÁCH 02/12 (chat qua Hùng: "max bàn giao dù 3K1, 2, 3 chưa làm xong thì bằng min của 3K3 so với tổng của 3K1 và 3K2"; lệnh 1 chiếc chỉ 3K1);
//   HÙNG 02/12 15:16 + 15:26 (2K đủ số; theo số KCS nhận vào) + 15:41 OK.
//   Đáp án = số tính tay theo luật (không gọi công thức sổ). Bằng hàm thật HandoverService / WtsSaveService (WtsSvcHelp) + sổ chung; sau mỗi bước ghi: Check() chung.
//   Chạy trên code CŨ (trước [KCS-3K12-CHIA]) phải SAI ở K1 / K2 / K3 / K5 (sổ cũ lấy min từng mã → Đã làm = OK 3K1).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static partial class SuaScen
{
    /// <summary>PO <paramref name="qty"/> chiếc, quy trình KCS = <paramref name="kcsCodes"/> (thay K1 mặc định), Workflow theo tham số.</summary>
    static AppDbContext SeedK3K(decimal qty, string[] kcsCodes, bool workflow = true)
    {
        var db = SeedQ(qty, workflow);
        db.KhPlanRouteSnapshotInspection.List.Clear();
        for (int i = 0; i < kcsCodes.Length; i++)
            db.KhPlanRouteSnapshotInspection.List.Add(new KhPlanRouteSnapshotInspection { SnapshotId = i + 1, KhPlanDetailId = 1, StepOrder = i + 1, NC = kcsCodes[i] });
        db.Fixup();
        return db;
    }

    static readonly string[] K3kDu = { "1K", "2K", "3K1", "3K2", "3K3" };

    /// <summary>Kho → Gia công n · NC1–NC3 OK n · Gia công → KCS n · KCS nhận n.</summary>
    static async Task ToKcs(AppDbContext db, HandoverService svc, decimal n)
    {
        await svc.IssueByCellAsync(1, "KHO", "GC", n, 1, "MOI", false, "MOI");
        await svc.ReceiveAsync(LastTx(db), n, 0, null, Gc);
        foreach (var nc in new[] { "NC1", "NC2", "NC3" }) await VuHelp.Wts(db, "GC", nc, null, n, 0, Gc, 0);
        await svc.IssueByCellAsync(1, "GC", "KCS", n, Gc, "MOI", false, "MOI");
        var r = await svc.ReceiveAsync(LastTx(db), n, 0, null, Kcs);
        Ok(r.Ok, $"dựng: KCS nhận {n} (từ Gia công)", r.Error);
    }

    static async Task<bool> W(AppDbContext db, string code, decimal ok, decimal ng = 0)
    {
        var r = await WtsSvcHelp.SaveAsync(db, 1, "KCS", null, code, ok, ng, Kcs);
        return r.Ok;
    }

    static LedgerStepLine KL(LedgerRow r, string code) => r.G("KCS").Steps.Single(s => s.Code == code);

    public static async Task<int> RunK3K()
    {
        fails = 0;
        HandoverService.TuXacNhanSuaDat = true;
        var sinhVu = WtsSaveService.SinhVuWts;
        WtsSaveService.SinhVuWts = false;   // luật hiện hành (N21): WTS NG không tự sinh vụ
        try
        {
        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K1] Lệnh 100: 2K 100 · 3K1 10 · 3K2 90 · 3K3 100 → KCS giao được 100 (ví dụ Hùng 02/12: 3K1 làm 10 thì 3K2 làm phần còn lại 90)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            var a0 = await Check(db, "K1 KCS nhận 100");
            Ok(HandoverLedgerService.WtsCap(a0, "KCS", "3K1").Max == 100 && HandoverLedgerService.WtsCap(a0, "KCS", "3K2").Max == 100,
               "Chưa ghi gì: 3K1 và 3K2 mỗi mã còn ghi được 100 (chung 100 hàng vào)");
            Ok(await W(db, "1K", 0) && await W(db, "2K", 100) && await W(db, "3K1", 10), "WTS 1K (chuẩn bị) · 2K 100 · 3K1 10 lưu được");
            var a1 = await Check(db, "K1 3K1 10");
            var c2 = HandoverLedgerService.WtsCap(a1, "KCS", "3K2"); var c1 = HandoverLedgerService.WtsCap(a1, "KCS", "3K1");
            Ok(c2.Max == 90 && c1.Max == 90 && !c2.Locked, "Trần chung: 3K1 đã 10 → 3K2 còn ghi được 90, 3K1 cũng chỉ còn 90", $"3K2 {c2.Max} 3K1 {c1.Max}");
            Ok(c2.Explain.Terms.Sum(t => t.Sign * t.Value) == c2.Max && c2.Explain.Terms.Any(t => t.Label.Contains("3K1") && t.Value == 10)
               && c2.Hint.Contains("chia nhau số lượng") && c2.Explain.Note!.Contains("chia nhau số lượng"),
               "Câu giải thích trần 3K2: phép tính khớp số (Nhận vào cặp 100 − OK − NG − đã ghi 3K1 10 = 90), có câu \"chia nhau số lượng\"", $"{c2.Explain.Arithmetic} | {c2.Hint}");
            Ok(a1.G("KCS").DaLam == 0, "3K3 chưa làm → KCS chưa giao được (Đã làm 0)", $"{a1.G("KCS").DaLam}");
            Ok(!await W(db, "3K2", 91), "WTS 3K2 91 bị chặn (vượt 90 còn lại của cặp)");
            Ok(await W(db, "3K2", 90) && await W(db, "3K3", 100), "WTS 3K2 90 · 3K3 100 lưu được");
            var a2 = await Check(db, "K1 đủ");
            var K = a2.G("KCS");
            Ok(K.DaLam == 100 && K.ConGiao == 100 && K.ChuaLam == 0, "KCS Đã làm 100 = min(2K 100, 3K3 100, 3K1 10 + 3K2 90) · Chưa làm 0", $"đã {K.DaLam} còn giao {K.ConGiao} chưa {K.ChuaLam}");
            Ok(KL(a2, "3K1").Waiting == 0 && KL(a2, "3K2").Waiting == 0, "3K1 / 3K2 hết chờ (0)", $"{KL(a2, "3K1").Waiting}/{KL(a2, "3K2").Waiting}");
            Ok(!await W(db, "3K1", 1), "Cặp đã đủ 100: ghi thêm 3K1 1 bị chặn");
            var g = await svc.IssueByCellAsync(1, "KCS", "PKG", 100, Kcs, "MOI", false, "MOI");
            Ok(g.Ok, "KCS giao Đóng gói 100 được", g.Error);
            await Check(db, "K1 giao 100");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K2] Chưa xong: tối đa giao = min(3K3, 3K1 + 3K2) (khách 02/12)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "2K", 100) && await W(db, "3K1", 10) && await W(db, "3K2", 50) && await W(db, "3K3", 100), "2K 100 · 3K1 10 · 3K2 50 · 3K3 100");
            var a = await Check(db, "K2 3K1+3K2 = 60");
            Ok(a.G("KCS").DaLam == 60 && KL(a, "3K1").IsLast && KL(a, "3K2").IsLast && !KL(a, "3K3").IsLast
               && a.G("KCS").Explains.Values.Any(e => e.Terms.Any(t => t.Label.Contains("3K1 + 3K2 (chia)") && t.Value == 60)),
               "Đã làm 60 = 3K1 10 + 3K2 50 (3K3 100); cả 3K1 và 3K2 đánh dấu quyết định; diễn giải \"OK nhỏ nhất: KCS 3K1 + 3K2 (chia)\" = 60", $"{a.G("KCS").DaLam}");
            Ok(HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max == 40 && HandoverLedgerService.WtsCap(a, "KCS", "3K1").Max == 40, "Cặp còn ghi được 40");
            var over = await svc.IssueByCellAsync(1, "KCS", "PKG", 61, Kcs, "MOI", false, "MOI");
            Ok(!over.Ok, "Giao 61 bị chặn", over.Error);
            var ok = await svc.IssueByCellAsync(1, "KCS", "PKG", 60, Kcs, "MOI", false, "MOI");
            Ok(ok.Ok, "Giao 60 được", ok.Error);
            await Check(db, "K2 giao 60");

            var db2 = SeedK3K(100, K3kDu); var svc2 = new HandoverService(db2); WtsSvcHelp.Reset();
            await ToKcs(db2, svc2, 100);
            Ok(await W(db2, "2K", 100) && await W(db2, "3K1", 10) && await W(db2, "3K2", 90) && await W(db2, "3K3", 40), "2K 100 · 3K1 10 · 3K2 90 · 3K3 40");
            var b = await Check(db2, "K2b 3K3 40");
            Ok(b.G("KCS").DaLam == 40 && KL(b, "3K3").IsLast && !KL(b, "3K1").IsLast, "Đã làm 40 = 3K3 (nhỏ hơn cặp 100), 3K3 quyết định", $"{b.G("KCS").DaLam}");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K3] Lệnh 1 chiếc: chỉ 3K1 (không có 3K2) → giao được 1");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(1, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 1);
            Ok(await W(db, "1K", 0) && await W(db, "2K", 1) && await W(db, "3K1", 1) && await W(db, "3K3", 1), "1K · 2K 1 · 3K1 1 · 3K3 1");
            var a = await Check(db, "K3 lệnh 1");
            Ok(a.G("KCS").DaLam == 1 && a.G("KCS").ChuaLam == 0, "Đã làm 1, Chưa làm 0 (không cần 3K2)", $"{a.G("KCS").DaLam}/{a.G("KCS").ChuaLam}");
            var c2 = HandoverLedgerService.WtsCap(a, "KCS", "3K2");
            Ok(c2.Max == 0 && !c2.Locked && LedgerQtyText.Color(KL(a, "3K2")) == "secondary", "3K2 còn ghi được 0 (không báo \"chưa nhận hàng\"), badge 3K2 xám (không đỏ)",
               $"max {c2.Max} locked {c2.Locked} màu {LedgerQtyText.Color(KL(a, "3K2"))}");
            Ok(!await W(db, "3K2", 1), "WTS 3K2 1 bị chặn (chiếc đã làm 3K1)");
            var g = await svc.IssueByCellAsync(1, "KCS", "PKG", 1, Kcs, "MOI", false, "MOI");
            Ok(g.Ok, "KCS giao Đóng gói 1 được", g.Error);
            await Check(db, "K3 giao 1");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K4] 2K mã độc lập vẫn phải đủ số (Hùng 02/12 15:26)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "2K", 50) && await W(db, "3K1", 5) && await W(db, "3K2", 95) && await W(db, "3K3", 100), "2K 50 · 3K1 5 · 3K2 95 · 3K3 100");
            var a = await Check(db, "K4");
            Ok(a.G("KCS").DaLam == 50 && KL(a, "2K").IsLast, "Đã làm 50 = 2K", $"{a.G("KCS").DaLam}");
            Ok(HandoverLedgerService.WtsCap(a, "KCS", "2K").Max == 50, "2K còn ghi được 50");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K5] NG: NG ở 3K1 / 3K2 là NG của cặp; NG ở 3K3 làm cặp bớt hàng cần kiểm");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "2K", 100) && await W(db, "3K1", 8, 2), "2K 100 · 3K1 OK 8 NG 2");
            var a = await Check(db, "K5 3K1 NG 2");
            Ok(HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max == 90 && HandoverLedgerService.WtsCap(a, "KCS", "3K3").Max == 98,
               "Cặp còn 90 (100 − 8 − 2) · 3K3 còn 98 (2 chiếc NG đã rời)", $"3K2 {HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max} 3K3 {HandoverLedgerService.WtsCap(a, "KCS", "3K3").Max}");
            Ok(await W(db, "3K2", 90) && await W(db, "3K3", 98), "3K2 90 · 3K3 98");
            var b = await Check(db, "K5 đủ");
            Ok(b.G("KCS").DaLam == 98 && b.G("KCS").NgCuoi == 2 && b.G("KCS").ChuaLam == 0, "Đã làm 98 · NG 2 · Chưa làm 0", $"{b.G("KCS").DaLam}/{b.G("KCS").NgCuoi}/{b.G("KCS").ChuaLam}");

            var db2 = SeedK3K(100, K3kDu); var svc2 = new HandoverService(db2); WtsSvcHelp.Reset();
            await ToKcs(db2, svc2, 100);
            Ok(await W(db2, "2K", 100) && await W(db2, "3K3", 95, 5), "2K 100 · 3K3 OK 95 NG 5 (làm 3K3 trước)");
            var c = await Check(db2, "K5b 3K3 NG 5");
            Ok(HandoverLedgerService.WtsCap(c, "KCS", "3K1").Max == 95, "Cặp còn ghi được 95 (5 chiếc NG ở 3K3 đã rời)", $"{HandoverLedgerService.WtsCap(c, "KCS", "3K1").Max}");
            Ok(await W(db2, "3K1", 3) && await W(db2, "3K2", 92) && !await W(db2, "3K2", 1), "3K1 3 · 3K2 92 được, thêm 3K2 1 bị chặn");
            var d = await Check(db2, "K5b đủ");
            Ok(d.G("KCS").DaLam == 95 && d.G("KCS").ChuaLam == 0, "Đã làm 95", $"{d.G("KCS").DaLam}");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K6] Quy trình chỉ có 3K1 (không có 3K2) → 3K1 là mã thường như cũ");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, new[] { "2K", "3K1", "3K3" }); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "2K", 100) && await W(db, "3K1", 10) && await W(db, "3K3", 100), "2K 100 · 3K1 10 · 3K3 100");
            var a = await Check(db, "K6");
            Ok(a.G("KCS").DaLam == 10 && KL(a, "3K1").ChiaUnit == null && HandoverLedgerService.WtsCap(a, "KCS", "3K1").Max == 90,
               "Không cặp: Đã làm 10 (3K1 phải đủ 100 như mọi mã), 3K1 còn 90", $"{a.G("KCS").DaLam}");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K7] Xoá dòng WTS 3K1 khi KCS đã giao hết → K5 chặn (hàng đã dùng)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(20, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 20);
            var w1 = await WtsSvcHelp.SaveAsync(db, 1, "KCS", null, "3K1", 4, 0, Kcs);
            Ok(w1.Ok && await W(db, "2K", 20) && await W(db, "3K2", 16) && await W(db, "3K3", 20), "2K 20 · 3K1 4 · 3K2 16 · 3K3 20");
            var g = await svc.IssueByCellAsync(1, "KCS", "PKG", 20, Kcs, "MOI", false, "MOI");
            Ok(g.Ok, "KCS giao 20", g.Error);
            var v = await WtsSvcHelp.VoidAsync(db, w1.LogId!.Value, 1, Kcs);
            Ok(!v.Ok, "Xoá dòng 3K1 4 bị chặn (K5: 20 chiếc đã giao)", v.Err);
            await Check(db, "K7 sau chặn xoá");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K8] Workflow OFF: cặp vẫn tính chung, nhập vượt chỉ cảnh báo (N7)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(10, K3kDu, workflow: false); var svc = new HandoverService(db);
            await ToKcs(db, svc, 10);
            Ok(await W(db, "3K1", 6) && await W(db, "3K2", 6), "OFF: 3K1 6 · 3K2 6 lưu được (không chặn)");
            var a = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            Ok(a.G("KCS").Warnings.Any(x => x.Contains("3K1 + 3K2 (chia số lượng)") && x.Contains("12")) && a.G("KCS").Warnings.Count(x => x.Contains("3K1")) == 1,
               "Sổ cảnh báo 1 câu cho cặp: 3K1 + 3K2 OK + NG 12 nhiều hơn số nhận vào", string.Join(" | ", a.G("KCS").Warnings));
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K9] 1 lần lưu có cả 3K1 và 3K2 → trần cộng chung (rà độc lập T1)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            async Task<(bool Ok, string? Err)> Hai(decimal a, decimal b)
            {
                var grp = WtsSvcHelp.Build(1, "KCS", null, "3K1", a, 0, Kcs, null, null, null);
                var g2 = WtsSvcHelp.Build(1, "KCS", null, "3K2", b, 0, Kcs, null, null, null);
                grp.Rows.Add(g2.Rows[0]);
                var res = await new WtsSaveService(db, new HandoverLedgerService(db)).SaveGroupAsync(grp);
                db.Fixup();
                return (res.Ok, res.Ok ? null : res.ErrorMsg);
            }
            var r1 = await Hai(60, 60);
            Ok(!r1.Ok && (r1.Err ?? "").Contains("3K1 + 3K2 (chia số lượng)") && (r1.Err ?? "").Contains("nhập 120") && (r1.Err ?? "").Contains("vượt Chưa làm 100")
               && !(r1.Err ?? "").Contains("K5"),
               "3K1 60 + 3K2 60 cùng lần lưu: chặn ở bước trần với lời \"mã 3K1 + 3K2 (chia số lượng): nhập 120 vượt Chưa làm 100\" (không đổ cho K5)", r1.Err);
            Ok(!db.WtsProductionLogs.List.Any(w => w.ProcessGroup == "KCS"), "Không dòng nào được ghi");
            var r2 = await Hai(40, 60);
            Ok(r2.Ok, "3K1 40 + 3K2 60 cùng lần lưu: được", r2.Err);
            var a = await Check(db, "K9 cùng lần lưu");
            Ok(HandoverLedgerService.WtsCap(a, "KCS", "3K1").Max == 0, "Cặp hết chỗ (0)");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K10] Sửa dòng WTS đổi mã 3K1 → 3K2 (cặp đã đủ): lưu được, Đã làm không đổi");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(20, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 20);
            var w1 = await WtsSvcHelp.SaveAsync(db, 1, "KCS", null, "3K1", 5, 0, Kcs);
            Ok(w1.Ok && await W(db, "2K", 20) && await W(db, "3K2", 15) && await W(db, "3K3", 20), "2K 20 · 3K1 5 · 3K2 15 · 3K3 20");
            var e = await WtsSvcHelp.SaveAsync(db, 1, "KCS", null, "3K2", 5, 0, Kcs, editLogId: w1.LogId);
            var a = await Check(db, "K10 sửa 3K1 → 3K2");
            Ok(e.Ok && a.G("KCS").DaLam == 20 && KL(a, "3K1").Ok == 0 && KL(a, "3K2").Ok == 20, "Sửa được; 3K1 0 · 3K2 20 · Đã làm 20", $"{e.Err} đã {a.G("KCS").DaLam}");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K11] Mã chữ thường / khoảng trắng + mã dự phòng của 3K1 vẫn là cặp; 3K1 2 dòng chính → không cặp");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, new[] { "2K", "3k1 ", "3K2", "3K3" });
            db.KhPlanRouteSnapshotInspection.List.Add(new KhPlanRouteSnapshotInspection { SnapshotId = 9, KhPlanDetailId = 1, StepOrder = 9, NC = "3K1D", IsBackup = true, ParentNC = "3k1 " });
            db.Fixup();
            var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "2K", 100) && await W(db, "3K1D", 30) && await W(db, "3K3", 100), "2K 100 · 3K1D (dự phòng của 3K1) 30 · 3K3 100");
            var a = await Check(db, "K11 chữ thường + dự phòng");
            Ok(a.G("KCS").DaLam == 30 && HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max == 70, "Cặp: OK 30 (từ mã dự phòng) → Đã làm 30, 3K2 còn 70",
               $"{a.G("KCS").DaLam} / {HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max}");

            WtsSvcHelp.Reset();
            var db2 = SeedK3K(100, new[] { "2K", "3K1", "3K1", "3K2", "3K3" }); var svc2 = new HandoverService(db2);
            await ToKcs(db2, svc2, 100);
            var b = await Check(db2, "K11b 3K1 2 dòng");
            Ok(b.G("KCS").Steps.All(x => x.ChiaUnit == null), "3K1 có 2 dòng chính: không lập cặp (giữ cách cũ)");
        }

        // ─────────────────────────────────────────────────────────────────
        Console.WriteLine("[K12] Trần cặp khi có NG: NG trong cặp không trừ 2 lần; NG mã khác chỉ trừ phần vượt OK cặp (đột biến M3 / M5 / M8)");
        {
            WtsSvcHelp.Reset();
            var db = SeedK3K(100, K3kDu); var svc = new HandoverService(db);
            await ToKcs(db, svc, 100);
            Ok(await W(db, "3K1", 0, 2), "3K1 OK 0 NG 2");
            var a = await Check(db, "K12 3K1 NG 2");
            Ok(HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max == 98 && HandoverLedgerService.WtsCap(a, "KCS", "3K1").Max == 98,
               "Cặp còn 98 (NG 2 trong cặp chỉ trừ 1 lần)", $"{HandoverLedgerService.WtsCap(a, "KCS", "3K2").Max}");
            Ok(await W(db, "3K1", 10) && await W(db, "3K3", 0, 5), "3K1 OK 10 · 3K3 NG 5");
            var b = await Check(db, "K12 3K3 NG 5");
            // cặp: vào 100 − (10 + 2) − max(0, 5 − 10) = 88 (5 chiếc NG ở 3K3 có thể là chiếc đã làm 3K1), không vượt Chưa làm nhóm (100 − 0 − 7 = 93)
            Ok(HandoverLedgerService.WtsCap(b, "KCS", "3K2").Max == 88 && HandoverLedgerService.WtsCap(b, "KCS", "3K1").Max == 88,
               "Cặp còn 88 = 100 − 12 − max(0, 5 − 10)", $"{HandoverLedgerService.WtsCap(b, "KCS", "3K2").Max}");
        }
        }
        finally { WtsSaveService.SinhVuWts = sinhVu; }
        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: SAI {fails}");
        return fails == 0 ? 0 : 1;
    }
}
