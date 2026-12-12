// [ACT-SL-VU 2026-12-12] Dữ liệu + đọc trạng thái cho drive_act.py (dòng 17 — "Việc không ra sản phẩm": PO / mã vụ bộ phận đang giữ, Số lượng).
//   POST /harness/act-seed (dựng khi drive gọi): mã CV "SH" (nhóm ACT-SUA → Gia công + HTSP), "KV" (nhóm ACT-KCS → KCS); bằng HandoverService thật:
//     KH-ACT (Workflow ON)  PO-ACTA 20: Kho → Gia công 20, Gia công báo lỗi 5 (vụ A, ô Hàng lỗi), gửi HTSP nhờ sửa 2 (HTSP nhận ô Hàng sửa) → Gia công giữ 3, HTSP giữ 2
//                           PO-ACTB 10: Kho → Gia công 10, không lỗi (không được hiện trong danh sách PO)
//     KH-ACTF (Workflow OFF) PO-ACTF 10: Kho → Gia công 10, Gia công báo lỗi 2 (vụ F)
//   GET /harness/act → { vuA, vuF, rows: dòng việc không ra SP còn hiệu lực (người, PO, vụ, Qty) }.
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;

public static class HarnessAct
{
    public static async Task<object> SeedAsync(AppDbContext db)
    {
        if (!db.KhPlans.List.Any(p => p.PlanNo == "KH-ACT"))
        {
            var admin = db.Users.List.First(u => u.Username == "admin");
            var cust = db.Customers.List.First();
            var t0 = DateTime.Now.AddHours(-3);
            foreach (var (cat, code, name, groups) in new[] { ("ACT-SUA", "SH", "Sửa hàng lỗi", new[] { "GC", "HTSP" }), ("ACT-KCS", "KV", "Kiểm lại hàng lỗi", new[] { "KCS" }) })
            {
                db.StandardWtsTasks.Add(new StandardWtsTask { CategoryCode = cat, CategoryName = name, TaskCode = code, TaskName = name, IsActive = true, CreatedBy = admin.UserId });
                foreach (var g in groups)
                    db.WtsCategoryGroupMappings.Add(new WtsCategoryGroupMapping { CategoryCode = cat, CategoryName = name, ProcessGroup = g, CreatedBy = admin.UserId, CreatedAt = t0 });
            }
            await db.SaveChangesAsync(); db.Fixup();
            var catNg = db.NgCategories.List.First(c => c.IsActive);
            var svc = new HandoverService(db);
            async Task Must(Task<(bool Ok, string Error)> t, string what) { var r = await t; if (!r.Ok) throw new Exception("act-seed " + what + ": " + r.Error); db.Fixup(); }
            long Last() => db.HandoverTransactions.List.Max(x => x.HandoverTxId);
            async Task<KhPlanDetail> Po(KhPlan plan, string po, int qty, int line)
            {
                var d = new KhPlanDetail { KhPlanId = plan.KhPlanId, LineNo = line, PartNo = "PART-ACT", PurchaseOrder = po, Quantity = qty, Unit = "EA", STD = t0.AddDays(10), CreatedAt = t0 };
                db.KhPlanDetails.Add(d); await db.SaveChangesAsync();
                db.KhPlanRouteSnapshotMachining.Add(new KhPlanRouteSnapshotMachining { KhPlanDetailId = d.KhPlanDetailId, StepOrder = 1, NC = "NC01", MachineRegistered = "M1", SetupTime = 5, MachiningTime = 2, InspectionTime = 1 });
                db.KhPlanRouteSnapshotMachining.Add(new KhPlanRouteSnapshotMachining { KhPlanDetailId = d.KhPlanDetailId, StepOrder = 2, NC = "NC02", MachineRegistered = "M2", SetupTime = 5, MachiningTime = 2, InspectionTime = 1 });
                db.KhoVatLieus.Add(new KhoVatLieu { PlanDetailId = d.KhPlanDetailId, IsActive = true, SoLuongThucNhan = qty, SoLuongKeHoach = qty, NgayNhanPhoi = t0, OrderVatLieu = "OVL-" + po, ViTriDePhoi = "ACT", SoPO = po, PartNo = "PART-ACT", CreatedAt = t0, CreatedBy = admin.UserId });
                await db.SaveChangesAsync(); db.Fixup();
                await Must(svc.IssueByCellAsync(d.KhPlanDetailId, "KHO", "GC", qty, admin.UserId, "MOI", false, "MOI"), po + " Kho giao GC");
                await Must(svc.ReceiveAsync(Last(), qty, 0, null, admin.UserId), po + " GC nhận");
                return d;
            }
            var plan = new KhPlan { PlanNo = "KH-ACT", PlanDate = t0, CustomerId = cust.CustomerId, ApplyWorkflow = true, CreatedBy = admin.UserId, CreatedAt = t0 };
            var planF = new KhPlan { PlanNo = "KH-ACTF", PlanDate = t0, CustomerId = cust.CustomerId, ApplyWorkflow = false, CreatedBy = admin.UserId, CreatedAt = t0 };
            db.KhPlans.Add(plan); db.KhPlans.Add(planF); await db.SaveChangesAsync();
            var a = await Po(plan, "PO-ACTA", 20, 1);
            await Po(plan, "PO-ACTB", 10, 2);
            var f = await Po(planF, "PO-ACTF", 10, 1);
            var gc = new List<string> { "GC" };
            await Must(svc.ReportNgAfterReceiveAsync(a.KhPlanDetailId, "GC", HandoverNgSource.Chua, "NC01", 5, HandoverNgSource.DauRa, "GC", "", null, admin.UserId, gc, catNg.NgCategoryId), "PO-ACTA GC báo lỗi 5");
            var vuA = db.HandoverNgReports.List.Where(r => r.KhPlanDetailId == a.KhPlanDetailId).OrderBy(r => r.HandoverNgReportId).Last().NgCaseId!.Value;
            await Must(svc.IssueByCellAsync(a.KhPlanDetailId, "GC", "HTSP", 2, admin.UserId, "LOI", false, "SUA", ngCaseId: vuA), "PO-ACTA GC gửi HTSP sửa 2");
            await Must(svc.ReceiveAsync(Last(), 2, 0, null, admin.UserId), "PO-ACTA HTSP nhận ô Hàng sửa 2");
            await Must(svc.ReportNgAfterReceiveAsync(f.KhPlanDetailId, "GC", HandoverNgSource.Chua, "NC01", 2, HandoverNgSource.DauRa, "GC", "", null, admin.UserId, gc, catNg.NgCategoryId), "PO-ACTF GC báo lỗi 2");
        }
        return await StateAsync(db, new HandoverLedgerService(db));
    }

