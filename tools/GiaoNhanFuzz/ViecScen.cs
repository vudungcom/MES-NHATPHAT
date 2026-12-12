// [ML16-ACT][TOOLS-PUSH 2026-11-01] Kịch bản cố định `viec`: "Việc không ra sản phẩm" (WorkerActivityLogs) qua HÀM THẬT
//   WtsSaveService.SaveActivityAsync / VoidRowAsync. Dựng lại ca kịch bản viec của gói ML2 (30/10) — bản cũ ở zip sandbox, chưa lên master.
//   Luật (Sổ luật · ML16-ACT): chỉ hôm nay · giờ tròn phút · mã CV phải có trong WTS tiêu chuẩn + thuộc nhóm WTS của người nhập (Admin bỏ qua) ·
//   PO + vụ lỗi tuỳ chọn, vụ phải thuộc PO · chặn chồng giờ với WTS / việc khác của CHÍNH người đó (chạm mép không tính) ·
//   sửa = huỷ dòng cũ + dòng mới (append-only, mục phát sinh chép sang) · chỉ sửa / xoá dòng của mình, hôm nay · KHÔNG đổi sổ số lượng PO.
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;
using Microsoft.EntityFrameworkCore;

public static class ViecScen
{
    static int fails = 0;
    static void Ok(bool cond, string name, string? info = null)
    {
        Console.WriteLine((cond ? "  ĐẠT  " : "  SAI  ") + name + (info != null && !cond ? "\n         → " + info.Replace("\n", "\n           ") : ""));
        if (!cond) fails++;
    }
    static void Eq(string? got, string expect, string name) => Ok(got == expect, name, $"có:  {got}\n           cần: {expect}");

    static readonly DateTime D = DateTime.Today;
    const int UGc = 7;   // người nhập có quyền WTS Gia công (không Admin)

