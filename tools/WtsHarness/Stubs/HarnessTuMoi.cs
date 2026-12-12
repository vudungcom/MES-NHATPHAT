// [PH1112D-SCEN 2026-12-12] Dữ liệu drive_th23.py bước B (POST /harness/tumoi-seed) — không trong seed khởi động (drive.py không đổi). Chỉ chép vào harness bản có
//   luật PH1112d (mk.sh: nguồn có "RepTot"). KH-TUMOI / PO-TUMOI 10 chiếc (Workflow ON): GC NC01 → NC02, HTSP Taro T20, KCS K1.
//   Kho giao GC 10 → GC nhận 10 → WTS NC01 / NC02 10 → GC giao HTSP 10 Hàng mới → HTSP nhận 8 + lỗi 2 (kiểu mới: KHÔNG phiếu trả tự lập — chiếc lỗi ở lại ô Hàng lỗi GC).
//   GET /harness/tumoi: phiếu / Kết quả sửa / số hiển thị Gia công + HTSP của PO này.
//   Nguồn: KHÁCH 11/12 20:00 (mockup PH1112_TuSua cách B); HÙNG 12/12 07:57.
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static class HarnessTuMoi
{
    public static async Task<object> SeedAsync(AppDbContext db)
    {
        var admin = db.Users.List.First(u => u.Username == "admin");
        if (!db.KhPlans.List.Any(p => p.PlanNo == "KH-TUMOI"))
        {
            var cust = db.Customers.List.First();
            var t0 = DateTime.Now.AddHours(-3);
            var plan = new KhPlan { PlanNo = "KH-TUMOI", PlanDate = t0, CustomerId = cust.CustomerId, ApplyWorkflow = true, CreatedBy = admin.UserId, CreatedAt = t0 };
            db.KhPlans.Add(plan); db.SaveChanges();
            var d = new KhPlanDetail { KhPlanId = plan.KhPlanId, LineNo = 1, PartNo = "PART-TUMOI", PurchaseOrder = "PO-TUMOI", Quantity = 10, Unit = "EA", STD = t0.AddDays(10), CreatedAt = t0 };
            db.KhPlanDetails.Add(d); db.SaveChanges();
            int so = 0;
            foreach (var (nc, m) in new[] { ("NC01", "M1"), ("NC02", "M2") })
                db.KhPlanRouteSnapshotMachining.Add(new KhPlanRouteSnapshotMachining { KhPlanDetailId = d.KhPlanDetailId, StepOrder = ++so, NC = nc, MachineRegistered = m, SetupTime = 5, MachiningTime = 2, InspectionTime = 1, PreparationTime = 10, TrialRunTime = 3 });
            db.KhPlanRouteSnapshotTaro.Add(new KhPlanRouteSnapshotTaro { KhPlanDetailId = d.KhPlanDetailId, StepOrder = 1, NC = "2", WtsTaskCode = "T20", StepName = "Taro T20", StandardTime = 1, SnapshotAt = t0, SnapshotBy = admin.UserId });
            db.KhPlanRouteSnapshotInspection.Add(new KhPlanRouteSnapshotInspection { KhPlanDetailId = d.KhPlanDetailId, StepOrder = 1, NC = "K1" });
            db.KhoVatLieus.Add(new KhoVatLieu { PlanDetailId = d.KhPlanDetailId, IsActive = true, SoLuongThucNhan = 10, SoLuongKeHoach = 10, NgayNhanPhoi = t0, OrderVatLieu = "OVL-PO-TUMOI", ViTriDePhoi = "PO-TUMOI", SoPO = "PO-TUMOI", PartNo = "PART-TUMOI", CreatedAt = t0, CreatedBy = admin.UserId });
            if (!db.StandardWtsTasks.List.Any(t => t.TaskCode == "T20"))
                db.StandardWtsTasks.Add(new StandardWtsTask { CategoryCode = "TARO", CategoryName = "Công việc nhóm Taro", TaskCode = "T20", TaskName = "Taro T20", DisplayOrder = 65, IsActive = true, CreatedAt = t0, CreatedBy = admin.UserId });
            if (!db.NgCategories.List.Any(c => c.IsActive))
                db.NgCategories.Add(new NgCategory { Code = "KT-SAI", Name = "Sai kích thước", SortOrder = 1, IsActive = true, CreatedBy = admin.UserId, CreatedAt = t0 });
            await db.SaveChangesAsync(); db.Fixup();
            var cat = db.NgCategories.List.First(c => c.IsActive);
            var svc = new HandoverService(db); int id = d.KhPlanDetailId;
            async Task Must(Task<(bool Ok, string Error)> t, string what) { var r = await t; if (!r.Ok) throw new Exception("tumoi-seed " + what + ": " + r.Error); db.Fixup(); }
            long Last() => db.HandoverTransactions.List.Max(x => x.HandoverTxId);
            void Wts(string nc, int k)
                => db.WtsProductionLogs.Add(new WtsProductionLog { KhPlanDetailId = id, ProcessGroup = "GC", NC = nc, QtyDone = 10, QtyOk = 10, QtyNg = 0,
                    StartTime = t0.AddMinutes(k), EndTime = t0.AddMinutes(k + 5), WorkerId = admin.UserId, CreatedAt = t0.AddMinutes(k + 5) });
            var tl = HandoverService.TuLapPhieuTraNg;
            HandoverService.TuLapPhieuTraNg = false;   // lỗi lúc nhận kiểu mới (TH23-KN) — harness mặc định kiểu cũ
            try
            {
                await Must(svc.IssueByCellAsync(id, "KHO", "GC", 10, admin.UserId, "MOI", false, "MOI"), "Kho giao GC 10");
                await Must(svc.ReceiveAsync(Last(), 10, 0, null, admin.UserId), "GC nhận 10");
                Wts("NC01", 10); Wts("NC02", 20); await db.SaveChangesAsync(); db.Fixup();
                await Must(svc.IssueByCellAsync(id, "GC", "HTSP", 10, admin.UserId, "MOI", false, "MOI"), "GC giao HTSP 10");
                await Must(svc.ReceiveAsync(Last(), 8, 2, cat.Name, admin.UserId, ngCategoryId: cat.NgCategoryId), "HTSP nhận 8 + lỗi 2 (không nhận)");
            }
            finally { HandoverService.TuLapPhieuTraNg = tl; }
        }
        var det = db.KhPlanDetails.List.First(x => x.PurchaseOrder == "PO-TUMOI").KhPlanDetailId;
        var vu = db.HandoverReceives.List.Where(r => r.NgCaseId != null && db.HandoverTransactions.List.Any(t => t.HandoverTxId == r.HandoverTxId && t.KhPlanDetailId == det)).Max(r => r.NgCaseId!.Value);
        return new { det, vu };
    }

    public static async Task<object> DumpAsync(AppDbContext db, HandoverLedgerService led)
    {
        var det = db.KhPlanDetails.List.First(x => x.PurchaseOrder == "PO-TUMOI").KhPlanDetailId;
        var row = (await led.GetLedgerForDetailAsync(det))!;
        object G(string g) { var x = row.G(g); return new { hienNhanMoi = x.HienNhanMoi, hienNhanLoiXl = x.HienNhanLoiXl, hienGiaoMoi = x.HienGiaoMoi, hienGiaoLoi = x.HienGiaoLoi,
            hienNhanLoi = x.HienNhanLoi, chuaLam = x.ChuaLam, ton = x.Ton, conGiao = x.ConGiao, loiGiu = x.LoiGiu, xlGiu = x.XlGiu, choNhan = x.ChoNhan }; }
        return new
        {
            det, balanced = row.Balanced, neg = HandoverLedgerService.NegativeCells(row).Count,
            txs = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == det).Select(t => new { t.HandoverTxId, t.FromGroupCode, t.ToGroupCode, t.Purpose, t.FromCell, t.ToCell, t.QtyIssued, t.NgCaseId, t.Status, t.IsVoided }).ToList(),
            reps = db.HandoverRepairResults.List.Where(r => r.KhPlanDetailId == det).Select(r => new { r.HandoverRepairResultId, r.GroupCode, r.SourceCell, r.QtyPass, r.QtyFail, r.NgCaseId, r.ToNC }).ToList(),
            gc = G("GC"), htsp = G("HTSP"),
        };
    }
}