    public static async Task<object> StateAsync(AppDbContext db, HandoverLedgerService l)
    {
        int Det(string po) => db.KhPlanDetails.List.First(d => d.PurchaseOrder == po).KhPlanDetailId;
        long Vu(string po) => db.HandoverNgReports.List.Where(r => r.KhPlanDetailId == Det(po)).OrderBy(r => r.HandoverNgReportId).First().NgCaseId!.Value;
        var la = await l.GetLedgerForDetailAsync(Det("PO-ACTA"));
        var vuA = Vu("PO-ACTA"); var vuF = Vu("PO-ACTF");
        return new
        {
            vuA, vuF, noA = NgCaseNo.Format(vuA), noF = NgCaseNo.Format(vuF),
            gcA = la!.CaseHeld(vuA, "GC", HandoverCell.Loi) + la.CaseHeld(vuA, "GC", HandoverCell.Sua),
            htspA = la.CaseHeld(vuA, "HTSP", HandoverCell.Loi) + la.CaseHeld(vuA, "HTSP", HandoverCell.Sua),
            rows = db.WorkerActivityLogs.List.Where(x => !x.IsVoided).OrderBy(x => x.ActivityLogId)
                .Select(x => new { x.ActivityLogId, user = db.Users.List.FirstOrDefault(u => u.UserId == x.WorkerId)?.Username, x.RefKhPlanDetailId,
                    po = x.RefKhPlanDetailId == null ? null : db.KhPlanDetails.List.First(d => d.KhPlanDetailId == x.RefKhPlanDetailId).PurchaseOrder, x.NgCaseId, Qty = x.GetType().GetProperty("Qty")?.GetValue(x), x.WtsCode })   // phản chiếu: bản cũ (chưa có cột Qty) vẫn dựng harness được.ToList(),
        };
    }
}
