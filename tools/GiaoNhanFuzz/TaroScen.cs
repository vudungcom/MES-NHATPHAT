// [TARO-NC-MA][TARO-3T-GOP 2026-11-06] Kịch bản `taro`: Taro dùng CHUNG mã CV ở nhiều NC (khách chốt B 02/11 09:14) + mã gộp 3T thay bộ 3T1–3T3
//   (khai trong WTS tiêu chuẩn, chụp vào PO — HÙNG 02/11 10:34, 05/11 15:37). Gọi HÀM THẬT: Part Master (PartTaroService), tạo KH + snapshot
//   (KhPlanService), Kho → Gia công → HTSP (HandoverService), WTS (WtsSaveService), WTS tiêu chuẩn (StandardWtsTaskService).
//   Đáp án số tính tay theo luật (không đọc lại công thức sổ). Nguồn: KHÁCH 02/11 09:14; HÙNG 06/11 21:45 (SQL 07 đã chạy, câu B2 / B3 làm theo đề xuất).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;
using QuetSo;

public static class TaroScen
{
    static int fails = 0;
    static void Ok(bool cond, string name, string? info = null)
    {
        Console.WriteLine((cond ? "  ĐẠT  " : "  SAI  ") + name + (info != null ? "\n         → " + info.Replace("\n", "\n           ") : ""));
        if (!cond) fails++;
    }
    const int U = ChuoiHelp.Admin;

    /// <summary>Khai báo gộp 3T ← 3T1 / 3T2 / 3T3 (như đã khai ở trang WTS tiêu chuẩn).</summary>
    static void SeedGop(AppDbContext db)
    {
        int id = db.StandardWtsTaskGops.List.Count;
        foreach (var p in new[] { "3T1", "3T2", "3T3" })
            db.StandardWtsTaskGops.List.Add(new StandardWtsTaskGop { Id = ++id, GopTaskCode = "3T", PartTaskCode = p, IsActive = true, CreatedAt = DateTime.Now });
        db.Fixup();
    }

    /// <summary>Part 1 NC Gia công + Taro 2 NC (3 và 5) dùng chung mã 2T / 3T1 / 3T2 / 3T3 / 3T (+ 1T chuẩn bị ở NC 3), KCS K1. T.Chuẩn NC 3 ≠ NC 5.</summary>
    static async Task<int> BuildPart(AppDbContext db, string partNo, bool nc5 = true)
    {
        var pid = await ChuoiHelp.BuildPartAsync(db, partNo, new ChuoiHelp.Shape { Gc = 1, DongDang = false, DuPhong = false, Taro = 0, Bavia = 0, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
        var t = new PartTaroService(db);
        await t.AddAsync(pid, new PartTaroStep { NC = "3", WtsTaskCode = "1T", StepName = "Chuẩn bị dao + máy", StandardTime = 2 }, U, "taro");
        foreach (var (c, s3, s5) in new[] { ("2T", 1m, 0.5m), ("3T1", 1m, 0.5m), ("3T2", 0.5m, 0.4m), ("3T3", 1m, 0.6m), ("3T", 2.5m, 1.5m) })
        {
            await t.AddAsync(pid, new PartTaroStep { NC = "3", WtsTaskCode = c, StepName = "Taro " + c, StandardTime = s3 }, U, "taro");
            if (nc5) await t.AddAsync(pid, new PartTaroStep { NC = "5", WtsTaskCode = c, StepName = "Taro " + c, StandardTime = s5 }, U, "taro");
        }
        return pid;
    }

    /// <summary>Kho nhận q phôi → Gia công NC01 → WTS NC01 OK q → giao HTSP q, HTSP nhận q.</summary>
    static async Task Feed(AppDbContext db, int det, decimal q)
    {
        var kho = new KhoVatLieuService(db, new UserService(null)); var svc = new HandoverService(db);
        var r0 = await kho.SaveKhoInputAsync(det, DateTime.Now, (int)q, "OVL", "A1", null, null, null, "nhan phoi", U);
        var i1 = await svc.IssueByCellAsync(det, "KHO", "GC", q, U, "MOI", false, "MOI", null, "NC01");
        var r1 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, q, 0, null, U);
        var w = await WtsSvcHelp.SaveAsync(db, det, "GC", "NC01", null, q, 0, U);
        var i2 = await svc.IssueByCellAsync(det, "GC", "HTSP", q, U, "MOI", false, "MOI");
        var r2 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, q, 0, null, U);
        if (!(r0.Success && i1.Ok && r1.Ok && w.Ok && i2.Ok && r2.Ok)) throw new Exception($"Feed hỏng: {r0.Error} {i1.Error} {r1.Error} {w.Err} {i2.Error} {r2.Error}");
    }

    static Task<(bool Ok, string? Err, long? LogId)> Taro(AppDbContext db, int det, string code, string? nc, decimal ok, decimal ng = 0, long? edit = null)
        => WtsSvcHelp.SaveAsync(db, det, "TARO", null, code, ok, ng, U, ng > 0 ? 1 : null, null, edit, stepNc: nc);

    static LedgerStepLine? L(LedgerRow r, string key) => r.G("HTSP").Steps.FirstOrDefault(s => s.Pg == "TARO" && s.Code == key);

    public static async Task<int> Run()
    {
        Console.WriteLine("[T1] Part Master: Taro cùng mã CV ở NC khác được; cùng mã CÙNG NC bị chặn (máy chủ, dưới khoá)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA1");
            var rows = db.PartTaroSteps.List.Where(s => s.PartId == pid && s.IsActive).ToList();
            Ok(rows.Count == 11 && rows.Count(s => s.WtsTaskCode == "3T1") == 2, "Thêm 3T1 ở NC 3 và NC 5 (+ 2T, 3T2, 3T3, 3T) — được (trước: trang chặn trùng mã CV Taro)", string.Join(",", rows.Select(s => s.NC + ":" + s.WtsTaskCode)));
            string? err = null; try { await new PartTaroService(db).AddAsync(pid, new PartTaroStep { NC = " 5", WtsTaskCode = "3t1 ", StepName = "x" }, U, "taro"); } catch (Exception ex) { err = ex.Message; }
            Ok(err != null && err.Contains("3t1") && err.Contains("NC 5") && db.PartTaroSteps.List.Count(s => s.PartId == pid && s.IsActive) == 11, "Thêm 3T1 lần 2 ở NC 5 (khác hoa thường / khoảng trắng) → chặn", err);
            var r2t5 = rows.Single(s => s.NC == "5" && s.WtsTaskCode == "2T");
            err = null; try { await new PartTaroService(db).UpdateAsync(r2t5.StepId, new PartTaroStep { NC = "5", WtsTaskCode = "3T", StepName = "x", StandardTime = 1 }, U, "taro"); } catch (Exception ex) { err = ex.Message; }
            Ok(err != null && err.Contains("3T") && db.PartTaroSteps.List.Single(s => s.StepId == r2t5.StepId).WtsTaskCode == "2T", "Sửa 2T ở NC 5 thành 3T (đã có 3T ở NC 5) → chặn, dòng giữ nguyên", err);
            err = null; try { await new PartTaroService(db).UpdateAsync(r2t5.StepId, new PartTaroStep { NC = "5", WtsTaskCode = "2T", StepName = "Taro 2T mới", StandardTime = 0.7m }, U, "taro"); } catch (Exception ex) { err = ex.Message; }
            Ok(err == null && db.PartTaroSteps.List.Single(s => s.StepId == r2t5.StepId).StandardTime == 0.7m, "Sửa ô khác (tên, T.Chuẩn) của dòng mã dùng chung → được", err);
            Ok(Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Contains("MES_PM_STEPS_" + pid), "Thêm / sửa Taro chạy dưới khoá MES_PM_STEPS_<Part> (như các nhóm khác)");
        }

