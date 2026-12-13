using MES.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace MES.Web.Data
{
    /// <summary>AppDbContext giả: chỉ các bảng HandoverService / HandoverLedgerService dùng.</summary>
    public class AppDbContext : DbContext
    {
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<User> Users => Set<User>();
        public DbSet<KhPlan> KhPlans => Set<KhPlan>();
        public DbSet<KhPlanDetail> KhPlanDetails => Set<KhPlanDetail>();
        public DbSet<KhoVatLieu> KhoVatLieus => Set<KhoVatLieu>();
        public DbSet<KhoVatLieuChangeLog> KhoVatLieuChangeLogs => Set<KhoVatLieuChangeLog>();
        public DbSet<KhPlanDetailChangeLog> KhPlanDetailChangeLogs => Set<KhPlanDetailChangeLog>();
        public DbSet<WtsProductionLog> WtsProductionLogs => Set<WtsProductionLog>();
        public DbSet<HandoverTransaction> HandoverTransactions => Set<HandoverTransaction>();
        public DbSet<HandoverReceive> HandoverReceives => Set<HandoverReceive>();
        public DbSet<HandoverNgReport> HandoverNgReports => Set<HandoverNgReport>();   // [GN-NG-AFTER]
        public DbSet<HandoverRepairResult> HandoverRepairResults => Set<HandoverRepairResult>();   // [GC-SUA-TAI-CHO]
        public DbSet<HandoverRepairCheck> HandoverRepairChecks => Set<HandoverRepairCheck>();      // [GC-SUA-TAI-CHO]
        public DbSet<HandoverTxClose> HandoverTxCloses => Set<HandoverTxClose>();                 // [K5-CLOSE-NHIEU 2026-11-06]
        public DbSet<HandoverXxn> HandoverXxns => Set<HandoverXxn>();   // [XXN-KH 2026-12-13] KCS kết thúc XXN (SQL 28)
        public DbSet<HandoverReplacement> HandoverReplacements => Set<HandoverReplacement>();     // [KHACH-GUI-LAI 2026-11-11] Gói 14 phôi bù
        public DbSet<KhPlanDeletedDetail> KhPlanDeletedDetails => Set<KhPlanDeletedDetail>();       // [KHE-5 2026-11-06]
        public DbSet<NgCategory> NgCategories => Set<NgCategory>();                   // [VULOI]
        public DbSet<NgCategoryChangeLog> NgCategoryChangeLogs => Set<NgCategoryChangeLog>();
        public DbSet<NgCase> NgCases => Set<NgCase>();
        public DbSet<KhPlanRouteSnapshotMachining> KhPlanRouteSnapshotMachining => Set<KhPlanRouteSnapshotMachining>();
        public DbSet<KhPlanRouteSnapshotTaro> KhPlanRouteSnapshotTaro => Set<KhPlanRouteSnapshotTaro>();
        public DbSet<KhPlanRouteSnapshotBavia> KhPlanRouteSnapshotBavia => Set<KhPlanRouteSnapshotBavia>();
        public DbSet<KhPlanRouteSnapshotWashing> KhPlanRouteSnapshotWashing => Set<KhPlanRouteSnapshotWashing>();
        public DbSet<KhPlanRouteSnapshotInspection> KhPlanRouteSnapshotInspection => Set<KhPlanRouteSnapshotInspection>();
        public DbSet<KhPlanRouteSnapshotPackaging> KhPlanRouteSnapshotPackaging => Set<KhPlanRouteSnapshotPackaging>();
        public DbSet<KhPlanRouteSnapshotMachineExclude> KhPlanRouteSnapshotMachineExclude => Set<KhPlanRouteSnapshotMachineExclude>();

        public DbSet<PartMaster> PartMasters => Set<PartMaster>();
        public DbSet<PartMasterAttribute> PartMasterAttributes => Set<PartMasterAttribute>();
        public DbSet<UserGroup> UserGroups => Set<UserGroup>();
        public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();   // [INTERNET-USER 2026-12-12] kịch bản auth U20
        public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
        public DbSet<FileStorage> FileStorages => Set<FileStorage>();
        public DbSet<FileAttachment> FileAttachments => Set<FileAttachment>();
        public DbSet<ThietBi> ThietBis => Set<ThietBi>();
        public DbSet<ThietBiChangeLog> ThietBiChangeLogs => Set<ThietBiChangeLog>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<DepartmentChangeLog> DepartmentChangeLogs => Set<DepartmentChangeLog>();
        public DbSet<CustomerChangeLog> CustomerChangeLogs => Set<CustomerChangeLog>();
        public DbSet<PartMachiningTiming> PartMachiningTimings => Set<PartMachiningTiming>();
        public DbSet<PartMachiningTimingConfirm> PartMachiningTimingConfirms => Set<PartMachiningTimingConfirm>();
        public DbSet<PartStepStdTimeConfirm> PartStepStdTimeConfirms => Set<PartStepStdTimeConfirm>();
        public DbSet<KhPlanRouteSnapshotMachiningTiming> KhPlanRouteSnapshotMachiningTimings => Set<KhPlanRouteSnapshotMachiningTiming>();
        public DbSet<KhPlanRouteSnapshotStdConfirm> KhPlanRouteSnapshotStdConfirms => Set<KhPlanRouteSnapshotStdConfirm>();
        public DbSet<StandardWtsTaskGop> StandardWtsTaskGops => Set<StandardWtsTaskGop>();                       // [TARO-3T-GOP 2026-11-06]
        public DbSet<KhPlanRouteSnapshotWtsGop> KhPlanRouteSnapshotWtsGops => Set<KhPlanRouteSnapshotWtsGop>();   // [TARO-3T-GOP 2026-11-06]
        public DbSet<WtsProductionLogStd> WtsProductionLogStds => Set<WtsProductionLogStd>();
        public DbSet<StdUpdateBatch> StdUpdateBatches => Set<StdUpdateBatch>();
        public DbSet<StdUpdateBatchDetail> StdUpdateBatchDetails => Set<StdUpdateBatchDetail>();
        public DbSet<DoGa> DoGas => Set<DoGa>();
        public DbSet<DoGaMuonTraLog> DoGaMuonTraLogs => Set<DoGaMuonTraLog>();
        public DbSet<DoGaChangeLog> DoGaChangeLogs => Set<DoGaChangeLog>();
        public DbSet<Dao> Daos => Set<Dao>();
        public DbSet<DaoChangeLog> DaoChangeLogs => Set<DaoChangeLog>();
        public DbSet<StandardWtsTask> StandardWtsTasks => Set<StandardWtsTask>();
        public DbSet<StandardWtsTaskChangeLog> StandardWtsTaskChangeLogs => Set<StandardWtsTaskChangeLog>();
        public DbSet<WtsCategoryGroupMapping> WtsCategoryGroupMappings => Set<WtsCategoryGroupMapping>();
        public DbSet<PartMachiningStep> PartMachiningSteps => Set<PartMachiningStep>();
        public DbSet<PartTaroStep> PartTaroSteps => Set<PartTaroStep>();
        public DbSet<PartBaviaStep> PartBaviaSteps => Set<PartBaviaStep>();
        public DbSet<PartWashingStep> PartWashingSteps => Set<PartWashingStep>();
        public DbSet<PartInspectionStep> PartInspectionSteps => Set<PartInspectionStep>();
        public DbSet<PartPackagingStep> PartPackagingSteps => Set<PartPackagingStep>();
        public DbSet<PartProcessStepChangeLog> PartProcessStepChangeLogs => Set<PartProcessStepChangeLog>();
        public DbSet<MachineExcludeSetting> MachineExcludeSettings => Set<MachineExcludeSetting>();
        public DbSet<WorkerActivityLog> WorkerActivityLogs => Set<WorkerActivityLog>();
        public DbSet<WtsExtraItemLog> WtsExtraItems => Set<WtsExtraItemLog>();
        public DbSet<CaLamViec> CaLamViecs => Set<CaLamViec>();
        public DbSet<CaLamViecChangeLog> CaLamViecChangeLogs => Set<CaLamViecChangeLog>();   // [CA-LOG 2026-11-06]
        public DbSet<CaLamViec_NghiGiaiLao> CaLamViec_NghiGiaiLaos => Set<CaLamViec_NghiGiaiLao>();
        public DbSet<WtsBreakWorkLog> WtsBreakWorkLogs => Set<WtsBreakWorkLog>();   // [ML17-XN]

        public AppDbContext()
        {
            // tạo sẵn mọi set để snapshot giao dịch luôn thấy đủ bảng
            _ = Customers; _ = Users; _ = KhPlans; _ = KhPlanDetails; _ = KhoVatLieus; _ = KhoVatLieuChangeLogs; _ = KhPlanDetailChangeLogs; _ = WtsProductionLogs;
            _ = NgCategories; _ = NgCategoryChangeLogs; _ = NgCases;   // [VULOI]
            _ = HandoverRepairResults; _ = HandoverRepairChecks;   // [GC-SUA-TAI-CHO]
            _ = StandardWtsTaskGops; _ = KhPlanRouteSnapshotWtsGops;   // [TARO-3T-GOP] 06/11 — giao dịch quay lại phải thấy 2 bảng
            _ = HandoverReplacements;   // [KHACH-GUI-LAI] giao dịch quay lại phải thấy bảng phiếu bù
            _ = HandoverXxns;   // [XXN-KH 2026-12-13] giao dịch quay lại phải thấy bảng Kết quả XXN
            _ = SystemSettings;   // [INTERNET-USER 2026-12-12]
            _ = HandoverTxCloses; _ = KhPlanDeletedDetails; _ = CaLamViecChangeLogs;   // [K5-CLOSE-NHIEU][KHE-5][CA-LOG] 06/11 — giao dịch quay lại phải thấy cả 3 bảng
            _ = HandoverTransactions; _ = HandoverNgReports; _ = HandoverReceives; _ = KhPlanRouteSnapshotMachining; _ = KhPlanRouteSnapshotTaro;
            _ = KhPlanRouteSnapshotBavia; _ = KhPlanRouteSnapshotWashing; _ = KhPlanRouteSnapshotInspection;
            _ = KhPlanRouteSnapshotPackaging; _ = KhPlanRouteSnapshotMachineExclude;
            _ = WorkerActivityLogs; _ = WtsExtraItems; _ = WtsBreakWorkLogs; _ = CaLamViecs; _ = CaLamViec_NghiGiaiLaos;   // [ML17-XN]
        }

        public override void Fixup()
        {
            var users = Users.List.ToDictionary(u => u.UserId);
            var txById = HandoverTransactions.List.ToDictionary(t => t.HandoverTxId);
            foreach (var t in HandoverTransactions.List)
            {
                t.Receives = new List<HandoverReceive>();
                if (users.TryGetValue(t.IssuedBy, out var u)) t.IssuedByUser = u;
            }
            foreach (var r in HandoverReceives.List)
            {
                if (txById.TryGetValue(r.HandoverTxId, out var t)) { r.Transaction = t; t.Receives.Add(r); }
                if (users.TryGetValue(r.ReceivedBy, out var u)) r.ReceivedByUser = u;
            }
            // [GC-SUA-TAI-CHO] Kết quả sửa ↔ lần KCS xác nhận, người ghi / xác nhận / huỷ (EF tự nối)
            var repById = HandoverRepairResults.List.ToDictionary(r => r.HandoverRepairResultId);
            foreach (var r in HandoverRepairResults.List)
            {
                r.Checks = new List<HandoverRepairCheck>();
                if (users.TryGetValue(r.CreatedBy, out var u)) r.CreatedByUser = u;
                r.VoidedByUser = r.VoidedBy != null && users.TryGetValue(r.VoidedBy.Value, out var vu) ? vu : null;
            }
            foreach (var x in HandoverXxns.List)   // [XXN-KH] người bấm / huỷ (EF tự nối)
            {
                if (users.TryGetValue(x.CreatedBy, out var u)) x.CreatedByUser = u;
                x.VoidedByUser = x.VoidedBy != null && users.TryGetValue(x.VoidedBy.Value, out var vu) ? vu : null;
            }
            foreach (var c in HandoverRepairChecks.List)
            {
                if (repById.TryGetValue(c.HandoverRepairResultId, out var r)) { c.RepairResult = r; r.Checks.Add(c); }
                if (users.TryGetValue(c.CheckedBy, out var u)) c.CheckedByUser = u;
                c.VoidedByUser = c.VoidedBy != null && users.TryGetValue(c.VoidedBy.Value, out var vu) ? vu : null;
            }
            var dets = KhPlanDetails.List.ToDictionary(d => d.KhPlanDetailId);   // [WTS-SVC] WtsSaveService.CheckMachineOverlapAsync Include(l => l.KhPlanDetail) đọc số PO
            foreach (var w in WtsProductionLogs.List)
            {
                if (users.TryGetValue(w.WorkerId, out var u)) w.Worker = u;
                if (dets.TryGetValue(w.KhPlanDetailId, out var d)) w.KhPlanDetail = d;
            }
            // [CHUOI] Part Master → snapshot bằng hàm thật:
            //  - User.Group theo GroupId (Part*Service.EnsurePermissionAsync đọc user.Group)
            //  - PartMachiningStep.Timings = máy đồng dạng ĐANG DÙNG (CopyRouteSnapshotAsync thật Include(t => t.IsActive))
            //  - KhPlanRouteSnapshotMachining.TimingRows nối thêm dòng theo MachiningSnapshotId (không bỏ dòng seed sẵn)
            var groups = UserGroups.List.ToDictionary(g => g.GroupId);
            foreach (var u in Users.List)
                if (u.Group == null && u.GroupId != null && groups.TryGetValue(u.GroupId.Value, out var g)) u.Group = g;
            var timByStep = PartMachiningTimings.List.Where(t => t.IsActive).GroupBy(t => t.StepId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var s in PartMachiningSteps.List)
                s.Timings = timByStep.TryGetValue(s.StepId, out var ts) ? ts.ToList() : new List<PartMachiningTiming>();
            var snapTim = KhPlanRouteSnapshotMachiningTimings.List.GroupBy(t => t.MachiningSnapshotId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var m in KhPlanRouteSnapshotMachining.List)
                if (snapTim.TryGetValue(m.SnapshotId, out var ts))
                    foreach (var t in ts) if (!m.TimingRows.Contains(t)) m.TimingRows.Add(t);
        }
    }
}