    /// <summary>Seed của kịch bản wts (PO1 Workflow ON 40 chiếc đã vào GC) + mã CV "VS" (nhóm CHUNG → GC), "XX" (nhóm KHAC, không ánh xạ),
    /// "NG0" đã ngưng; nhóm quyền WTSGC (Xem + Sửa "Nhập WTS: Gia công") cho u7.</summary>
    static async Task<AppDbContext> SeedAsync(int po1 = 40)
    {
        var db = await WtsScen.SeedAsync(po1);
        db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 1, CategoryCode = "CHUNG", CategoryName = "Việc chung", TaskCode = "VS", TaskName = "Vệ sinh máy", IsActive = true });
        db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 2, CategoryCode = "KHAC", CategoryName = "Khác", TaskCode = "XX", TaskName = "Việc nhóm khác", IsActive = true });
        db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 3, CategoryCode = "CHUNG", CategoryName = "Việc chung", TaskCode = "NG0", TaskName = "Mã đã ngưng", IsActive = false });
        db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 1, CategoryCode = "CHUNG", ProcessGroup = "GC" });
        var g = new UserGroup { GroupId = 77, GroupCode = "WTSGC", GroupName = "WTS Gia công (thử)", IsActive = true, Permissions = FuzzPerm.Json(MES.Web.Constants.SystemPermissions.WtsGc) };
        db.UserGroups.List.Add(g);
        db.Users.List.Add(new User { UserId = UGc, Username = "u7", FullName = "U7", IsActive = true, Group = g, GroupId = 77 });
        db.Users.List.Add(new User { UserId = 8, Username = "u8", FullName = "U8", IsActive = true, Group = g, GroupId = 77 });
        db.Fixup();
        return db;
    }

    static WtsSaveService.WtsActivityRequest Req(int user, string? code, DateTime s, DateTime e, int? po = null, long? vu = null, string? notes = null, long? edit = null, decimal? qty = null)
        => new() { UserId = user, WtsCode = code, StartTime = s, EndTime = e, RefKhPlanDetailId = po, NgCaseId = vu, Notes = notes, ActivityLogId = edit, CaId = 1, Qty = qty };   // [ACT-SL-VU] + Số lượng

    static int Acts(AppDbContext db, bool active = true) => db.WorkerActivityLogs.List.Count(a => !active || !a.IsVoided);
    static async Task<string> SoPo(AppDbContext db, int id) => System.Text.Json.JsonSerializer.Serialize(await new HandoverLedgerService(db).GetLedgerForDetailAsync(id));

    public static async Task<int> Run()
    {
        Console.WriteLine("[X1] Kiểm đầu vào — từng lời báo, không ghi dòng nào");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db); int n0 = Acts(db, false);
            Eq((await s.SaveActivityAsync(Req(UGc, " ", D.AddHours(9), D.AddHours(10)))).ErrorMsg, "Chưa chọn Mã CV.", "Mã CV trống");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddDays(-1).AddHours(9), D.AddDays(-1).AddHours(10)))).ErrorMsg, "Việc không ra sản phẩm chỉ nhập cho ngày hôm nay.", "Ngày hôm qua");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(10), D.AddHours(10)))).ErrorMsg, "T.Kết thúc phải sau T.Bắt đầu.", "Kết thúc = bắt đầu");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(23), D.AddDays(1).AddHours(1)))).ErrorMsg, "T.Kết thúc phải trong ngày hôm nay.", "Kết thúc qua ngày mai");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), notes: new string('a', WtsSaveService.ActivityNotesMax + 1)))).ErrorMsg,
               $"Ghi chú dài quá {WtsSaveService.ActivityNotesMax} ký tự.", "Ghi chú quá dài");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), vu: 1))).ErrorMsg, $"Chọn PO trước khi chọn {NgCaseNo.Term}.", "Chọn vụ mà chưa chọn PO");
            Eq((await s.SaveActivityAsync(Req(UGc, "ZZZ", D.AddHours(9), D.AddHours(10)))).ErrorMsg, "Mã CV ZZZ không có trong WTS tiêu chuẩn hoặc đã ngưng dùng.", "Mã không có");
            Eq((await s.SaveActivityAsync(Req(UGc, "NG0", D.AddHours(9), D.AddHours(10)))).ErrorMsg, "Mã CV NG0 không có trong WTS tiêu chuẩn hoặc đã ngưng dùng.", "Mã đã ngưng");
            Eq((await s.SaveActivityAsync(Req(UGc, "XX", D.AddHours(9), D.AddHours(10)))).ErrorMsg,
               "Mã CV XX không thuộc nhóm WTS của bạn (WTS tiêu chuẩn → Cấu hình nhóm) — nhờ Admin thêm.", "Mã thuộc nhóm WTS người nhập không có");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 999))).ErrorMsg, "PO đã chọn không còn trong Kế hoạch — chọn lại.", "PO không còn");
            Eq((await s.SaveActivityAsync(Req(99, "VS", D.AddHours(9), D.AddHours(10)))).ErrorMsg, "Tài khoản không hoạt động — đăng nhập lại.", "Tài khoản không có");
            Ok(Acts(db, false) == n0 && db.WtsBreakWorkLogs.List.Count == 0, "Không dòng việc / dòng nghỉ nào được ghi");
        }

        Console.WriteLine("[X2] Lưu được: dòng đúng, giờ tròn phút, mã chuẩn hoá, PO + vụ chỉ là nhãn — sổ số lượng PO giống hệt trước / sau");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            // vụ lỗi của PO1: 1 dòng WTS NG (hàm thật) → NgCases
            var g = WtsScen.Gc(); g.Rows.Add(WtsScen.Row(1, 4, 1, D.AddHours(7), D.AddHours(8), cat: 1)); var rg = await s.SaveGroupAsync(g); db.Fixup();
            var vu = db.NgCases.List.Single(c => c.KhPlanDetailId == 1).NgCaseId;
            var so0 = await SoPo(db, 1); var so2 = await SoPo(db, 2);
            int case0 = db.NgCases.List.Count, tx0 = db.HandoverTransactions.List.Count, wts0 = db.WtsProductionLogs.List.Count;
            var r = await s.SaveActivityAsync(Req(UGc, " vs ", D.AddHours(9).AddSeconds(40), D.AddHours(10).AddSeconds(10), po: 1, vu: vu, notes: "  sửa đồ gá  ", qty: 1));   // [ACT-SL-VU] có PO → vụ + Số lượng
            db.Fixup();
            var a = db.WorkerActivityLogs.List.LastOrDefault();
            Ok(rg.Ok && r.Ok && a != null && a.WorkerId == UGc && a.WtsCode == "VS" && a.WtsName == "Vệ sinh máy" && a.Notes == "sửa đồ gá"
               && a.StartTime == D.AddHours(9).AddMinutes(1) && a.EndTime == D.AddHours(10) && a.WorkDate == DateOnly.FromDateTime(D)
               && a.RefKhPlanDetailId == 1 && a.NgCaseId == vu && a.Qty == 1 && !a.IsVoided,
               "1 dòng: người, mã 'VS' (gõ ' vs '), tên, ghi chú cắt trắng, 09:00:40 → 09:01, 10:00:10 → 10:00, PO + vụ", rg.ErrorMsg + " | " + r.ErrorMsg);
            Ok(await SoPo(db, 1) == so0 && await SoPo(db, 2) == so2, "Sổ số lượng PO1 + PO2 không đổi (việc không ra SP không phải chứng từ số lượng)");
            Ok(db.NgCases.List.Count == case0 && db.HandoverTransactions.List.Count == tx0 && db.WtsProductionLogs.List.Count == wts0, "Không sinh vụ lỗi / phiếu / dòng WTS nào");
            // vụ của PO khác → chặn
            var bad = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(11), D.AddHours(12), po: 2, vu: vu));
            Eq(bad.ErrorMsg, $"{NgCaseNo.TermCap} {NgCaseNo.Format(vu)} không thuộc PO đã chọn — chọn lại.", "Vụ lỗi không thuộc PO đã chọn: chặn");
            // Admin không cần ánh xạ nhóm
            var ad = await s.SaveActivityAsync(Req(1, "XX", D.AddHours(11), D.AddHours(12)));
            Ok(ad.Ok, "Admin lưu mã nhóm KHAC (không ánh xạ) được", ad.ErrorMsg);
        }

        Console.WriteLine("[X3] Trùng giờ chỉ xét CHÍNH người nhập (WTS sản xuất + việc khác), chạm mép không tính");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            // u2 có WTS sản xuất 08:00–09:00 (NC1, PO1)
            var g = WtsScen.Gc(); g.Rows.Add(WtsScen.Row(1, 2, 0, D.AddHours(8), D.AddHours(9))); var rg = await s.SaveGroupAsync(g);
            // u2 thuộc nhóm XUONG (không có quyền WTS) → cho u2 vào nhóm WTSGC để kiểm trùng giờ (không đổi luật quyền)
            db.Users.List.First(u => u.UserId == 2).GroupId = 77; db.Users.List.First(u => u.UserId == 2).Group = db.UserGroups.List.First(x => x.GroupId == 77); db.Fixup();
            var r1 = await s.SaveActivityAsync(Req(2, "VS", D.AddHours(8).AddMinutes(30), D.AddHours(9).AddMinutes(30)));
            Ok(!r1.Ok && r1.ErrorMsg == "Trùng giờ với dòng WTS của bạn 08:00–09:00 (PO PO1 · NC1) — sửa giờ cho khỏi chồng nhau.", "Chồng WTS sản xuất của chính mình: chặn, nêu PO + NC", rg.ErrorMsg + " | " + r1.ErrorMsg);
            var r2 = await s.SaveActivityAsync(Req(2, "VS", D.AddHours(9), D.AddHours(10)));
            Ok(r2.Ok, "Chạm mép 09:00 (bắt đầu = kết thúc WTS): được", r2.ErrorMsg);
            var r3 = await s.SaveActivityAsync(Req(2, "VS", D.AddHours(9).AddMinutes(45), D.AddHours(10).AddMinutes(30)));
            Eq(r3.ErrorMsg, "Trùng giờ với việc VS 09:00–10:00 đã lưu — sửa giờ cho khỏi chồng nhau.", "Chồng việc khác của chính mình: chặn");
            var r4 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(8).AddMinutes(30), D.AddHours(9).AddMinutes(30)));
            Ok(r4.Ok, "Người khác cùng giờ: được (trùng giờ chỉ xét chính người nhập)", r4.ErrorMsg);
            var vv = db.WorkerActivityLogs.List.First(a => a.WorkerId == 2 && !a.IsVoided);
            var vd = await s.VoidRowAsync(new WtsSaveService.WtsVoidRequest { ActivityLogId = vv.ActivityLogId, UserId = 2 });
            var r5 = await s.SaveActivityAsync(Req(2, "VS", D.AddHours(9).AddMinutes(45), D.AddHours(10).AddMinutes(30)));
            Ok(vd.Ok && r5.Ok, "Dòng đã xoá (IsVoided) không tính trùng giờ", vd.ErrorMsg + " | " + r5.ErrorMsg);
        }

        Console.WriteLine("[X4] Sửa = huỷ dòng cũ + dòng mới (append-only); chỉ dòng của mình, hôm nay, chưa bị huỷ; mục phát sinh chép sang");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            var r0 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(13), D.AddHours(14), notes: "a")); db.Fixup();
            var old = db.WorkerActivityLogs.List.Last();
            db.WtsExtraItems.List.Add(new WtsExtraItemLog { Id = 501, ActivityLogId = old.ActivityLogId, WtsCode = "PS", WtsName = "Phát sinh", Minutes = 5, CreatedAt = D });
            db.Fixup();
            int n0 = Acts(db, false);
            // sửa giờ đè lên chính dòng đang sửa: không tính trùng với chính nó
            var r1 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(13).AddMinutes(30), D.AddHours(14).AddMinutes(30), notes: "b", edit: old.ActivityLogId)); db.Fixup();
            var neu = db.WorkerActivityLogs.List.Last();
            Ok(r0.Ok && r1.Ok && old.IsVoided && old.VoidReason == "Sửa lại" && old.VoidedBy == UGc && Acts(db, false) == n0 + 1 && Acts(db) == 1
               && neu.ActivityLogId != old.ActivityLogId && neu.Notes == "b" && neu.StartTime == D.AddHours(13).AddMinutes(30),
               "Dòng cũ huỷ ('Sửa lại', người sửa), dòng mới ghi thêm — không UPDATE nội dung dòng cũ", r0.ErrorMsg + " | " + r1.ErrorMsg);
            Ok(db.WtsExtraItems.List.Any(e => e.ActivityLogId == neu.ActivityLogId && e.WtsCode == "PS" && e.Minutes == 5)
               && db.WtsExtraItems.List.Any(e => e.Id == 501 && e.ActivityLogId == old.ActivityLogId), "Mục phát sinh chép sang dòng mới, dòng cũ giữ nguyên");
            var r2 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(15), D.AddHours(16), edit: old.ActivityLogId));
            Eq(r2.ErrorMsg, "Dòng này đã bị sửa / xoá ở nơi khác (tab khác) — tải lại trang rồi sửa lại.", "Sửa lại dòng đã huỷ (tab cũ): chặn");
            var r3 = await s.SaveActivityAsync(Req(8, "VS", D.AddHours(15), D.AddHours(16), edit: neu.ActivityLogId));
            Eq(r3.ErrorMsg, WtsSaveService.ActNoPermEditOther, "Sửa dòng của người khác (không quyền cao hơn): chặn — đáp án đổi 20/11 [ACT-SUA-CU] (trước: 'Không tìm thấy dòng cần sửa của bạn')");
            db.WorkerActivityLogs.List.Add(new WorkerActivityLog { ActivityLogId = 900, WorkerId = UGc, WorkDate = DateOnly.FromDateTime(D.AddDays(-1)), WtsCode = "VS", WtsName = "Vệ sinh máy",
                                                                   StartTime = D.AddDays(-1).AddHours(9), EndTime = D.AddDays(-1).AddHours(10), CreatedAt = D.AddDays(-1) });
            db.Fixup();
            var r4 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(15), D.AddHours(16), edit: 900));
            Eq(r4.ErrorMsg, WtsSaveService.ActNoPermEditOld, "Sửa dòng hôm qua (không quyền cao hơn): chặn — đáp án đổi 20/11 [ACT-SUA-CU] (trước: 'Chỉ sửa được dòng của ngày hôm nay.')");
            Ok(Acts(db, false) == n0 + 2 && db.WorkerActivityLogs.List.Count(a => a.ActivityLogId == 900 && !a.IsVoided) == 1, "3 lần bị chặn không ghi / huỷ gì");
        }

        Console.WriteLine("[X5] Ngẫu nhiên 300 lượt (lưu / sửa / xoá, 3 người): mỗi người không có 2 khoảng hiệu lực chồng nhau; sổ PO không đổi; dòng huỷ không mất");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            foreach (var u in db.Users.List.Where(u => u.UserId == 2 || u.UserId == 3)) { u.GroupId = 77; u.Group = db.UserGroups.List.First(x => x.GroupId == 77); }
            db.Fixup();
            var so0 = await SoPo(db, 1);
            var rnd = new Random(1101); int okN = 0, blockN = 0; string? bad = null; int everIds = 0;
            for (int i = 0; i < 300 && bad == null; i++)
            {
                int u = new[] { 2, 3, UGc }[rnd.Next(3)];
                var st = D.AddHours(6).AddMinutes(rnd.Next(0, 14 * 60) / 5 * 5); var en = st.AddMinutes(5 + rnd.Next(0, 24) * 5);
                if (en > D.AddDays(1)) en = D.AddDays(1);
                var mine = db.WorkerActivityLogs.List.Where(a => a.WorkerId == u && !a.IsVoided).ToList();
                int op = rnd.Next(10);
                WtsSaveService.WtsSaveResult r;
                if (op < 2 && mine.Any()) r = await s.VoidRowAsync(new WtsSaveService.WtsVoidRequest { ActivityLogId = mine[rnd.Next(mine.Count)].ActivityLogId, UserId = u });
                else if (op < 5 && mine.Any()) r = await s.SaveActivityAsync(Req(u, "VS", st, en, edit: mine[rnd.Next(mine.Count)].ActivityLogId));
                else r = await s.SaveActivityAsync(Req(u, "VS", st, en));   // [ACT-SL-VU] có PO thì phải vụ + Số lượng — phần đó ở [X8]
                db.Fixup();
                if (r.Ok) okN++; else blockN++;
                foreach (var grp in db.WorkerActivityLogs.List.Where(a => !a.IsVoided).GroupBy(a => a.WorkerId))
                {
                    var L = grp.OrderBy(a => a.StartTime).ToList();
                    for (int k = 1; k < L.Count; k++)
                        if (L[k].StartTime < L[k - 1].EndTime) bad = $"lượt {i}: người {grp.Key} có 2 khoảng chồng {L[k - 1].StartTime:HH:mm}–{L[k - 1].EndTime:HH:mm} / {L[k].StartTime:HH:mm}–{L[k].EndTime:HH:mm}";
                }
                if (db.WorkerActivityLogs.List.Count < everIds) bad = $"lượt {i}: số dòng giảm (mất dòng đã huỷ)";
                everIds = db.WorkerActivityLogs.List.Count;
                if (!r.Ok && r.ErrorMsg != null && !(r.ErrorMsg.StartsWith("Trùng giờ") || r.ErrorMsg.StartsWith("T.Kết thúc"))) bad = $"lượt {i}: lời báo lạ: {r.ErrorMsg}";
            }
            Ok(bad == null && okN > 50 && blockN > 10, $"300 lượt: {okN} lưu được, {blockN} bị chặn đúng luật, không người nào chồng giờ", bad);
            Ok(await SoPo(db, 1) == so0, "Sổ số lượng PO1 giống hệt trước khi chạy");
        }

        // [ML16-DOCS 2026-11-02] PO chỉ có giờ sửa (dòng "Việc không ra sản phẩm" ghi PO đó, kể cả đã huỷ) KHÔNG còn là PO trắng:
        //   WorkerActivityLogs.RefKhPlanDetailId có khoá ngoại → Xoá / Tách PO phải chặn trước (không để SQL báo lỗi giữa chừng).
        Console.WriteLine("[X6] ML16-DOCS — PO chỉ có giờ sửa (việc không ra SP, kể cả đã huỷ): Xoá / Tách PO bị chặn");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db); var kh = new KhPlanService(db);
            var plan = db.KhPlans.List.First(p => p.KhPlanId == 1);
            var d3 = new KhPlanDetail { STD = DateTime.Today, KhPlanDetailId = 3, KhPlanId = 1, KhPlan = plan, PartNo = "P", PurchaseOrder = "PO3", Quantity = 10, Unit = "EA", LineNo = 2 };
            db.KhPlanDetails.List.Add(d3); plan.Details.Add(d3); db.Fixup();
            var c0 = await PoGuard.CountDocsAsync(db, 3);
            Ok(!c0.HasAny, "PO3 mới (không phôi / WTS / phiếu / báo lỗi / giờ sửa): PO trắng", c0.Text());
            // [ACT-SL-VU 2026-12-12] dòng PO không mã vụ nay chỉ còn ở dữ liệu ghi trước bản này → ghi thẳng vào DB giả (như dòng cũ)
            db.WorkerActivityLogs.List.Add(new WorkerActivityLog { ActivityLogId = 9301, WorkerId = UGc, WorkDate = DateOnly.FromDateTime(D), StartTime = D.AddHours(9), EndTime = D.AddHours(10),
                WtsCode = "VS", WtsName = "Vệ sinh máy", Notes = "sua do ga PO3", RefKhPlanDetailId = 3, CreatedAt = D });
            var r = new WtsSaveService.WtsSaveResult { Ok = true };
            db.Fixup();
            var c1 = await PoGuard.CountDocsAsync(db, 3);
            Ok(r.Ok && c1.GioSuaAll == 1 && c1.HasAny && c1.Text() == "1 dòng việc không ra sản phẩm (giờ sửa) ghi PO này",
               "1 dòng việc không ra SP (dòng cũ) ghi PO3 → PoGuard đếm 1 dòng giờ sửa, HasAny", (r.ErrorMsg ?? "") + " · " + c1.Text());
            EfRaw().Clear();
            var del = await kh.DeleteDetailAsync(3, 1, "tao nham");
            Ok(!del.Success && del.Error!.Contains("1 dòng việc không ra sản phẩm (giờ sửa) ghi PO này") && db.KhPlanDetails.List.Any(x => x.KhPlanDetailId == 3) && EfRaw().Count == 0,
               "Xoá PO3: chặn, lời báo nêu dòng giờ sửa, không chạy lệnh xoá nào", del.Error);
            var act = db.WorkerActivityLogs.List.Single(a => a.RefKhPlanDetailId == 3);
            var vd = await s.VoidRowAsync(new WtsSaveService.WtsVoidRequest { ActivityLogId = act.ActivityLogId, UserId = UGc }); db.Fixup();
            var c2 = await PoGuard.CountDocsAsync(db, 3);
            del = await kh.DeleteDetailAsync(3, 1, "tao nham");
            Ok(vd.Ok && act.IsVoided && c2.GioSuaAll == 1 && !del.Success && del.Error!.Contains("giờ sửa"), "Huỷ dòng giờ sửa → vẫn đếm (lịch sử, khoá ngoại) → Xoá PO3 vẫn chặn", (vd.ErrorMsg ?? "") + " · " + del.Error);
            string? err = null; try { await kh.SplitPOAsync(3, new() { new() { PurchaseOrder = "PO3A", Quantity = 5 }, new() { PurchaseOrder = "PO3B", Quantity = 5 } }, 1, "tach"); } catch (Exception ex) { err = ex.Message; }
            Ok(err != null && err.Contains("không tách được") && err.Contains("giờ sửa") && !db.KhPlanDetails.List.Any(x => x.PurchaseOrder == "PO3A"), "Tách PO3: chặn, không sinh PO mới", err);
        }

        // [ML16-Q 2026-11-02] Hùng duyệt: chiều ngược lại — lưu WTS sản xuất chồng giờ "Việc không ra SP" đã lưu của CHÍNH người đó → chặn;
        //   khoá WTS_WORKER_ đầu tiên (thứ tự người → máy → PO); WTS chồng WTS (GC nhiều máy) vẫn được.
        Console.WriteLine("[X7] ML16-Q — lưu WTS sản xuất chồng giờ việc không ra SP của chính mình: chặn; chạm mép / người khác / việc đã huỷ: được; khoá người → máy → PO");
        {
            var db = await SeedAsync(1000); var s = WtsScen.Svc(db);   // [B3-SO-NGUYEN 06/11] PO1 1000: phần trộn ngẫu nhiên ghi WTS 1 chiếc / dòng (trước 0.01)
            db.Users.List.First(u => u.UserId == 2).GroupId = 77; db.Users.List.First(u => u.UserId == 2).Group = db.UserGroups.List.First(x => x.GroupId == 77); db.Fixup();
            var a1 = await s.SaveActivityAsync(Req(2, "VS", D.AddHours(10), D.AddHours(11)));
            int w0 = db.WtsProductionLogs.List.Count;
            var g = WtsScen.Gc(); g.Rows.Add(WtsScen.Row(1, 2, 0, D.AddHours(10).AddMinutes(30), D.AddHours(11).AddMinutes(30)));
            var r1 = await s.SaveGroupAsync(g);
            Ok(a1.Ok && !r1.Ok && r1.ErrorMsg == "Trùng giờ với việc không ra sản phẩm VS 10:00–11:00 đã lưu — sửa giờ, hoặc sửa / xoá dòng việc đó." && db.WtsProductionLogs.List.Count == w0,
               "WTS 10:30–11:30 chồng việc VS 10:00–11:00 của chính mình: chặn, không ghi dòng nào", a1.ErrorMsg + " | " + r1.ErrorMsg);
            var g2 = WtsScen.Gc(); g2.Rows.Add(WtsScen.Row(1, 2, 0, D.AddHours(11), D.AddHours(12)));
            Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.Clear();
            var r2 = await s.SaveGroupAsync(g2);
            var ln = Microsoft.EntityFrameworkCore.DatabaseFacade.LockNames.ToList();
            Ok(r2.Ok, "Chạm mép 11:00 (bắt đầu WTS = kết thúc việc): lưu được", r2.ErrorMsg);
            int iw = ln.IndexOf("WTS_WORKER_2"), im = ln.IndexOf("WTS_MACHINE_M1"), ip = ln.IndexOf("MES_PO_1");
            Ok(iw >= 0 && im > iw && ip > im, "Thứ tự khoá lúc lưu WTS: WTS_WORKER_2 → WTS_MACHINE_M1 → MES_PO_1", string.Join(",", ln));
            var g3 = WtsScen.Gc(machine: "M2"); g3.UserId = UGc; g3.Rows.Add(WtsScen.Row(1, 2, 0, D.AddHours(10).AddMinutes(30), D.AddHours(10).AddMinutes(50)));
            var r3 = await s.SaveGroupAsync(g3);
            Ok(r3.Ok, "Người khác (u7) cùng giờ việc của u2: lưu được (chỉ xét chính người nhập)", r3.ErrorMsg);
            var w11 = db.WtsProductionLogs.List.First(w => w.WorkerId == 2 && !w.IsVoided);
            var g4 = WtsScen.Gc(); var e4 = WtsScen.Row(1, 2, 0, D.AddHours(10).AddMinutes(15), D.AddHours(11)); e4.IsEditing = true; e4.WtsLogId = w11.WtsLogId; g4.Rows.Add(e4);
            var r4 = await s.SaveGroupAsync(g4); db.Fixup();
            Ok(!r4.Ok && r4.ErrorMsg!.StartsWith("Trùng giờ với việc không ra sản phẩm VS 10:00–11:00") && !w11.IsVoided,
               "Sửa dòng WTS 11:00–12:00 thành 10:15–11:00 (đè lên việc): chặn, dòng cũ KHÔNG bị huỷ", r4.ErrorMsg);
            var vv = db.WorkerActivityLogs.List.First(a => a.WorkerId == 2 && !a.IsVoided);
            var vd = await s.VoidRowAsync(new WtsSaveService.WtsVoidRequest { ActivityLogId = vv.ActivityLogId, UserId = 2 }); db.Fixup();
            var g5 = WtsScen.Gc(); g5.Rows.Add(WtsScen.Row(1, 2, 0, D.AddHours(10).AddMinutes(30), D.AddHours(10).AddMinutes(55)));
            var r5 = await s.SaveGroupAsync(g5);
            Ok(vd.Ok && r5.Ok, "Việc đã xoá (IsVoided) không tính trùng: WTS 10:30–10:55 lưu được", vd.ErrorMsg + " | " + r5.ErrorMsg);
            var g6 = WtsScen.Gc(machine: "M3"); g6.Rows.Add(WtsScen.Row(1, 1, 0, D.AddHours(10).AddMinutes(30), D.AddHours(10).AddMinutes(55)));
            var r6 = await s.SaveGroupAsync(g6);
            Ok(r6.Ok, "WTS chồng WTS của chính mình (GC đứng 2 máy M1 + M3): vẫn lưu được như cũ", r6.ErrorMsg);
            // ngẫu nhiên: u2 trộn lưu WTS (máy ngẫu nhiên) + việc không ra SP → không bao giờ có WTS hiệu lực chồng việc hiệu lực
            var rnd = new Random(1102); string? bad = null; int okW = 0, okA = 0, blk = 0;
            for (int i = 0; i < 200 && bad == null; i++)
            {
                var st = D.AddHours(6).AddMinutes(rnd.Next(0, 14 * 60) / 5 * 5); var en = st.AddMinutes(5 + rnd.Next(0, 12) * 5);
                if (en > D.AddDays(1)) en = D.AddDays(1);
                WtsSaveService.WtsSaveResult r;
                if (rnd.Next(2) == 0) { var gg = WtsScen.Gc(machine: "MR" + rnd.Next(1, 40)); gg.Rows.Add(WtsScen.Row(1, 1m, 0, st, en)); r = await s.SaveGroupAsync(gg); if (r.Ok) okW++; }
                else { r = await s.SaveActivityAsync(Req(2, "VS", st, en)); if (r.Ok) okA++; }
                if (!r.Ok) blk++;
                db.Fixup();
                var W = db.WtsProductionLogs.List.Where(w => w.WorkerId == 2 && !w.IsVoided).ToList();
                var A = db.WorkerActivityLogs.List.Where(a => a.WorkerId == 2 && !a.IsVoided).ToList();
                foreach (var a in A) foreach (var w in W)
                    if (w.StartTime < a.EndTime && w.EndTime > a.StartTime) bad = $"lượt {i}: WTS {w.StartTime:HH:mm}–{w.EndTime:HH:mm} chồng việc {a.StartTime:HH:mm}–{a.EndTime:HH:mm}";
            }
            Ok(bad == null && okW > 10 && okA >= 5 && blk > 10, $"200 lượt trộn: {okW} WTS + {okA} việc lưu được, {blk} bị chặn; không WTS nào chồng việc", bad);
        }

        // [ACT-SL-VU 2026-12-12] Dòng 17 — KHÁCH 12/12 Câu hỏi 2 A + 3 A (giới hạn "đang giữ"): có PO → bắt buộc vụ + Số lượng; Số lượng ≤ số chiếc của vụ
        //   bộ phận đang giữ (ô Hàng lỗi + Hàng sửa); Workflow OFF chỉ cảnh báo; dòng sửa giữ nguyên PO + vụ + Số lượng không kiểm lại. Số lượng không vào sổ.
        Console.WriteLine("[X8] ACT-SL-VU — PO → vụ + Số lượng bắt buộc; Số lượng ≤ vụ bộ phận đang giữ; OFF cảnh báo; dòng cũ không bị chặn");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 4, CategoryCode = "KCSV", CategoryName = "Việc KCS", TaskCode = "KV", TaskName = "Việc KCS", IsActive = true });
            db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 2, CategoryCode = "KCSV", ProcessGroup = "KCS" });
            db.Fixup();
            // vụ PO1: 3 chiếc NG ở WTS Gia công (cùng cách X2) · vụ PO2 (Workflow OFF): 2 chiếc
            var g1 = WtsScen.Gc(); g1.Rows.Add(WtsScen.Row(1, 2, 3, D.AddHours(6), D.AddHours(7), cat: 1)); var rg1 = await s.SaveGroupAsync(g1); db.Fixup();
            var g2 = WtsScen.Gc(); g2.Rows.Add(WtsScen.Row(2, 2, 2, D.AddHours(7), D.AddHours(8), cat: 1)); var rg2 = await s.SaveGroupAsync(g2); db.Fixup();
            var v1 = db.NgCases.List.Single(c => c.KhPlanDetailId == 1).NgCaseId; var v2 = db.NgCases.List.Single(c => c.KhPlanDetailId == 2).NgCaseId;
            var L1 = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            var h1 = WtsSaveService.ActVuGiu(L1, v1, new[] { "GC" });
            Ok(rg1.Ok && rg2.Ok && h1.Qty == 3 && h1.Group == "GC" && WtsSaveService.ActVuGiu(L1, v1, new[] { "KCS" }).Qty == 0
               && WtsSaveService.ActCasesHeld(L1, new[] { "GC" }).GetValueOrDefault(v1) == 3,
               "Chuẩn bị: vụ PO1 Gia công đang giữ 3 (ô Hàng lỗi), KCS 0", $"{rg1.ErrorMsg} {rg2.ErrorMsg} giữ={h1}");
            var so1 = await SoPo(db, 1); int n0 = Acts(db);
            string No(long v) => NgCaseNo.Format(v);
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1))).ErrorMsg, WtsSaveService.ActNeedCase, "K1 có PO, không vụ → chặn (bắt buộc vụ)");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1))).ErrorMsg, WtsSaveService.ActNeedQty, "K2 có PO + vụ, không Số lượng → chặn");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), qty: 2))).ErrorMsg, WtsSaveService.ActQtyNoPo, "K3 Số lượng mà không PO → chặn");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: 0))).ErrorMsg, WtsSaveService.ActQtyPos, "K4a Số lượng 0 → chặn");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: -1))).ErrorMsg, WtsSaveService.ActQtyPos, "K4b Số lượng âm → chặn");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: 1.5m))).ErrorMsg, QtyRule.Msg, "K4c Số lượng lẻ → chặn (số nguyên)");
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: 4))).ErrorMsg,
               $"{NgCaseNo.TermCap} {No(v1)}: {HandoverLedgerService.GroupLabel("GC")} đang giữ 3 chiếc — Số lượng tối đa 3.", "K5 Số lượng 4 > Gia công đang giữ 3 → chặn");
            Eq((await s.SaveActivityAsync(Req(1, "KV", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: 1))).ErrorMsg,
               $"{HandoverLedgerService.GroupLabel("KCS")} không giữ chiếc nào của {NgCaseNo.Term} {No(v1)} (ô Hàng lỗi / Hàng sửa) — chỉ ghi giờ sửa cho {NgCaseNo.Term} bộ phận mình đang giữ.",
               "K6 mã KCS (bộ phận KCS) — KCS không giữ vụ → chặn");
            Ok(Acts(db) == n0, "K1–K6 không ghi dòng nào");
            var r7 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(10), po: 1, vu: v1, qty: 3)); db.Fixup();
            var a7 = db.WorkerActivityLogs.List.LastOrDefault(a => !a.IsVoided);
            Ok(r7.Ok && r7.Warnings.Count == 0 && a7 != null && a7.Qty == 3 && a7.NgCaseId == v1 && await SoPo(db, 1) == so1,
               "K7 Số lượng 3 = đang giữ → lưu, Qty 3; sổ PO1 không đổi", r7.ErrorMsg);
            // K8 Workflow OFF (PO2): vượt số đang giữ → vẫn lưu + cảnh báo
            var r8 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(10), D.AddHours(11), po: 2, vu: v2, qty: 5)); db.Fixup();
            Ok(r8.Ok && r8.Warnings.Count == 1 && r8.Warnings[0].Contains("đang giữ 2 chiếc — Số lượng tối đa 2") && r8.Warnings[0].Contains("Workflow OFF")
               && db.WorkerActivityLogs.List.Last(a => !a.IsVoided).Qty == 5,
               "K8 PO Workflow OFF: Số lượng 5 > đang giữ 2 → vẫn lưu, 1 cảnh báo", (r8.ErrorMsg ?? "") + " | " + string.Join(" / ", r8.Warnings));
            // K9 dòng ghi trước bản này (PO, không vụ, không Số lượng): sửa giờ / ghi chú giữ nguyên PO → lưu được; đổi Số lượng → phải đủ vụ
            db.WorkerActivityLogs.List.Add(new WorkerActivityLog { ActivityLogId = 9401, WorkerId = UGc, WorkDate = DateOnly.FromDateTime(D), StartTime = D.AddHours(12), EndTime = D.AddHours(13),
                WtsCode = "VS", WtsName = "Vệ sinh máy", RefKhPlanDetailId = 1, CreatedAt = D });
            db.Fixup();
            var r9 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(12), D.AddHours(13).AddMinutes(10), po: 1, notes: "sửa giờ", edit: 9401)); db.Fixup();
            Ok(r9.Ok, "K9a dòng cũ (PO không vụ) sửa giờ + ghi chú, giữ nguyên PO → lưu được (không chặn dữ liệu cũ)", r9.ErrorMsg);
            var cur9 = db.WorkerActivityLogs.List.Last(a => !a.IsVoided && a.RefKhPlanDetailId == 1 && a.NgCaseId == null);
            Eq((await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(12), D.AddHours(13).AddMinutes(10), po: 1, qty: 1, edit: cur9.ActivityLogId))).ErrorMsg, WtsSaveService.ActNeedCase,
               "K9b dòng cũ thêm Số lượng mà không vụ → chặn (đổi là phải đủ luật mới)");
            // K10 hàng đã rời ô (WTS NG bị xoá → vụ không còn giữ): dòng đã lưu sửa giờ, giữ nguyên PO + vụ + Số lượng → lưu được; đổi Số lượng → chặn
            var wNg = db.WtsProductionLogs.List.First(w => w.KhPlanDetailId == 1 && !w.IsVoided && w.QtyNg > 0);
            var vd = await s.VoidRowAsync(new WtsSaveService.WtsVoidRequest { WtsLogId = wNg.WtsLogId, KhPlanDetailId = 1, UserId = 2 }); db.Fixup();
            var L1b = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            var r10 = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(9).AddMinutes(50), po: 1, vu: v1, qty: 3, edit: a7!.ActivityLogId)); db.Fixup();
            Ok(vd.Ok && WtsSaveService.ActVuGiu(L1b, v1, new[] { "GC" }).Qty == 0 && r10.Ok, "K10a vụ không còn giữ: dòng đã lưu sửa giờ (PO + vụ + Số lượng giữ nguyên) → lưu được", (vd.ErrorMsg ?? "") + " | " + r10.ErrorMsg);
            var a10 = db.WorkerActivityLogs.List.Last(a => !a.IsVoided && a.NgCaseId == v1);
            var r10b = await s.SaveActivityAsync(Req(UGc, "VS", D.AddHours(9), D.AddHours(9).AddMinutes(50), po: 1, vu: v1, qty: 2, edit: a10.ActivityLogId));
            Ok(!r10b.Ok && r10b.ErrorMsg!.Contains("không giữ chiếc nào"), "K10b vụ không còn giữ: đổi Số lượng → chặn", r10b.ErrorMsg);
            // K11 hàm dùng chung trang + máy chủ: bộ phận = nhóm mã ∩ nhóm người; Admin = mọi nhóm của mã; không giao nhau = nhóm của mã
            Ok(WtsSaveService.ActGroups(new[] { "GC", "KCS" }, false, new[] { "KCS" }).SequenceEqual(new[] { "KCS" })
               && WtsSaveService.ActGroups(new[] { "GC", "KCS" }, true, new string[0]).SequenceEqual(new[] { "GC", "KCS" })
               && WtsSaveService.ActGroups(new[] { "HTSP" }, false, new[] { "GC" }).SequenceEqual(new[] { "HTSP" })
               && WtsSaveService.ActGroups(new[] { "KHO", "XYZ", "GC" }, true, new string[0]).SequenceEqual(new[] { "KHO", "GC" }),
               "K11 ActGroups: giao nhau / Admin / không giao nhau / bỏ mã nhóm lạ");
        }

        // [ACT-SL-VU] rà độc lập 12/12 (a)(c): hàng ở ô Hàng sửa cũng là "đang giữ"; mã thuộc nhiều nhóm → nhóm giữ nhiều nhất (không cộng); đổi mã CV → kiểm lại (L1)
        Console.WriteLine("[X9] ACT-SL-VU — ô Hàng sửa; mã nhiều nhóm lấy nhóm giữ nhiều nhất; sửa dòng đổi mã CV thì kiểm lại");
        {
            var db = await SeedAsync(); var s = WtsScen.Svc(db);
            db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 5, CategoryCode = "HTV", CategoryName = "Sửa HTSP", TaskCode = "HS", TaskName = "Sửa hàng HTSP", IsActive = true });
            db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 6, CategoryCode = "GHV", CategoryName = "Sửa GC + HTSP", TaskCode = "GH", TaskName = "Sửa hàng GC / HTSP", IsActive = true });
            db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 3, CategoryCode = "HTV", ProcessGroup = "HTSP" });
            db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 4, CategoryCode = "GHV", ProcessGroup = "GC" });
            db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 5, CategoryCode = "GHV", ProcessGroup = "HTSP" });
            db.Fixup();
            var g1 = WtsScen.Gc(); g1.Rows.Add(WtsScen.Row(1, 2, 3, D.AddHours(6), D.AddHours(7), cat: 1)); var rg = await s.SaveGroupAsync(g1); db.Fixup();
            var v = db.NgCases.List.Single(c => c.KhPlanDetailId == 1).NgCaseId;
            var hs = new HandoverService(db);
            var iss = await hs.IssueByCellAsync(1, "GC", "HTSP", 1, 1, "LOI", false, "SUA", ngCaseId: v); db.Fixup();
            var rcv = await hs.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, 1, 0, null, 1); db.Fixup(); db.ChangeTracker.Clear();
            var L = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            Ok(rg.Ok && iss.Ok && rcv.Ok && L.CaseHeld(v, "HTSP", HandoverCell.Sua) == 1 && WtsSaveService.ActVuGiu(L, v, new[] { "HTSP" }).Qty == 1
               && WtsSaveService.ActVuGiu(L, v, new[] { "GC", "HTSP" }) == (2m, "GC") && WtsSaveService.ActVuGiu(L, v, new[] { "HTSP", "GC" }) == (2m, "GC"),   // nhóm giữ nhiều nhất dù đứng sau
               "Chuẩn bị: vụ PO1 Gia công giữ 2 (ô Hàng lỗi), HTSP giữ 1 (ô Hàng sửa); 2 nhóm → Gia công 2 (lấy nhiều nhất, không cộng 3)", $"{rg.ErrorMsg} {iss.Error} {rcv.Error}");
            var a1 = await s.SaveActivityAsync(Req(1, "HS", D.AddHours(9), D.AddHours(10), po: 1, vu: v, qty: 2));
            Ok(!a1.Ok && a1.ErrorMsg!.Contains("đang giữ 1 chiếc — Số lượng tối đa 1"), "K12a mã HTSP: HTSP giữ 1 (ô Hàng sửa) → Số lượng 2 chặn", a1.ErrorMsg);
            var a2 = await s.SaveActivityAsync(Req(1, "HS", D.AddHours(9), D.AddHours(10), po: 1, vu: v, qty: 1)); db.Fixup();
            Ok(a2.Ok, "K12b mã HTSP Số lượng 1 → lưu (hàng ô Hàng sửa tính đang giữ)", a2.ErrorMsg);
            var a3 = await s.SaveActivityAsync(Req(1, "GH", D.AddHours(10), D.AddHours(11), po: 1, vu: v, qty: 3));
            Ok(!a3.Ok && a3.ErrorMsg!.Contains($"{HandoverLedgerService.GroupLabel("GC")} đang giữ 2 chiếc — Số lượng tối đa 2"), "K13a mã 2 nhóm (GC + HTSP): tối đa = Gia công 2 (không cộng 3)", a3.ErrorMsg);
            var a4 = await s.SaveActivityAsync(Req(1, "GH", D.AddHours(10), D.AddHours(11), po: 1, vu: v, qty: 2)); db.Fixup();
            Ok(a4.Ok, "K13b mã 2 nhóm Số lượng 2 → lưu", a4.ErrorMsg);
            // K14 sửa dòng HS (Qty 1) giữ PO + vụ + Số lượng nhưng đổi sang mã VS (Gia công): kiểm lại theo bộ phận mới — Gia công giữ 2 ≥ 1 → lưu; đổi sang mã KV (KCS không giữ) → chặn
            var hsRow = db.WorkerActivityLogs.List.Single(x => !x.IsVoided && x.WtsCode == "HS");
            db.StandardWtsTasks.List.Add(new StandardWtsTask { TaskId = 7, CategoryCode = "KCSV", CategoryName = "Việc KCS", TaskCode = "KV", TaskName = "Việc KCS", IsActive = true });
            db.WtsCategoryGroupMappings.List.Add(new WtsCategoryGroupMapping { MappingId = 6, CategoryCode = "KCSV", ProcessGroup = "KCS" });
            db.Fixup();
            var a5 = await s.SaveActivityAsync(Req(1, "KV", D.AddHours(9), D.AddHours(10), po: 1, vu: v, qty: 1, edit: hsRow.ActivityLogId));
            Ok(!a5.Ok && a5.ErrorMsg!.Contains("không giữ chiếc nào"), "K14 sửa dòng giữ nguyên PO + vụ + Số lượng nhưng đổi mã sang KCS (không giữ) → kiểm lại, chặn", a5.ErrorMsg);
        }

        Console.WriteLine(fails == 0 ? "\nKẾT QUẢ: ĐẠT hết" : $"\nKẾT QUẢ: {fails} SAI");
        return fails == 0 ? 0 : 1;
    }
    static List<string> EfRaw() => Microsoft.EntityFrameworkCore.DatabaseFacade.RawLog;   // [ML16-DOCS] lệnh SQL thô đã chạy (EfStub)
}
