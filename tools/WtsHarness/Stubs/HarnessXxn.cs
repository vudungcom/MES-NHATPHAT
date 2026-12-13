// [XXN-KH-SCEN 2026-12-13] Dữ liệu + đọc trạng thái cho drive_xxn.py (mục "Xin xác nhận KH (XXN)" + chờ XXN + Kết quả XXN — khách Câu hỏi 8.2–8.4 A 12/12;
//   Hùng 12/12 16:06). Chỉ chép vào harness bản có bảng HandoverXxn (mk.sh). Bằng HandoverService thật (WTS Gia công ghi thẳng bảng như HarnessTuMoi):
//     KH-XXN (Workflow ON), quy trình GC NC01 → NC02 → NC03, KCS K1:
//       PO-XXNB 10 (b.2): Kho → Gia công 10, Gia công nhận, WTS NC01 10 — Gia công phát hiện lỗi ở form (driver)
//       PO-XXNK 10 (b.1): Kho → Gia công 10, NC01–NC03 10, Gia công → KCS 10, KCS nhận, KCS báo lỗi 1 (Chưa kiểm, lỗi công đoạn trước Gia công), KCS giữ
//       [XXN-3A 13/12] PO-XXNA 10 (a.1): như PO-XXNK, KCS báo lỗi 2 giữ → gửi Gia công sửa 2 (ô Hàng sửa), Gia công nhận — Gia công bấm 3a ở form (driver)
//   POST /harness/xxn-a1recv (PO-XXNA: KCS nhận phiếu tự trả 3a — ô Hàng lỗi, đếm cột Hàng sửa trả về chưa đạt)
//   POST /harness/xxn-seed · POST /harness/xxn-kcs (PO-XXNB: WTS NC02 / NC03 10, Gia công → KCS 10, KCS nhận) · GET /harness/xxn?po=… (vụ, chờ XXN, ô KCS, chứng từ).
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static class HarnessXxn
{
    static int Det(AppDbContext db, string po) => db.KhPlanDetails.List.First(d => d.PurchaseOrder == po).KhPlanDetailId;

    static void Wts(AppDbContext db, int id, string nc, int k, int uid)
    {
        var t0 = DateTime.Now.AddHours(-2);
        db.WtsProductionLogs.Add(new WtsProductionLog { KhPlanDetailId = id, ProcessGroup = "GC", NC = nc, QtyDone = 10, QtyOk = 10, QtyNg = 0,
            StartTime = t0.AddMinutes(k), EndTime = t0.AddMinutes(k + 5), WorkerId = uid, CreatedAt = t0.AddMinutes(k + 5) });
    }

    public static async Task<object> SeedAsync(AppDbContext db)
    {
        var admin = db.Users.List.First(u => u.Username == "admin");
        if (!db.KhPlans.List.Any(p => p.PlanNo == "KH-XXN"))
        {
            var cust = db.Customers.List.First();
            var t0 = DateTime.Now.AddHours(-3);
            var plan = new KhPlan { PlanNo = "KH-XXN", PlanDate = t0, CustomerId = cust.CustomerId, ApplyWorkflow = true, CreatedBy = admin.UserId, CreatedAt = t0 };
            db.KhPlans.Add(plan); db.SaveChanges();
            if (!db.NgCategories.List.Any(c => c.IsActive))
                db.NgCategories.Add(new NgCategory { Code = "KT-SAI", Name = "Sai kích thước", SortOrder = 1, IsActive = true, CreatedBy = admin.UserId, CreatedAt = t0 });
            var svc = new HandoverService(db);
            async Task Must(Task<(bool Ok, string Error)> t, string what) { var r = await t; if (!r.Ok) throw new Exception("xxn-seed " + what + ": " + r.Error); db.Fixup(); }
            long Last() => db.HandoverTransactions.List.Max(x => x.HandoverTxId);
            int line = 0;
            async Task<int> Po(string po)
            {
                var d = new KhPlanDetail { KhPlanId = plan.KhPlanId, LineNo = ++line, PartNo = "PART-XXN", PurchaseOrder = po, Quantity = 10, Unit = "EA", STD = t0.AddDays(10), CreatedAt = t0 };
                db.KhPlanDetails.Add(d); db.SaveChanges();
                int so = 0;
                foreach (var (nc, m) in new[] { ("NC01", "M1"), ("NC02", "M2"), ("NC03", "M3") })
                    db.KhPlanRouteSnapshotMachining.Add(new KhPlanRouteSnapshotMachining { KhPlanDetailId = d.KhPlanDetailId, StepOrder = ++so, NC = nc, MachineRegistered = m, SetupTime = 5, MachiningTime = 2, InspectionTime = 1, PreparationTime = 10, TrialRunTime = 3 });
                db.KhPlanRouteSnapshotInspection.Add(new KhPlanRouteSnapshotInspection { KhPlanDetailId = d.KhPlanDetailId, StepOrder = 1, NC = "K1" });
                db.KhoVatLieus.Add(new KhoVatLieu { PlanDetailId = d.KhPlanDetailId, IsActive = true, SoLuongThucNhan = 10, SoLuongKeHoach = 10, NgayNhanPhoi = t0, OrderVatLieu = "OVL-" + po, ViTriDePhoi = po, SoPO = po, PartNo = "PART-XXN", CreatedAt = t0, CreatedBy = admin.UserId });
                await db.SaveChangesAsync(); db.Fixup();
                await Must(svc.IssueByCellAsync(d.KhPlanDetailId, "KHO", "GC", 10, admin.UserId, "MOI", false, "MOI"), po + " Kho giao GC 10");
                await Must(svc.ReceiveAsync(Last(), 10, 0, null, admin.UserId), po + " GC nhận 10");
                Wts(db, d.KhPlanDetailId, "NC01", 10, admin.UserId); await db.SaveChangesAsync(); db.Fixup();
                return d.KhPlanDetailId;
            }
            await Po("PO-XXNB");
            var k = await Po("PO-XXNK");
            Wts(db, k, "NC02", 20, admin.UserId); Wts(db, k, "NC03", 30, admin.UserId); await db.SaveChangesAsync(); db.Fixup();
            await Must(svc.IssueByCellAsync(k, "GC", "KCS", 10, admin.UserId, "MOI", false, "MOI"), "PO-XXNK GC giao KCS 10");
            await Must(svc.ReceiveAsync(Last(), 10, 0, null, admin.UserId), "PO-XXNK KCS nhận 10");
            var cat = db.NgCategories.List.First(c => c.IsActive);
            await Must(svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = k, Group = "KCS", UserId = admin.UserId, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "GC",
                Action = HandoverForm.AGiu, Qty = 1, CatId = cat.NgCategoryId }), "PO-XXNK KCS báo lỗi 1 giữ lại");
            var a = await Po("PO-XXNA");   // [XXN-3A] a.1
            Wts(db, a, "NC02", 60, admin.UserId); Wts(db, a, "NC03", 70, admin.UserId); await db.SaveChangesAsync(); db.Fixup();
            await Must(svc.IssueByCellAsync(a, "GC", "KCS", 10, admin.UserId, "MOI", false, "MOI"), "PO-XXNA GC giao KCS 10");
            await Must(svc.ReceiveAsync(Last(), 10, 0, null, admin.UserId), "PO-XXNA KCS nhận 10");
            await Must(svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = a, Group = "KCS", UserId = admin.UserId, Kind = HandoverForm.Loi, Pos = "CHUA", Prev = true, Cause = "GC",
                Action = HandoverForm.AGiu, Qty = 2, CatId = cat.NgCategoryId }), "PO-XXNA KCS báo lỗi 2 giữ lại");
            var va = db.NgCases.List.Where(c => c.KhPlanDetailId == a).Max(c => c.NgCaseId);
            await Must(svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = a, Group = "KCS", UserId = admin.UserId, Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = va,
                Action = HandoverForm.AGiao, Purpose = HandoverForm.PNho, ToGroup = "GC", Qty = 2 }), "PO-XXNA KCS gửi Gia công sửa 2");
            await Must(svc.ReceiveAsync(Last(), 2, 0, null, admin.UserId), "PO-XXNA GC nhận 2 (ô Hàng sửa)");
        }
        return new { b = Det(db, "PO-XXNB"), k = Det(db, "PO-XXNK") };
    }

    /// <summary>PO-XXNB: Gia công làm nốt NC02 / NC03, giao KCS 10, KCS nhận 10 (sau khi driver bấm 3b).</summary>
    public static async Task<object> KcsAsync(AppDbContext db)
    {
        var admin = db.Users.List.First(u => u.Username == "admin");
        var id = Det(db, "PO-XXNB"); var svc = new HandoverService(db);
        Wts(db, id, "NC02", 40, admin.UserId); Wts(db, id, "NC03", 50, admin.UserId); await db.SaveChangesAsync(); db.Fixup();
        var g = await svc.IssueByCellAsync(id, "GC", "KCS", 10, admin.UserId, "MOI", false, "MOI"); db.Fixup();
        var r = await svc.ReceiveAsync(db.HandoverTransactions.List.Max(x => x.HandoverTxId), 10, 0, null, admin.UserId); db.Fixup();
        return new { ok = g.Ok && r.Ok, err = g.Error + " | " + r.Error };
    }

    /// <summary>[XXN-3A] PO-XXNA: KCS nhận phiếu tự trả 3a (chiếc sửa xong chờ XXN) — ô Hàng lỗi.</summary>
    public static async Task<object> A1RecvAsync(AppDbContext db)
    {
        var admin = db.Users.List.First(u => u.Username == "admin");
        var id = Det(db, "PO-XXNA"); var svc = new HandoverService(db);
        var tv = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == id && HandoverCell.IsTraVe(t.ToCell) && !t.IsVoided).OrderBy(t => t.HandoverTxId).LastOrDefault();
        if (tv == null) return new { ok = false, err = "không có phiếu tự trả" };
        var r = await svc.ReceiveAsync(tv.HandoverTxId, 0, tv.QtyIssued, null, admin.UserId); db.Fixup();
        return new { ok = r.Ok, err = r.Error };
    }

    public static async Task<object> StateAsync(AppDbContext db, HandoverLedgerService l, string po)
    {
        var id = Det(db, po);
        var row = (await l.GetLedgerForDetailAsync(id))!;
        var k = row.G("KCS"); var gc = row.G("GC");
        return new
        {
            det = id, balanced = row.Balanced, neg = HandoverLedgerService.NegativeCells(row).Count,
            cases = row.Cases.Values.Where(c => c.Id > 0).Select(c => new { id = c.Id, no = c.No, choXxn = c.ChoXxn, xxnOk = c.XxnOk, xxnNg = c.XxnNg, sinh = c.SinhRa, lech = c.Lech,
                kcsLoi = c.HeldAt("KCS", HandoverCell.Loi), gcLoi = c.HeldAt("GC", HandoverCell.Loi), gcSua = c.HeldAt("GC", HandoverCell.Sua), held = c.HeldTotal, traKhach = c.TraKhach,
                transit = c.Transit, daXuLy = c.DaXuLyTotal }).ToList(),
            kcs = new { chuaLam = k.ChuaLam, conGiao = k.ConGiao, loiGiu = k.LoiGiu, ton = k.Ton, nhanLoiVe = k.NhanLoiVe },
            txs = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == id).Select(t => new { t.HandoverTxId, t.FromGroupCode, t.ToGroupCode, t.ToCell, t.QtyIssued, t.NgCaseId, t.IsVoided }).ToList(),
            gc = new { chuaLam = gc.ChuaLam, loiGiu = gc.LoiGiu, nc02 = gc.Steps.FirstOrDefault(s => s.Code == "NC02")?.Waiting },
            reps = db.HandoverRepairResults.List.Where(r => r.KhPlanDetailId == id).Select(r => new { r.HandoverRepairResultId, r.GroupCode, r.SourceCell, r.QtyPass, r.QtyFail, r.NgCaseId, r.Kind, r.IsVoided, r.Notes }).ToList(),
            xxns = db.HandoverXxns.List.Where(x => x.KhPlanDetailId == id).Select(x => new { x.HandoverXxnId, x.NgCaseId, x.Kind, x.Qty, x.SourceCell, x.IsVoided, x.Notes }).ToList(),
            reports = db.HandoverNgReports.List.Count(b => b.KhPlanDetailId == id),
        };
    }
}