        Console.WriteLine("[T2] Tạo KH: snapshot chụp khai báo gộp (3T ← 3T1, 3T2, 3T3); sổ đếm Taro theo cặp (mã, NC)");
        int det; AppDbContext dbm;
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); SeedGop(db);
            var pid = await BuildPart(db, "P-TA2");
            var ids = await ChuoiHelp.CreateKhAsync(db, pid, "P-TA2", new decimal[] { 10 }, "PO-TA");
            det = ids[0]; dbm = db;
            var gops = db.KhPlanRouteSnapshotWtsGops.List.Where(g => g.KhPlanDetailId == det).Select(g => g.GopCode + ">" + g.PartCode).OrderBy(x => x).ToList();
            Ok(gops.SequenceEqual(new[] { "3T>3T1", "3T>3T2", "3T>3T3" }), "Snapshot PO có 3 dòng khai báo gộp", string.Join(",", gops));
            await Feed(db, det, 10);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            var keys = row.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => s.Code).ToList();
            Ok(keys.Contains("2T (NC 3)") && keys.Contains("2T (NC 5)") && keys.Contains("3T1 (NC 5)") && keys.Contains("3T (NC 3)") && !keys.Contains("2T"),
               "Sổ HTSP: mỗi mã dùng chung thành 2 dòng (mã, NC 3) / (mã, NC 5)", string.Join(", ", keys));
            Ok(row.G("HTSP").Steps.Any(s => s.IsPrep && s.Code == "1T") && !row.TaroNcs.ContainsKey("1T"), "Mã chuẩn bị 1T giữ nguyên (không theo NC, không tính số)");
            var g3 = L(row, "3T (NC 3)"); var p31 = L(row, "3T1 (NC 3)");
            Ok(g3 != null && g3.IsGop && g3.GopUnit == "3T (NC 3)" && p31 != null && !p31.IsGop && p31.GopUnit == "3T (NC 3)" && L(row, "3T (NC 5)")!.GopUnit == "3T (NC 5)",
               "Bộ gộp theo từng NC: 3T (NC 3) là mã gộp của 3T1/3T2/3T3 (NC 3); NC 5 bộ riêng");
            Ok(row.G("HTSP").ChuaLam == 10 && L(row, "2T (NC 3)")!.Waiting == 10 && L(row, "3T (NC 5)")!.Waiting == 10 && L(row, "3T2 (NC 5)")!.Waiting == 10,
               "HTSP nhận 10: Chưa làm 10, mỗi dòng (mã, NC) chờ 10");
        }

        Console.WriteLine("[T3] WTS mã dùng chung: bắt buộc chọn đúng NC (máy chủ đọc sổ dưới khoá PO), lưu StepNC");
        {
            var db = dbm;
            int n0 = db.WtsProductionLogs.List.Count;
            var a = await Taro(db, det, "2T", null, 1);
            Ok(!a.Ok && a.Err!.Contains("NC 3") && a.Err.Contains("NC 5") && a.Err.Contains("chọn NC") && db.WtsProductionLogs.List.Count == n0, "Không chọn NC → chặn, báo mã dùng ở NC 3, NC 5", a.Err);
            a = await Taro(db, det, "2T", "7", 1);
            Ok(!a.Ok && a.Err!.Contains("NC 7") && db.WtsProductionLogs.List.Count == n0, "NC 7 (không có mã 2T) → chặn", a.Err);
            a = await Taro(db, det, "2T", " 3 ", 10);
            var w = db.WtsProductionLogs.List.LastOrDefault();
            Ok(a.Ok && w != null && w.WtsCode == "2T" && w.StepNC == "3" && w.ProcessGroup == "TARO", "NC ' 3 ' → lưu, StepNC chuẩn hoá '3'", a.Err);
            var b = await WtsSvcHelp.SaveAsync(db, det, "TARO", null, "1T", 0, 0, U, stepNc: "5");
            var w1 = db.WtsProductionLogs.List.Last();
            Ok(b.Ok && w1.WtsCode == "1T" && w1.StepNC == null, "Mã 1 NC (1T chuẩn bị) gửi NC lạ → máy chủ bỏ NC (StepNC NULL như dòng cũ)", b.Err);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            Ok(L(row, "2T (NC 3)")!.Ok == 10 && L(row, "2T (NC 5)")!.Ok == 0 && L(row, "2T (NC 5)")!.Waiting == 10,
               "Sổ: 2T NC 3 OK 10, 2T NC 5 vẫn chờ 10 (trước: dòng WTS 2T cộng vào cả 2 dòng)");
        }

        Console.WriteLine("[T4] 3T gộp: mỗi chiếc làm 3T HOẶC đủ 3T1 + 3T2 + 3T3 — OK bộ = OK 3T + min(3T1..3T3), trần từng mã");
        {
            var db = dbm; var led = new HandoverLedgerService(db);
            await Taro(db, det, "2T", "5", 10);
            var s1 = await Taro(db, det, "3T", "3", 4);
            var s2 = await Taro(db, det, "3T1", "3", 6);
            var s3 = await Taro(db, det, "3T2", "3", 6);
            var s4 = await Taro(db, det, "3T3", "3", 5);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(s1.Ok && s2.Ok && s3.Ok && s4.Ok, "Ghi 3T NC3 = 4, 3T1 = 6, 3T2 = 6, 3T3 = 5", $"{s1.Err} {s2.Err} {s3.Err} {s4.Err}");
            // tay: vào 10 · 3T còn = 10 − 4 − max(6,6,5) = 0 · 3T1 = 10 − 4 − 6 = 0 · 3T3 = 10 − 4 − 5 = 1 · bộ NC3 OK = 4 + 5 = 9 · bộ NC5 OK 0 → HTSP OK 0
            Ok(L(row, "3T (NC 3)")!.Waiting == 0 && L(row, "3T1 (NC 3)")!.Waiting == 0 && L(row, "3T2 (NC 3)")!.Waiting == 0 && L(row, "3T3 (NC 3)")!.Waiting == 1,
               "Chờ: 3T 0 (10 − 4 − max 6) · 3T1 0 · 3T2 0 · 3T3 1", string.Join(" · ", row.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => $"{s.Code}={s.Waiting}")));
            Ok(row.G("HTSP").ChuaLam == 10, "HTSP Đã làm = OK nhỏ nhất = bộ NC 5 (0) → Chưa làm 10", $"ChuaLam {row.G("HTSP").ChuaLam}");
            var x = await Taro(db, det, "3T", "3", 1);
            Ok(!x.Ok && x.Err!.Contains("3T (NC 3)") && x.Err.Contains("vượt"), "Ghi thêm 3T NC 3 (chờ 0) → chặn: chiếc còn lại đã bắt đầu 3T1/3T2", x.Err);
            x = await Taro(db, det, "3T1", "3", 1);
            Ok(!x.Ok, "Ghi thêm 3T1 NC 3 (chờ 0) → chặn", x.Err);
            x = await Taro(db, det, "3T", "5", 10);
            row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(x.Ok && row.G("HTSP").ChuaLam == 1 && row.G("HTSP").ConGiao == 9, "3T NC 5 = 10 → bộ NC 5 OK 10; HTSP OK = min(2T 10, 2T 10, bộ NC3 9, bộ NC5 10) = 9 → Chưa làm 1, Đã làm chưa giao 9",
               $"{x.Err} · ChuaLam {row.G("HTSP").ChuaLam} · ConGiao {row.G("HTSP").ConGiao}");
            Ok(L(row, "3T1 (NC 5)")!.Waiting == 0 && L(row, "3T (NC 5)")!.Waiting == 0, "NC 5 làm hết bằng 3T → 3T1 / 3T2 / 3T3 NC 5 chờ 0 (không làm thêm được)");
            x = await Taro(db, det, "3T3", "3", 1);
            row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(x.Ok && row.G("HTSP").ChuaLam == 0 && row.G("HTSP").ConGiao == 10 && row.Balanced && !HandoverLedgerService.NegativeCells(row).Any(),
               "3T3 NC 3 thêm 1 → bộ NC3 = 4 + 6 = 10 → HTSP làm xong 10, cân, không ô âm", x.Err);
            var okTerm = row.G("HTSP").Steps.Count(s => s.IsLast);
            Ok(okTerm >= 1, "Đánh dấu mã đang quyết định Đã làm", okTerm.ToString());
        }

        Console.WriteLine("[T5] K5: giao 10 sang KCS rồi xoá dòng 3T NC 5 → chặn (bộ NC 5 về 0 → HTSP Đã làm chưa giao âm)");
        {
            var db = dbm; var svc = new HandoverService(db);
            var i = await svc.IssueByCellAsync(det, "HTSP", "KCS", 10, U, "MOI", false, "MOI");
            var w5 = db.WtsProductionLogs.List.Last(w => w.WtsCode == "3T" && w.StepNC == "5" && !w.IsVoided);
            var v = await WtsSvcHelp.VoidAsync(db, w5.WtsLogId, det, U);
            Ok(i.Ok && !v.Ok && !db.WtsProductionLogs.List.Single(w => w.WtsLogId == w5.WtsLogId).IsVoided, "Xoá dòng 3T NC 5 → chặn K5, dòng còn nguyên", $"{i.Error} · {v.Err}");
            var e = await Taro(db, det, "3T", "3", 10, edit: w5.WtsLogId);
            Ok(!e.Ok && !db.WtsProductionLogs.List.Single(w => w.WtsLogId == w5.WtsLogId).IsVoided, "Sửa dòng 3T NC 5 sang NC 3 → chặn (NC 3 hết chờ + K5), dòng cũ còn nguyên", e.Err);
        }

        Console.WriteLine("[T6] NG ở mã dùng chung chỉ tính 1 lần (trước: NG trừ ở cả 2 dòng cùng mã)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); SeedGop(db);
            var pid = await BuildPart(db, "P-TA6");
            var d6 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA6", new decimal[] { 10 }, "PO-T6"))[0];
            await Feed(db, d6, 10);
            var s = await Taro(db, d6, "2T", "3", 3, ng: 1);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(d6))!;
            // tay: vào 10 · 2T NC3: OK 3 NG 1 → chờ 6 · 2T NC5: chiếc NG đã rời (1) mà 2T NC5 chưa làm → chờ 10 − 1 = 9 · NG cuối HTSP 1
            Ok(s.Ok && row.G("HTSP").NgCuoi == 1 && L(row, "2T (NC 3)")!.Waiting == 6 && L(row, "2T (NC 5)")!.Waiting == 9 && L(row, "2T (NC 5)")!.Ng == 0,
               "NG 1 ở 2T NC 3: NG cuối HTSP 1; 2T NC 3 chờ 6; 2T NC 5 chờ 9 (NG 0)", $"{s.Err} · NgCuoi {row.G("HTSP").NgCuoi} · {L(row, "2T (NC 3)")!.Waiting} / {L(row, "2T (NC 5)")!.Waiting} NG5 {L(row, "2T (NC 5)")!.Ng}");
            var s2 = await Taro(db, d6, "3T1", "5", 2, ng: 1);
            row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(d6))!;
            // bộ NC5: 3T1 OK 2 NG 1 · NG khác bộ = 1 (2T NC3) → 3T NC5 chờ = 10 − 0 − max(3) − max(0, 1 − (0 + 2)) = 7 · 3T1 NC5 = 10 − 0 − 3 − 0 = 7
            //   3T2 NC5 = min(10 − 0 − 0 − max(0, 1 − 0) = 9, Chưa làm HTSP = 10 − OK nhỏ nhất 0 − NG 2 = 8) = 8 (chỉ còn 8 chiếc tốt) · 2T NC5 = 10 − 0 − 2 = 8
            Ok(s2.Ok && L(row, "3T (NC 5)")!.Waiting == 7 && L(row, "3T2 (NC 5)")!.Waiting == 8 && L(row, "3T1 (NC 5)")!.Waiting == 7 && L(row, "2T (NC 5)")!.Waiting == 8
               && row.G("HTSP").NgCuoi == 2 && row.G("HTSP").ChuaLam == 8 && row.Balanced,
               "NG 1 ở 3T1 NC 5 (thuộc bộ gộp): 3T NC5 chờ 7, 3T1 NC5 chờ 7, 3T2 NC5 chờ 8 (≤ Chưa làm 8), 2T NC5 chờ 8, NG cuối 2, cân",
               $"{s2.Err} · " + string.Join(" · ", row.G("HTSP").Steps.Where(x => !x.IsPrep).Select(x => $"{x.Code}={x.Waiting}")));
        }

        Console.WriteLine("[T7] T.Chuẩn: máy chủ lấy đúng dòng (mã, NC) — trang gửi dòng NC 3 khi làm NC 5 vẫn ghi chuẩn NC 5");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA7");
            var d7 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA7", new decimal[] { 10 }, "PO-T7"))[0];
            await Feed(db, d7, 10);
            var nc3 = db.KhPlanRouteSnapshotTaro.List.Single(s => s.KhPlanDetailId == d7 && s.NC == "3" && s.WtsTaskCode == "3T1");
            var nc5 = db.KhPlanRouteSnapshotTaro.List.Single(s => s.KhPlanDetailId == d7 && s.NC == "5" && s.WtsTaskCode == "3T1");
            var grp = WtsSvcHelp.Build(d7, "TARO", null, "3T1", 2, 0, U, null, null, null, stepNc: "5");
            grp.Rows[0].StdTimePerPc = nc3.StandardTime; grp.Rows[0].StdSrcTable = StdTrack.Table.Taro; grp.Rows[0].StdSrcRowId = nc3.SnapshotId;
            var res = await new WtsSaveService(db, new HandoverLedgerService(db)).SaveGroupAsync(grp); db.Fixup();
            var std = db.WtsProductionLogStds.List.LastOrDefault(x => x.WtsLogId == grp.Rows[0].WtsLogId);
            Ok(res.Ok && std != null && std.StdValue == nc5.StandardTime && std.SnapshotRowId == nc5.SnapshotId,
               $"Chuẩn ghi = 3T1 NC 5 ({nc5.StandardTime}), dòng snapshot NC 5 (trước: luôn dòng đầu NC 3 = {nc3.StandardTime})", $"{res.ErrorMsg} · {std?.StdValue} #{std?.SnapshotRowId}");
        }

        Console.WriteLine("[T8] PO tạo TRƯỚC khi khai gộp: 3T là mã thường (giữ như cũ — câu B2 Hùng 06/11 21:45); PO chưa chạy làm mới quy trình thì lấy khai báo mới");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA8");
            var ids = await ChuoiHelp.CreateKhAsync(db, pid, "P-TA8", new decimal[] { 10, 10 }, "PO-T8");
            SeedGop(db);   // khai gộp SAU khi tạo PO
            Ok(!db.KhPlanRouteSnapshotWtsGops.List.Any(), "PO tạo trước: không có khai báo gộp trong snapshot");
            await Feed(db, ids[0], 10);
            await Taro(db, ids[0], "3T", "3", 10);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(ids[0]))!;
            Ok(L(row, "3T (NC 3)")!.GopUnit == null && L(row, "3T1 (NC 3)")!.Waiting == 10, "PO đã chạy: 3T tính như mã thường (3T1 NC 3 vẫn chờ 10)");
            var kh = new KhPlanService(db);
            await kh.RefreshRouteSnapshotAsync(ids[1], pid, U, "lay khai bao gop");
            var g2 = db.KhPlanRouteSnapshotWtsGops.List.Count(g => g.KhPlanDetailId == ids[1]);
            Ok(g2 == 3 && !db.KhPlanRouteSnapshotWtsGops.List.Any(g => g.KhPlanDetailId == ids[0]), "PO chưa chạy: làm mới quy trình → có 3 dòng gộp; PO đã chạy không đổi", g2.ToString());
            var rDel = await kh.DeleteDetailAsync(ids[1], U, "xoa thu PO trang");
            Ok(rDel.Success && !db.KhPlanRouteSnapshotWtsGops.List.Any(g => g.KhPlanDetailId == ids[1]), "Xoá PO trắng: xoá luôn khai báo gộp của PO (khoá ngoại NO ACTION)", rDel.Error);
        }

        Console.WriteLine("[T9] Dòng WTS cũ mã dùng chung KHÔNG có NC (dữ liệu trước gói): tính vào NC đầu + cảnh báo (câu B3 Hùng 06/11 21:45)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA9");
            var d9 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA9", new decimal[] { 10 }, "PO-T9"))[0];
            await Feed(db, d9, 10);
            db.WtsProductionLogs.List.Add(new WtsProductionLog { WtsLogId = 900, KhPlanDetailId = d9, ProcessGroup = "TARO", WtsCode = "2T", HtspSubGroup = "Taro", QtyDone = 4, QtyOk = 4, QtyNg = 0, WorkerId = U, StartTime = DateTime.Now.AddMinutes(-2), EndTime = DateTime.Now, CreatedAt = DateTime.Now });
            db.Fixup();
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(d9))!;
            Ok(L(row, "2T (NC 3)")!.Ok == 4 && L(row, "2T (NC 5)")!.Ok == 0 && row.Warnings.Any(w => w.Contains("#900") && w.Contains("TARO-NC-MA")),
               "Dòng #900 2T không NC → tính vào NC 3 (NC đầu), NC 5 không cộng; sổ có cảnh báo đỏ", string.Join(" | ", row.Warnings));
            var q = await QuetCore.ScanAsync(db, new HandoverLedgerService(db));
            Ok(q.Findings.Any(f => f.Kind == QuetCore.CanhBao && f.Detail.Contains("#900")), "QuetSo báo dòng này (CANH_BAO_SO)");
            Ok(!q.Findings.Any(f => f.Kind == QuetCore.MaTrung && f.Po == "PO-T9"), "QuetSo: mã dùng chung ở NC khác không còn báo MA_TRUNG");
        }

        Console.WriteLine("[T10] WTS tiêu chuẩn: khai mã gộp (máy chủ kiểm luật, PIN, lịch sử, bỏ khai = IsActive 0)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            db.Users.List.Single(u => u.UserId == U).PIN = "1111";
            var wts = new StandardWtsTaskService(db, new AuthService(db));
            foreach (var c in new[] { "3T", "3T1", "3T2", "3T3", "1T", "4T" })
                await wts.CreateAsync(new StandardWtsTask { CategoryCode = "TARO", CategoryName = "Taro", TaskCode = c, TaskName = "Taro " + c }, U, "1111");
            await wts.CreateAsync(new StandardWtsTask { CategoryCode = "BAVIA", CategoryName = "Bavia", TaskCode = "2V", TaskName = "Bavia 2V" }, U, "1111");
            StandardWtsTask T(string c) => db.StandardWtsTasks.List.Single(x => x.TaskCode == c);
            StandardWtsTask Cp(StandardWtsTask t) => new() { TaskId = t.TaskId, CategoryCode = t.CategoryCode, CategoryName = t.CategoryName, TaskCode = t.TaskCode, TaskName = t.TaskName, DefaultUnit = t.DefaultUnit, StandardTimeSec = t.StandardTimeSec, DisplayOrder = t.DisplayOrder, GhiChu = t.GhiChu, IsProductiveTask = t.IsProductiveTask };
            var r = await wts.UpdateAsync(Cp(T("3T")), "khai gop", U, "1111", new List<string> { "3T1", "3T2", "3t3 " });
            var act = db.StandardWtsTaskGops.List.Where(g => g.IsActive).Select(g => g.GopTaskCode + ">" + g.PartTaskCode).OrderBy(x => x).ToList();
            Ok(r.Success && act.SequenceEqual(new[] { "3T>3T1", "3T>3T2", "3T>3T3" }) && db.StandardWtsTaskChangeLogs.List.Any(l => l.FieldName == "Mã gộp (làm thay)" && l.NewValue == "3T1 + 3T2 + 3T3"),
               "Khai 3T ← 3T1, 3T2, 3t3 → 3 dòng (mã chuẩn hoá theo danh mục) + lịch sử", $"{r.Error} · {string.Join(",", act)}");
            r = await wts.UpdateAsync(Cp(T("3T")), "x", U, "0000", new List<string> { "3T1" });
            Ok(!r.Success && db.StandardWtsTaskGops.List.Count(g => g.IsActive) == 3, "Sai PIN → không đổi", r.Error);
            r = await wts.UpdateAsync(Cp(T("4T")), "x", U, "1111", new List<string> { "3T" });
            Ok(!r.Success && r.Error!.Contains("lồng"), "4T gộp mã 3T (đang là mã gộp) → chặn lồng", r.Error);
            r = await wts.UpdateAsync(Cp(T("3T1")), "x", U, "1111", new List<string> { "4T" });
            Ok(!r.Success && r.Error!.Contains("lồng"), "3T1 (đang là thành phần) khai làm mã gộp → chặn lồng", r.Error);
            r = await wts.UpdateAsync(Cp(T("4T")), "x", U, "1111", new List<string> { "3T2" });
            Ok(!r.Success && r.Error!.Contains("3T"), "4T gộp 3T2 (đã thuộc 3T) → chặn (1 thành phần 1 mã gộp)", r.Error);
            r = await wts.UpdateAsync(Cp(T("4T")), "x", U, "1111", new List<string> { "2V" });
            Ok(!r.Success && r.Error!.Contains("khác nhóm"), "4T gộp 2V (nhóm Bavia) → chặn", r.Error);
            r = await wts.UpdateAsync(Cp(T("4T")), "x", U, "1111", new List<string> { "1T" });
            Ok(!r.Success && r.Error!.Contains("chuẩn bị"), "4T gộp 1T (mã chuẩn bị) → chặn", r.Error);
            var t3 = Cp(T("3T")); t3.TaskCode = "3TX";
            r = await wts.UpdateAsync(t3, "x", U, "1111", null);
            Ok(!r.Success && r.Error!.Contains("khai báo mã gộp") && T("3T") != null, "Đổi mã 3T (đang khai gộp) → chặn", r.Error);
            r = await wts.UpdateAsync(Cp(T("3T")), "bo 3T3", U, "1111", new List<string> { "3T1", "3T2" });
            Ok(r.Success && db.StandardWtsTaskGops.List.Count(g => g.IsActive) == 2 && db.StandardWtsTaskGops.List.Any(g => !g.IsActive && g.PartTaskCode == "3T3" && g.RemovedBy == U && g.RemovedAt != null),
               "Bỏ 3T3 khỏi bộ gộp → dòng 3T3 IsActive 0 (giữ ai / lúc nào), không xoá", r.Error);
            r = await wts.SoftDeleteAsync(T("3T1").TaskId, U, "1111");
            Ok(r.Success && !db.StandardWtsTaskGops.List.Any(g => g.IsActive && g.PartTaskCode == "3T1"), "Xoá mã 3T1 khỏi danh mục → bỏ luôn khai báo gộp có 3T1", r.Error);
            var n = db.StandardWtsTaskGops.List.Count;
            r = await wts.UpdateAsync(Cp(T("3T")), "doi ten", U, "1111", null);
            Ok(db.StandardWtsTaskGops.List.Count == n, "Sửa ô khác (không gửi danh sách gộp) → khai báo gộp không đổi");
        }

        // ── Rà độc lập gói 4 (06/11) mục 1–4: ca chứng minh lỗi + chặn tái phát ──
        Console.WriteLine("[T11] Gợi ý gỡ K5 (HandoverWhy) tìm ra dòng WTS của mã Taro dùng chung (ô âm mang khoá \"2T (NC 3)\")");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA11");
            var d = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA11", new decimal[] { 10 }, "PO-T11"))[0];
            var kho = new KhoVatLieuService(db, new UserService(null)); var svc = new HandoverService(db);
            await kho.SaveKhoInputAsync(d, DateTime.Now, 10, "OVL", "A1", null, null, null, "nhan phoi", U);
            await svc.IssueByCellAsync(d, "KHO", "GC", 10, U, "MOI", false, "MOI", null, "NC01");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 10, 0, null, U);
            await WtsSvcHelp.SaveAsync(db, d, "GC", "NC01", null, 10, 0, U);
            long rLast = 0;
            for (int k = 0; k < 2; k++)
            {
                await svc.IssueByCellAsync(d, "GC", "HTSP", 5, U, "MOI", false, "MOI");
                await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
                rLast = db.HandoverTransactions.List.Last().Receives.Last().ReceiveId;
            }
            var w = await Taro(db, d, "2T", "3", 10);
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(d))!;
            var plan = HandoverWhy.Plan(inp, HandoverWhy.OpVoidReceive(rLast), new HashSet<string> { "R:" + rLast });
            Ok(w.Ok && plan.Complete && plan.Steps.Any(st => st.Kind == "WTS" && st.Id == w.LogId),
               "Huỷ lần nhận thứ 2 (ô 2T (NC 3) sẽ âm 5) → gợi ý ra đúng dòng WTS 2T NC 3 (trước: \"chưa lần ra\", 0 bước)",
               $"{w.Err} · complete={plan.Complete} · {string.Join(" | ", plan.Steps.Select(st => st.Text))}");
        }

        Console.WriteLine("[T12] Gợi ý gỡ K5 tính trên sổ CÓ bộ gộp (Clone chép khai báo gộp)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); SeedGop(db);
            var pid = await BuildPart(db, "P-TA12");
            var d = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA12", new decimal[] { 10 }, "PO-T12"))[0];
            await Feed(db, d, 10);
            var g3 = await Taro(db, d, "3T", "3", 10);
            await Taro(db, d, "3T", "5", 10); await Taro(db, d, "2T", "3", 10); await Taro(db, d, "2T", "5", 10);
            var svc = new HandoverService(db);
            var iss = await svc.IssueByCellAsync(d, "HTSP", "KCS", 10, U, "MOI", false, "MOI");
            var txId = db.HandoverTransactions.List.Last().HandoverTxId;
            var inp = (await new HandoverLedgerService(db).GetInputForDetailAsync(d))!;
            var plan = HandoverWhy.Plan(inp, HandoverWhy.OpWts(new[] { g3.LogId!.Value }), new HashSet<string> { "W:" + g3.LogId });
            Ok(iss.Ok && plan.Steps.Any(st => st.Id == txId), "Xoá dòng 3T NC 3 (bộ gộp NC 3 về 0, đã giao KCS 10) → gợi ý ra phiếu giao KCS (trước: sổ không gộp → gợi ý rỗng)",
               $"{iss.Error} · complete={plan.Complete} · {string.Join(" | ", plan.Steps.Select(st => st.Kind + "#" + st.Id))}");
        }

        Console.WriteLine("[T13] WTS tiêu chuẩn: đổi mã + khai gộp cùng 1 lần Lưu → khai báo theo MÃ MỚI; khai gộp chạy dưới khoá MES_WTS_GOP");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            db.Users.List.Single(u => u.UserId == U).PIN = "1111";
            var wts = new StandardWtsTaskService(db, new AuthService(db));
            foreach (var c in new[] { "5TX", "5T1", "5T2" })
                await wts.CreateAsync(new StandardWtsTask { CategoryCode = "TARO", CategoryName = "Taro", TaskCode = c, TaskName = "Taro " + c }, U, "1111");
            var t = db.StandardWtsTasks.List.Single(x => x.TaskCode == "5TX");
            var m = new StandardWtsTask { TaskId = t.TaskId, CategoryCode = t.CategoryCode, CategoryName = t.CategoryName, TaskCode = "5T", TaskName = t.TaskName, DefaultUnit = t.DefaultUnit, DisplayOrder = t.DisplayOrder, IsProductiveTask = t.IsProductiveTask };
            Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Clear();
            var r = await wts.UpdateAsync(m, "doi ma + khai gop", U, "1111", new List<string> { "5T1", "5T2" });
            var act = db.StandardWtsTaskGops.List.Where(g => g.IsActive).Select(g => g.GopTaskCode + ">" + g.PartTaskCode).OrderBy(x => x).ToList();
            Ok(r.Success && t.TaskCode == "5T" && act.SequenceEqual(new[] { "5T>5T1", "5T>5T2" }), "5TX → 5T + tích 5T1, 5T2 → khai báo 5T ← 5T1 + 5T2 (trước: ghi 5TX — mồ côi)", $"{r.Error} · {string.Join(",", act)}");
            Ok(Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Contains(StandardWtsTaskService.GopLock), "Khai gộp lấy khoá MES_WTS_GOP (2 người cùng khai 1 mã thành phần: người sau đọc lại trong khoá)");
            Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Clear();
            var rd = await wts.SoftDeleteAsync(db.StandardWtsTasks.List.Single(x => x.TaskCode == "5T2").TaskId, U, "1111");
            Ok(rd.Success && Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Contains(StandardWtsTaskService.GopLock) && !db.StandardWtsTaskGops.List.Any(g => g.IsActive && g.PartTaskCode == "5T2"),
               "Xoá mã 5T2 cũng lấy khoá MES_WTS_GOP rồi mới tắt khai báo gộp có 5T2 (rà độc lập vòng 2 mục 2)", rd.Error);
        }

        Console.WriteLine("[T14] Mã CHUẨN BỊ dùng ở nhiều NC (1T ở NC 3 + NC 5): WTS bắt chọn NC, T.Chuẩn đúng dòng; sổ không đổi (không tính số)");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA14");
            await new PartTaroService(db).AddAsync(pid, new PartTaroStep { NC = "5", WtsTaskCode = "1T", StepName = "Chuẩn bị NC 5", StandardTime = 3 }, U, "taro");
            var d = (await ChuoiHelp.CreateKhAsync(db, pid, "P-TA14", new decimal[] { 10 }, "PO-T14"))[0];
            await Feed(db, d, 10);
            var before = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(d))!;
            int n0 = db.WtsProductionLogs.List.Count;
            var a = await WtsSvcHelp.SaveAsync(db, d, "TARO", null, "1T", 0, 0, U);
            Ok(!a.Ok && a.Err!.Contains("NC 3") && a.Err.Contains("NC 5") && db.WtsProductionLogs.List.Count == n0, "1T không chọn NC → chặn (trước: lưu, chuẩn lấy dòng NC 3)", a.Err);
            var b = await WtsSvcHelp.SaveAsync(db, d, "TARO", null, "1T", 0, 0, U, stepNc: "5");
            var w = db.WtsProductionLogs.List.Last();
            var nc5 = db.KhPlanRouteSnapshotTaro.List.Single(s => s.KhPlanDetailId == d && s.NC == "5" && s.WtsTaskCode == "1T");
            var std = db.WtsProductionLogStds.List.LastOrDefault(x => x.WtsLogId == w.WtsLogId);
            Ok(b.Ok && w.WtsCode == "1T" && w.StepNC == "5" && std != null && std.StdValue == 3 && std.SnapshotRowId == nc5.SnapshotId,
               "1T NC 5 → lưu StepNC 5, T.Chuẩn = dòng 1T NC 5 (3)", $"{b.Err} · {w.StepNC} · {std?.StdValue} #{std?.SnapshotRowId}");
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(d))!;
            Ok(row.TaroPrepNcs.ContainsKey("1T") && !row.TaroNcs.ContainsKey("1T") && row.G("HTSP").ChuaLam == before.G("HTSP").ChuaLam && row.Balanced
               && row.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => s.Code + s.Waiting).SequenceEqual(before.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => s.Code + s.Waiting)),
               "Sổ: 1T chỉ ghi danh sách NC để chọn (TaroPrepNcs), không đổi khoá / số mã khác, Chưa làm giữ nguyên, cân");
        }

        // [TARO-DUPHONG 2026-11-07] Taro không dùng dòng dự phòng (HÙNG 07/11 09:11): máy chủ chặn thêm / đổi thành dự phòng / đổi cha của dự phòng cũ;
        //   dự phòng CŨ (có sẵn trong DB) vẫn sửa tên / giờ chuẩn được, đổi thành dòng chính được, xoá kèm dòng cha như cũ. Bản trước gói 5 phải SAI T15a.
        Console.WriteLine("[T15] [TARO-DUPHONG] Taro: chặn tạo dòng dự phòng (máy chủ); dự phòng cũ vẫn sửa ô khác / thành dòng chính");
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false);
            var pid = await BuildPart(db, "P-TA15");
            var t = new PartTaroService(db);
            int n0 = db.PartTaroSteps.List.Count(x => x.PartId == pid);
            string? e1 = null; try { await t.AddAsync(pid, new PartTaroStep { NC = "3-DP", WtsTaskCode = "2T-DP", IsBackup = true, ParentNC = "3", StepName = "dp", StandardTime = 1 }, U, "taro dp"); } catch (Exception ex) { e1 = ex.Message; }
            Ok(e1 == PartStepGuard.TaroNoBackupMsg && db.PartTaroSteps.List.Count(x => x.PartId == pid) == n0, "T15a thêm dòng dự phòng Taro → chặn, không thêm dòng", e1);
            var m2 = db.PartTaroSteps.List.Single(x => x.PartId == pid && x.NC == "5" && x.WtsTaskCode == "2T");
            string? e2 = null; try { await t.UpdateAsync(m2.StepId, new PartTaroStep { NC = "5", WtsTaskCode = "2T", IsBackup = true, ParentNC = "3", StepName = m2.StepName, StandardTime = m2.StandardTime }, U, "thanh dp"); } catch (Exception ex) { e2 = ex.Message; }
            Ok(e2 == PartStepGuard.TaroNoBackupMsg && !db.PartTaroSteps.List.Single(x => x.StepId == m2.StepId).IsBackup, "T15b đổi dòng chính 2T NC 5 thành dự phòng → chặn, dòng giữ nguyên", e2);
            // dữ liệu cũ: dòng dự phòng có sẵn (như Part "sssssssss" trên DB MES 07/11)
            var old = new PartTaroStep { StepId = 9915, PartId = pid, StepOrder = 99, NC = "3-DP-01", IsBackup = true, ParentNC = "3", StepName = "cu", StandardTime = 1, IsActive = true, CreatedBy = U, CreatedAt = DateTime.Now };
            db.PartTaroSteps.List.Add(old); db.Fixup();
            string? e3 = null; try { await t.UpdateAsync(9915, new PartTaroStep { NC = "3-DP-01", IsBackup = true, ParentNC = "3", StepName = "cu sua", StandardTime = 2 }, U, "sua gio"); } catch (Exception ex) { e3 = ex.Message; }
            var o3 = db.PartTaroSteps.List.Single(x => x.StepId == 9915);
            Ok(e3 == null && o3.StepName == "cu sua" && o3.StandardTime == 2 && o3.IsBackup, "T15c dự phòng CŨ: sửa tên / giờ chuẩn → được", e3);
            string? e4 = null; try { await t.UpdateAsync(9915, new PartTaroStep { NC = "3-DP-01", IsBackup = true, ParentNC = "5", StepName = "cu sua 2", StandardTime = 2 }, U, "doi cha"); } catch (Exception ex) { e4 = ex.Message; }
            var o4 = db.PartTaroSteps.List.Single(x => x.StepId == 9915);
            Ok(e4 == null && o4.ParentNC == "3" && o4.StepName == "cu sua 2" && !db.PartProcessStepChangeLogs.List.Any(l => l.StepId == 9915 && l.FieldName == "ParentNC"),
               "T15d dự phòng cũ: trang gửi dòng cha khác (NC 5) → bỏ qua phần đổi cha (giữ NC 3, không lịch sử đổi cha), phần sửa tên vẫn lưu, không báo lỗi", e4);
            string? e5 = null; try { await t.UpdateAsync(9915, new PartTaroStep { NC = "7", WtsTaskCode = "2T", IsBackup = false, ParentNC = null, StepName = "chinh", StandardTime = 2 }, U, "thanh chinh"); } catch (Exception ex) { e5 = ex.Message; }
            var o5 = db.PartTaroSteps.List.Single(x => x.StepId == 9915);
            Ok(e5 == null && !o5.IsBackup && o5.NC == "7" && o5.WtsTaskCode == "2T", "T15e dự phòng cũ đổi thành dòng chính (2T NC 7) → được (gỡ dữ liệu cũ)", e5);
            // [TARO-DOI-CHEO-NC] lời máy chủ khi 2 dòng cùng mã đổi chéo NC lọt qua trang: nói rõ cách làm
            var a3 = db.PartTaroSteps.List.Single(x => x.PartId == pid && x.NC == "3" && x.WtsTaskCode == "2T");
            string? e6 = null; try { await t.UpdateAsync(a3.StepId, new PartTaroStep { NC = "5", WtsTaskCode = "2T", StepName = a3.StepName, StandardTime = a3.StandardTime }, U, "doi cheo"); } catch (Exception ex) { e6 = ex.Message; }
            Ok(e6 != null && e6.Contains("đổi chéo NC") && e6.Contains("lưu, rồi đổi tiếp") && db.PartTaroSteps.List.Single(x => x.StepId == a3.StepId).NC == "3",
               "T15f [TARO-DOI-CHEO-NC] 2T NC 3 → NC 5 khi 2T NC 5 còn đó → máy chủ chặn, lời báo nói cách đổi chéo (1 dòng sang NC khác, lưu, đổi tiếp)", e6);
        }

        await LamHo();
        await LamHoRv();
        await LamHoSuaMaVu();   // [T19] [LAMHO-SUA-MA-VU]
        await LamHoKcsCause();  // [T20] [LAMHO-L2-KCS]
        await LamHoTrang();     // [T21] [LAMHO-WTS-DSPO] [LAMHO-B-CHU]
        await LamHoNhoSua();    // [T22] [LAMHO-NHO-SUA]
        await KhongHtsp();      // [T23] [GOI8-THAP-E]
        await LamHoNhanNg();    // [T25] [LAMHO-NHAN-NG]
        await NcKeyTrung();     // [T26] [LAMHO-NCKEY]
        await LamHoOff();       // [T27] [LAMHO-OFF]
        await QuetChoOn();      // [T29] [QUET-CHO-ON] Gói 28
        await OkBoNgCheo();     // [T24] [OKBO-NG-CHEO] ghi nhớ hành vi hiện tại
        await GopBao();         // [T28] [WTS-3T-BAO]

        Console.WriteLine(fails == 0 ? "KẾT QUẢ: ĐẠT hết" : $"KẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }

    // =====================================================================
    // [TARO-LAMHO-NC] Taro làm hộ ở NC máy loại trừ GIỮA chuỗi Gia công (như Part 3B-PT1268610 của khách):
    //   Gia công NC01 → NC02 → NC03 (H04, loại trừ) → NC04 → NC05 (H04, cuối chuỗi). Taro ở NC "3" (2T, bộ gộp 3T ← 3T1 + 3T2 + 3T3, 1T chuẩn bị)
    //   và NC "5" (2T). Khách (a): làm xong NC 2 → gửi Taro → về NC 4 → lại gửi Taro (NC 5). Đáp án tính tay theo luật Hùng 07/11 10:18.
    //   Mã ca: [T16] [T17] (+ [T18] ca rà độc lập). Đột biến phần máy chủ: 9 / 9 bị bắt.
    // =====================================================================
    // [N21-SCEN 2026-11-25] dùng lại cho kịch bản n21 (D8: NG ở WTS Taro làm hộ chưa báo lỗi)
    public static Task<int> BuildLamHoPartN21(AppDbContext db, string partNo) => BuildLamHoPart(db, partNo);
    public static void SeedGopN21(AppDbContext db) => SeedGop(db);

    static async Task<int> BuildLamHoPart(AppDbContext db, string partNo)
    {
        var pid = await ChuoiHelp.BuildPartAsync(db, partNo, new ChuoiHelp.Shape { Gc = 0, DongDang = false, DuPhong = false, Taro = 0, Bavia = 0, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
        var gc = new PartMachiningService(db);
        foreach (var (nc, m) in new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4"), ("NC05", "H04") })
            await gc.AddAsync(pid, new PartMachiningStep { NC = nc, MachineRegistered = m, TimingMachine = m, SetupTime = 10, MachiningTime = 5, InspectionTime = 1, PreparationTime = 2, TrialRunTime = 3 }, U, "lamho");
        var t = new PartTaroService(db);
        await t.AddAsync(pid, new PartTaroStep { NC = "3", WtsTaskCode = "1T", StepName = "Chuẩn bị", StandardTime = 2 }, U, "taro");
        foreach (var c in new[] { "2T", "3T", "3T1", "3T2", "3T3" })
            await t.AddAsync(pid, new PartTaroStep { NC = "3", WtsTaskCode = c, StepName = "Taro " + c, StandardTime = 1 }, U, "taro");
        await t.AddAsync(pid, new PartTaroStep { NC = "5", WtsTaskCode = "2T", StepName = "Taro 2T NC5", StandardTime = 0.5m }, U, "taro");
        return pid;
    }

    static async Task LamHo()
    {
        Console.WriteLine("[T16] [TARO-LAMHO-NC] Taro làm hộ NC 3 (máy loại trừ giữa chuỗi): vào = hàng giao theo NC, không vào 4 số HTSP; câu 1 trả về ≤ OK bộ; câu 2 NG trả Gia công ô Hàng lỗi");
        var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: true); SeedGop(db);
        var pid = await BuildLamHoPart(db, "P-LH1");
        var det = (await ChuoiHelp.CreateKhAsync(db, pid, "P-LH1", new decimal[] { 10 }, "PO-LH"))[0];
        var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
        var kho = new KhoVatLieuService(db, new UserService(null));
        var k0 = await kho.SaveKhoInputAsync(det, DateTime.Now, 10, "OVL", "A1", null, null, null, "nhan phoi", U);
        var i1 = await svc.IssueByCellAsync(det, "KHO", "GC", 10, U, "MOI", false, "MOI");
        var r1 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 10, 0, null, U);
        var w1 = await WtsSvcHelp.SaveAsync(db, det, "GC", "NC01", null, 10, 0, U);
        var w2 = await WtsSvcHelp.SaveAsync(db, det, "GC", "NC02", null, 10, 0, U);
        var hs = await svc.IssueSpecialAsync(det, "GC", "HTSP", 10, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho taro NC3");
        var hsId = db.HandoverTransactions.List.Last().HandoverTxId;
        var hr = await svc.ReceiveAsync(hsId, 9, 1, null, U, ngCategoryId: 1);   // HTSP đếm 1 chiếc lỗi lúc nhận → trả ngay Gia công
        Ok(k0.Success && i1.Ok && r1.Ok && w1.Ok && w2.Ok && hs.Ok && hr.Ok, "Chuẩn bị: phôi 10 → GC NC01, NC02 OK 10 → giao theo NC từ NC02 cho HTSP 10, HTSP nhận 9 + NG 1",
           $"{k0.Error} {i1.Error} {r1.Error} {w1.Err} {w2.Err} {hs.Error} {hr.Error}");
        var row = (await led.GetLedgerForDetailAsync(det))!;
        var run = row.LamHoRuns.SingleOrDefault(r => r.HasTaro);
        Ok(row.LamHoRuns.Count == 1 && run != null && run.Key == "NC03" && run.FromNc == "NC02" && run.NextNc == "NC04" && run.In == 9,
           "T16 đoạn làm hộ: NC03 (H04) giữa NC02 → NC04 (NC05 H04 cuối chuỗi không phải đoạn làm hộ); HTSP nhận vào 9 (phần OK lúc nhận)",
           string.Join(" | ", row.LamHoRuns.Select(r => $"{r.Key} {r.FromNc}->{r.NextNc} taro={r.HasTaro} in={r.In}")));
        Ok(L(row, "2T (NC 3)")?.LamHoNc == "NC03" && L(row, "2T (NC 3)")!.Waiting == 9 && L(row, "3T1")!.Waiting == 9
           && L(row, "2T (NC 5)")!.LamHoNc == null && L(row, "2T (NC 5)")!.Waiting == 0 && row.G("HTSP").ChuaLam == 0 && row.G("HTSP").LamHoGiu == 9,
           "T16a Taro NC 3 chờ 9 (Taro làm hộ, NC 3 khớp NC03); Taro NC 5 chờ 0; HTSP Chưa làm 0, Tồn hàng giao theo NC 9 (trước: Taro NC 3 vào 0 — chặn WTS)",
           string.Join(" · ", row.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => $"{s.Code}={s.Waiting}{(s.LamHoNc != null ? "*" : "")}")));

        var a1 = await Taro(db, det, "2T", "3", 9);
        var a2 = await Taro(db, det, "3T", "3", 4, 1);
        var a2id = db.WtsProductionLogs.List.Last().WtsLogId;
        var ngCase = db.WtsProductionLogs.List.Last().NgCaseId;
        var a3 = await Taro(db, det, "3T1", "3", 3); var a4 = await Taro(db, det, "3T2", "3", 3); var a5 = await Taro(db, det, "3T3", "3", 3);
        row = (await led.GetLedgerForDetailAsync(det))!;
        run = row.LamHoRuns.Single(r => r.HasTaro);
        // tay: bộ 3T NC3 = OK 3T 4 + min(3T1..3T3) 3 = 7; 2T 9 → OK bộ Taro NC 3 = 7. NG 1 (3T) → vụ HTSP, chiếc nằm trong Tồn hàng giao theo NC.
        //   3T1 chờ = 9 − (4 + 1) − 3 = 1 · 3T chờ = 9 − 5 − max(3) = 1 · "chưa làm" NC 3 = 9 − 7 − 1 = 1
        Ok(a1.Ok && a2.Ok && a3.Ok && a4.Ok && a5.Ok && run.Done == 7 && L(row, "3T1")!.Waiting == 1 && L(row, "3T")!.Waiting == 1 && L(row, "2T (NC 3)")!.Waiting == 0,
           "T16b WTS Taro NC 3: 2T 9, 3T OK 4 NG 1, 3T1/3T2/3T3 3 → lưu được; OK bộ = min(9, 4 + 3) = 7; chờ 3T1 = 1, 3T = 1, 2T = 0",
           $"{a1.Err} {a2.Err} {a3.Err} done={run.Done} " + string.Join(" · ", row.G("HTSP").Steps.Where(s => !s.IsPrep).Select(s => $"{s.Code}={s.Waiting}")));
        {   // T16q [G20-NOTE-BO 2026-11-14] mã Taro làm hộ thuộc bộ gộp: lời giải thích nói làm hộ + theo bộ (không "chiếc đã NG ở mã khác cùng NC")
            var nk = HandoverLedgerService.WtsCap(row, "TARO", "3T1").Explain.Note;
            var nk2 = HandoverLedgerService.WtsCap(row, "TARO", "2T (NC 3)").Explain.Note;
            Ok(nk.StartsWith("Taro làm hộ NC03") && nk.Contains("thuộc bộ 3T = 3T1 + 3T2 + 3T3") && nk.Contains("NG ở mã cùng bộ là NG của chính bộ") && nk.EndsWith("Không tính vào Chưa làm / Đã làm của HTSP.")
               && nk2.Contains("chiếc đã NG ở mã khác cùng NC mà mã này chưa làm") && !nk2.Contains("thuộc bộ"),
               "T16q lời giải thích mã làm hộ: 3T1 (bộ 3T) nói làm hộ + theo bộ; 2T giữ câu làm hộ cũ", $"3T1: {nk}\n2T: {nk2}");
        }
        Ok(row.G("HTSP").ChuaLam == 0 && row.G("HTSP").DaLam == 0 && row.G("HTSP").NgCuoi == 0 && row.G("HTSP").LoiGiu == 0 && row.G("HTSP").LamHoGiu == 9
           && row.LamHoNgHeld("HTSP") == 1 && ngCase != null && row.CaseHeld(ngCase.Value, "HTSP", HandoverCell.LamHo) == 1,
           "T16c 4 số HTSP không đổi (Chưa làm 0, Đã làm 0, NG 0, Tồn hàng lỗi 0); chiếc NG nằm trong Tồn hàng giao theo NC 9, vụ giữ ô làm hộ 1 (câu 2)",
           $"CL {row.G("HTSP").ChuaLam} DL {row.G("HTSP").DaLam} NG {row.G("HTSP").NgCuoi} LG {row.G("HTSP").LoiGiu} LH {row.G("HTSP").LamHoGiu} lhNg {row.LamHoNgHeld("HTSP")}");
        var x1 = await Taro(db, det, "2T", "3", 1);
        Ok(!x1.Ok, "T16d ghi thêm 2T NC 3 (chờ 0) → chặn", x1.Err);

        // câu 1: trả về NC04 tối đa OK bộ 7
        var b1 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 8, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
        var b2 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 7, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
        var b2id = db.HandoverTransactions.List.Last().HandoverTxId;
        var b3 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 1, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
        var b4 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 1, U, HandoverPurpose.HelpReturn, null, "NC02", "tra NC2");
        Ok(!b4.Ok && b4.Error.Contains("NC04"), "T16e2 trả hàng làm hộ vào NC02 (không phải NC sau đoạn) → chặn, báo trả về NC04 (chiếc chưa xong Taro không lọt câu 1)", b4.Error);
        Ok(!b1.Ok && b1.Error.Contains("7") && b2.Ok && !b3.Ok, "T16e câu 1: trả về NC04 8 → chặn (OK bộ 7); 7 → được; thêm 1 → chặn (OK bộ − đã trả = 0)", $"{b1.Error} | {b3.Error}");
        var g1 = await svc.ReceiveAsync(b2id, 7, 0, null, U);
        row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(g1.Ok && row.G("GC").Steps.Single(s => s.Code == "NC04").Waiting == 7 && row.G("HTSP").LamHoGiu == 2, "T16f Gia công nhận 7 vào NC04: NC04 chờ 7; HTSP Tồn hàng giao theo NC 2 (1 chưa xong + 1 NG)", g1.Error);
        var v1 = await WtsSvcHelp.VoidAsync(db, a2id, det, U);
        Ok(!v1.Ok && db.WtsProductionLogs.List.Single(w => w.WtsLogId == a2id).IsVoided == false, "T16g K5: xoá dòng WTS 3T NC 3 (OK 4 NG 1) sau khi đã trả 7 → chặn (OK bộ còn 3 < đã trả 7)", v1.Err);

        // câu 2: Form → Hàng lỗi → "Hàng làm hộ bị lỗi" → trả Gia công ô Hàng lỗi, cùng vụ
        var pos = HandoverForm.FormPositions(row, "HTSP", false).FirstOrDefault(p => p.Id == "LAMHOLOI");
        Ok(pos != null && pos.Have == 1 && pos.HeldCell == HandoverCell.LamHo && HandoverForm.FormPositions(row, "HTSP", true).Single(p => p.Id == "LAMHO").Have == 0,
           "T16h form: dòng Hàng làm hộ bị lỗi có 1 (vụ); dòng hàng tốt LAMHO trả được 0 (OK bộ 7 − đã trả 7)", $"{pos?.Have} / {HandoverForm.FormPositions(row, "HTSP", true).Single(p => p.Id == "LAMHO").Have}");
        var bad = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = ngCase, Action = HandoverForm.AGiao, ToGroup = "KCS", Qty = 1 });
        var f1 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = ngCase, Action = HandoverForm.AGiao, Qty = 1 });
        var lt = db.HandoverTransactions.List.Last();
        Ok(!bad.Ok && f1.Ok && lt.Purpose == HandoverPurpose.HelpReturn && lt.FromCell == HandoverCell.Loi && lt.ToCell == HandoverCell.Loi && lt.NgCaseId == ngCase && lt.ToNC == null && lt.QtyIssued == 1,
           "T16i trả lỗi: giao KCS → chặn; trả Gia công 1 → phiếu Trả về Gia công theo NC ô Hàng lỗi → ô Hàng lỗi, mang vụ, không NC", $"{bad.Error} | {f1.Error}");
        {   // T16i2 [N22-SUA 2026-11-26] Sửa phiếu "Trả lỗi hàng làm hộ" (chưa nhận): được — ô nhận máy chủ tự đặt lại (trước: "Ô nhận không hợp lệ" oan — trạm kiem 26/11 chuoi_ktt seed 28794)
            var ed = await svc.EditIssueAsync(lt.HandoverTxId, "GC", 1, null, null, "ghi chu moi", "Sửa ghi chú", U);
            var lt2 = db.HandoverTransactions.List.Last();
            Ok(ed.Ok && lt2.HandoverTxId != lt.HandoverTxId && lt2.Purpose == HandoverPurpose.HelpReturn && lt2.FromCell == HandoverCell.Loi && lt2.ToCell == HandoverCell.Loi
               && lt2.NgCaseId == ngCase && lt2.ToNC == null && lt2.QtyIssued == 1 && db.HandoverTransactions.List.Single(t => t.HandoverTxId == lt.HandoverTxId).IsVoided,
               "T16i2 Sửa phiếu Trả lỗi hàng làm hộ: phiếu cũ huỷ, phiếu mới y dạng (ô Hàng lỗi, cùng vụ, không NC)", ed.Error);
            lt = lt2;
        }
        var gx = await svc.ReceiveAsync(lt.HandoverTxId, 0, 1, null, U, toCell: HandoverCell.Xl, toCellReason: "doi o");
        var gl = await svc.ReceiveAsync(lt.HandoverTxId, 0, 1, null, U);
        row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(!gx.Ok && gl.Ok && row.G("HTSP").LamHoGiu == 1 && row.LamHoNgHeld("HTSP") == 0 && row.CaseHeld(ngCase!.Value, "GC", HandoverCell.Loi) == 1,
           "T16j Gia công nhận: đổi sang ô Hàng lỗi đã xử lý → chặn; nhận ô Hàng lỗi → vụ về Tồn hàng lỗi Gia công; HTSP còn 1 chiếc làm hộ chưa xong", $"{gx.Error} | {gl.Error}");
        var v2 = await WtsSvcHelp.VoidAsync(db, a2id, det, U);
        Ok(!v2.Ok, "T16k K5: xoá dòng WTS 3T NG sau khi chiếc lỗi đã trả Gia công → chặn (vụ không còn nguồn)", v2.Err);

        // sau NC04: Gia công giao Hàng mới cho HTSP làm Taro NC 5 (cuối chuỗi) — chỉ bắt nhập Taro NC 5, không bắt nhập lại Taro NC 3
        var w4 = await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 7, 0, U);
        var i5 = await svc.IssueByCellAsync(det, "GC", "HTSP", 7, U, "MOI", false, "MOI");
        var r5 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 7, 0, null, U);
        row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(w4.Ok && i5.Ok && r5.Ok && row.G("HTSP").ChuaLam == 7 && L(row, "2T (NC 5)")!.Waiting == 7 && L(row, "2T (NC 3)")!.Waiting == 0,
           "T16l GC NC04 7 → giao Hàng mới HTSP 7: HTSP Chưa làm 7, Taro NC 5 chờ 7, Taro NC 3 không đòi thêm", $"{w4.Err} {i5.Error} {r5.Error}");
        var t5 = await Taro(db, det, "2T", "5", 7);
        row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(t5.Ok && row.G("HTSP").DaLam == 7 && row.G("HTSP").ConGiao == 7 && row.G("HTSP").ChuaLam == 0,
           "T16m WTS 2T NC 5 = 7 → HTSP Đã làm 7 (OK nhỏ nhất chỉ xét mã của HTSP — trước: kẹt ở Taro NC 3 phải nhập lại)", t5.Err);
        var warn = row.Groups.Values.SelectMany(g => g.Warnings).ToList();
        var bal = row.TonTong + row.DangGiao + row.TpNhap + row.DaHuy + row.TraKhach;
        Ok(warn.Count == 0 && bal == row.Phoi && HandoverLedgerService.NegativeCells(row).Count == 0,
           "T16n cân PO (L6) = phôi 10, không cảnh báo, không ô âm", $"bal {bal} / phôi {row.Phoi} · {string.Join(" | ", warn)} · {string.Join(",", HandoverLedgerService.NegativeCells(row).Keys)}");
        var qs = await QuetCore.ScanAsync(db, led);
        var qd = qs.Findings.Where(f => f.DetailId == det).ToList();
        Ok(qd.Count == 1 && qd[0].Kind == QuetCore.LamHoTaro && qd[0].Detail.Contains("OK bộ Taro 7") && qd[0].Detail.Contains("đã trả về 7"),
           "T16o trạm quet: PO chỉ có 1 dòng LAMHO_TARO (chỉ để biết: nhận 9 · OK bộ 7 · đã trả 7), không phát hiện lỗi số", string.Join(" | ", qd.Select(f => f.Kind + ": " + f.Detail)));
        var ng0 = HandoverNgTrace.Build((await led.GetInputForDetailAsync(det))!);
        Ok(ng0.Problems.Count == 0, "T16p khung đường đi hàng lỗi (NgTrace) khớp sổ: WTS Taro làm hộ NG + phiếu trả lỗi + Gia công nhận", string.Join(" | ", ng0.Problems));

        Console.WriteLine("[T17] [TARO-LAMHO-NC] Workflow OFF: câu 1 không chặn (chỉ Tồn hàng giao theo NC còn tốt); PO không Taro ở NC loại trừ giữa chuỗi: như cũ");
        {
            var db2 = new AppDbContext(); ChuoiHelp.SeedBase(db2, exclH04: true); SeedGop(db2);
            var pid2 = await BuildLamHoPart(db2, "P-LH2");
            var d2 = (await ChuoiHelp.CreateKhAsync(db2, pid2, "P-LH2", new decimal[] { 5 }, "PO-LH2", workflow: false))[0];
            var s2 = new HandoverService(db2);
            await new KhoVatLieuService(db2, new UserService(null)).SaveKhoInputAsync(d2, DateTime.Now, 5, "OVL", "A1", null, null, null, "phoi", U);
            await s2.IssueByCellAsync(d2, "KHO", "GC", 5, U, "MOI", false, "MOI"); await s2.ReceiveAsync(db2.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await WtsSvcHelp.SaveAsync(db2, d2, "GC", "NC01", null, 5, 0, U); await WtsSvcHelp.SaveAsync(db2, d2, "GC", "NC02", null, 5, 0, U);
            await s2.IssueSpecialAsync(d2, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho"); await s2.ReceiveAsync(db2.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db2, d2, "2T", "3", 2);
            await Taro(db2, d2, "3T", "3", 0, 1);   // 1 chiếc làm hộ bị lỗi (vụ) — vẫn nằm trong Tồn hàng giao theo NC
            var o0 = await s2.IssueSpecialAsync(d2, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra");
            var o1 = await s2.IssueSpecialAsync(d2, "HTSP", "GC", 4, U, HandoverPurpose.HelpReturn, null, "NC04", "tra");
            Ok(!o0.Ok && o1.Ok, "T17a Workflow OFF: trả hàng tốt về NC04 5 → chặn (1 chiếc làm hộ bị lỗi không trả như hàng tốt); 4 → được dù OK bộ Taro mới 0 (câu 1 chỉ Workflow ON)", $"{o0.Error} | {o1.Error}");

            // hàng HTSP nhận thẳng (không qua đoạn làm hộ): Đã làm HTSP chỉ xét mã của HTSP (Taro NC 5), không bị mã Taro làm hộ NC 3 (OK 0) kéo xuống
            var db4 = new AppDbContext(); ChuoiHelp.SeedBase(db4, exclH04: true); SeedGop(db4);
            var pid4 = await BuildLamHoPart(db4, "P-LH4");
            var d4 = (await ChuoiHelp.CreateKhAsync(db4, pid4, "P-LH4", new decimal[] { 5 }, "PO-LH4"))[0];
            var s4 = new HandoverService(db4);
            await new KhoVatLieuService(db4, new UserService(null)).SaveKhoInputAsync(d4, DateTime.Now, 5, "OVL", "A1", null, null, null, "phoi", U);
            var k4 = await s4.IssueByCellAsync(d4, "KHO", "HTSP", 5, U, "MOI", false, "MOI");
            var n4 = await s4.ReceiveAsync(db4.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var t4 = await Taro(db4, d4, "2T", "5", 5);
            var row4 = (await new HandoverLedgerService(db4).GetLedgerForDetailAsync(d4))!;
            Ok(k4.Ok && n4.Ok && t4.Ok && row4.G("HTSP").DaLam == 5 && row4.G("HTSP").ChuaLam == 0 && L(row4, "2T (NC 3)")!.Waiting == 0,
               "T17c Kho giao thẳng HTSP 5, WTS 2T NC 5 = 5 → HTSP Đã làm 5 (mã Taro làm hộ NC 3 OK 0 không tính vào OK nhỏ nhất), Taro NC 3 chờ 0", $"{k4.Error} {n4.Error} {t4.Err} DL {row4.G("HTSP").DaLam}");

            var db3 = new AppDbContext(); ChuoiHelp.SeedBase(db3, exclH04: true);
            var pid3 = await ChuoiHelp.BuildPartAsync(db3, "P-LH3", new ChuoiHelp.Shape { Gc = 3, ExclAt = 1, DongDang = false, DuPhong = false, Taro = 1, Bavia = 0, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
            var d3 = (await ChuoiHelp.CreateKhLegacyAsync(db3, pid3, "P-LH3", new decimal[] { 4 }, "PO-LH3"))[0];
            var row3 = (await new HandoverLedgerService(db3).GetLedgerForDetailAsync(d3))!;
            Ok(row3.LamHoRuns.Count == 1 && !row3.LamHoRuns[0].HasTaro && row3.G("HTSP").Steps.All(s => s.LamHoNc == null),
               "T17b PO có NC loại trừ giữa chuỗi nhưng Taro ở NC riêng (T1): đoạn không có Taro → mã Taro tính như cũ");
        }
    }

    // [T18] [TARO-LAMHO-NC] Ca từ rà độc lập Gói 6 (vòng 1): 1 Cao + các Trung — bản trước vòng sửa: T18a / T18b / T18c / T18d / T18e / T18f SAI
    static async Task<(AppDbContext db, int det)> LhStart(string partNo, (string nc, string m)[] gcs, (string nc, string code)[] taros, decimal q, string[] gcDone, int bavia = 0, bool wfOff = false)
    {
        var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: true);
        var pid = await ChuoiHelp.BuildPartAsync(db, partNo, new ChuoiHelp.Shape { Gc = 0, DongDang = false, DuPhong = false, Taro = 0, Bavia = bavia, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
        var gc = new PartMachiningService(db);
        foreach (var (nc, m) in gcs)
            await gc.AddAsync(pid, new PartMachiningStep { NC = nc, MachineRegistered = m, TimingMachine = m, SetupTime = 10, MachiningTime = 5, InspectionTime = 1, PreparationTime = 2, TrialRunTime = 3 }, U, "lamho");
        var t = new PartTaroService(db);
        foreach (var (nc, c) in taros) await t.AddAsync(pid, new PartTaroStep { NC = nc, WtsTaskCode = c, StepName = "Taro " + c, StandardTime = 1 }, U, "taro");
        // [PM-LOAITRU-TARO 2026-11-10] NC máy loại trừ không có Taro (đoạn nhóm khác làm hộ) = dữ liệu cũ: nay Kế hoạch không chép quy trình Part thiếu Taro
        //   → thêm Taro "9X" tạm ở NC đó, tạo KH, gỡ lại (CreateKhLegacyAsync) — PO giữ đúng quy trình ca kiểm cần (như PO tạo trước luật)
        int xi = 0;
        foreach (var (nc, m) in gcs.Where(g => g.m == "H04"))
            if (!taros.Any(x => HandoverLedgerService.NcKey(x.nc) == HandoverLedgerService.NcKey(nc) && !HandoverLedgerService.IsPrepCode(x.code)))   // NC chỉ có mã chuẩn bị (P-LH8 1T) cũng tính thiếu (rà T4)
                await t.AddAsync(pid, new PartTaroStep { NC = nc, WtsTaskCode = "9X" + (xi++), StepName = "Taro tam", StandardTime = 1 }, U, "taro tam");
        // NC máy loại trừ trùng khoá NC với NC khác (P-NCK1 "NC03"/"3" — rà T4: khoá lẫn = thiếu, Taro tạm không gỡ được) → dữ liệu cũ:
        //   bỏ máy loại trừ khi tạo KH rồi ghi lại vào bảng chụp của PO (như PO tạo trước luật [PM-LOAITRU-TARO])
        var keys = gcs.Select(g => HandoverLedgerService.NcKey(g.nc)).ToList();
        bool amb = gcs.Any(g => g.m == "H04" && keys.Count(k => k == HandoverLedgerService.NcKey(g.nc)) > 1);
        var exSet = amb ? db.MachineExcludeSettings.List.ToList() : new();
        if (amb) { db.MachineExcludeSettings.List.Clear(); db.Fixup(); }
        var det = (await ChuoiHelp.CreateKhLegacyAsync(db, pid, partNo, new decimal[] { q }, "PO-" + partNo))[0];
        if (amb)
        {
            db.MachineExcludeSettings.List.AddRange(exSet);
            foreach (var m in exSet) db.KhPlanRouteSnapshotMachineExclude.List.Add(new KhPlanRouteSnapshotMachineExclude { KhPlanDetailId = det, SnapshotAt = DateTime.Now, SnapshotBy = 1, SoMay = m.SoMay });
            await db.SaveChangesAsync(); db.Fixup();
        }
        if (wfOff) { db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId)).ApplyWorkflow = false; db.Fixup(); }   // [T19d]
        var svc = new HandoverService(db);
        await new KhoVatLieuService(db, new UserService(null)).SaveKhoInputAsync(det, DateTime.Now, (int)q, "OVL", "A1", null, null, null, "phoi", U);
        await svc.IssueByCellAsync(det, "KHO", "GC", q, U, "MOI", false, "MOI");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, q, 0, null, U);
        foreach (var nc in gcDone) await WtsSvcHelp.SaveAsync(db, det, "GC", nc, null, q, 0, U);
        return (db, det);
    }

    static async Task LamHoRv()
    {
        Console.WriteLine("[T18] [TARO-LAMHO-NC] rà độc lập gói 6: số dư từng đoạn, giao theo NC đúng NC / đúng nhóm, mã chuẩn bị, HTSP chỉ làm hộ, NC làm tiếp của vụ làm hộ");
        var G6 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4"), ("NC05", "H04"), ("NC06", "M6") };
        var G4 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") };
        {   // S1 (Cao): 2 đoạn — NC03 có Taro, NC05 không — hàng đoạn NC03 trả qua NC06 (NC sau đoạn kia) lách câu 1
            var (db, det) = await LhStart("P-LH5", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var b6 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC06", "tra NC6");
            Ok(!b6.Ok, "T18a hàng đoạn NC03 (Taro chưa làm) trả vào NC06 (NC sau đoạn NC05 không Taro) → chặn (số dư đoạn NC05 = 0)", b6.Error);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            Ok(row.LamHoRuns.Single(r => r.Key == "NC03").Held == 5 && row.LamHoRuns.Single(r => r.Key == "NC05").Held == 0, "T18a2 số dư: đoạn NC03 còn 5, đoạn NC05 0");
        }
        {   // S9: hàng đoạn có Taro giao theo NC cho KCS thay vì HTSP
            var (db, det) = await LhStart("P-LH6", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var hs = await new HandoverService(db).IssueSpecialAsync(det, "GC", "KCS", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            Ok(!hs.Ok && hs.Error.Contains("HTSP"), "T18b giao theo NC từ NC02 (đoạn sau có Taro) cho KCS → chặn, báo giao cho HTSP", hs.Error);
        }
        {   // S7: giao theo NC từ NC01 (không phải NC ngay trước đoạn)
            var (db, det) = await LhStart("P-LH7", G4, new[] { ("3", "2T") }, 5, new[] { "NC01" });
            var hs = await new HandoverService(db).IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC01", null, "lam ho NC02");
            Ok(!hs.Ok && hs.Error.Contains("chỉ từ NC02"), "T18c PO có Taro làm hộ: giao theo NC từ NC01 (NC sau là NC thường) → chặn, báo chỉ từ NC02", hs.Error);
        }
        {   // S2: NC làm hộ chỉ có mã chuẩn bị 1T → không phải đoạn Taro (không kẹt câu 1)
            var (db, det) = await LhStart("P-LH8", G4, new[] { ("3", "1T"), ("T9", "2T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            var b = await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            Ok(!row.LamHoRuns[0].HasTaro && b.Ok, "T18d NC 3 chỉ có mã chuẩn bị 1T: đoạn không tính Taro làm hộ, trả về NC04 5 được (trước: tối đa 0, kẹt)", b.Error);
        }
        {   // S3: HTSP chỉ có mã Taro làm hộ → không giao Hàng mới cho HTSP
            var (db, det) = await LhStart("P-LH9", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 5);
            await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 5, 0, U);
            var i = await svc.IssueByCellAsync(det, "GC", "HTSP", 5, U, "MOI", false, "MOI");
            var k = await svc.IssueByCellAsync(det, "GC", "KCS", 5, U, "MOI", false, "MOI");
            Ok(!i.Ok && i.Error.Contains("Taro làm hộ") && k.Ok, "T18e HTSP chỉ làm Taro làm hộ: giao Hàng mới cho HTSP → chặn (trước: hàng vào HTSP kẹt, Đã làm luôn 0); giao KCS → được", $"{i.Error} | {k.Error}");
        }
        {   // S4: vụ Taro làm hộ NG về Gia công → NC làm tiếp mặc định như NG lúc nhận hàng giao theo NC (NC trước đoạn), không nhảy NC cuối
            var (db, det) = await LhStart("P-LHA", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 4, 1);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId;
            var row = (await led.GetLedgerForDetailAsync(det))!;
            var def = HandoverForm.CaseNextNc(row, cs!.Value, "GC");
            Ok(def == "NC02", "T18f vụ Taro làm hộ NG: NC làm tiếp mặc định ở Gia công = NC02 (làm lại NC trước rồi giao Taro lại), không phải NC06 (cuối)", def);
        }
        {   // vòng 2 T1: đoạn 2 NC loại trừ liền nhau, Taro ở cả 2 NC — NG ở NC 3 cũng là chiếc đã rời với mã NC 4
            var (db, det) = await LhStart("P-LHB", new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "H04"), ("NC05", "M5") }, new[] { ("3", "2T"), ("4", "4T") }, 10, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 10, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 10, 0, null, U);
            var a1 = await Taro(db, det, "2T", "3", 7, 3);
            var a2 = await Taro(db, det, "4T", "4", 10);
            var a3 = await Taro(db, det, "4T", "4", 7);
            Ok(a1.Ok && !a2.Ok && a3.Ok, "T18g đoạn NC03 + NC04: 2T NC 3 OK 7 NG 3 → 4T NC 4 ghi 10 bị chặn (chỉ còn 7 chiếc tốt), ghi 7 được (vòng 2 T1)", $"{a1.Err} | {a2.Err} | {a3.Err}");
        }
        {   // vòng 2 T2-R2: hàng giao theo NC lúc Workflow OFF từ NC01 (không thuộc đoạn) → bật ON vẫn trả về được (vào NC khác NC sau đoạn), không kẹt
            var (db, det) = await LhStart("P-LHC", G4, new[] { ("3", "2T") }, 5, new[] { "NC01" });
            var plan = db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId));
            plan.ApplyWorkflow = false; db.Fixup();
            var svc = new HandoverService(db);
            var hs = await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC01", null, "lam ho NC02");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            plan.ApplyWorkflow = true; db.Fixup();
            var b4 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            var b2 = await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC02", "tra NC2");
            Ok(hs.Ok && !b4.Ok && b2.Ok, "T18h hàng giao theo NC không thuộc đoạn (Workflow OFF từ NC01): bật ON → trả NC04 bị chặn (đoạn NC03 không có hàng), trả NC02 được (trước: kẹt)", $"{hs.Error} | {b4.Error} | {b2.Error}");
        }
        {   // vòng 2 T2-R3: KCS giữ hàng đoạn có Taro (giao lúc Workflow OFF) → bật ON không trả thẳng vào NC sau đoạn
            var (db, det) = await LhStart("P-LHD", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var plan = db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId));
            plan.ApplyWorkflow = false; db.Fixup();
            var svc = new HandoverService(db);
            var hs = await svc.IssueSpecialAsync(det, "GC", "KCS", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            plan.ApplyWorkflow = true; db.Fixup();
            var b4 = await svc.IssueSpecialAsync(det, "KCS", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            var b2 = await svc.IssueSpecialAsync(det, "KCS", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC02", "tra NC2");
            Ok(hs.Ok && !b4.Ok && b2.Ok, "T18i KCS giữ hàng đoạn có Taro: trả vào NC04 (sau đoạn) → chặn (Taro chưa làm); trả NC02 được", $"{hs.Error} | {b4.Error} | {b2.Error}");
        }
        {   // vòng 2 L1: HTSP chỉ làm hộ — nhận phiếu ô Hàng lỗi rồi đổi sang Hàng mới cũng bị chặn
            var (db, det) = await LhStart("P-LHE", G4, new[] { ("3", "2T") }, 5, new string[0]);
            var svc = new HandoverService(db);
            var i = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", true, "LOI", "NC01", null, null, null, 1);
            var tid = db.HandoverTransactions.List.Last().HandoverTxId;
            var r = await svc.ReceiveAsync(tid, 0, 1, null, U, toCell: HandoverCell.Moi, toCellReason: "hang tot");
            Ok(i.Ok && !r.Ok && r.Error.Contains("Taro làm hộ"), "T18j HTSP chỉ làm Taro làm hộ: nhận phiếu Hàng lỗi rồi đổi ô sang Hàng mới → chặn (vòng 2 L1)", $"{i.Error} | {r.Error}");
        }
        {   // vòng 3 T2: vụ Taro làm hộ NG trả Gia công → Gia công trả nơi gây lỗi (HTSP ô Hàng lỗi) → HTSP không sửa tại chỗ / không giao vào ô hàng đạt nhóm khác
            var (db, det) = await LhStart("P-LHF", G6, new[] { ("3", "2T"), ("5", "5T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 4, 1);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 1 });
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 1, null, U);
            var tra = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);   // Gia công chuyển vụ về HTSP ô Hàng lỗi (nơi gây lỗi)
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 1, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            var kq = await svc.CreateRepairResultAsync(det, "HTSP", HandoverCell.Loi, cs, 1, 0, null, "sua", U);
            var rk = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            var rg = await svc.IssueByCellAsync(det, "HTSP", "GC", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);
            Ok(f.Ok && tra.Ok && row.CaseHeld(cs, "HTSP", HandoverCell.Loi) == 1 && !kq.Ok && kq.Error.Contains("Taro làm hộ") && !rk.Ok && rk.Error.Contains("Taro làm hộ") && rg.Ok,
               "T18k vụ Taro làm hộ ở HTSP ô Hàng lỗi: sửa tại HTSP → chặn; giao KCS ô Hàng lỗi đã xử lý → chặn; giao trả Gia công ô Hàng lỗi → được (vòng 3 T2)", $"{f.Error} | {tra.Error} | {kq.Error} | {rk.Error} | {rg.Error}");
        }
        {   // vòng 3 T1: hàng đoạn không Taro (NC05) đang ở HTSP — dòng form LAMHO có số (trả vào NC06), không bị khoá 0
            var (db, det) = await LhStart("P-LHG", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 5);
            await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 5, 0, U);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC04", null, "lam ho NC05");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            var pos = HandoverForm.FormPositions(row, "HTSP", true).Single(p => p.Id == "LAMHO");
            var sv = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Tot, Pos = "LAMHO", Action = HandoverForm.AGiao, ToGroup = "GC", ToNC = "NC06", Qty = 5 });
            Ok(pos.Have == 5 && sv.Ok, "T18l hàng đoạn NC05 (không Taro) ở HTSP: dòng LAMHO có 5, trả NC06 qua form được (vòng 3 T1 — trước: dòng có 0, khoá)", $"{pos.Have} | {sv.Error}");
        }
    }

    // [T19] [LAMHO-SUA-MA-VU 2026-11-07] Sửa dòng WTS Taro NG làm hộ đổi mã / NC sang ĐOẠN máy loại trừ khác: NC Gia công làm tiếp của vụ (K2, sổ tính
    //   HelpFromNc theo đoạn của mã) đổi theo → vụ đã đi phiếu thì chặn; chưa đi thì cho (sổ tự theo). PO NC01 → NC02 → NC03 (H04) → NC04 → NC05 (H04) → NC06:
    //   Taro 2T ở NC 3 (đoạn NC03, làm tiếp NC02), 5T ở NC 5 (đoạn NC05, làm tiếp NC04). Bản becb81e: T19a SAI (lưu được, NC làm tiếp nhảy NC02 → NC04).
    //   Nguồn: CLAUDE (rà Gói 7 vòng 2, sổ dòng LAMHO-SUA-MA-VU); Hùng 07/11 22:38 giao Gói 8.
    static async Task LamHoSuaMaVu()
    {
        Console.WriteLine("[T19] [LAMHO-SUA-MA-VU] sửa dòng WTS Taro NG làm hộ sang đoạn khác: vụ đã đi → chặn; chưa đi → được, NC làm tiếp theo đoạn mới");
        var G6 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4"), ("NC05", "H04"), ("NC06", "M6") };
        async Task<(AppDbContext db, int det, long ngLog, long cs)> Setup(string partNo)
        {
            var (db, det) = await LhStart(partNo, G6, new[] { ("3", "2T"), ("5", "5T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho NC03");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 4);
            var ng = await Taro(db, det, "2T", "3", 0, 1);                     // dòng riêng: NG 1 → vụ Taro làm hộ đoạn NC03
            await svc.IssueSpecialAsync(det, "HTSP", "GC", 4, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 4, 0, null, U);
            await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 4, 0, U);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 4, U, HandoverPurpose.HelpSend, "NC04", null, "lam ho NC05");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 4, 0, null, U);
            return (db, det, ng.LogId!.Value, db.WtsProductionLogs.List.Single(w => w.WtsLogId == ng.LogId).NgCaseId!.Value);
        }
        {   // vụ đã trả về Gia công (đi phiếu) → đổi dòng NG sang 5T NC 5 bị chặn, sổ giữ NC làm tiếp NC02
            var (db, det, lid, cs) = await Setup("P-LHS1");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 1 });
            var e = await WtsSvcHelp.SaveAsync(db, det, "TARO", null, "5T", 0, 1, U, 1, keepCase: cs, editLogId: lid, stepNc: "5");
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(f.Ok && !e.Ok && (e.Err ?? "").Contains("NC Gia công làm tiếp") && HandoverForm.CaseNextNc(row, cs, "GC") == "NC02"
               && !db.WtsProductionLogs.List.Single(w => w.WtsLogId == lid).IsVoided,
               "T19a vụ Taro làm hộ đã trả về Gia công: sửa dòng NG 2T NC 3 → 5T NC 5 bị chặn, dòng cũ giữ, NC làm tiếp vẫn NC02", $"{f.Error} | {e.Err}");
            var e2 = await WtsSvcHelp.SaveAsync(db, det, "TARO", null, "2T", 0, 1, U, 1, keepCase: cs, editLogId: lid, stepNc: "3");
            Ok(e2.Ok, "T19b cùng vụ, sửa dòng giữ mã / NC (cùng đoạn) → được", e2.Err);
        }
        {   // vụ chưa đi phiếu → đổi được, sổ tính NC làm tiếp theo đoạn mới (NC04)
            var (db, det, lid, cs) = await Setup("P-LHS2");
            var led = new HandoverLedgerService(db);
            var e = await WtsSvcHelp.SaveAsync(db, det, "TARO", null, "5T", 0, 1, U, 1, keepCase: cs, editLogId: lid, stepNc: "5");
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(e.Ok && HandoverForm.CaseNextNc(row, cs, "GC") == "NC04", "T19c vụ chưa đi phiếu: sửa dòng NG 2T NC 3 → 5T NC 5 được, NC làm tiếp theo đoạn mới = NC04", $"{e.Err} | {HandoverForm.CaseNextNc(row, cs, "GC")}");
        }
        {   // rà độc lập Gói 8 (Trung-1): Workflow OFF, vụ Taro làm hộ đã trả về Gia công → sửa dòng NG sang Bavia (mất đoạn làm hộ).
            //   [GOI9-OFF-CANHBAO 2026-11-08] Hùng 08/11 07:54 chốt OFF chỉ cảnh báo → đáp án đổi: lưu được + cảnh báo NC làm tiếp đổi (trước Gói 9: chặn).
            var (db, det) = await LhStart("P-LHS3", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1, wfOff: true);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho NC03");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var ng = await Taro(db, det, "2T", "3", 0, 1);
            var lid = ng.LogId!.Value; var cs = db.WtsProductionLogs.List.Single(w => w.WtsLogId == lid).NgCaseId!.Value;
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 1 });
            var e = await WtsSvcHelp.SaveWAsync(db, det, "BAVIA", null, "B1", 0, 1, U, 1, keepCase: cs, editLogId: lid);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(f.Ok && e.Ok && (e.Warn ?? "").Contains(NgCaseNo.Format(cs) + " (Taro làm hộ) đã đi phiếu — NC Gia công làm tiếp của vụ đổi NC02 → ")
               && (e.Warn ?? "").EndsWith("Workflow OFF nên vẫn lưu — kiểm lại số liệu.") && db.WtsProductionLogs.List.Single(w => w.WtsLogId == lid).IsVoided,
               "T19d Workflow OFF: sửa dòng NG Taro làm hộ (vụ đã trả về Gia công) sang Bavia B1 → LƯU ĐƯỢC + cảnh báo NC làm tiếp đổi (Hùng 08/11 07:54; trước: chặn)", $"{f.Error} | {e.Err} | {e.Warn}");
        }
        {   // [GOI9-OFF-CANHBAO] T19e: cùng thao tác T19d nhưng nhóm có dòng thứ 2 lỗi (vượt SL PO) → cả nhóm không lưu → KHÔNG được để cảnh báo trên dòng (chỉ gắn sau Commit; đột biến M6)
            var (db, det) = await LhStart("P-LHS4", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1, wfOff: true);
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho NC03");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            var ng = await Taro(db, det, "2T", "3", 0, 1);
            var lid = ng.LogId!.Value; var cs = db.WtsProductionLogs.List.Single(w => w.WtsLogId == lid).NgCaseId!.Value;
            await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 1 });
            var grp = WtsSvcHelp.Build(det, "BAVIA", null, "B1", 0, 1, U, 1, cs, lid);
            var r0 = grp.Rows[0];
            grp.Rows.Add(new WtsSaveService.WtsSaveRow { KhPlanDetailId = det, PO = "PO" + det, StartTime = r0.StartTime.AddMinutes(-3), EndTime = r0.StartTime.AddMinutes(-2), NC = "B1", WtsCode = "B1",
                QtyDone = 500, QtyOk = 500, QtyNg = 0, ActualTimePerPc = 1, ProductionMode = "serial" });
            var res = await new WtsSaveService(db, new HandoverLedgerService(db)).SaveGroupAsync(grp); db.Fixup();
            Ok(!res.Ok && !r0.HasWarning && string.IsNullOrEmpty(r0.WarningMsg) && !db.WtsProductionLogs.List.Single(w => w.WtsLogId == lid).IsVoided,
               "T19e Workflow OFF: nhóm có dòng khác vượt PO → không lưu, dòng đổi đoạn làm hộ KHÔNG mang cảnh báo, dòng cũ giữ", $"{res.ErrorMsg} | {r0.WarningMsg}");
        }
    }

    // [T20] [LAMHO-L2-KCS 2026-11-07] PO mà HTSP chỉ có Taro làm hộ: Gia công giao thẳng KCS; KCS tích "Lỗi công đoạn trước" bỏ trống nơi gây lỗi → nơi gây lỗi
    //   = Gia công (máy chủ HandoverService.GiaoXuLy + trang GiaoXuLyModal dùng HandoverForm.PrevGroup(nhóm, sổ)). PO thường: vẫn HTSP.
    //   Bản becb81e: T20a / T20b SAI (vụ ghi HTSP gây, phiếu không phải Hàng lỗi công đoạn trước về Gia công). Nguồn: CLAUDE (rà độc lập Gói 6 L2).
    static async Task LamHoKcsCause()
    {
        Console.WriteLine("[T20] [LAMHO-L2-KCS] HTSP chỉ Taro làm hộ: KCS báo lỗi công đoạn trước, bỏ trống nơi gây lỗi → Gia công");
        var G4 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") };
        var (db, det) = await LhStart("P-LHK1", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
        var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
        await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        await Taro(db, det, "2T", "3", 5);
        await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 5, 0, U);
        await svc.IssueByCellAsync(det, "GC", "KCS", 5, U, "MOI", false, "MOI");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        var row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(HandoverForm.PrevGroup("KCS", row) == "GC" && HandoverForm.PrevGroup("HTSP", row) == "GC" && HandoverForm.PrevGroup("PKG", row) == "KCS",
           "T20a nhóm trước theo PO: KCS ← Gia công (HTSP chỉ làm hộ); HTSP ← Gia công, Đóng gói ← KCS giữ nguyên", HandoverForm.PrevGroup("KCS", row));
        // [CAUSE-BAT-BUOC 2026-11-10] bỏ trống nơi gây lỗi nay bị chặn (không lấy nhóm trước) → kiểm chặn + chọn tay. Nguồn: HÙNG 10/11 16:52
        int t0 = db.HandoverTransactions.List.Count;
        var f0 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = null,
                                                               CatId = 1, Action = HandoverForm.AGiao, Purpose = HandoverForm.PTra, ToGroup = "GC", Qty = 1 });
        Ok(!f0.Ok && f0.Error.Contains("nơi gây lỗi") && db.HandoverTransactions.List.Count == t0, "T20b0 [CAUSE-BAT-BUOC] KCS tích Lỗi công đoạn trước, bỏ trống nơi gây lỗi → chặn, không phiếu", f0.Error);
        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "GC",
                                                               CatId = 1, Action = HandoverForm.AGiao, Purpose = HandoverForm.PTra, ToGroup = "GC", Qty = 1 });
        var tx = db.HandoverTransactions.List.Last();
        var cs = tx.NgCaseId == null ? null : db.NgCases.List.FirstOrDefault(c => c.NgCaseId == tx.NgCaseId);
        Ok(f.Ok && tx.Purpose == HandoverPurpose.NgReturn && tx.ToGroupCode == "GC" && cs?.CauseGroupCode == "GC",
           "T20b KCS lỗi công đoạn trước, chọn Gia công gây, trả Gia công → phiếu Hàng lỗi công đoạn trước về Gia công, vụ ghi Gia công gây",
           $"{f.Error} | {tx.Purpose} → {tx.ToGroupCode} · do {cs?.CauseGroupCode}");
        {   // PO thường (HTSP có mã chính không làm hộ): KCS ← HTSP như cũ
            var (db2, det2) = await LhStart("P-LHK2", G4, new[] { ("3", "2T"), ("T9", "9T") }, 5, new[] { "NC01" });
            var row2 = (await new HandoverLedgerService(db2).GetLedgerForDetailAsync(det2))!;
            Ok(HandoverForm.PrevGroup("KCS", row2) == "HTSP", "T20c PO HTSP có mã thường (không chỉ làm hộ): nhóm trước của KCS vẫn HTSP", HandoverForm.PrevGroup("KCS", row2));
        }
    }

    // [T21] [LAMHO-WTS-DSPO][LAMHO-B-CHU 2026-11-07] Thử live PO TEST-0711-TARO: (a) HTSP chỉ nhận hàng giao theo NC cho Taro làm hộ → trang WTS phải hiện PO
    //   (HandoverLedgerService.HasWtsInput — trước lọc theo Nhận sản xuất = 0 nên ẩn); (b) dòng B lần trả / nhận hàng làm hộ bị lỗi không ghi "NG … trả ngay".
    //   Bản becb81e: T21b SAI (chữ cũ); T21a không có hàm (phần trang kiểm ở harness drive_g8.py). Nguồn: CLAUDE (thử live 07/11 22:4x).
    static async Task LamHoTrang()
    {
        Console.WriteLine("[T21] [LAMHO-WTS-DSPO][LAMHO-B-CHU] HTSP chỉ có hàng làm hộ: PO có hàng vào để ghi WTS; dòng B trả / nhận hàng làm hộ bị lỗi đúng chữ");
        var G4 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") };
        var (db, det) = await LhStart("P-LHT1", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
        var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
        var row0 = (await led.GetLedgerForDetailAsync(det))!;
        await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        var row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(!HandoverLedgerService.HasWtsInput(row0, "HTSP") && row.G("HTSP").NhanSanXuat == 0 && HandoverLedgerService.HasWtsInput(row, "HTSP") && HandoverLedgerService.HasWtsInput(row, "GC"),
           "T21a HTSP nhận 5 giao theo NC (Taro làm hộ), Nhận sản xuất 0 → vẫn có hàng vào ghi WTS (trước khi nhận: chưa)", $"{row.G("HTSP").NhanSanXuat}");
        await Taro(db, det, "2T", "3", 3, 2);
        var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 2 });
        var tid = db.HandoverTransactions.List.Last().HandoverTxId;
        await svc.ReceiveAsync(tid, 0, 2, null, U);
        var steps = HandoverLedgerService.ComputeSteps((await led.GetInputForDetailAsync(det))!);
        var nhan = steps.LastOrDefault(x => x.Kind == "NHAN" && x.Text.Contains("phiếu #" + tid))?.Text ?? "";
        Ok(f.Ok && nhan.Contains("hàng làm hộ bị lỗi") && nhan.Contains("ô Hàng lỗi") && !nhan.Contains("trả ngay"),
           "T21b dòng B Gia công nhận hàng làm hộ bị lỗi: \"nhận 2 hàng làm hộ bị lỗi · ô Hàng lỗi (cùng vụ)\", không ghi \"NG 2 trả ngay\"", nhan);
        Ok(steps.Any(x => x.Text.Contains("trả hàng làm hộ bị lỗi 2")), "T21c dòng B HTSP lập phiếu: \"trả hàng làm hộ bị lỗi 2 → Gia công ô Hàng lỗi (cùng vụ)\"",
           string.Join(" | ", steps.Where(x => x.Text.Contains("HTSP tr")).Select(x => x.Text)));
    }

    // [T22] [LAMHO-NHO-SUA 2026-11-08] Vụ Taro làm hộ bị lỗi chỉ Gia công sửa → không gửi vào ô Hàng sửa nhóm khác (lập phiếu, form, nhận đổi ô, phiếu cũ
    //   đã chỉ định ô Hàng sửa). Ô Hàng lỗi nhóm khác vẫn được; vụ thường vẫn gửi nhờ sửa được. Bản a32c59a: T22a / T22b / T22c / T22d SAI (lưu được → đường cụt).
    //   Nguồn: CLAUDE (kiem trạm Gói 9 seed 23980 PO19, sổ LAMHO-NHO-SUA); Hùng 08/11 11:24 OK Gói 10.
    static async Task LamHoNhoSua()
    {
        Console.WriteLine("[T22] [LAMHO-NHO-SUA] vụ Taro làm hộ bị lỗi: không gửi vào ô Hàng sửa nhóm khác Gia công (đường cụt)");
        var G4 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") };
        async Task<(AppDbContext db, int det, long cs)> Setup(string partNo)
        {
            var (db, det) = await LhStart(partNo, G4, new[] { ("3", "2T"), ("T9", "9T") }, 5, new[] { "NC01", "NC02" });
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 3, 2);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
            await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 2 });
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 2, null, U);   // Gia công giữ vụ ở ô Hàng lỗi
            return (db, det, cs);
        }
        {
            var (db, det, cs) = await Setup("P-LHN1");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            int n0 = db.HandoverTransactions.List.Count;
            var a = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            var k = await svc.IssueByCellAsync(det, "GC", "KCS", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            Ok(!a.Ok && a.Error.Contains("chỉ Gia công sửa") && !k.Ok && k.Error.Contains("chỉ Gia công sửa") && db.HandoverTransactions.List.Count == n0,
               "T22a Gia công gửi vụ làm hộ vào ô Hàng sửa HTSP / KCS → chặn, không phiếu nào được lập", $"{a.Error} | {k.Error}");
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs,
                                                                   Action = HandoverForm.AGiao, Purpose = HandoverForm.PNho, ToGroup = "HTSP", Qty = 1 });
            Ok(!f.Ok && f.Error.Contains("chỉ Gia công sửa") && db.HandoverTransactions.List.Count == n0, "T22b form \"Giao / xử lý hàng\": Gia công gửi nhờ HTSP sửa vụ làm hộ → chặn", f.Error);
            var t = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);   // ô Hàng lỗi: vẫn được
            var tid = db.HandoverTransactions.List.Last().HandoverTxId;
            var r1 = await svc.ReceiveAsync(tid, 1, 0, null, U, toCell: HandoverCell.Sua, toCellReason: "sua giup");   // ô Hàng sửa: số chiếc nhận ghi ở số đạt
            var r2 = await svc.ReceiveAsync(tid, 0, 1, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(t.Ok && !r1.Ok && r1.Error.Contains("chỉ Gia công sửa") && r2.Ok && row.CaseHeld(cs, "HTSP", HandoverCell.Loi) == 1 && row.CaseHeld(cs, "HTSP", HandoverCell.Sua) == 0,
               "T22c giao HTSP ô Hàng lỗi được; HTSP nhận đổi ô sang Hàng sửa → chặn; nhận ô Hàng lỗi → được (vụ ở HTSP ô Hàng lỗi 1)", $"{t.Error} | {r1.Error} | {r2.Error}");
            var gs = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs,
                                                                    Action = HandoverForm.ASua, Pass = 1, Notes = "sua tai GC" });
            Ok(gs.Ok, "T22e Gia công sửa tại nhóm vụ làm hộ (chiếc còn ở Gia công) → được", gs.Error);
        }
        {   // phiếu cũ (lập trước Gói 10) đã chỉ định ô Hàng sửa: dựng phiếu ô Hàng lỗi rồi đổi ToCell = SUA trong DB giả như dữ liệu cũ
            var (db, det, cs) = await Setup("P-LHN2");
            var svc = new HandoverService(db);
            await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);
            var tx = db.HandoverTransactions.List.Last(); tx.ToCell = HandoverCell.Sua; tx.Purpose = HandoverPurpose.RepairSend; db.Fixup();
            var r1 = await svc.ReceiveAsync(tx.HandoverTxId, 1, 0, null, U);
            var r2 = await svc.ReceiveAsync(tx.HandoverTxId, 0, 1, null, U, toCell: HandoverCell.Loi, toCellReason: "lam ho chi GC sua");
            Ok(!r1.Ok && r1.Error.Contains("chỉ Gia công sửa") && r1.Error.Contains("nhận vào ô Hàng lỗi") && r2.Ok,
               "T22d phiếu cũ chỉ định ô Hàng sửa HTSP: nhận như phiếu → chặn, lời báo chỉ đường; đổi ô Hàng lỗi (ghi lý do) → được", $"{r1.Error} | {r2.Error}");
        }
        {   // đối chứng: vụ thường (Gia công WTS NG) vẫn gửi nhờ HTSP sửa được
            var (db, det) = await LhStart("P-LHN3", G4, new[] { ("3", "2T"), ("T9", "9T") }, 5, new string[0]);
            await WtsSvcHelp.SaveAsync(db, det, "GC", "NC01", null, 4, 1, U, 1);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
            var a = await new HandoverService(db).IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            Ok(a.Ok, "T22f đối chứng: vụ thường của Gia công → gửi nhờ HTSP sửa (ô Hàng sửa) vẫn được", a.Error);
        }
    }

    // [T23] [GOI8-THAP-E 2026-11-08] PO không có công đoạn HTSP (Part không khai Taro / Bavia / Rửa): nhóm trước của KCS = Gia công (nơi gây lỗi mặc định khi KCS tích
    //   "Lỗi công đoạn trước" bỏ trống), nhóm kế tiếp của Gia công trên form = KCS. Bản a32c59a: T23a / T23b SAI (vẫn HTSP). Nguồn: CLAUDE (sổ GOI8-THAP (e)).
    static async Task KhongHtsp()
    {
        Console.WriteLine("[T23] [GOI8-THAP-E] PO không có công đoạn HTSP: KCS ← Gia công, Gia công → KCS (mặc định form)");
        var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); WtsSvcHelp.Reset();
        var pid = await ChuoiHelp.BuildPartAsync(db, "P-NOHT", new ChuoiHelp.Shape { Gc = 2, DongDang = false, DuPhong = false, Taro = 0, Bavia = 0, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
        var det = (await ChuoiHelp.CreateKhAsync(db, pid, "P-NOHT", new decimal[] { 5 }, "PO-NOHT"))[0];
        var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
        await new KhoVatLieuService(db, new UserService(null)).SaveKhoInputAsync(det, DateTime.Now, 5, "OVL", "A1", null, null, null, "phoi", U);
        await svc.IssueByCellAsync(det, "KHO", "GC", 5, U, "MOI", false, "MOI");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        await WtsSvcHelp.SaveAsync(db, det, "GC", "NC01", null, 5, 0, U);
        await WtsSvcHelp.SaveAsync(db, det, "GC", "NC02", null, 5, 0, U);
        await svc.IssueByCellAsync(det, "GC", "KCS", 5, U, "MOI", false, "MOI");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        var row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(!row.G("HTSP").Steps.Any() && HandoverForm.PrevGroup("KCS", row) == "GC" && HandoverForm.NextGroup("GC", row) == "KCS"
           && HandoverForm.PrevGroup("PKG", row) == "KCS" && HandoverForm.NextGroup("KHO", row) == "GC",
           "T23a PO không có công đoạn HTSP: nhóm trước KCS = Gia công, nhóm kế Gia công = KCS (Đóng gói ← KCS, Kho → Gia công giữ nguyên)",
           $"{HandoverForm.PrevGroup("KCS", row)} / {HandoverForm.NextGroup("GC", row)}");
        // [CAUSE-BAT-BUOC 2026-11-10] bỏ trống nơi gây lỗi nay bị chặn (không lấy nhóm trước) → kiểm chặn + chọn tay. Nguồn: HÙNG 10/11 16:52
        int t0 = db.HandoverTransactions.List.Count;
        var f0 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = null,
                                                               CatId = 1, Action = HandoverForm.AGiao, Purpose = HandoverForm.PTra, ToGroup = "GC", Qty = 1 });
        Ok(!f0.Ok && f0.Error.Contains("nơi gây lỗi") && db.HandoverTransactions.List.Count == t0, "T23b0 [CAUSE-BAT-BUOC] PO không HTSP: KCS bỏ trống nơi gây lỗi → chặn", f0.Error);
        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "GC",
                                                               CatId = 1, Action = HandoverForm.AGiao, Purpose = HandoverForm.PTra, ToGroup = "GC", Qty = 1 });
        var tx = db.HandoverTransactions.List.Last();
        var cs = tx.NgCaseId == null ? null : db.NgCases.List.FirstOrDefault(c => c.NgCaseId == tx.NgCaseId);
        Ok(f.Ok && tx.Purpose == HandoverPurpose.NgReturn && cs?.CauseGroupCode == "GC",
           "T23b KCS lỗi công đoạn trước, chọn Gia công gây → vụ ghi Gia công gây", $"{f.Error} | {tx.Purpose} · do {cs?.CauseGroupCode}");
        await KhongSnapshotHtspThat();
    }

    // [T23c] [GOI8-THAP-E rà độc lập Gói 10 T1] PO cũ CHƯA có snapshot HTSP (dữ liệu trước snapshot) mà HTSP vẫn nhận + làm hàng thật rồi giao KCS: KCS lỗi công đoạn
    //   trước bỏ trống nơi gây → vụ ghi HTSP gây (không phải Gia công); nhóm kế Gia công trên form vẫn HTSP. Bản Gói 10 trước sửa: SAI (Gia công / KCS).
    //   Nguồn: CLAUDE (rà độc lập Gói 10 ca R1).
    static async Task KhongSnapshotHtspThat()
    {
        var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); WtsSvcHelp.Reset();
        var pid = await ChuoiHelp.BuildPartAsync(db, "P-R1", new ChuoiHelp.Shape { Gc = 1, DongDang = false, DuPhong = false, Taro = 0, Bavia = 1, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
        var det = (await ChuoiHelp.CreateKhAsync(db, pid, "P-R1", new decimal[] { 5 }, "PO-R1"))[0];
        db.KhPlanRouteSnapshotBavia.List.RemoveAll(s => s.KhPlanDetailId == det); db.Fixup();   // giả lập PO cũ chưa có snapshot HTSP
        var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
        await new KhoVatLieuService(db, new UserService(null)).SaveKhoInputAsync(det, DateTime.Now, 5, "OVL", "A1", null, null, null, "phoi", U);
        await svc.IssueByCellAsync(det, "KHO", "GC", 5, U, "MOI", false, "MOI"); await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        await WtsSvcHelp.SaveAsync(db, det, "GC", "NC01", null, 5, 0, U);
        var r1 = await svc.IssueByCellAsync(det, "GC", "HTSP", 5, U, "MOI", false, "MOI");
        var rowP = (await led.GetLedgerForDetailAsync(det))!;   // [T23d] (rà độc lập Gói 10 vòng 2) HTSP chưa bấm Nhận: phiếu sau của Gia công vẫn mặc định HTSP
        Ok(r1.Ok && rowP.G("HTSP").ChoNhan == 5 && HandoverForm.NextGroup("GC", rowP) == "HTSP",
           "T23d PO chưa có snapshot HTSP, Gia công vừa giao HTSP 5 (chờ nhận): nhóm kế Gia công trên form = HTSP", $"{r1.Error} | chờ {rowP.G("HTSP").ChoNhan} · {HandoverForm.NextGroup("GC", rowP)}");
        await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        await WtsSvcHelp.SaveAsync(db, det, "BAVIA", null, "B1", 5, 0, U);
        var r2 = await svc.IssueByCellAsync(det, "HTSP", "KCS", 5, U, "MOI", false, "MOI"); await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
        var row = (await led.GetLedgerForDetailAsync(det))!;
        Ok(r1.Ok && r2.Ok && !row.G("HTSP").Steps.Any() && row.G("HTSP").NhanSanXuat == 5 && !HandoverForm.HtspNoOwnWork(row)
           && HandoverForm.PrevGroup("KCS", row) == "HTSP" && HandoverForm.NextGroup("GC", row) == "HTSP",
           "T23c PO chưa có snapshot HTSP nhưng HTSP đã nhận làm 5: nhóm trước KCS = HTSP, nhóm kế Gia công = HTSP (không coi là PO không có HTSP)",
           $"{r1.Error} {r2.Error} | steps {row.G("HTSP").Steps.Count} nhận {row.G("HTSP").NhanSanXuat} | {HandoverForm.PrevGroup("KCS", row)} / {HandoverForm.NextGroup("GC", row)}");
        var n0 = db.NgCases.List.Count;
        // [CAUSE-BAT-BUOC 2026-11-10] bỏ trống nơi gây lỗi nay bị chặn (không lấy nhóm trước) → kiểm chặn + chọn tay. Nguồn: HÙNG 10/11 16:52
        var f0 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "  ",
                                                               CatId = 1, Action = HandoverForm.AGiu, Qty = 1 });
        Ok(!f0.Ok && f0.Error.Contains("nơi gây lỗi") && db.NgCases.List.Count == n0, "T23c0 [CAUSE-BAT-BUOC] KCS giữ lại, nơi gây lỗi chỉ khoảng trắng → chặn, không vụ", f0.Error);
        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "KCS", UserId = U, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "HTSP",
                                                               CatId = 1, Action = HandoverForm.AGiu, Qty = 1 });
        var cs = db.NgCases.List.Count > n0 ? db.NgCases.List.Last() : null;
        Ok(f.Ok && cs?.CauseGroupCode == "HTSP",
           "T23c KCS lỗi công đoạn trước chọn HTSP gây → vụ ghi HTSP gây", $"{f.Error} · do {cs?.CauseGroupCode}");
    }

    // [T25] [LAMHO-NHAN-NG 2026-11-08] Vụ sinh lúc ĐẾM NG KHI NHẬN phiếu theo NC (Gia công nhận hàng làm hộ trả về / nhóm làm hộ nhận hàng Gia công giao theo NC):
    //   chiếc thuộc chuỗi Gia công → chỉ Gia công sửa; không vào ô hàng đạt / ô Hàng sửa nhóm khác (như vụ Taro làm hộ NG — TARO-LAMHO-NC / LAMHO-NHO-SUA).
    //   Bản 5d42247 (đo 08/11): vụ thường → HTSP sửa tại chỗ + KCS xác nhận = chiếc vào hàng sản xuất HTSP, hoặc HTSP giao KCS ô Hàng lỗi đã xử lý / Hàng mới,
    //   bỏ qua NC04..NC06 (số PO vẫn cân, sai đường đi) → T25a / T25b / T25d / T25f SAI. Nguồn: CLAUDE (sổ LAMHO-NHAN-NG); Hùng 08/11 16:37 OK.
    static async Task LamHoNhanNg()
    {
        Console.WriteLine("[T25] [LAMHO-NHAN-NG] NG đếm lúc nhận hàng làm hộ (trả về / giao đi theo NC): chỉ Gia công sửa, không vào hàng đạt nhóm khác");
        var G6 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4"), ("NC05", "M5"), ("NC06", "M6") };
        // (1) Gia công nhận hàng Taro làm hộ trả về NC04, đếm NG 1 → phiếu tự lập trả HTSP ô Hàng lỗi (vụ); HTSP có mã riêng (Bavia) để ô hàng đạt nhận được
        async Task<(AppDbContext db, int det, long cs)> TraVe(string partNo, (string nc, string code)[] taros)
        {
            var (db, det) = await LhStart(partNo, G6, taros, 5, new[] { "NC01", "NC02" }, bavia: 1);
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            if (taros.Length > 0) await Taro(db, det, taros[0].code, taros[0].nc, 5, 0);
            var b = await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            var r = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 4, 1, null, U, ngCategoryId: 1);
            var auto = db.HandoverTransactions.List.Last();
            var r2 = await svc.ReceiveAsync(auto.HandoverTxId, 0, 1, null, U);   // HTSP nhận lại phiếu trả NG (ô Hàng lỗi)
            if (!(b.Ok && r.Ok && r2.Ok && auto.NgCaseId != null && auto.Purpose == HandoverPurpose.NgReturn)) throw new Exception($"T25 dựng hỏng: {b.Error} {r.Error} {r2.Error}");
            return (db, det, auto.NgCaseId!.Value);
        }
        {
            var (db, det, cs) = await TraVe("P-LNN1", new[] { ("3", "2T") });
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(row.Cases[cs].IsLamHo && row.Cases[cs].LamHoNhan && row.CaseHeld(cs, "HTSP", HandoverCell.Loi) == 1 && row.Cases[cs].DetectNc == "NC04",
               "T25 tiền đề: Gia công nhận 4 + NG 1 hàng làm hộ trả về NC04 → vụ ở HTSP ô Hàng lỗi, là vụ làm hộ (NG lúc nhận), nơi phát hiện NC04",
               $"IsLamHo {row.Cases[cs].IsLamHo} · HTSP lỗi {row.CaseHeld(cs, "HTSP", HandoverCell.Loi)} · {row.Cases[cs].DetectNc}");
            int nk = db.HandoverRepairResults.List.Count, nt = db.HandoverTransactions.List.Count;
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs, Action = HandoverForm.ASua, Pass = 1, Notes = "sua" });
            Ok(!f.Ok && f.Error.Contains("làm hộ bị lỗi") && f.Error.Contains("sửa ở Gia công") && db.HandoverRepairResults.List.Count == nk,
               "T25a HTSP sửa tại nhóm vụ đó (Kết quả sửa) → chặn: chỉ Gia công sửa (trước: lưu được, KCS xác nhận = chiếc vào hàng sản xuất HTSP)", f.Error);
            var x1 = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            var x2 = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "MOI", null, null, null, null, null, cs);
            var x3 = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            Ok(!x1.Ok && !x2.Ok && !x3.Ok && x1.Error.Contains("làm hộ bị lỗi") && x3.Error.Contains("chỉ Gia công sửa") && db.HandoverTransactions.List.Count == nt,
               "T25b HTSP giao vụ đó sang KCS ô Hàng lỗi đã xử lý / Hàng mới / Hàng sửa → chặn (trước: lưu được, chiếc bỏ qua NC04..NC06)", $"{x1.Error} | {x2.Error} | {x3.Error}");
            var t = await svc.IssueByCellAsync(det, "HTSP", "GC", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);
            var tr = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 1, null, U);
            row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(t.Ok && tr.Ok && row.CaseHeld(cs, "GC", HandoverCell.Loi) == 1 && HandoverForm.CaseNextNc(row, cs) == "NC04",
               "T25c HTSP trả Gia công ô Hàng lỗi → được; Gia công giữ vụ, NC làm tiếp mặc định NC04 (NC đích của phiếu trả)", $"{t.Error} {tr.Error} · {HandoverForm.CaseNextNc(row, cs)}");
            var gs = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs, Action = HandoverForm.ASua, Pass = 1, Notes = "sua tai GC" });
            Ok(gs.Ok && db.HandoverRepairResults.List.Last().ToNC == "NC04", "T25c Gia công sửa tại nhóm → được, làm tiếp NC04", gs.Error);
        }
        {   // [FUZZ-32514 2026-11-23] vụ làm hộ (NG lúc nhận) HTSP gửi Gia công nhờ sửa (ô Hàng sửa) → Gia công "Sửa xong, trả nơi gửi" HTSP / Kho → chặn bằng
            //   luật vụ làm hộ (câu cụ thể, kiểm trước luật chung SUA-QUA-KCS); "Trả lại (chưa sửa được)" HTSP ô Hàng lỗi → được. Nguồn: CLAUDE (sổ FUZZ-32514); HÙNG 23/11 13:03.
            var (db, det, cs) = await TraVe("P-LNN5", new[] { ("3", "2T") });
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var g0 = await svc.IssueByCellAsync(det, "HTSP", "GC", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            var gr = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            int nt = db.HandoverTransactions.List.Count;
            var sx1 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONSUA", CaseId = cs, Action = HandoverForm.ASuaXong, ToGroup = "HTSP", Qty = 1 });
            var sx2 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONSUA", CaseId = cs, Action = HandoverForm.ASuaXong, ToGroup = "KHO", Qty = 1 });
            Ok(g0.Ok && gr.Ok && row.Cases[cs].IsLamHo && row.CaseHeld(cs, "GC", HandoverCell.Sua) == 1
               && !sx1.Ok && sx1.Error.Contains("làm hộ bị lỗi") && sx1.Error.Contains("sửa xong trả về Gia công") && !sx2.Ok && sx2.Error.Contains("làm hộ bị lỗi")
               && db.HandoverTransactions.List.Count == nt,
               "T25h Gia công giữ vụ làm hộ ở ô Hàng sửa (HTSP gửi nhờ) → \"Sửa xong, trả nơi gửi\" HTSP / Kho bị chặn bằng luật vụ làm hộ (câu cụ thể), không ghi gì",
               $"{g0.Error} {gr.Error} sua {row.CaseHeld(cs, "GC", HandoverCell.Sua)} | {sx1.Error} | {sx2.Error}");
            {   // [XXN-3A 2026-12-13] (rà đột biến Y12) vụ làm hộ ở ô Hàng sửa Gia công: 3a "Sửa xong — chờ XXN" (tự trả nơi báo lỗi) → chặn, theo luật làm hộ
                int nk = db.HandoverRepairResults.List.Count;
                var a3 = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONSUA", CaseId = cs, Action = HandoverForm.AXxn, XxnOpt = HandoverForm.XxnSauA, Qty = 1 });
                Ok(!a3.Ok && a3.Error.Contains("theo luật làm hộ") && db.HandoverRepairResults.List.Count == nk && db.HandoverTransactions.List.Count == nt,
                   "T25h-XXN Gia công giữ vụ làm hộ ở ô Hàng sửa → mục XXN 3a bị chặn (luật làm hộ), không ghi gì", a3.Error);
            }
            var tl = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONSUA", CaseId = cs, Action = HandoverForm.ATraLai, ToGroup = "HTSP", Qty = 1 });
            Ok(tl.Ok && db.HandoverTransactions.List.Last().ToCell == HandoverCell.Loi, "T25h đối chứng: \"Trả lại\" HTSP ô Hàng lỗi (cùng vụ) → được", tl.Error);
        }
        {   // làm hộ N3 không phải Taro (HTSP làm NC03 máy loại trừ, PO không có mã Taro ở đó): cùng luật
            var (db, det, cs) = await TraVe("P-LNN2", new (string, string)[0]);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            var x = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            Ok(row.Cases[cs].IsLamHo && !x.Ok && x.Error.Contains("làm hộ bị lỗi — NG lúc nhận"), "T25d làm hộ không Taro (N3 thường): vụ NG lúc nhận cũng chỉ Gia công sửa — giao KCS ô Hàng lỗi đã xử lý → chặn", x.Error);
        }
        {   // (2) nhóm làm hộ nhận hàng Gia công giao theo NC, đếm NG 1 → trả Gia công ô Hàng lỗi; Gia công "sửa xong trả nơi gửi" HTSP ô Hàng lỗi đã xử lý → chặn
            var (db, det) = await LhStart("P-LNN3", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 4, 1, null, U, ngCategoryId: 1);
            var auto = db.HandoverTransactions.List.Last(); var cs = auto.NgCaseId!.Value;
            await svc.ReceiveAsync(auto.HandoverTxId, 0, 1, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            var x = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            var s = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            Ok(row.Cases[cs].IsLamHo && row.CaseHeld(cs, "GC", HandoverCell.Loi) == 1 && !x.Ok && !s.Ok,
               "T25e HTSP đếm NG 1 lúc nhận hàng Gia công giao theo NC → vụ về Gia công; Gia công giao HTSP ô Hàng lỗi đã xử lý / Hàng sửa → chặn", $"{x.Error} | {s.Error}");
            var gs = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "GC", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs, Action = HandoverForm.ASua, Pass = 1, Notes = "sua" });
            Ok(gs.Ok && db.HandoverRepairResults.List.Last().ToNC == "NC02", "T25f Gia công sửa tại nhóm → được, NC làm tiếp mặc định NC02 (làm lại NC giao theo NC — NC03 máy loại trừ)",
               $"{gs.Error} · {db.HandoverRepairResults.List.LastOrDefault()?.ToNC}");
        }
        {   // đối chứng: phiếu Gia công → HTSP hàng mới (không theo NC), HTSP đếm NG lúc nhận → vụ thường, HTSP vẫn sửa / giao như cũ
            var (db, det) = await LhStart("P-LNN4", new[] { ("NC01", "M1"), ("NC02", "M2") }, new[] { ("T1", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var row0 = (await led.GetLedgerForDetailAsync(det))!;
            var i = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "MOI", false, "MOI");
            var r = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 1, null, U, ngCategoryId: 1);
            var auto = db.HandoverTransactions.List.Last();
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(i.Ok && r.Ok && auto.NgCaseId is long c0 && !row.Cases[c0].IsLamHo, "T25g đối chứng: NG lúc nhận phiếu hàng mới (không theo NC) → vụ thường (không phải vụ làm hộ)", $"{i.Error} {r.Error}");
        }
    }

    // [T24] [OKBO-NG-CHEO 2026-11-08] GHI NHỚ hành vi hiện tại (sổ đếm theo SỐ, không theo từng chiếc — giới hạn mô hình, chờ Hùng chốt có đổi luật N5 không):
    //   HTSP nhận 2, mã 3T + 4T. A: 3T đạt rồi 4T hỏng; B: 4T đạt → OK HTSP 1 dù chưa chiếc nào xong đủ (không phân biệt được với ca B làm đủ, A hỏng 4T trước 3T).
    //   B tiếp 3T hỏng: Workflow ON chặn (vượt Chưa làm 0); OFF lưu được, Chưa làm −1 + cảnh báo ô âm. Kịch bản này để mọi thay đổi cách tính phải có chủ đích.
    //   Nguồn: CLAUDE (sổ OKBO-NG-CHEO, đo 08/11 trên 5d42247).
    static async Task OkBoNgCheo()
    {
        Console.WriteLine("[T24] [OKBO-NG-CHEO] NG chéo mã (ghi nhớ — sổ đếm theo số): OK HTSP = OK nhỏ nhất các mã");
        foreach (var wf in new[] { true, false })
        {
            var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); WtsSvcHelp.Reset();
            var pid = await ChuoiHelp.BuildPartAsync(db, "P-CHEO" + wf, new ChuoiHelp.Shape { Gc = 1, DongDang = false, DuPhong = false, Taro = 2, Bavia = 0, Rua = 0, Kcs = 1, Pkg = 0, Prep = false });
            var det = (await ChuoiHelp.CreateKhAsync(db, pid, "P-CHEO" + wf, new decimal[] { 2 }, "PO-CHEO" + wf, wf))[0];
            await Feed(db, det, 2);
            var led = new HandoverLedgerService(db);
            var a1 = await Taro(db, det, "3T", null, 1, 0); var a2 = await Taro(db, det, "4T", null, 0, 1); var b1 = await Taro(db, det, "4T", null, 1, 0);
            var g = (await led.GetLedgerForDetailAsync(det))!.G("HTSP");
            var b2 = await Taro(db, det, "3T", null, 0, 1);
            var g2 = (await led.GetLedgerForDetailAsync(det))!.G("HTSP");
            if (wf)
                Ok(a1.Ok && a2.Ok && b1.Ok && g.DaLam == 1 && g.NgCuoi == 1 && g.ChuaLam == 0 && !b2.Ok && (b2.Err ?? "").Contains("vượt Chưa làm 0") && g2.ChuaLam == 0,
                   "T24a Workflow ON: sau 3 dòng OK HTSP 1 · NG 1 · Chưa làm 0; dòng B 3T NG 1 bị chặn (vượt Chưa làm 0)", $"{g.DaLam}/{g.NgCuoi}/{g.ChuaLam} · {b2.Err}");
            else
                Ok(b2.Ok && g2.DaLam == 1 && g2.NgCuoi == 2 && g2.ChuaLam == -1,
                   "T24b Workflow OFF: dòng B 3T NG 1 lưu được → OK HTSP 1 · NG 2 · Chưa làm −1 (ô âm, họ tự cân)", $"{b2.Err} · {g2.DaLam}/{g2.NgCuoi}/{g2.ChuaLam}");
        }
    }

    // [T28] [WTS-3T-BAO 2026-11-12] mã gộp đã hết chỗ vì các chiếc đã làm mã lẻ trong bộ: trước báo "chưa nhận hàng" (Locked, Nhận vào 0) dù HTSP đã nhận
    //   (khách test 12/11 TH9). Nay: không khoá, báo "vượt Chưa làm 0" + câu giải thích ghi tiếp mã lẻ còn thiếu; số trần giữ nguyên.
    //   Nguồn: KHÁCH 12/11 (sheet test giao nhận TH9); HÙNG 12/11 17:50.
    static async Task GopBao()
    {
        Console.WriteLine("[T28] [WTS-3T-BAO] mã gộp 3T: chiếc đã làm mã lẻ → báo đúng (không \"chưa nhận hàng\"), số trần giữ nguyên");
        var db = new AppDbContext(); ChuoiHelp.SeedBase(db, exclH04: false); SeedGop(db); WtsSvcHelp.Reset();
        var pid = await BuildPart(db, "P-T28");
        var d = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 10 }, "PO-T28"))[0];
        await Feed(db, d, 10);
        var led = new HandoverLedgerService(db);
        var s1 = await Taro(db, d, "3T1", "3", 10); var s2 = await Taro(db, d, "3T2", "3", 10); var s3 = await Taro(db, d, "3T3", "3", 7);
        var row = (await led.GetLedgerForDetailAsync(d))!;
        var g3 = L(row, "3T (NC 3)")!;
        var cap = HandoverLedgerService.WtsCap(row, "TARO", "3T (NC 3)");
        // tay: vào 10, 3T OK 0 · mã lẻ đã làm max(10, 10, 7) = 10 → 3T chờ 0; In dòng gộp = 0 (trước: Locked) · GopDone 10 · 3T3 còn 3
        Ok(s1.Ok && s2.Ok && s3.Ok && g3.Waiting == 0 && g3.GopDone == 10 && cap.Max == 0 && !cap.Locked && cap.Hint.Contains("3T1 + 3T2 + 3T3") && cap.Hint.Contains("10 chiếc đã làm mã lẻ") && cap.Hint.Contains("(3T3 thiếu 3)"),
           "T28a 3T1 = 10, 3T2 = 10, 3T3 = 7: trần 3T (NC 3) = 0 (giữ), KHÔNG khoá, câu giải thích nêu bộ + chỉ 3T3 thiếu 3",
           $"{s1.Err} {s2.Err} {s3.Err} · chờ {g3.Waiting} · GopDone {g3.GopDone} · Max {cap.Max} Locked {cap.Locked} · {cap.Hint}");
        var terms = string.Join(" | ", cap.Explain.Terms.Select(t => $"{t.Label}:{t.Sign * t.Value}"));
        Ok(cap.Explain.Terms.Sum(t => t.Sign * t.Value) == cap.Explain.Result && cap.Explain.Result == 0 && terms.Contains("Nhận vào bộ:10") && terms.Contains("chiếc đã làm mã lẻ trong bộ:-10"),
           "T28b phép tính: Nhận vào bộ 10 − đã ghi OK 0 − NG 0 − chiếc đã làm mã lẻ 10 = còn 0 (cộng đúng)", terms);
        int n0 = db.WtsProductionLogs.List.Count;
        var x = await Taro(db, d, "3T", "3", 1);
        Ok(!x.Ok && db.WtsProductionLogs.List.Count == n0 && (x.Err ?? "").Contains("vượt Chưa làm 0") && !(x.Err ?? "").Contains("chưa nhận hàng") && (x.Err ?? "").Contains("ghi tiếp mã lẻ còn thiếu"),
           "T28c ghi 3T NC 3 = 1 → vẫn chặn (số giữ), lời báo \"vượt Chưa làm 0 … ghi tiếp mã lẻ còn thiếu\" (trước: \"chưa nhận hàng\")", x.Err);
        var y = await Taro(db, d, "3T3", "3", 3);
        row = (await led.GetLedgerForDetailAsync(d))!;
        Ok(y.Ok && L(row, "3T (NC 3)")!.GopDone == 10 && L(row, "3T3 (NC 3)")!.Waiting == 0 && row.Balanced, "T28d ghi tiếp 3T3 = 3 (mã lẻ còn thiếu) → lưu được, cân", y.Err);
        var cd = HandoverLedgerService.WtsCap(row, "TARO", "3T (NC 3)");
        Ok(cd.Hint.Contains("10 chiếc đã làm đủ các mã lẻ trong bộ") && !cd.Hint.Contains("thiếu"), "T28d2 bộ đã đủ → câu giải thích nói đã làm đủ, không nêu mã thiếu", cd.Hint);
        // T28f (rà độc lập Gói 19 Trung 2): HTSP nhận 20, mới 10 chiếc vào bộ — "thiếu" tính trên chiếc đã vào bộ, không phải Chờ của mã lẻ
        var d3 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 20 }, "PO-T28C"))[0];
        await Feed(db, d3, 20);
        var f1 = await Taro(db, d3, "3T1", "3", 10); var f2 = await Taro(db, d3, "3T2", "3", 10); var f3 = await Taro(db, d3, "3T3", "3", 7);
        var c3 = HandoverLedgerService.WtsCap((await led.GetLedgerForDetailAsync(d3))!, "TARO", "3T (NC 3)");
        // tay: 3T chờ = 20 − 0 − max(10, 10, 7) = 10 · thiếu: 3T1 10 − 10 = 0, 3T2 0, 3T3 10 − 7 = 3
        Ok(f1.Ok && f2.Ok && f3.Ok && c3.Max == 10 && !c3.Locked && c3.Hint.Contains("(3T3 thiếu 3)") && !c3.Hint.Contains("3T1 thiếu") && !c3.Hint.Contains("3T2 thiếu"),
           "T28f HTSP nhận 20, bộ đã làm 10 (3T3 = 7): trần 3T 10, câu giải thích chỉ \"3T3 thiếu 3\" (không lấy Chờ 10 / 10 / 13 của mã lẻ)", $"{c3.Max} {c3.Locked} · {c3.Hint}");
        // T28g [G19-3T-NGKHAC 2026-11-12] (ghi nhớ rà độc lập Gói 19 Thấp 1): chiếc NG ở mã lẻ khác → câu "thiếu" nói rõ có thể gồm chiếc đã NG; số trần giữ.
        //   PO 25, HTSP nhận 25 · 3T1 OK 20 NG 5 · 3T2 OK 20 (5 chiếc NG ở 3T1 không làm tiếp được — ghi 3T2 tối đa 20 chiếc còn tốt) · 3T3 OK 10 → GopDone = max(25, 20, 10) = 25
        //   tay: 3T chờ = 25 − 0 − 25 = 0 · thiếu: 3T1 25 − 25 = 0, 3T2 25 − 20 = 5 (đúng 5 chiếc NG ở 3T1), 3T3 25 − 10 = 15; mỗi mã tới min(thiếu, 5) chiếc đã NG ở 3T1
        var d4 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 25 }, "PO-T28G"))[0];
        await Feed(db, d4, 25);
        var g1 = await Taro(db, d4, "3T1", "3", 20, 5); var g2 = await Taro(db, d4, "3T2", "3", 20); var g3b = await Taro(db, d4, "3T3", "3", 10);
        var row4 = (await led.GetLedgerForDetailAsync(d4))!;
        var c4 = HandoverLedgerService.WtsCap(row4, "TARO", "3T (NC 3)");
        var w3 = L(row4, "3T3 (NC 3)")!.Waiting;
        Ok(g1.Ok && g2.Ok && g3b.Ok && c4.Max == 0 && !c4.Locked && c4.Hint.Contains("3T3 thiếu 15, trong đó có thể có tới 5 chiếc đã NG ở 3T1 (NG 5)")
           && c4.Hint.Contains("(3T2 thiếu 5, trong đó có thể có tới 5 chiếc đã NG ở 3T1 (NG 5); 3T3 thiếu 15") && c4.Hint.EndsWith(")). Chiếc đã NG không cần làm tiếp.") && !c4.Hint.Contains("3T1 thiếu") && row4.Balanced,
           "T28g 3T1 OK 20 NG 5, 3T2 20, 3T3 10: trần 3T 0 (giữ), câu \"3T2 thiếu 5, trong đó có thể có tới 5 chiếc đã NG ở 3T1 (NG 5)\" + 3T3 thiếu 15 (cùng ghi chú), không nêu 3T1",
           $"{g1.Err} {g2.Err} {g3b.Err} · Max {c4.Max} · 3T3 chờ {w3} · {c4.Hint}");
        // 3T3 vẫn ghi được 15 (trần sổ không trừ NG mã lẻ khác — số giữ như Gói 19)
        Ok(w3 == 15, "T28g2 trần 3T3 vẫn 15 (chỉ đổi chữ, không đổi số)", $"{w3}");
        int n4 = db.WtsProductionLogs.List.Count;
        var x4 = await Taro(db, d4, "3T", "3", 1);
        Ok(!x4.Ok && db.WtsProductionLogs.List.Count == n4 && (x4.Err ?? "").Contains("vượt Chưa làm 0") && (x4.Err ?? "").Contains("có thể có tới 5 chiếc đã NG ở 3T1 (NG 5)") && (x4.Err ?? "").Contains("Chiếc đã NG không cần làm tiếp."),
           "T28g3 lưu WTS 3T NC 3 = 1 → chặn (số giữ), lời báo máy chủ có câu \"có thể có tới 5 chiếc đã NG ở 3T1\" + \"Chiếc đã NG không cần làm tiếp.\"", x4.Err);
        // T28h (rà độc lập Gói 20 Trung 2): NG ở 2 mã lẻ, mã đang thiếu có NG ở chính nó, nhánh min lấy "thiếu" (thiếu < tổng NG mã khác)
        //   PO 20, HTSP nhận 20 · 3T1 OK 5 NG 5 · 3T2 OK 6 NG 2 · 3T3 OK 9 → GopDone = max(10, 8, 9) = 10 (mỗi lần ghi ≤ Chưa làm nhóm — NG làm giảm Chưa làm)
        //   tay: 3T1 thiếu 0 (không nêu) · 3T2 thiếu 10 − 8 = 2, NG mã khác = 3T1 5 → "tới min(2, 5) = 2 chiếc đã NG ở 3T1 (NG 5)" (KHÔNG nêu NG của chính 3T2)
        //        3T3 thiếu 10 − 9 = 1, NG mã khác 3T1 5 + 3T2 2 = 7 → "tới min(1, 7) = 1 chiếc đã NG ở 3T1 (NG 5) + 3T2 (NG 2)"
        var d5 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 20 }, "PO-T28H"))[0];
        await Feed(db, d5, 20);
        var h1 = await Taro(db, d5, "3T1", "3", 5, 5); var h2 = await Taro(db, d5, "3T2", "3", 6, 2); var h3 = await Taro(db, d5, "3T3", "3", 9);
        var row5 = (await led.GetLedgerForDetailAsync(d5))!;
        var c5 = HandoverLedgerService.WtsCap(row5, "TARO", "3T (NC 3)");
        string Part(string hint, string head) => hint.Contains(head) ? hint.Substring(hint.IndexOf(head)).Split(';')[0] : "";
        var p32 = Part(c5.Hint, "3T2 thiếu"); var p33 = Part(c5.Hint, "3T3 thiếu");
        Ok(h1.Ok && h2.Ok && h3.Ok && row5.Balanced && !c5.Locked && L(row5, "3T (NC 3)")!.GopDone == 10
           && p32.StartsWith("3T2 thiếu 2, trong đó có thể có tới 2 chiếc đã NG ở 3T1 (NG 5)") && !p32.Contains("3T2 (NG")
           && p33.StartsWith("3T3 thiếu 1, trong đó có thể có tới 1 chiếc đã NG ở 3T1 (NG 5) + 3T2 (NG 2)") && !c5.Hint.Contains("3T1 thiếu"),
           "T28h NG ở 2 mã lẻ: \"3T2 thiếu 2, trong đó … tới 2 chiếc đã NG ở 3T1 (NG 5)\" (không nêu NG của chính 3T2), \"3T3 thiếu 1, trong đó … tới 1 chiếc (min) đã NG ở 3T1 (NG 5) + 3T2 (NG 2)\", không nêu 3T1",
           $"{h1.Err} {h2.Err} {h3.Err} · {c5.Hint}");
        // T28i (ca trộn): chỉ 3T1 có NG và chính 3T1 đang thiếu → 3T1 không có ghi chú, 3T3 có; có ghi chú thì nối "; "
        //   PO 20 · 3T1 OK 5 NG 5 · 3T2 OK 15 (≤ Chưa làm 15) → GopDone 15 · 3T1 thiếu 5 (NG mã khác 0) · 3T3 thiếu 15, tới min(15, 5) = 5 chiếc đã NG ở 3T1
        var d6 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 20 }, "PO-T28I"))[0];
        await Feed(db, d6, 20);
        var i1 = await Taro(db, d6, "3T1", "3", 5, 5); var i2 = await Taro(db, d6, "3T2", "3", 15);
        var c6 = HandoverLedgerService.WtsCap((await led.GetLedgerForDetailAsync(d6))!, "TARO", "3T (NC 3)");
        Ok(i1.Ok && i2.Ok && c6.Hint.Contains("(3T1 thiếu 5; 3T3 thiếu 15, trong đó có thể có tới 5 chiếc đã NG ở 3T1 (NG 5)). Chiếc đã NG không cần làm tiếp.") && !c6.Hint.Contains("3T2 thiếu"),
           "T28i ca trộn: 3T1 (mã có NG) thiếu 5 không ghi chú; 3T3 ghi chú NG ở 3T1; nối bằng \"; \"", $"{i1.Err} {i2.Err} · {c6.Hint}");
        // T28j: 2 mã thiếu, không NG → nối ", " như Gói 19 (không đổi chữ cũ)
        var d7 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 10 }, "PO-T28J"))[0];
        await Feed(db, d7, 10);
        var j1 = await Taro(db, d7, "3T1", "3", 10); var j2 = await Taro(db, d7, "3T2", "3", 7); var j3 = await Taro(db, d7, "3T3", "3", 8);
        var c7 = HandoverLedgerService.WtsCap((await led.GetLedgerForDetailAsync(d7))!, "TARO", "3T (NC 3)");
        Ok(j1.Ok && j2.Ok && j3.Ok && c7.Hint.EndsWith("(3T2 thiếu 3, 3T3 thiếu 2).") && !c7.Hint.Contains("có thể có tới") && !c7.Hint.Contains("Chiếc đã NG"),
           "T28j 2 mã thiếu, không NG: \"(3T2 thiếu 3, 3T3 thiếu 2)\" — nối \", \", không ghi chú NG", c7.Hint);
        // T28k [G20-NOTE-BO 2026-11-14] lời giải thích trần (Explain.Note) mã thuộc bộ gộp: NG cùng bộ là NG của bộ, không "trừ chiếc đã rời (NG ở mã khác)";
        //   mã ngoài bộ (2T) giữ câu cũ; "một lần:" thay "một lần —" ([G20-CHU-WTSCAP]). Bản 4f446b8: SAI (câu cũ cho mọi mã). Nguồn: CLAUDE (ghi nhớ bàn giao 13/11); HÙNG 14/11 08:28.
        {
            var rk = (await led.GetLedgerForDetailAsync(d))!;
            var n31 = HandoverLedgerService.WtsCap(rk, "TARO", "3T1 (NC 3)").Explain.Note;
            var n3 = HandoverLedgerService.WtsCap(rk, "TARO", "3T (NC 3)").Explain.Note;
            var n2 = HandoverLedgerService.WtsCap(rk, "TARO", "2T (NC 3)").Explain.Note;
            var hk3 = HandoverLedgerService.WtsCap(rk, "TARO", "3T (NC 3)").Hint;
            Ok(n31.Contains("Mã 3T1 thuộc bộ 3T = 3T1 + 3T2 + 3T3") && n31.Contains("chiếc đã ghi mã 3T") && n31.Contains("NG ở mã ngoài bộ") && n31.Contains("NG ở mã cùng bộ là NG của chính bộ")
               && !n31.Contains("(NG ở mã khác, trả hàng lỗi)") && !n31.Contains("(NC 3)")
               && n3.Contains("nhận vào bộ = hàng vào sản xuất − chiếc đã rời nhóm (NG ở mã ngoài bộ, trả hàng lỗi) mà bộ chưa làm; mã 3T trừ thêm chiếc đã làm mã lẻ trong bộ") && n3.Contains("NG ở mã cùng bộ là NG của chính bộ")
               && n2.Contains("(NG ở mã khác, trả hàng lỗi) mà mã này chưa làm") && !n2.Contains("thuộc bộ")
               && hk3.StartsWith("Mã 3T (NC 3) làm cả bộ 3T1 + 3T2 + 3T3 một lần: chỉ ghi") && !hk3.Contains(" — "),
               "T28k lời giải thích: 3T1 / 3T nói theo bộ (NG cùng bộ không tính đã rời, không \"(NC 3)\"), 2T giữ câu cũ; câu 3T \"một lần: chỉ ghi\", không còn \" — \"",
               $"3T1: {n31}\n3T: {n3}\n2T: {n2}\nhint: {hk3}");
        }
        // PO mới chưa làm gì: dòng gộp không có câu thêm, phép tính như cũ (Nhận vào, không "Nhận vào bộ")
        var d2 = (await ChuoiHelp.CreateKhAsync(db, pid, "P-T28", new decimal[] { 5 }, "PO-T28B"))[0];
        await Feed(db, d2, 5);
        var c2 = HandoverLedgerService.WtsCap((await led.GetLedgerForDetailAsync(d2))!, "TARO", "3T (NC 3)");
        Ok(c2.Max == 5 && !c2.Locked && c2.Hint == "" && c2.Explain.Terms[0].Label == "Nhận vào" && !c2.Explain.Terms.Any(t => t.Label.Contains("mã lẻ")),
           "T28e PO chưa làm mã lẻ: 3T trần 5, không câu thêm, phép tính như cũ", $"{c2.Max} {c2.Locked} '{c2.Hint}' {c2.Explain.Terms[0].Label}");
        // T28m [G20-NOTE-BO] (rà độc lập Gói 21 vòng 2 Thấp 2) chưa làm mã lẻ nào: Note mã gộp nói "nhận vào 3T", không vế "trừ thêm chiếc đã làm mã lẻ"
        Ok(c2.Explain.Note.Contains("nhận vào 3T = hàng vào sản xuất − chiếc đã rời nhóm") && c2.Explain.Note.Contains("chưa có chiếc nào làm mã lẻ trong bộ") && !c2.Explain.Note.Contains("trừ thêm"),
           "T28m Note mã gộp khi chưa làm mã lẻ: \"nhận vào 3T\", không \"trừ thêm\" (khớp phép tính chỉ \"Nhận vào\")", c2.Explain.Note);
    }

    // [T26] [LAMHO-NCKEY 2026-11-08] NC Taro so với NC Gia công bằng NcKey (bỏ chữ "NC" + số 0 đầu). 2 NC Gia công KHÁC CHỮ cùng khoá ("NC03" máy loại trừ và "3"
    //   máy thường): NC Taro "3" không biết khớp NC nào → không ghép làm hộ (tính như mã HTSP thường) + cảnh báo sổ + QuetSo TARO_NC_LECH. "NC0" → khoá "0".
    //   Bản 5d42247: T26a / T26b / T26c SAI (gán làm hộ NC03 — NC gặp đầu; "NC0" → khoá rỗng). Nguồn: CLAUDE (sổ LAMHO-NCKEY); Hùng 08/11 16:37 OK.
    static async Task NcKeyTrung()
    {
        Console.WriteLine("[T26] [LAMHO-NCKEY] NC Taro khớp 2 NC Gia công khác chữ → không ghép làm hộ, cảnh báo; NcKey \"NC0\" = \"0\"");
        var G5 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("3", "M5"), ("NC04", "M4") };
        var (db, det) = await LhStart("P-NCK1", G5, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
        var led = new HandoverLedgerService(db);
        var row = (await led.GetLedgerForDetailAsync(det))!;
        var st = row.G("HTSP").Steps.FirstOrDefault(s => s.Code == "2T");
        Ok(st != null && st.LamHoNc == null && !row.LamHoRuns.Any(r => r.HasTaro),
           "T26a NC Gia công \"NC03\" (máy loại trừ) và \"3\" cùng khoá; Taro NC \"3\" → KHÔNG ghép Taro làm hộ NC03 (trước: lấy NC gặp đầu)", $"LamHoNc {st?.LamHoNc}");
        var w = row.G("HTSP").Warnings.FirstOrDefault(m => m.StartsWith(HandoverLedgerService.TaroNcLechHead));
        Ok(w != null && w.Contains("NC03") && w.Contains("\"3\""), "T26b sổ HTSP cảnh báo NC Taro \"3\" khớp NC03 / 3", w);
        var q = await QuetSo.QuetCore.ScanAsync(db, led);
        Ok(q.Findings.Any(f => f.Kind == QuetSo.QuetCore.TaroNcLech && f.DetailId == det) && !q.Findings.Any(f => f.Kind == QuetSo.QuetCore.CanhBao && f.Detail.StartsWith(HandoverLedgerService.TaroNcLechHead)),
           "T26b QuetSo: loại TARO_NC_LECH (không lặp ở CANH_BAO_SO)", string.Join(" | ", q.Findings.Where(f => f.DetailId == det).Select(f => f.Kind)));
        Ok(HandoverLedgerService.NcKey("NC0") == "0" && HandoverLedgerService.NcKey(" 00 ") == "0" && HandoverLedgerService.NcKey("nc03") == "3" && HandoverLedgerService.NcKey("NC") == ""
           && HandoverLedgerService.NcKey("NC4A") == "4A",
           "T26c NcKey: \"NC0\" / \"00\" → \"0\" (trước: rỗng), \"nc03\" → \"3\", \"NC4A\" → \"4A\"", $"{HandoverLedgerService.NcKey("NC0")}|{HandoverLedgerService.NcKey(" 00 ")}");
        // đối chứng: không trùng khoá (chỉ NC03) → vẫn ghép làm hộ
        var (db2, det2) = await LhStart("P-NCK2", new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") }, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" });
        var row2 = (await new HandoverLedgerService(db2).GetLedgerForDetailAsync(det2))!;
        Ok(row2.G("HTSP").Steps.First(s => s.Code == "2T").LamHoNc == "NC03" && !row2.G("HTSP").Warnings.Any(m => m.StartsWith(HandoverLedgerService.TaroNcLechHead)),
           "T26d đối chứng: chỉ NC03 mang khoá \"3\" → Taro \"3\" vẫn là Taro làm hộ NC03, không cảnh báo");
        // [T26f] (rà độc lập Gói 11 vòng 2 Th1) NC máy loại trừ CUỐI chuỗi ("NC03" H04) cùng khoá với NC thường "3" → không có đoạn làm hộ → không cảnh báo
        var (db4, det4) = await LhStart("P-NCK4", new[] { ("NC01", "M1"), ("3", "M5"), ("NC03", "H04") }, new[] { ("3", "2T") }, 5, new[] { "NC01" });
        var row4 = (await new HandoverLedgerService(db4).GetLedgerForDetailAsync(det4))!;
        Ok(!row4.LamHoRuns.Any() && !row4.G("HTSP").Warnings.Any(m => m.StartsWith(HandoverLedgerService.TaroNcLechHead)),
           "T26f NC máy loại trừ cuối chuỗi cùng khoá NC thường → không đoạn làm hộ, không cảnh báo NC Taro khớp nhiều NC", string.Join(" | ", row4.G("HTSP").Warnings));
        // [T26e] (rà độc lập Gói 11 L2) 2 NC máy THƯỜNG cùng khoá ("NC03" / "3"), không máy loại trừ nào mang khoá đó → không có làm hộ, không cảnh báo
        var (db3, det3) = await LhStart("P-NCK3", new[] { ("NC01", "M1"), ("NC03", "M3"), ("3", "M5"), ("NC04", "M4") }, new[] { ("3", "2T") }, 5, new[] { "NC01" });
        var row3 = (await new HandoverLedgerService(db3).GetLedgerForDetailAsync(det3))!;
        Ok(row3.G("HTSP").Steps.First(s => s.Code == "2T").LamHoNc == null && !row3.G("HTSP").Warnings.Any(m => m.StartsWith(HandoverLedgerService.TaroNcLechHead)),
           "T26e 2 NC máy thường cùng khoá (NC03 / 3), không máy loại trừ → không cảnh báo NC Taro khớp nhiều NC (trước bản rà: badge đỏ giả)",
           string.Join(" | ", row3.G("HTSP").Warnings));
    }

    // [T27] [LAMHO-OFF 2026-11-09] Workflow OFF: các chặn vụ làm hộ (chỉ Gia công sửa, không vào ô hàng đạt / ô Hàng sửa nhóm khác, nhóm khác không ghi Kết quả sửa)
    //   KHÔNG chặn nữa — lưu được, sổ cảnh báo ở nhóm đó; số PO vẫn cân. Workflow ON y như cũ (T22 / T25). Bản 719c14c: T27a–d SAI (OFF bị chặn).
    //   Nguồn: HÙNG 09/11 08:21 ("off họ phải tự kiểm soát") + 09:18 OK làm theo đề xuất Claude.
    // [T29] [QUET-CHO-ON 2026-11-20] Bộ quét lúc bàn giao: phiếu chờ nhận sẽ bị máy chủ chặn khi PO bật Workflow — ngoài PHIEU_CHO_O_DAT (Gói 21) thêm
    //   (c) HTSP chỉ làm Taro hộ mà phiếu giao Hàng mới → PHIEU_CHO_HTSP_LAMHO; (d) vụ Taro làm hộ bị lỗi chỉ định ô Hàng sửa nhóm khác Gia công → PHIEU_CHO_LAMHO_SUA.
    //   Đối chứng: máy chủ chặn nhận đúng phiếu quét báo. Bản 572cd3b: chưa có 2 loại quét → không biên dịch. Nguồn: CLAUDE rà độc lập Gói 21 (G21-GHI-NHO 4); HÙNG 20/11 22:51 OK Gói 28.
    static async Task QuetChoOn()
    {
        Console.WriteLine("[T29] [QUET-CHO-ON] quét phiếu chờ sẽ bị chặn khi bật Workflow: HTSP chỉ làm Taro hộ (PHIEU_CHO_HTSP_LAMHO) · vụ làm hộ vào ô Hàng sửa nhóm khác (PHIEU_CHO_LAMHO_SUA)");
        var G4 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4") };
        void On(AppDbContext db, int det) { db.KhPlanDetails.List.First(d => d.KhPlanDetailId == det).KhPlan!.ApplyWorkflow = true; db.Fixup(); }
        {
            var (db, det) = await LhStart("P-QC1", G4, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, wfOff: true);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 5);
            await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await WtsSvcHelp.SaveAsync(db, det, "GC", "NC04", null, 5, 0, U);
            var i = await svc.IssueByCellAsync(det, "GC", "HTSP", 2, U, "MOI", false, "MOI");
            var tx = db.HandoverTransactions.List.Last().HandoverTxId;
            var r0 = await QuetCore.ScanAsync(db, led);
            Ok(i.Ok && !r0.Findings.Any(f => f.Kind == QuetCore.PhieuChoHtspLamHo), "T29a Workflow OFF: Gia công giao Hàng mới cho HTSP (chỉ làm Taro hộ) lưu được, quét không báo", i.Error);
            On(db, det);
            var r1 = await QuetCore.ScanAsync(db, led);
            var f1 = r1.Findings.Where(f => f.Kind == QuetCore.PhieuChoHtspLamHo).ToList();
            Ok(f1.Count == 1 && f1[0].Detail.StartsWith($"phiếu #{tx} Gia công → HTSP chỉ định ô Hàng mới, còn chờ nhận 2"), "T29b bật ON: quét báo đúng phiếu (ô chỉ định, còn chờ nhận)", string.Join(" | ", f1.Select(f => f.Detail)));
            var rv = await svc.ReceiveAsync(tx, 2, 0, null, U);
            Ok(!rv.Ok && rv.Error.Contains("chỉ làm Taro làm hộ"), "T29c đối chứng: HTSP nhận phiếu đó bị máy chủ chặn (đúng lý do quét báo)", rv.Error);
            var sw = new StringWriter(); QuetCore.Write(r1, sw, "GIA");
            Ok(sw.ToString().Contains($"({QuetCore.PhieuChoHtspLamHo}, lọc trước khi lên máy khách): 1 phiếu"), "T29c' file kết quả quét có dòng tổng PHIEU_CHO_HTSP_LAMHO");
        }
        {
            var (db, det) = await LhStart("P-QC2", G4, new[] { ("3", "2T"), ("T9", "9T") }, 5, new[] { "NC01", "NC02" }, wfOff: true);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 3, 2);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
            await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 2 });
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 2, null, U);   // Gia công giữ vụ làm hộ ở ô Hàng lỗi
            var a = await svc.IssueByCellAsync(det, "GC", "HTSP", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);   // OFF: lưu được + cảnh báo (LAMHO-OFF)
            var tx = db.HandoverTransactions.List.Last().HandoverTxId;
            var r0 = await QuetCore.ScanAsync(db, led);
            Ok(a.Ok && !r0.Findings.Any(f => f.Kind == QuetCore.PhieuChoLamHoSua), "T29d Workflow OFF: Gia công gửi vụ làm hộ vào ô Hàng sửa HTSP lưu được, quét không báo", a.Error);
            On(db, det);
            var r1 = await QuetCore.ScanAsync(db, led);
            var f1 = r1.Findings.Where(f => f.Kind == QuetCore.PhieuChoLamHoSua).ToList();
            Ok(f1.Count == 1 && f1[0].Detail.StartsWith($"phiếu #{tx} Gia công → HTSP mang {NgCaseNo.Format(cs)}") && f1[0].Detail.Contains("chỉ định ô Hàng sửa, còn chờ nhận 1"),
               "T29e bật ON: quét báo đúng phiếu mang vụ làm hộ chỉ định ô Hàng sửa", string.Join(" | ", f1.Select(f => f.Detail)));
            var rv = await svc.ReceiveAsync(tx, 1, 0, null, U);
            Ok(!rv.Ok && rv.Error.Contains("chỉ Gia công sửa"), "T29f đối chứng: HTSP nhận như phiếu bị máy chủ chặn", rv.Error);
            var rv2 = await svc.ReceiveAsync(tx, 0, 1, null, U, toCell: HandoverCell.Loi, toCellReason: "lam ho chi GC sua");
            var r2 = await QuetCore.ScanAsync(db, led);
            Ok(rv2.Ok && !r2.Findings.Any(f => f.Kind == QuetCore.PhieuChoLamHoSua), "T29g nhận vào ô Hàng lỗi (ghi lý do) → hết báo", rv2.Error);
        }
    }

    static async Task LamHoOff()
    {
        Console.WriteLine("[T27] [LAMHO-OFF] Workflow OFF: vụ làm hộ vào hàng đạt / Hàng sửa / Kết quả sửa nhóm khác → lưu được + sổ cảnh báo");
        var G6 = new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "H04"), ("NC04", "M4"), ("NC05", "M5"), ("NC06", "M6") };
        async Task<(AppDbContext db, int det, long cs)> TraVe(string partNo)
        {
            var (db, det) = await LhStart(partNo, G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1, wfOff: true);
            var svc = new HandoverService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 5, 0);
            await svc.IssueSpecialAsync(det, "HTSP", "GC", 5, U, HandoverPurpose.HelpReturn, null, "NC04", "tra NC4");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 4, 1, null, U, ngCategoryId: 1);
            var auto = db.HandoverTransactions.List.Last();
            await svc.ReceiveAsync(auto.HandoverTxId, 0, 1, null, U);
            return (db, det, auto.NgCaseId!.Value);
        }
        string W(LedgerRow r, string g, long cs) => r.G(g).Warnings.FirstOrDefault(m => m.StartsWith(NgCaseNo.Format(cs)) && m.Contains("chỉ Gia công sửa (")) ?? "";
        async Task<string> Sach(AppDbContext db, int det)   // (rà độc lập Gói 12 mục 3) sổ sạch: PO cân, "Đang ở đâu" = phôi, mọi vụ cân
        {
            var r = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            var w = HandoverLedgerService.WhereIs(r);
            var lech = r.Cases.Values.Where(x => x.Lech != 0).Select(x => x.No).ToList();
            return r.Balanced && w.Balanced && lech.Count == 0 ? "" : $"cân {r.Balanced} · đang ở đâu {w.Total}/{w.Phoi} · vụ lệch {string.Join(",", lech)}";
        }
        {
            var (db, det, cs) = await TraVe("P-LOF1");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var row0 = (await led.GetLedgerForDetailAsync(det))!;
            Ok(!row0.ApplyWorkflow && row0.Cases[cs].IsLamHo && W(row0, "HTSP", cs) == "", "T27 tiền đề: PO Workflow OFF, vụ làm hộ (NG lúc nhận) ở HTSP ô Hàng lỗi, chưa cảnh báo");
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs, Action = HandoverForm.ASua, Pass = 1, Notes = "sua" });
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(f.Ok && db.HandoverRepairResults.List.Any(k => k.NgCaseId == cs && k.GroupCode == "HTSP") && W(row, "HTSP", cs).Contains("có Kết quả sửa") && row.Balanced,
               "T27a OFF: HTSP sửa tại nhóm vụ làm hộ → lưu được (ON chặn), sổ HTSP cảnh báo \"có Kết quả sửa … Workflow OFF không chặn\", PO cân", $"{f.Error} | {W(row, "HTSP", cs)}");
        }
        {
            var (db, det, cs) = await TraVe("P-LOF2");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var x1 = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            var r1 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(x1.Ok && r1.Ok && W(row, "KCS", cs).Contains("vào hàng đạt") && row.Balanced,
               "T27b OFF: HTSP giao vụ làm hộ sang KCS ô Hàng lỗi đã xử lý + KCS nhận → lưu được, sổ KCS cảnh báo \"vào hàng đạt\", PO cân", $"{x1.Error} {r1.Error} | {W(row, "KCS", cs)}");
        }
        {
            var (db, det, cs) = await TraVe("P-LOF3");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            var x = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            var r = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, U);
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(x.Ok && r.Ok && row.CaseHeld(cs, "KCS", HandoverCell.Sua) == 1 && W(row, "KCS", cs).Contains("ô Hàng sửa") && await Sach(db, det) == "",
               "T27c OFF: gửi vụ làm hộ vào ô Hàng sửa KCS + nhận → lưu được, sổ KCS cảnh báo \"ở ô Hàng sửa\"", $"{x.Error} {r.Error} | {W(row, "KCS", cs)}");
        }
        {   // nhận đổi ô: HTSP giao KCS ô Hàng lỗi, KCS nhận đổi sang Hàng sửa → OFF được
            var (db, det, cs) = await TraVe("P-LOF4");
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "LOI", null, null, null, null, null, cs);
            var r = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, U, toCell: HandoverCell.Sua, toCellReason: "sua giup");
            var row = (await led.GetLedgerForDetailAsync(det))!;
            Ok(r.Ok && row.CaseHeld(cs, "KCS", HandoverCell.Sua) == 1 && W(row, "KCS", cs) != "" && await Sach(db, det) == "", "T27d OFF: KCS nhận đổi ô vụ làm hộ sang Hàng sửa → lưu được + cảnh báo", $"{r.Error} | {W(row, "KCS", cs)}");
        }
        {   // [T27f] (rà độc lập Gói 12 mục 3) vụ Taro làm hộ NG (chặng ô LAMHO), OFF: Gia công gửi HTSP ô Hàng sửa → HTSP nhận → Kết quả sửa → KCS xác nhận → sổ sạch + cảnh báo
            var (db, det) = await LhStart("P-LOF6", G6, new[] { ("3", "2T") }, 5, new[] { "NC01", "NC02" }, bavia: 1, wfOff: true);
            var svc = new HandoverService(db); var led = new HandoverLedgerService(db);
            await svc.IssueSpecialAsync(det, "GC", "HTSP", 5, U, HandoverPurpose.HelpSend, "NC02", null, "lam ho");
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 5, 0, null, U);
            await Taro(db, det, "2T", "3", 3, 2);
            var cs = db.WtsProductionLogs.List.Last().NgCaseId!.Value;
            await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = cs, Action = HandoverForm.AGiao, Qty = 2 });
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 0, 2, null, U);   // Gia công giữ vụ ở ô Hàng lỗi
            var g = await svc.IssueByCellAsync(det, "GC", "HTSP", 2, U, "LOI", false, "SUA", null, null, null, null, null, cs);
            var n1 = await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 2, 0, null, U);
            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = det, Group = "HTSP", UserId = U, Kind = HandoverForm.Loi, Pos = "TONSUA", CaseId = cs, Action = HandoverForm.ASua, Pass = 1, Fail = 1, Notes = "sua" });
            var k = db.HandoverRepairResults.List.LastOrDefault();
            // [N17-KCS-BO 2026-11-23] đổi theo khách 23/11 (N17): sửa đạt không cần KCS xác nhận — đạt 1 tự xác nhận lúc ghi (trước: KCS bấm xác nhận)
            var x = k == null ? (false, "không có Kết quả sửa")
                  : db.HandoverRepairChecks.List.Any(c => c.HandoverRepairResultId == k.HandoverRepairResultId && !c.IsVoided && c.QtyOk == 1 && c.Notes == HandoverService.AutoCheckNote)
                    ? (true, "") : (false, "không có dòng tự xác nhận đạt 1");
            var row = (await led.GetLedgerForDetailAsync(det))!; var s = await Sach(db, det);
            Ok(row.Cases[cs].IsLamHo && !row.Cases[cs].LamHoNhan && g.Ok && n1.Ok && f.Ok && x.Item1 && W(row, "HTSP", cs).Contains("Workflow OFF không chặn") && s == "",
               "T27f OFF, vụ Taro làm hộ NG: gửi HTSP ô Hàng sửa → nhận → Kết quả sửa (đạt tự xác nhận — N17) đều lưu được; sổ sạch (cân, Đang ở đâu = phôi, vụ cân) + cảnh báo HTSP",
               $"{g.Error} {n1.Error} {f.Error} {x.Item2} | {W(row, "HTSP", cs)} | {s}");
        }
        {   // [T27g] phiếu lập lúc OFF vào ô hàng đạt KCS (chưa nhận) → bật Workflow → nhận bị chặn; đổi sang ô Hàng lỗi (lý do) → được
            var (db, det, cs) = await TraVe("P-LOF7");
            var svc = new HandoverService(db);
            var x = await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            var tid = db.HandoverTransactions.List.Last().HandoverTxId;
            db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId)).ApplyWorkflow = true; db.Fixup();
            var r1 = await svc.ReceiveAsync(tid, 1, 0, null, U);
            var r2 = await svc.ReceiveAsync(tid, 0, 1, null, U, toCell: HandoverCell.Loi, toCellReason: "lam ho tra GC");
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            Ok(x.Ok && !r1.Ok && r1.Error.Contains("làm hộ bị lỗi") && r2.Ok && row.CaseHeld(cs, "KCS", HandoverCell.Loi) == 1 && W(row, "KCS", cs) == "",
               "T27g phiếu lập lúc OFF vào ô hàng đạt KCS, bật Workflow rồi nhận → chặn (chỗ chặn lúc nhận ô hàng đạt, ON); đổi ô Hàng lỗi → được, không cảnh báo",
               $"{x.Error} | {r1.Error} | {r2.Error} | {W(row, "KCS", cs)}");
        }
        {   // [T27h] (rà độc lập Gói 12 mục 1) dữ liệu nhập lúc OFF rồi bật Workflow: cảnh báo vẫn hiện, đuôi chữ nói "nhập lúc Workflow OFF / dữ liệu cũ"
            var (db, det, cs) = await TraVe("P-LOF8");
            var svc = new HandoverService(db);
            await svc.IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            await svc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, U);
            db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId)).ApplyWorkflow = true; db.Fixup();
            var row = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(det))!;
            Ok(W(row, "KCS", cs).Contains("nhập lúc Workflow OFF / dữ liệu cũ") && !W(row, "KCS", cs).Contains("Workflow OFF không chặn"),
               "T27h dữ liệu nhập lúc OFF, PO nay ON: cảnh báo ghi \"nhập lúc Workflow OFF / dữ liệu cũ — Gia công kiểm lại\"", W(row, "KCS", cs));
        }
        {   // đối chứng: ON vẫn chặn (cùng dữ liệu, bật Workflow)
            var (db, det, cs) = await TraVe("P-LOF5");
            db.KhPlans.List.First(p => db.KhPlanDetails.List.Any(d => d.KhPlanDetailId == det && d.KhPlanId == p.KhPlanId)).ApplyWorkflow = true; db.Fixup();
            var x = await new HandoverService(db).IssueByCellAsync(det, "HTSP", "KCS", 1, U, "LOI", false, "XL", null, null, null, null, null, cs);
            Ok(!x.Ok && x.Error.Contains("làm hộ bị lỗi"), "T27e đối chứng: cùng dữ liệu, Workflow ON → vẫn chặn", x.Error);
        }
    }
}
