// Kiểm in/out ngẫu nhiên: Giao / Nhận (đủ + từng phần, có NG) / WTS (thêm + xoá) / Huỷ lần nhận / Huỷ phiếu / Huỷ phần chưa nhận.
// Gọi đúng hàm thật của HandoverService + HandoverLedgerService; WTS mô phỏng đúng 3 bước trang HieuSuat_Index:
//   (1) trần WtsCap, (2) thử lưu → NewNegatives (K5), (3) ghi dòng. Xoá WTS: NewNegatives với dòng bị bỏ.
// Sau MỖI thao tác thành công kiểm: cân PO, không ô âm (gồm từng NC GC + từng mã CV HTSP/KCS/PKG), WTS mỗi mã ≤ hàng thật,
// trạng thái phiếu khớp số đã nhận, phiếu trả tự lập khớp lần nhận gốc.
using MES.Web.Data;
using MES.Web.Data.Entities;
using MES.Web.Services;
using Microsoft.EntityFrameworkCore;

// [FUZZ-UX] 27/10/2026: tự hiện tiếng Việt ở mọi cửa sổ cmd / VS, không cần gõ chcp 65001
Console.OutputEncoding = System.Text.Encoding.UTF8;
// [KIEM-NHAN 2026-11-01] cuối mỗi tiến trình in giây CPU đã dùng — lệnh nang so CPU / thời gian thực để biết máy có bận việc khác không
AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Console.WriteLine($"CPU tiến trình: {System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}"); } catch { } };

// [N21-NGW 2026-11-25] Kịch bản CŨ (trước luật N21) dựng dòng WTS có NG kiểu cũ (sinh vụ) bằng hàm thật — kiểm chứng từ cũ giữ nghĩa cũ;
//   kịch bản n21 + lượt ngẫu nhiên chạy luật mới (lượt ngẫu nhiên trộn kiểu cũ theo NGWCU, mặc định 0.3 — đặt ở vòng thao tác WTS).
WtsSaveService.SinhVuWts = !(args.Length > 0 && args[0] == "n21");
// [WTS-1NGUON 2026-11-26] kịch bản CŨ dựng Part Master bằng mã tự đặt (K1, B1, 3T…) chưa khai ở WTS tiêu chuẩn → tắt kiểm mã CV Part Master;
//   kịch bản w1n + lượt ngẫu nhiên (ChuoiHelp tự khai mã) chạy luật mới.
PartStepGuard.KiemMaWts = args.Length > 0 && args[0] == "w1n";
// [TH23-KN 2026-12-11] Kịch bản CŨ dựng lần nhận có NG kiểu cũ (tự lập phiếu trả — bản trước 11/12) bằng hàm thật — kiểm chứng từ cũ giữ nghĩa cũ;
//   kịch bản th23 + lượt ngẫu nhiên chạy luật mới (lượt ngẫu nhiên trộn kiểu cũ theo KNCU, mặc định 0.3 — đặt ở thao tác nhận).
HandoverService.TuLapPhieuTraNg = args.Length > 0 && !int.TryParse(args[0], out _) && args[0] != "th23" && args[0] != "nang";
if (args.Length > 0 && args[0] == "scen") { await Scen.Run(); return 0; }
if (args.Length > 0 && args[0] == "kh") { return await KhScen.Run(); }
if (args.Length > 0 && args[0] == "a1") { return await A1Scen.Run(); }
if (args.Length > 0 && args[0] == "a2") { return await A2Scen.Run(); }   // [A2-SCEN 2026-11-19] Sổ luật ↔ code / Workflow ON-OFF (Gói 25: L7-WTS-CU)   // [A1-SCEN 2026-11-15] điểm ghi số lượng / khoá / đồng thời (Gói 22: A1-01, A1-02)
if (args.Length > 0 && args[0] == "bench") { await Bench.Run(); return 0; }
if (args.Length > 0 && args[0] == "sua") { return await SuaScen.Run(); }   // [GC-SUA-TAI-CHO] Kết quả sửa + KCS xác nhận
if (args.Length > 0 && args[0] == "n23") { return await SuaScen.RunN23(); }
if (args.Length > 0 && args[0] == "xxn") { return await SuaScen.RunXxn(); }   // [XXN-KH-SCEN 2026-12-13] mục XXN khách hàng + chờ XXN + Kết quả XXN (khách Câu hỏi 8.2–8.4 A 12/12; Hùng 12/12 16:06)
if (args.Length > 0 && args[0] == "th23") { return await SuaScen.RunTh23(); }   // [TH23-SCEN 2026-12-11] lỗi lúc nhận ở lại bên giao + sửa giúp chiếc chưa từng nhận + Kho tự phát hiện nhờ sửa (khách 11/12 PH1112_TH3 / TH2). Nguồn: KHÁCH 11/12; HÙNG 11/12 14:30
if (args.Length > 0 && args[0] == "xltu") { return await SuaScen.RunXlTu(); }   // [XLTU-SCEN 2026-12-11] hàng mình sửa đạt giao về nơi báo lỗi: bảng không hiện qua ô Hàng lỗi đã xử lý của mình ([XL-TU-SUA-HIEN]). Nguồn: KHÁCH 11/12; HÙNG 11/12 13:46
if (args.Length > 0 && args[0] == "n19") { return await SuaScen.RunN19(); }   // [N19-SCEN 2026-11-26] phôi khách gửi bù theo mã vụ Cách A (G-F)
if (args.Length > 0 && args[0] == "n22") { return await SuaScen.RunN22(); }   // [N22-SCEN 2026-11-25] Sửa phiếu / Sửa lần nhận / Đổi loại lỗi (G-B)
if (args.Length > 0 && args[0] == "n21") { return await SuaScen.RunN21(); }   // [N21-SCEN 2026-11-25] WTS NG không tự sinh vụ, NG ở WTS chưa báo lỗi, báo lỗi riêng (G-D)
if (args.Length > 0 && args[0] == "n18") { return await SuaScen.RunN18(); }   // [N18-SCEN 2026-11-25] Cách Y — hàng sửa trả về chưa đạt (G-E)   // [N23-SCEN 2026-11-25] form 6 nút (G-A2)
if (args.Length > 0 && args[0] == "n17") { return await SuaScen.RunN17(); }   // [N17-KCS-BO 2026-11-23] sửa đạt không cần KCS xác nhận (chứng từ mới)
if (args.Length > 0 && args[0] == "bu") { return await BuScen.Run(); }
if (args.Length > 0 && args[0] == "ktt") { return await KhoTaroScen.Run(); }   // [KHO-TARO-THANG 2026-11-12] Kho giao thẳng Taro (NC đầu là Taro) + Taro trả phôi lỗi Kho   // [KHACH-GUI-LAI 2026-11-11] Gói 14 khách gửi bù phôi
if (args.Length > 0 && args[0] == "form") { return await FormScen.Run(); }
if (args.Length > 0 && args[0] == "why") { return WhyScen.Run(); }   // [H10-KET-WHY] gợi ý gỡ K5 trên sổ các ca kẹt WHYALL
if (args.Length > 0 && args[0] == "taro") { return await TaroScen.Run(); }   // [TARO-NC-MA][TARO-3T-GOP] Taro mã dùng chung nhiều NC + mã gộp 3T   // [GN-FORM1] form Giao / xử lý hàng (1 form 4 bước)
if (args.Length > 0 && args[0] == "loi") { return await LoiScen.Run(); }   // [GN-NG-TRACE] kịch bản hàng lỗi qua nhiều nơi
if (args.Length > 0 && args[0] == "vu") { return await VuScen.Run(); }   // [VULOI] kịch bản vụ lỗi: A/B/C/D + K5 theo vụ
if (args.Length > 0 && args[0] == "chuoi") { return await ChuoiScen.Run(); }   // [CHUOI] kịch bản đi đủ chuỗi Part Master → KH → snapshot → Kho → giao nhận + WTS bằng hàm thật
if (args.Length > 0 && args[0] == "wts") { return await WtsScen.Run(); }   // [WTS-SVC] kịch bản lưu / sửa / xoá WTS bằng service thật, chữ báo y cũ
if (args.Length > 0 && args[0] == "g26") { return await G26Scen.Run(); }
if (args.Length > 0 && args[0] == "saoluu") { return await SaoLuuScen.Run(args); }   // [G32-SCEN 2026-11-22] Gói 32a: sao lưu trong phần mềm (luật dọn, trọn bộ, lỗi, lịch, cài đặt, băng đỏ)
if (args.Length > 0 && args[0] == "w1n") { return await W1NScen.Run(); }
if (args.Length > 0 && args[0] == "k3k") { return await SuaScen.RunK3K(); }   // [K3K-SCEN 2026-12-02] KCS 3K1 + 3K2 chia nhau số lượng ([KCS-3K12-CHIA]). Nguồn: KHÁCH 02/12 qua Hùng; HÙNG 02/12 15:16–15:41   // [W1N-SCEN 2026-11-26] Gói WTS-1NGUON: có ích / vô ích chỉ từ cờ mã WTS tiêu chuẩn
if (args.Length > 0 && args[0] == "rpt") { return await RptScen.Run(); }   // [G29-SCEN 2026-11-21] Gói 29: báo cáo WTS theo kỳ + hiệu suất máy theo kỳ (đếm từng phút)
if (args.Length > 0 && args[0] == "g28") { return await G28Scen.Run(); }   // [G28-SCEN 2026-11-20] Gói 28: sửa lỗi ngầm (Workflow báo Giao nhận, chữ Taro, đăng nhập, độ dài, đổi loại dừng, log, bản quyền)   // [G26-SCEN 2026-11-20] Gói 26: seed mẫu / bản quyền mất mạng / log ra file
if (args.Length > 0 && args[0] == "len") { return await LenScen.Run(); }   // [LEN-SCEN 2026-11-16] độ dài chữ theo cột DB ở service (LenCheck) + UiSafe
if (args.Length > 0 && args[0] == "quyen") { return await QuyenScen.Run(); }   // [RS-C1][RS-C2][RS-E8][RS-E15][RS-E16] quyền máy chủ + danh mục + quy trình trống + khoá cấp số KH
if (args.Length > 0 && args[0] == "iso") { return await IsoScen.Run(); }
if (args.Length > 0 && args[0] == "nghi") { return await NghiScen.Run(); }   // [ML17-XN][CA-NGHI-HIST] làm thông nghỉ + giờ nghỉ chép lúc lưu + ca qua đêm
if (args.Length > 0 && args[0] == "quet") { return await QuetScen.Run(); }   // [RA-SOCHUNG] tự kiểm công cụ quét DB tools/QuetSo (chỉ đọc)   // [ISO-FIX] không giao dịch Serializable + mọi lần ghi số sau khoá MES_PO_
if (args.Length > 0 && args[0] == "auth") { return await AuthScen.Run(); }   // [RS-C3][RS-C4][TOOLS-PUSH] đăng nhập / phiên
if (args.Length > 0 && args[0] == "viec") { return await ViecScen.Run(); }   // [ML16-ACT][TOOLS-PUSH] Việc không ra sản phẩm
if (args.Length > 0 && args[0] == "std") { return await StdScen.Run(); }   // [STD-UPDATE][STD-UPD][STD-5] Update TG chuẩn Part Master bằng StdUpdateService thật
if (args.Length > 0 && args[0] == "danhmuc") { return DanhMuc.Run(); }   // [KIEM-TONG] đối chiếu tools/DanhMucKiem.txt với tag trong code + ca kiểm
if (args.Length > 2 && args[0] == "whyreplay") { return WhyReplay.Run(args[1], long.Parse(args[2])); }   // [H10-KET-WHY 07/11] tái hiện ca [H10 kẹt] từ JSON
if (args.Length > 0 && args[0] == "nang") { return await Nang.Run(args); }   // [GN-NG-TRACE] chạy nặng: nhiều cấu hình song song
// [N21-NGW 2026-11-25] lượt ngẫu nhiên: luật mới (WTS NG không sinh vụ) + trộn NGWCU (mặc định 0.3) phần dòng WTS kiểu cũ (sinh vụ — như dữ liệu trước N21).
//   Rút bằng Random RIÊNG (seed + PO + op) → dãy thao tác các seed cũ không đổi.
WtsSaveService.SinhVuWts = false;
PartStepGuard.KiemMaWts = true;   // [WTS-1NGUON] lượt ngẫu nhiên: luật mới (ChuoiHelp.WtsCodes khai mã trước khi dựng Part)
double ngwCu = double.TryParse(Environment.GetEnvironmentVariable("NGWCU"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ngwCuV) ? ngwCuV : 0.3;
// [TH23-KN 2026-12-11] lượt ngẫu nhiên: phần lần nhận dựng kiểu cũ (tự lập phiếu trả — như dữ liệu trước 11/12), mặc định 0.3; rút bằng Random RIÊNG → dãy thao tác seed cũ không đổi
double knCu = double.TryParse(Environment.GetEnvironmentVariable("KNCU"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var knCuV) ? knCuV : 0.3;
double knSx = double.TryParse(Environment.GetEnvironmentVariable("KNSX"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var knSxV) ? knSxV : -1;   // [PH1112D-TU-SUA-MOI] lượt ngẫu nhiên dồn ca bộ phận sản xuất tự sửa (không đặt = y như cũ)
var poCount = args.Length > 0 ? int.Parse(args[0]) : 200;
var opsPerPo = args.Length > 1 ? int.Parse(args[1]) : 120;
var seed0 = args.Length > 2 ? int.Parse(args[2]) : 1;
var stats = new Dictionary<string, int>();
void Inc(string k, int n = 1) { stats[k] = stats.TryGetValue(k, out var v) ? v + n : n; }
var fails = new List<string>();
int checks = 0;
// [TARO-LAMHO-NC 2026-11-07] Đáp án trần trả hàng làm hộ về Gia công (từ ô sổ, theo luật Hùng 10:18 + rà độc lập gói 6 vòng 1–2):
//   tốt = Tồn hàng giao theo NC − chiếc làm hộ bị lỗi (vụ ô LAMHO); Workflow ON + PO có đoạn Taro: nhóm khác HTSP → 0 nếu NC sau đoạn Taro;
//   HTSP → NC sau đoạn R: ≤ (nhận − trả − NG) của R, R có Taro: ≤ OK bộ − đã trả; NC khác: ≤ hàng không thuộc đoạn nào
static decimal ExpLamHoRet(LedgerRow row, string from, string? tnc)
{
    var good = row.G(from).LamHoGiu - row.Cases.Values.Sum(x => x.HeldAt(from, HandoverCell.LamHo))
             - row.LamHoNgPendOf(from);   // [N21-NGW] − NG ở WTS Taro làm hộ chưa báo lỗi (thay vụ LAMHO kiểu cũ: chiếc hỏng chưa trả về được — fuzz seed 2102 PO21)
    if (row.ApplyWorkflow && row.LamHoRuns.Any(x => x.HasTaro))
    {
        var lr = row.LamHoRuns.FirstOrDefault(x => tnc != null && string.Equals(x.NextNc, tnc, StringComparison.OrdinalIgnoreCase));
        if (from != "HTSP") return lr is { HasTaro: true } ? 0 : Math.Max(0, good);
        var held = row.LamHoRuns.Sum(x => Math.Max(0, x.In - x.Ret - x.Ng - x.TraKho - x.Bao));   // [KTT-PHOILOI] − phôi lỗi Taro trả thẳng Kho · [N21-NGW] − báo lỗi dư
        if (lr == null) return Math.Max(0, Math.Min(good, good - held));
        var cap = Math.Min(good, lr.In - lr.Ret - lr.Ng - lr.TraKho - lr.Bao);   // [N21-NGW] − báo lỗi dư (chiếc đã xong bộ Taro bị báo lỗi)
        if (lr.HasTaro) cap = Math.Min(cap, lr.Done - lr.Ret - lr.Bao);
        return Math.Max(0, cap);
    }
    return Math.Max(0, good);
}
bool dumped = false;
var whyMs = new List<double>(); var whyComputes = new List<int>(); var whyMiss = new List<string>(); string lastErr = "";
var All = new List<string> { "KHO", "GC", "HTSP", "KCS", "PKG" };
int n22w = int.TryParse(Environment.GetEnvironmentVariable("N22"), out var n22e) ? n22e : 6;   // [N22-FUZZ 2026-11-25]

string[] groups = { "KHO", "GC", "HTSP", "KCS", "PKG" };
var editAll = groups.ToList();

var startPo = args.Length > 3 ? int.Parse(args[3]) : 0;
// [GN-NG-TRACE 2026-10-28] LOI=1: thử nặng hàng lỗi — chọn thao tác có hàng thật để làm (ít bỏ qua), NG nhiều hơn,
// nhiều phiếu Hàng lỗi / Hàng sửa hơn, không sửa phôi (trừ khi đặt PHOI). Không đặt LOI thì giữ nguyên như cũ (cùng seed ra cùng kết quả).
bool smart = Environment.GetEnvironmentVariable("LOI") == "1";
bool VuStrict = Environment.GetEnvironmentVariable("VU") != "0";   // [VULOI] mọi chứng từ lỗi mới đều phải gắn vụ (VU=0 để tắt)
// [CHUOI 2026-10-29] CHUOI=1: PO dựng bằng HÀM THẬT đi đủ chuỗi Part Master (ngẫu nhiên) → KhPlanService.CreateAsync + CopyRouteSnapshotAsync
//   → KhoVatLieuService.SaveKhoInputAsync, mã WTS đọc từ snapshot; thêm thao tác `pmedit` (sửa Part Master giữa chừng → PO cũ phải y nguyên)
//   và 1 PO "hàng xóm" cùng phiếu KH có sẵn chứng từ → sổ PO đó không được đổi. Không đặt CHUOI thì y như cũ (cùng seed ra cùng kết quả).
bool chuoi = Environment.GetEnvironmentVariable("CHUOI") == "1";
// [H10 2026-10-30] WHYALL=1: sau mỗi thao tác, thử tính đường gỡ [GN-WHY] cho MỌI lần nhận còn hiệu lực (như người dùng bấm Huỷ lần nhận) —
//   chỉ tính trên bản sao số liệu, không ghi gì, không rút số ngẫu nhiên (cùng seed vẫn ra cùng chuỗi thao tác). Gặp "chưa lần ra" (bị K5 chặn mà
//   không có đường gỡ) thì ghi lỗi [H10 kẹt] kèm sổ chứng từ để tái hiện vòng khoá.
bool whyAll = Environment.GetEnvironmentVariable("WHYALL") == "1";
var h10Seen = new HashSet<string>();
Dictionary<long, long>? editPrevCur = null; long lastRevertNew = 0;   // [H10-KET-WHY-3] số dòng mới của lần sửa về gần nhất   // [H10-KET-WHY-3] editPrev của PO đang chạy (bước gợi ý WTSV sửa dòng → ghi chuỗi sửa như thao tác wtsedit)
int h10MaxSteps = 0;
// [DONG17-GHI-DU 2026-12-14] DONG17=p (0..1, mặc định 0 = tắt → seed cũ ra đúng dãy cũ): có mốc áp luật "ghi đủ giờ sửa mới giao"; trước mỗi lần form sửa,
//   xác suất p bộ kiểm ghi giờ sửa đủ (80%) hoặc thiếu 1 (20%) — Random RIÊNG (seed + PO + op) → không đổi dãy thao tác; + huỷ dòng ghi giờ bằng hàm thật.
double dong17 = double.TryParse(Environment.GetEnvironmentVariable("DONG17"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d17v) ? d17v : 0;
async Task Dong17Prep(AppDbContext db17, FormGiaoRequest req17, bool fresh17, int po17, int op17)
{
    if (dong17 <= 0 || fresh17 || req17.CaseId is not long c17 || c17 <= 0 || req17.Group == "KHO") return;
    decimal want17 = req17.Action == HandoverForm.ASua ? req17.Pass + req17.Fail : req17.Action == HandoverForm.AXxn && req17.XxnOpt == HandoverForm.XxnSauA ? req17.Qty : 0;
    if (want17 <= 0) return;
    var r17 = new Random(seed0 * 7919 + po17 * 131 + op17);
    if (r17.NextDouble() >= dong17) return;
    var need = want17 - FormHelp.Dong17Con(db17, c17, req17.Group);
    if (r17.NextDouble() < 0.2) need -= 1;
    if (need > 0) { FormHelp.Dong17Ghi(db17, c17, req17.Group, need); db17.Fixup(); Inc("dong17.ghi"); }
    // huỷ 1 dòng ghi giờ bằng hàm thật (xác suất 0.15): đáp án = còn ghi (bỏ dòng) ≥ đã sửa (Workflow ON)
    if (r17.NextDouble() < 0.15 && db17.WorkerActivityLogs.List.Where(a => !a.IsVoided && a.ProcessGroup != null).ToList() is { Count: > 0 } al17)
    {
        var a17 = al17[r17.Next(al17.Count)];
        var row17 = (await new HandoverLedgerService(db17).GetLedgerForDetailAsync(1))!;
        var vu17 = db17.NgCases.List.First(x => x.NgCaseId == a17.NgCaseId);
        var ghi17 = db17.WorkerActivityLogs.List.Where(a => !a.IsVoided && a.ActivityLogId != a17.ActivityLogId && a.NgCaseId == a17.NgCaseId && a.ProcessGroup == a17.ProcessGroup).Sum(a => a.Qty ?? 0);
        var sua17 = db17.HandoverRepairResults.List.Where(r => !r.IsVoided && r.NgCaseId == a17.NgCaseId && r.GroupCode == a17.ProcessGroup && (r.Kind == null || r.Kind == HandoverRepairKind.SuaCho)).Sum(r => r.QtyPass + r.QtyFail);
        bool chan17 = row17.ApplyWorkflow && ghi17 < sua17;
        var vr17 = await WtsScen.Svc(db17).VoidRowAsync(new WtsSaveService.WtsVoidRequest { ActivityLogId = a17.ActivityLogId, UserId = 1 }); db17.Fixup(); db17.ChangeTracker.Clear();
        Inc(vr17.Ok ? "dong17.huy.ok" : "dong17.huy.chan");
        if (vr17.Ok == chan17) fails.Add($"[DONG17 huỷ ghi giờ] PO{po17} op{op17} vụ {a17.NgCaseId} {a17.ProcessGroup}: còn ghi {ghi17} · đã sửa {sua17} · cần {(chan17 ? "chặn" : "lưu")} · có {(vr17.Ok ? "lưu" : "chặn: " + vr17.ErrorMsg)}");
    }
}
var swProg = System.Diagnostics.Stopwatch.StartNew(); double lastProg = 0; // [FUZZ-UX] đồng hồ báo tiến độ
for (int po = startPo; po < startPo + poCount; po++)
{
    var rnd = new Random(seed0 * 100000 + po);
    var db = new AppDbContext();
    if (dong17 > 0) db.SystemSettings.List.Add(new SystemSetting { SettingKey = SuaGhiGio.KeyMoc, SettingValue = DateTime.Today.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ss") });   // [DONG17-GHI-DU] mốc hôm qua → mọi vụ áp luật
    var editPrev = new Dictionary<long, long>(); editPrevCur = editPrev;   // [H10-KET-WHY-3] WtsRevertStep ghi tiếp chuỗi sửa · [WTS-SUA-PHAN] bộ kiểm tự ghi dòng sửa → dòng nó thay (KHÔNG qua EditOrigins — đáp án độc lập, rà độc lập lần 3 Vừa)
    WtsSvcHelp.Reset();   // [WTS-SVC] khung giờ WTS bắt đầu lại từng PO
    double exclP = Environment.GetEnvironmentVariable("EXCL") is string exv ? double.Parse(exv) : 0.3;
    bool excl;
    string[] ncs; Dictionary<string, (string pg, string[] codes)> codeOf;
    int pmId = 0; string snapSig0 = ""; string sigNb = ""; int nbId = 0; int nbDocs = 0;   // [CHUOI] Part Master, chữ ký snapshot PO 1, PO hàng xóm
    if (chuoi)
    {
        excl = rnd.NextDouble() < exclP;
        ChuoiHelp.SeedBase(db, exclH04: true);
        var shape = ChuoiHelp.Shape.Random(rnd, excl);
        pmId = await ChuoiHelp.BuildPartAsync(db, "P" + po, shape);
        var pic = ChuoiHelp.Picture(db, pmId);
        var twoPo = rnd.NextDouble() < 0.3;
        var q1 = rnd.Next(8, 40);
        var ids = await ChuoiHelp.CreateKhAsync(db, pmId, "P" + po, twoPo ? new decimal[] { q1, rnd.Next(5, 30) } : new decimal[] { q1 }, "PO" + po);
        if (ids[0] != 1) { fails.Add($"[CHUOI] PO{po} dòng KH đầu có Id {ids[0]} ≠ 1"); continue; }
        var dchk = ChuoiHelp.Diff(db, 1, pic, pmId);
        if (dchk != null) fails.Add($"[Snapshot ≠ Part Master] PO{po}: {dchk}");
        var kr = await new KhoVatLieuService(db, new UserService(null)).SaveKhoInputAsync(1, DateTime.Now, q1, "OVL", "A1", null, null, null, "nhan phoi", 1);
        if (!kr.Success) { fails.Add($"[CHUOI] PO{po} Kho nhận phôi lỗi: {kr.Error}"); continue; }
        if (twoPo)
        {   // PO hàng xóm: nhận phôi + giao Kho→GC + nhận có NG + 1 dòng WTS, rồi chụp chữ ký sổ — suốt lượt không được đổi
            nbId = ids[1]; var q2 = (int)db.KhPlanDetails.List.First(d => d.KhPlanDetailId == nbId).Quantity;
            await new KhoVatLieuService(db, new UserService(null)).SaveKhoInputAsync(nbId, DateTime.Now, q2, "OVL", "A2", null, null, null, "nhan phoi", 1);
            var nsvc = new HandoverService(db);
            var nbRow0 = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(nbId))!;   // [N3-TONC] NC thường đầu tiên (NC đầu có thể là máy loại trừ)
            var nc0 = nbRow0.G("GC").Steps.First(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code)).Code;   // [N3-FIRST] @VAO không phải NC nhận
            // [KHO-NC-DAU 2026-11-10] NC đầu là máy loại trừ: Kho không chọn NC (hàng vào "Nhận vào") — kiem sandbox seed 1302 PO7 / PO13
            // [KHO-TARO-THANG 12/11] PO hàng xóm NC đầu là máy loại trừ (có Taro làm hộ): Workflow ON chặn Kho → Gia công hàng mới → Kho giao thẳng Taro
            bool nbKtt = FormHelp.KhoTaroPo(db, nbId);
            var gi = nbKtt ? await nsvc.IssueSpecialAsync(nbId, "KHO", "HTSP", q2, 1, HandoverPurpose.HelpSend, HandoverLedgerService.VaoCode, null, null)
                           : await nsvc.IssueByCellAsync(nbId, "KHO", "GC", q2, 1, "MOI", false, "MOI", null, HandoverForm.KhoNcOk(nbRow0, nc0) ? nc0 : null);
            if (!gi.Ok) fails.Add($"[CHUOI] PO{po} PO hàng xóm giao Kho → {(nbKtt ? "Taro" : "GC")} lỗi: {gi.Error}");
            if (gi.Ok) await nsvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, q2 - 1, 1, "loi", nbKtt ? 3 : 2, null, null, null, 2);
            db.WtsProductionLogs.Add(new WtsProductionLog { KhPlanDetailId = nbId, ProcessGroup = "GC", NC = nc0, WorkerId = 2, QtyDone = 2, QtyOk = 2, StartTime = DateTime.Now, EndTime = DateTime.Now, CreatedAt = DateTime.Now });
            await db.SaveChangesAsync();
            sigNb = ChuoiHelp.LedgerSig((await new HandoverLedgerService(db).GetLedgerForDetailAsync(nbId))!);
            nbDocs = db.HandoverTransactions.List.Count(t => t.KhPlanDetailId == nbId) + db.HandoverReceives.List.Count(r => r.Transaction.KhPlanDetailId == nbId) + db.WtsProductionLogs.List.Count(w => w.KhPlanDetailId == nbId) + db.NgCases.List.Count(x => x.KhPlanDetailId == nbId) + db.HandoverNgReports.List.Count(b => b.KhPlanDetailId == nbId);
        }
        if (Environment.GetEnvironmentVariable("TARO") == "1" && shape.ExclAt < 0 && shape.Taro > 0)
        {   // [TARO-NC-MA][TARO-3T-GOP 2026-11-06] lượt chuoi_taro: đưa sẵn 1 phần hàng qua Gia công vào HTSP (hàm thật) để thao tác WTS Taro có hàng
            var tsvc = new HandoverService(db);
            var r0 = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            var gcN = r0.G("GC").Steps.Where(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code)).Select(s => s.Code).ToList();
            var feed = rnd.Next(Math.Max(1, q1 / 2), q1 + 1);
            bool fok = gcN.Count > 0 && (await tsvc.IssueByCellAsync(1, "KHO", "GC", feed, 1, "MOI", false, "MOI", null, gcN[0])).Ok
                       && (await tsvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, feed, 0, null, 1)).Ok;
            foreach (var n in gcN) if (fok) fok = (await WtsSvcHelp.SaveAsync(db, 1, "GC", n, null, feed, 0, 1)).Ok;
            fok = fok && (await tsvc.IssueByCellAsync(1, "GC", "HTSP", feed, 1, "MOI", false, "MOI")).Ok
                      && (await tsvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, feed, 0, null, 1)).Ok;
            if (!fok) fails.Add($"[CHUOI TARO] PO{po} đưa hàng vào HTSP lỗi");
            else Inc("taro.feed");
        }
        if (Environment.GetEnvironmentVariable("LAMHO") == "1" && shape.TaroLamHo)
        {   // [TARO-LAMHO-NC 2026-11-07] lượt chuoi_lamho: đưa sẵn 1 phần hàng qua các NC trước đoạn máy loại trừ rồi giao theo NC cho HTSP (hàm thật) để có Taro làm hộ
            var lsvc = new HandoverService(db);
            var r0 = (await new HandoverLedgerService(db).GetLedgerForDetailAsync(1))!;
            var lr = r0.LamHoRuns.FirstOrDefault(x => x.HasTaro);
            var gcN = r0.G("GC").Steps.Where(s => !s.IsExcluded && !HandoverLedgerService.IsVao(s.Code)).Select(s => s.Code).ToList();
            var feed = rnd.Next(Math.Max(1, q1 / 2), q1 + 1);
            bool fok = lr != null && gcN.Count > 0 && (await lsvc.IssueByCellAsync(1, "KHO", "GC", feed, 1, "MOI", false, "MOI", null, gcN[0])).Ok
                       && (await lsvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, feed, 0, null, 1)).Ok;
            foreach (var n in gcN.TakeWhile(n => n != lr?.NextNc)) if (fok) fok = (await WtsSvcHelp.SaveAsync(db, 1, "GC", n, null, feed, 0, 1)).Ok;
            fok = fok && (await lsvc.IssueSpecialAsync(1, "GC", "HTSP", feed, 1, HandoverPurpose.HelpSend, lr!.FromNc, null, "lam ho taro")).Ok
                      && (await lsvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, feed, 0, null, 1)).Ok;
            if (!fok) fails.Add($"[CHUOI LAMHO] PO{po} đưa hàng làm hộ vào HTSP lỗi");
            else Inc("lamho.feed");
        }
        if (Environment.GetEnvironmentVariable("KTTPO") == "1" && FormHelp.KhoTaroPo(db, 1))
        {   // [KHO-TARO-THANG 2026-11-12] lượt chuoi_ktt: Kho giao thẳng Taro 1 phần phôi + Taro nhận (hàm thật) để có hàng làm Taro / trả phôi lỗi
            var ksvc = new HandoverService(db);
            var feed = rnd.Next(Math.Max(1, q1 / 2), q1 + 1);
            bool fok = (await ksvc.IssueSpecialAsync(1, "KHO", "HTSP", feed, 1, HandoverPurpose.HelpSend, HandoverLedgerService.VaoCode, null, null)).Ok
                       && (await ksvc.ReceiveAsync(db.HandoverTransactions.List.Last().HandoverTxId, feed, 0, null, 3)).Ok;
            if (!fok) fails.Add($"[CHUOI KTT] PO{po} Kho giao thẳng Taro lỗi");
            else Inc("ktt.feed");
        }
        snapSig0 = ChuoiHelp.SnapPicture(db, 1).Sig;
        (ncs, codeOf) = ChuoiHelp.CodesFromSnapshot(db, 1);
        if (Environment.GetEnvironmentVariable("TRACEPO") == po.ToString()) Console.WriteLine($"   [TRACE] PO{po} SL={q1} Part Master:\n   " + snapSig0.Replace("\n", "\n   "));
        Inc("chuoi.po"); if (twoPo) Inc("chuoi.2po"); if (shape.ExclAt >= 0) Inc("chuoi.excl"); if (shape.ExclAt == 0 && shape.Gc >= 2) Inc("chuoi.exclfirst"); if (shape.DuPhong) Inc("chuoi.duphong"); if (shape.DongDang) Inc("chuoi.dongdang");
    }
    else
    {
    // ── Dữ liệu gốc 1 PO ──
    var adminG = new UserGroup { GroupId = 1, GroupCode = "ADMIN" };
    for (int u = 1; u <= 6; u++) db.Users.List.Add(new User { UserId = u, Username = "u" + u, FullName = "U" + u, IsActive = true, Group = u == 1 ? adminG : FuzzPerm.Xuong(db), GroupId = u == 1 ? 1 : FuzzPerm.XuongId });
    var cust = new Customer { CustomerId = 1, CustomerName = "KH" };
    db.Customers.List.Add(cust);
    var plan = new KhPlan { KhPlanId = 1, PlanNo = "KH-TEST", Customer = cust, CustomerId = 1, ApplyWorkflow = true };
    db.KhPlans.List.Add(plan);
    var qty = rnd.Next(8, 40);
    var det = new KhPlanDetail { STD = DateTime.Today, KhPlanDetailId = 1, KhPlanId = 1, KhPlan = plan, PartNo = "P", PurchaseOrder = "PO" + po, Quantity = qty };
    db.KhPlanDetails.List.Add(det);
    db.KhoVatLieus.List.Add(new KhoVatLieu { KhoVatLieuId = 1, PlanDetailId = 1, IsActive = true, SoLuongThucNhan = qty, NgayNhanPhoi = DateTime.Now, SoPO = "PO", PartNo = "P" });
    excl = rnd.NextDouble() < exclP;   // (giữ đúng thứ tự rút số ngẫu nhiên như bản cũ)
    ncs = new[] { "NC1", "NC2", "NC3" };
    for (int i = 0; i < 3; i++)
        db.KhPlanRouteSnapshotMachining.List.Add(new KhPlanRouteSnapshotMachining
        { SnapshotId = i + 1, KhPlanDetailId = 1, StepOrder = i + 1, NC = ncs[i], MachineRegistered = excl && i == 1 ? "H04" : "M" + i });
    if (excl) db.KhPlanRouteSnapshotMachineExclude.List.Add(new KhPlanRouteSnapshotMachineExclude { SnapshotId = 1, KhPlanDetailId = 1, SoMay = "H04" });
    db.KhPlanRouteSnapshotTaro.List.Add(new KhPlanRouteSnapshotTaro { SnapshotId = 1, KhPlanDetailId = 1, StepOrder = 1, NC = "T1", WtsTaskCode = "T1" });
    db.KhPlanRouteSnapshotBavia.List.Add(new KhPlanRouteSnapshotBavia { SnapshotId = 1, KhPlanDetailId = 1, StepOrder = 2, NC = "B1" });
    db.KhPlanRouteSnapshotBavia.List.Add(new KhPlanRouteSnapshotBavia { SnapshotId = 2, KhPlanDetailId = 1, StepOrder = 3, NC = "1V" });
    db.KhPlanRouteSnapshotWashing.List.Add(new KhPlanRouteSnapshotWashing { SnapshotId = 1, KhPlanDetailId = 1, StepOrder = 4, NC = "R1" });
    // [KCS-3K12-CHIA 2026-12-02] 1/3 số PO (po % 3 == 0, không rút số ngẫu nhiên — giữ chuỗi số như cũ): KCS = 1K (chuẩn bị) · 2K · 3K1 · 3K2 (cặp chia số lượng)
    var k3k = po % 3 == 0;
    var kcsCodes = k3k ? new[] { "1K", "2K", "3K1", "3K2" } : new[] { "K1", "K2" };
    for (int ki = 0; ki < kcsCodes.Length; ki++)
        db.KhPlanRouteSnapshotInspection.List.Add(new KhPlanRouteSnapshotInspection { SnapshotId = ki + 1, KhPlanDetailId = 1, StepOrder = ki + 1, NC = kcsCodes[ki] });
    if (k3k) Inc("k3k.po");
    db.KhPlanRouteSnapshotPackaging.List.Add(new KhPlanRouteSnapshotPackaging { SnapshotId = 1, KhPlanDetailId = 1, StepOrder = 1, NC = "P1" });
    VuHelp.SeedCats(db);   // [VULOI] 5 loại lỗi đang dùng + 1 đã ngưng (Id 6)
    db.Fixup();
    codeOf = new Dictionary<string, (string pg, string[] codes)>
    {
        ["GC"] = ("GC", ncs), ["HTSP"] = ("", new[] { "TARO|T1", "BAVIA|B1", "WASHING|R1" }),
        ["KCS"] = ("KCS", kcsCodes.Where(c => !HandoverLedgerService.IsPrepCode(c)).ToArray()), ["PKG"] = ("PKG", new[] { "P1" }),   // [KCS-3K12-CHIA] (mã chuẩn bị không ghi số)
    };
    }

    var svc = new HandoverService(db);
    var led = new HandoverLedgerService(db);
    var kho = new KhoVatLieuService(db, new UserService(null));

    var kq = int.TryParse(Environment.GetEnvironmentVariable("KQSUA"), out var kqw) ? kqw : 1;
    var buW = int.TryParse(Environment.GetEnvironmentVariable("BU"), out var bw0) ? bw0 : 12;
    var xxnW = int.TryParse(Environment.GetEnvironmentVariable("XXN"), out var xw0) ? xw0 : 0;   // [XXN-FUZZ 2026-12-13]   // [KHACH-GUI-LAI 2026-11-11] trọng số thao tác bu (vbu = một nửa)   // [GC-SUA-TAI-CHO] hệ số trọng số 4 thao tác Kết quả sửa
    for (int op = 0; op < opsPerPo; op++)
    {
        var row = (await led.GetLedgerForDetailAsync(1))!;
        WtsSaveService.SinhVuWts = false;   // [N21-NGW] mỗi thao tác bắt đầu ở luật mới (thao tác WTS tự bật kiểu cũ khi rút trúng)
        var kind = Pick(rnd, ("issue", 30), ("recv", 30), ("wts", 30), ("wtsvoid", 4), ("vrecv", 6), ("vissue", 6), ("close", 5), ("phoi", int.TryParse(Environment.GetEnvironmentVariable("PHOI"), out var pw) ? pw : smart ? 0 : 6),
            ("ngrep", int.TryParse(Environment.GetEnvironmentVariable("NGREP"), out var nw) ? nw : 10), ("vngrep", 4), ("wtsedit", int.TryParse(Environment.GetEnvironmentVariable("WTSEDIT"), out var we) ? we : 5),
            ("pmedit", chuoi ? 5 : 0),
            // [GC-SUA-TAI-CHO] Kết quả sửa + KCS xác nhận + huỷ. KQSUA=0 tắt (chạy lại seed cũ trước gói này ra đúng dãy thao tác cũ).
            ("kqsua", kq * 8), ("xnsua", kq * 7), ("vkqsua", kq * 3), ("vxnsua", kq * 3),
            ("form", int.TryParse(Environment.GetEnvironmentVariable("FORM"), out var fw) ? fw : 12),
            // [N22-FUZZ 2026-11-25] G-B: Sửa phiếu / Sửa lần nhận / Đổi loại lỗi (hàm thật). N22=<trọng số> (mặc định 6; 0 tắt). Trọng số 0 khi không có chứng từ phù hợp.
            ("suaphieu", db.HandoverTransactions.List.Any(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status == "PENDING" && t.SourceReceiveId == null) ? n22w : 0),
            ("suanhan", db.HandoverReceives.List.Any(r => !r.IsVoided && r.Transaction.KhPlanDetailId == 1) ? n22w : 0),
            ("doiloai", db.NgCases.List.Any(c => c.KhPlanDetailId == 1) ? Math.Max(1, n22w / 2) * (n22w > 0 ? 1 : 0) : 0),
            // [LAMHO-NHO-SUA][LAMHO-NHAN-NG 2026-11-08] Gói 11: thử gửi / nhận đổi ô vụ làm hộ vào ô Hàng sửa / ô hàng đạt nhóm khác Gia công (phải chặn).
            //   Chỉ lượt LAMHO=1 (trọng số 0 ở lượt khác → dãy thao tác các seed cũ không đổi). Nguồn: CLAUDE (Gói 10: fuzz chưa đi trúng đường này — chỉ T22 phủ).
            ("lhsua", Environment.GetEnvironmentVariable("LAMHO") == "1" ? 20 : 0),
            // [SUA-XL-GIU 2026-11-10] giao hàng đã sửa từ ô Tồn hàng lỗi đã xử lý (hàm thật IssueByCellAsync). Trọng số 0 khi không có hàng đã sửa → dãy thao tác seed cũ không đổi.
            ("xlgiao", row.Groups.Values.Any(gx => gx.XlGiu > 0) ? 25 : 0),
            // [N23-FUZZ 2026-11-25] G-A2: "Sửa tại bộ phận mình" + "Sửa đạt → giao đến" / "Sửa chưa đạt" tự trả nơi làm lỗi (hàm thật SaveFormAsync). Trọng số 0 khi không có vụ giữ
            //   ô Hàng lỗi / Hàng sửa → dãy thao tác tới lúc đó không đổi (sau đó các seed cũ không chạy lại y hệt — rà độc lập L9). FORM23=<trọng số> (mặc định 14).
            ("form23", row.Cases.Values.Any(c => c.Id > 0 && row.Groups.Keys.Any(g0 => c.HeldAt(g0, HandoverCell.Loi) > 0 || c.HeldAt(g0, HandoverCell.Sua) > 0))
                       ? (int.TryParse(Environment.GetEnvironmentVariable("FORM23"), out var f23) ? f23 : 14) : 0),
            // [KHACH-GUI-LAI 2026-11-11] Gói 14: Kho nhận phôi khách gửi bù / huỷ phiếu bù (hàm thật). Trọng số 0 khi chưa có vụ trả khách / huỷ (bù) → dãy thao tác seed cũ không đổi tới lúc đó.
            ("bu", row.Cases.Values.Any(c => c.Id > 0 && c.TraKhach + c.Huy > 0) ? buW : 0), ("vbu", row.Bu > 0 ? Math.Max(1, buW / 2) : 0),
            // [XXN-FUZZ 2026-12-13] mục XXN (1 OK / 3b chờ XXN / 3a phải chặn) + KCS Kết quả XXN OK / NG + huỷ (hàm thật). XXN=<trọng số> (mặc định 0 = tắt: dãy thao tác
            //   các seed cũ không đổi). Trọng số 0 khi không có vụ giữ / chờ XXN / Kết quả XXN.
            ("xxn", xxnW > 0 && row.Cases.Values.Any(c => c.Id > 0 && row.Groups.Keys.Any(g0 => c.HeldAt(g0, HandoverCell.Loi) > 0 || c.HeldAt(g0, HandoverCell.Sua) > 0)) ? xxnW : 0),
            ("xxnkq", xxnW > 0 && row.Cases.Values.Any(c => c.ChoXxn > 0) ? xxnW : 0),
            ("vxxn", xxnW > 0 && db.HandoverXxns.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided) ? Math.Max(1, xxnW / 3) : 0),
            // [N19-BU-VU 2026-11-26] Kho giao Gia công phôi bù theo mã vụ (form thật SaveFormAsync, CaseId). Trọng số 0 khi không có phôi bù chờ giao theo vụ (đáp án đọc bảng)
            //   → dãy thao tác seed cũ không đổi tới lúc đó. N19W=<trọng số> (mặc định 20).
            ("bvgiao", FormHelp.BuVuDb(db, 1).Any(x => x.Value.Moi - x.Value.Giao > 0) ? (int.TryParse(Environment.GetEnvironmentVariable("N19W"), out var n19w) ? n19w : 20) : 0),
            // [KTT-PHOILOI 2026-11-12] Taro trả phôi lỗi (hàng đoạn đầu chuỗi chưa xong bộ Taro) về Kho. Trọng số 0 khi PO không đi đường Kho giao thẳng Taro
            //   hoặc chưa có hàng → dãy thao tác các PO khác không đổi. KTT=<trọng số> tăng phủ.
            ("kttloi", HandoverLedgerService.KhoTaroRun(row) is { } ktr0 && ktr0.Held > 0 && (ktr0.Chua ?? 0) > 0 ? (int.TryParse(Environment.GetEnvironmentVariable("KTT"), out var kw0) ? kw0 : 10) : 0));   // BU=<trọng số> tăng phủ   // [GN-FORM1] form Giao / xử lý hàng (FORM=0 tắt)   // [CHUOI] sửa Part Master giữa chừng (chỉ khi CHUOI=1; trọng số 0 thì không bao giờ rút trúng)   // [VULOI] + sửa dòng WTS (giữ vụ)   // [GN-NG-AFTER] [GN-NG-TRACE] LOI=1: mặc định không sửa phôi
        string desc = kind;
        bool ok = false;
        try
        {
            switch (kind)
            {
                case "issue":
                {
                    var from = groups[rnd.Next(groups.Length)];
                    // [N3-FIRST 2026-11-04] PO có dòng "Nhận vào (chưa qua NC)": đường duy nhất qua máy loại trừ đầu chuỗi là giao theo NC → trả về,
                    //   nên tăng tỉ lệ phiếu đặc biệt / giao theo NC / trả về cho các PO này (PO khác giữ y tỉ lệ cũ)
                    bool vaoPo = row.G("GC").Steps.Any(x => HandoverLedgerService.IsVao(x.Code));
                    var lhRun = row.LamHoRuns.FirstOrDefault(x => x.HasTaro);   // [TARO-LAMHO-NC] PO có Taro làm hộ (chỉ lượt LAMHO=1) → nhiều phiếu giao theo NC / trả về hơn
                    var special = rnd.NextDouble() < (vaoPo || lhRun != null ? 0.35 : 0.12);
                    if (special)
                    {
                        var p = vaoPo || lhRun != null ? Pick(rnd, (HandoverPurpose.Scrap, 2), (HandoverPurpose.CustReturn, 1), (HandoverPurpose.HelpSend, 6), (HandoverPurpose.HelpReturn, 5))
                                      : Pick(rnd, (HandoverPurpose.Scrap, 3), (HandoverPurpose.CustReturn, 2), (HandoverPurpose.HelpSend, 3), (HandoverPurpose.HelpReturn, 3));
                        var to = p == HandoverPurpose.HelpReturn ? "GC" : groups[rnd.Next(groups.Length)];
                        if (p == HandoverPurpose.HelpSend) from = "GC";
                        // [KHO-TARO-THANG 2026-11-12] PO đi đường Kho giao thẳng Taro (đáp án độc lập FormHelp.KhoTaroPo — đọc snapshot): 50% phiếu giao theo NC do KHO lập
                        //   → HTSP (10% nhóm nhận khác → phải chặn), NC nguồn @VAO (8% NC khác → phải chặn). Chỉ PO này rút thêm số ngẫu nhiên.
                        bool kttKho = false; string? kttExp = null;
                        if (p == HandoverPurpose.HelpSend && FormHelp.KhoTaroPo(db, 1) && rnd.NextDouble() < 0.5)
                        {
                            kttKho = true; from = "KHO";
                            to = rnd.NextDouble() < 0.9 ? "HTSP" : new[] { "GC", "KCS", "PKG" }[rnd.Next(3)];
                            if (to != "HTSP") kttExp = "nhóm nhận là HTSP";
                        }
                        var fnc = p == HandoverPurpose.HelpSend ? ncs[rnd.Next(ncs.Length)] : null;
                        // [N3-FIRST 2026-11-04] NC đầu là máy loại trừ: giao theo NC từ dòng "Nhận vào (chưa qua NC)" (như trang: ô NC nguồn có dòng này)
                        bool hasVao = row.G("GC").Steps.Any(x => HandoverLedgerService.IsVao(x.Code));
                        if (p == HandoverPurpose.HelpSend && hasVao && rnd.NextDouble() < 0.8) fnc = HandoverLedgerService.VaoCode;
                        var ncsIn = row.G("GC").Steps.Where(x => !x.IsExcluded && !HandoverLedgerService.IsVao(x.Code)).Select(x => x.Code).ToArray();   // [N3-TONC] NC nhận vào hợp lệ (như trang) [N3-FIRST] trừ @VAO
                        var tnc = p == HandoverPurpose.HelpReturn ? (ncsIn.Length > 0 ? ncsIn[rnd.Next(ncsIn.Length)] : ncs[rnd.Next(ncs.Length)]) : null;
                        if (lhRun != null && rnd.NextDouble() < 0.8)
                        {   // [TARO-LAMHO-NC] giao theo NC từ NC trước đoạn / trả về NC sau đoạn (đường của khách)
                            if (p == HandoverPurpose.HelpSend) fnc = lhRun.FromNc;
                            if (p == HandoverPurpose.HelpReturn) { tnc = lhRun.NextNc; if (rnd.NextDouble() < 0.7) from = "HTSP"; }
                        }
                        if (kttKho)
                        {
                            fnc = rnd.NextDouble() < 0.92 ? HandoverLedgerService.VaoCode : ncs[rnd.Next(ncs.Length)];
                            if (!HandoverLedgerService.IsVao(fnc)) kttExp ??= "NC nguồn";
                        }
                        if (p == HandoverPurpose.HelpReturn && hasVao && rnd.NextDouble() < 0.08)
                        {   // [N3-FIRST] trả về vào "@VAO" phải bị chặn (trang không cho chọn; máy chủ kiểm lại)
                            var nb = db.HandoverTransactions.List.Count;
                            var bad = await svc.IssueSpecialAsync(1, from, "GC", 1, Uid(from), p, null, HandoverLedgerService.VaoCode, "ghi chu");
                            Inc("vao.tonc");
                            if (bad.Ok || db.HandoverTransactions.List.Count != nb) fails.Add($"[N3-FIRST trả về vào @VAO không bị chặn] PO{po} op{op} {from}");
                        }
                        // [VULOI] Huỷ / Trả khách: chọn 1 vụ đang giữ ở ô Hàng lỗi bên giao (trần theo vụ)
                        long? vu = null;
                        if (p is HandoverPurpose.Scrap or HandoverPurpose.CustReturn)
                        {
                            if (smart) { var fr = groups.Where(x => row.CasesHeldAt(x, HandoverCell.Loi).Any()).ToList(); if (fr.Any()) from = fr[rnd.Next(fr.Count)]; }
                            var held = row.CasesHeldAt(from, HandoverCell.Loi);
                            if (!held.Any()) { Inc("skip.issue"); continue; }
                            var pk = held[rnd.Next(held.Count)]; vu = pk.Id == 0 ? null : pk.Id;
                        }
                        var (max, _) = HandoverLedgerService.IssueCapCase(row, from, p, fnc, p is HandoverPurpose.Scrap or HandoverPurpose.CustReturn ? HandoverCell.Loi : null, vu, tnc);   // [TARO-LAMHO-NC] + NC nhận (câu 1)
                        // [TARO-LAMHO-NC] đáp án độc lập trần trả hàng làm hộ: Tồn hàng giao theo NC − chiếc làm hộ bị lỗi (vụ ô LAMHO), Workflow ON + NC sau đoạn Taro: ≤ OK bộ − đã trả
                        if (p == HandoverPurpose.HelpReturn)
                        {
                            var expM = ExpLamHoRet(row, from, tnc);
                            checks++;
                            if (Math.Max(0, expM) != max) fails.Add($"[TARO-LAMHO-NC trần trả về ≠ đáp án] PO{po} op{op} {from}→GC {tnc}: trần {max} · tính tay {Math.Max(0, expM)}");
                        }
                        if (kttKho && kttExp == null)
                        {   // [KHO-TARO-THANG] đáp án độc lập trần: Kho phôi còn đọc thẳng bảng (đường đơn giản) — phiếu Kho giao thẳng tính như Giao Hàng mới
                            var conT = KhoConFromTables(db);
                            if (conT != null) { checks++; if (Math.Max(0, conT.Value) != max) fails.Add($"[KHO-TARO-THANG trần Kho giao thẳng ≠ bảng] PO{po} op{op}: trần {max} · bảng {conT}"); }
                        }
                        if (max <= 0 && !(kttKho && kttExp != null && row.G("KHO").ConGiao > 0)) { Inc("skip.issue"); continue; }   // [KHO-TARO-THANG] NC nguồn sai (trần 0) vẫn thử — phải chặn
                        var q = rnd.NextDouble() < 0.06 ? (int)max + 1 : rnd.Next(1, (int)Math.Max(1, max) + 1);
                        desc = $"special {p} {from}->{to} {q} max={max} vu={vu} fnc={fnc} tnc={tnc}";
                        var r = await svc.IssueSpecialAsync(1, from, to, q, Uid(from), p, fnc, tnc, "ghi chu", null, vu);
                        ok = r.Ok; if (!ok) Inc("rej.issue");
                        if (kttKho)
                        {   // [KHO-TARO-THANG] đáp án: sai nhóm nhận / NC nguồn → chặn; đúng + trong trần → lưu được (K5 không thể âm: chỉ trừ phôi còn)
                            Inc(ok ? "ktt.issue.ok" : "ktt.issue.rej");
                            checks++;
                            if (ok && kttExp != null) fails.Add($"[KHO-TARO-THANG phiếu sai lọt] PO{po} op{op} {desc}: cần chặn \"{kttExp}\"");
                            if (!ok && kttExp != null && !r.Error.Contains(kttExp)) fails.Add($"[KHO-TARO-THANG chặn sai lời] PO{po} op{op} {desc}: cần \"{kttExp}\" · {r.Error}");
                            if (!ok && kttExp == null && q <= max) fails.Add($"[KHO-TARO-THANG trong trần bị từ chối] PO{po} op{op} {desc}: {r.Error}");
                            if (ok) { var kt = db.HandoverTransactions.List.Last(); if (kt.FromNC != HandoverLedgerService.VaoCode || kt.FromCell != HandoverCell.Moi || kt.ToNC != null) fails.Add($"[KHO-TARO-THANG phiếu ghi sai cột] PO{po} op{op} {desc}: {kt.FromNC} {kt.FromCell} {kt.ToNC}"); }
                        }
                        if (ok && HandoverLedgerService.IsVao(fnc)) Inc("vao.helpsend.ok");   // [N3-FIRST]
                        if (ok && vaoPo && p == HandoverPurpose.HelpReturn) Inc("vao.helpreturn.ok");
                        if (lhRun != null) { Inc("lamho.issue"); if (ok && p == HandoverPurpose.HelpReturn && from == "HTSP") Inc("lamho.ret.ok"); if (!ok && p == HandoverPurpose.HelpReturn && from == "HTSP") Inc("lamho.ret.rej"); if (ok && p == HandoverPurpose.HelpSend) Inc("lamho.send.ok"); }   // [TARO-LAMHO-NC]
                        if (ok && q > max) fails.Add($"[Giao vượt trần vụ] PO{po} op{op} {desc}");
                    }
                    else
                    {
                        var cell = smart ? Pick(rnd, (HandoverCell.Moi, 4), (HandoverCell.Loi, 4), (HandoverCell.Sua, 3)) : Pick(rnd, (HandoverCell.Moi, 6), (HandoverCell.Loi, 3), (HandoverCell.Sua, 2));
                        bool prev = cell == HandoverCell.Loi && rnd.NextDouble() < 0.5;
                        var toCell = rnd.NextDouble() < 0.8 ? HandoverCell.DefaultToCell(cell, prev) : HandoverCell.ReceiveCells[rnd.Next(4)];
                        var (purpose, _) = HandoverCell.ResolveCells(cell, prev, toCell);
                        if (purpose == null) { Inc("skip.issue"); continue; }
                        string to = ""; string? fnc = null; decimal max = 0; long? vu = null;   // [VULOI]
                        bool takes = HandoverLedgerService.TakesHeldCase(purpose, cell);
                        // [GN-NG-TRACE] LOI=1: thử lần lượt các nhóm giao (thứ tự ngẫu nhiên) tới khi có hàng ở ô đã chọn
                        foreach (var f in smart ? groups.OrderBy(_ => rnd.Next()).ToArray() : new[] { from })
                        {
                            from = f;
                            to = rnd.NextDouble() < 0.7 ? groups[(Array.IndexOf(groups, from) + (prev ? 4 : 1)) % 5] : groups[rnd.Next(groups.Length)];
                            if (to == from) continue;
                            fnc = null;
                            if (prev && from == "GC")
                            {
                                var cands = smart ? row.G("GC").Steps.Where(x => !x.IsExcluded && (x.Waiting ?? 0) > 0).Select(x => x.Code).ToList() : new List<string>();
                                // [GC-LOI-TRUOC-NCDAU 2026-11-10] Workflow ON: 85% chọn NC được tích (chờ NC đầu / sau máy loại trừ) — còn lại thử NC khác (phải bị chặn)
                                if (row.ApplyWorkflow && cands.Count > 0 && rnd.NextDouble() < 0.85) { var okC = cands.Where(c => FormHelp.GcPrevNcs(db, 1).Contains(c)).ToList(); if (okC.Count > 0) cands = okC; }
                                fnc = cands.Any() ? cands[rnd.Next(cands.Count)] : ncs[rnd.Next(ncs.Length)];
                            }
                            vu = null;
                            if (takes)
                            {   // [VULOI] chọn 1 vụ đang giữ ở ô lấy hàng
                                var held = row.CasesHeldAt(from, cell);
                                if (!held.Any()) { max = 0; continue; }
                                var pk = held[rnd.Next(held.Count)]; vu = pk.Id == 0 ? null : pk.Id;
                            }
                            (max, _) = HandoverLedgerService.IssueCapCase(row, from, purpose, fnc, cell, vu);
                            if (max > 0) break;
                        }
                        if (to == from || to == "") { Inc("skip.issue"); continue; }
                        if (max <= 0) { Inc("skip.issue"); continue; }
                        var q = rnd.NextDouble() < 0.08 ? (int)max + 1 : rnd.Next(1, (int)Math.Max(1, max) + 1);
                        // [VULOI] Hàng lỗi công đoạn trước: chọn loại lỗi (4% cố tình bỏ trống / loại đã ngưng → phải bị chặn)
                        int? cat = prev ? (rnd.NextDouble() < 0.04 ? (rnd.NextDouble() < 0.5 ? null : 6) : rnd.Next(1, 6)) : null;
                        desc = $"issue {from}->{to} {cell}{(prev ? "☑" : "")}->{toCell} q={q} max={max} fnc={fnc} vu={vu} cat={cat}";
                        var r = await svc.IssueByCellAsync(1, from, to, q, Uid(from), cell, prev, toCell, fnc, null, null, null, cat, vu);
                        ok = r.Ok; if (!ok) Inc("rej.issue");
                        // [KTT-CHI-TARO 2026-11-12] đáp án độc lập (KhoTaroPo đọc snapshot): Workflow ON, NC đầu là Taro → Kho Hàng mới (ô phôi) giao Gia công vào ô Hàng mới /
                        //   Hàng lỗi đã xử lý, hoặc giao HTSP Hàng mới → phải chặn; ngoài trường hợp đó không bao giờ gặp lời chặn này. Nguồn: KHÁCH 12/11 (3.3 b = A).
                        {
                            bool kttMust = row.ApplyWorkflow && from == "KHO" && cell == HandoverCell.Moi && FormHelp.KhoTaroPo(db, 1)
                                           && ((to == "GC" && toCell is HandoverCell.Moi or HandoverCell.Xl) || (to == "HTSP" && purpose == HandoverPurpose.New));
                            if (kttMust) { Inc(ok ? "ktt.chi.LOT" : "ktt.chi.chan"); checks++; if (ok) fails.Add($"[KTT-CHI-TARO Kho giao Gia công / HTSP Hàng mới lọt] PO{po} op{op} {desc}"); }
                            else if (!ok && r.Error.Contains("Kho giao phôi thẳng cho Taro")) fails.Add($"[KTT-CHI-TARO chặn oan] PO{po} op{op} {desc}: {r.Error}");
                        }
                        // [SUA-QUA-KCS 2026-11-11] đáp án độc lập: Workflow ON, giao từ ô Hàng lỗi / Hàng sửa vào ô Hàng lỗi đã xử lý / Hàng mới bên nhận → phải chặn
                        if (row.ApplyWorkflow && cell is HandoverCell.Loi or HandoverCell.Sua && toCell is HandoverCell.Xl or HandoverCell.Moi)
                        { Inc(ok ? "g16.issue.LOT" : "g16.issue.chan"); if (ok) fails.Add($"[SUA-QUA-KCS giao hàng lỗi / hàng sửa vào ô hàng đạt lọt] PO{po} op{op} {desc}"); }
                        else if (!ok && r.Error.StartsWith("Workflow ON: hàng lỗi / hàng sửa không giao thẳng")) fails.Add($"[SUA-QUA-KCS giao bị chặn oan] PO{po} op{op} {desc}");   // vòng 2 L4
                        if (row.ApplyWorkflow && takes && to != "GC" && toCell == HandoverCell.Sua && vu is long lhv && row.Cases.TryGetValue(lhv, out var lhvC) && lhvC.IsLamHo)
                        {   // [LAMHO-NHO-SUA 2026-11-08] đáp án: vụ làm hộ vào ô Hàng sửa nhóm khác Gia công → phải chặn
                            Inc(ok ? "lamho.nhosua.LOT" : "lamho.nhosua.chan");
                            if (ok) fails.Add($"[LAMHO-NHO-SUA gửi vụ làm hộ vào ô Hàng sửa nhóm khác không bị chặn] PO{po} op{op} {desc}");
                        }
                        if (ok && q > max) fails.Add($"[Giao vượt trần vụ] PO{po} op{op} {desc}");
                        // [GÓI 13 2026-11-10] đáp án độc lập (FormHelp, đọc snapshot): Workflow ON chặn Hàng mới giao ngược / Lỗi công đoạn trước Gia công ở hàng đã gia công
                        if (row.ApplyWorkflow && purpose == HandoverPurpose.New && FormHelp.Nguoc(from, to))
                        { Inc(ok ? "g13.nguoc.LOT" : "g13.nguoc.chan"); if (ok) fails.Add($"[GN-NGUOC-CHAN Hàng mới giao ngược lọt] PO{po} op{op} {desc}"); }
                        if (row.ApplyWorkflow && prev && from == "GC" && fnc != null && !FormHelp.GcPrevNcs(db, 1).Contains(fnc))
                        { Inc(ok ? "g13.gcprev.LOT" : "g13.gcprev.chan"); if (ok) fails.Add($"[GC-LOI-TRUOC-NCDAU lỗi công đoạn trước ở hàng đã gia công lọt] PO{po} op{op} {desc}"); }
                        if (ok && prev && cat is null or 6) fails.Add($"[Hàng lỗi công đoạn trước không có loại lỗi] PO{po} op{op} {desc}");
                        if (ok && prev)
                        {
                            var nt = db.HandoverTransactions.List.Last();
                            var ncs0 = db.NgCases.List.FirstOrDefault(x => x.NgCaseId == nt.NgCaseId);
                            if (ncs0 == null || ncs0.OriginKind != NgOrigin.TraLoi || ncs0.NgCategoryId != cat || ncs0.DetectGroupCode != from || ncs0.CauseGroupCode != to)
                                fails.Add($"[Vụ phiếu công đoạn trước sai nhãn] PO{po} op{op} {desc}");
                        }
                    }
                    break;
                }
                case "recv":
                {
                    var pend = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status != "COMPLETED" && !HandoverPurpose.IsOut(t.Purpose)).ToList();   // [CHUOI] chỉ chứng từ của PO 1 (PO hàng xóm không đụng)
                    if (!pend.Any()) { Inc("skip.recv"); continue; }
                    var t = pend[rnd.Next(pend.Count)];
                    var rem = t.QtyIssued - t.Receives.Where(x => !x.IsVoided).Sum(x => x.QtyOk + x.QtyNg);
                    var q = rnd.NextDouble() < 0.6 || rem <= 1 ? rem : rnd.Next(1, (int)rem);
                    var cell = t.SourceReceiveId != null ? HandoverCell.Loi : (HandoverCell.IsReceiveCell(HandoverCell.DesigOf(t.ToCell)) ? HandoverCell.DesigOf(t.ToCell) : null);   // [N18-TRAVE] LOIV = ô Hàng lỗi
                    // [VULOI] 15%: bên nhận đổi ô (thử nhận vào Hàng lỗi / Hàng sửa / Hàng lỗi đã xử lý / Hàng mới khác ô chỉ định)
                    string? pickCell = null;
                    var desig0 = cell;   // [NHAN-DOI-O-NC] ô bên giao chỉ định
                    if (cell != null && t.SourceReceiveId == null && rnd.NextDouble() < 0.15)
                    { pickCell = HandoverCell.ReceiveCells[rnd.Next(4)]; if (pickCell == cell) pickCell = null; else cell = pickCell; }
                    decimal ng = 0;
                    if (cell == HandoverCell.Loi) ng = q;
                    else if (cell != HandoverCell.Sua && rnd.NextDouble() < (knSx >= 0 && t.FromGroupCode is "GC" or "HTSP" or "KCS" or "PKG" ? knSx : smart ? 0.4 : 0.25)) ng = rnd.Next(1, (int)q + 1);   // [PH1112D-TU-SUA-MOI] KNSX=xác suất NG lúc nhận khi bên giao là bộ phận sản xuất (mặc định như cũ)
                    var okq = q - ng;
                    // [VULOI] Lần nhận sinh vụ mới (phiếu không mang vụ + vào ô Hàng lỗi / Hàng sửa, hoặc NG lúc nhận) thì phải chọn loại lỗi.
                    var tfc = row.TxFromCell.TryGetValue(t.HandoverTxId, out var tf) ? tf : null;
                    // [GOI16-FUZZ-XLCARRY 2026-11-11] + phiếu từ ô Hàng lỗi đã xử lý (hàng đã sửa, mang vụ — máy chủ carryTx có XL từ Gói 15): đáp án thiếu từ Gói 15,
                    //   lộ khi fuzz nhiều Kết quả sửa (LOI=1 KQSUA=6 NGREP=30 seed 1612 PO18 op118: KCS trả lại hàng đã sửa hỏng lại → Đóng gói nhận ô Hàng lỗi). Nguồn: CLAUDE (fuzz Gói 16)
                    bool carryR = t.SourceReceiveId == null && tfc is HandoverCell.Loi or HandoverCell.Sua or HandoverCell.Xl;
                    bool needCat = t.SourceReceiveId == null && !carryR && (cell is HandoverCell.Loi or HandoverCell.Sua || (cell != HandoverCell.Sua && (cell == HandoverCell.Loi ? q : ng) > 0));
                    int? rcat = rnd.NextDouble() < 0.06 ? null : rnd.Next(1, 6);
                    // [NHAN-DOI-O-NC 2026-11-06] đổi ô vào Gia công (Hàng lỗi đã xử lý / Hàng mới) với phiếu không có NC nhận: NC của lần nhận theo vụ (K2).
                    //   Đáp án độc lập FormHelp.ExpectNextNc; 20% chọn NC trước + lý do; 10% thử NC sau (vụ có mã) → phải bị chặn, không ghi.
                    var (ncsR, vaoR) = FormHelp.Chain(db, 1);
                    //   Chỉ khi bên nhận ĐỔI từ ô chỉ định Hàng lỗi / Hàng sửa sang ô đạt (rà độc lập 06/11 C1: phiếu chỉ định sẵn ô đạt không NC = bên giao
                    //   đã chọn "như hàng mới" — không điền đè). Đáp án cũ (seed 26) xét cả phiếu chỉ định ô đạt — đổi theo luật đã sửa.
                    bool ncApp = pickCell != null && desig0 is HandoverCell.Loi or HandoverCell.Sua
                                 && t.SourceReceiveId == null && t.ToGroupCode == "GC" && cell is HandoverCell.Xl or HandoverCell.Moi && string.IsNullOrEmpty(t.ToNC)
                                 && t.Purpose is not (HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn) && ncsR.Count > 0;
                    long caseK = carryR ? (t.NgCaseId ?? 0) : 0;
                    string? defR = ncApp ? FormHelp.ExpectNextNc(db, 1, caseK, "GC") : null, pickNc = null, ncWhyR = null;
                    if (ncApp)
                    {
                        int diR = defR == null ? (vaoR ? -1 : 0) : ncsR.FindIndex(x => x.Equals(defR, StringComparison.OrdinalIgnoreCase));
                        var earR = ncsR.Where((c, i) => i < diR).ToList();
                        var latR = ncsR.Where((c, i) => i > diR).ToList();
                        if (caseK != 0 && latR.Any() && rnd.NextDouble() < 0.1)
                        {
                            var nRc = db.HandoverReceives.List.Count;
                            var bl = await svc.ReceiveAsync(t.HandoverTxId, cell == HandoverCell.Loi ? 0 : okq, cell == HandoverCell.Sua ? 0 : ng, null, Uid(t.ToGroupCode),
                                null, pickCell, pickCell != null ? "doi o" : null, rcat, latR[rnd.Next(latR.Count)], "thu nc sau");
                            Inc("recv.nc.sau");
                            if (bl.Ok || db.HandoverReceives.List.Count != nRc) fails.Add($"[Nhận đổi ô vào NC sau lọt (K2)] PO{po} op{op} #{t.HandoverTxId} vụ {caseK}");
                        }
                        if (earR.Any() && rnd.NextDouble() < 0.2) { pickNc = earR[rnd.Next(earR.Count)]; ncWhyR = "lam lai nc truoc"; Inc("recv.nc.truoc"); }
                    }
                    desc = $"recv #{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} cell={cell}{(pickCell != null ? "(đổi)" : "")} ok={okq} ng={ng} rem={rem} cat={rcat} carry={carryR}" + (ncApp ? $" nc={pickNc ?? defR ?? "mới"}" : "");
                    HandoverService.TuLapPhieuTraNg = new Random(seed0 * 7919 + po * 131 + op).NextDouble() < knCu;   // [TH23-KN] kiểu cũ (phiếu trả tự lập) hay luật mới
                    bool knR = !HandoverService.TuLapPhieuTraNg && ng > 0 && cell is not (HandoverCell.Loi or HandoverCell.Sua) && t.SourceReceiveId == null;
                    if (knR) desc += " KN";
                    var nTxR = db.HandoverTransactions.List.Count;
                    var r = await svc.ReceiveAsync(t.HandoverTxId, cell == HandoverCell.Loi ? 0 : okq, cell == HandoverCell.Sua ? 0 : ng, null, Uid(t.ToGroupCode),
                        null, pickCell, pickCell != null ? "doi o" : null, rcat, pickNc, ncWhyR);
                    ok = r.Ok; if (!ok) { Inc("rej.recv"); desc += " ERR " + r.Error; }
                    // [SUA-QUA-KCS 2026-11-11] đáp án độc lập: Workflow ON, bên nhận đổi ô Hàng lỗi / Hàng sửa (bên giao chỉ định) sang Hàng lỗi đã xử lý / Hàng mới → phải chặn
                    //   + rà độc lập Gói 16 T3: theo ô bên giao lấy (tfc), cả khi không đổi ô (phiếu cũ chỉ định sẵn ô đạt); T2: phiếu hàng đã sửa (tfc XL) chỉ nhận XL / Hàng lỗi
                    if (row.ApplyWorkflow && t.SourceReceiveId == null && ((pickCell != null && desig0 is HandoverCell.Loi or HandoverCell.Sua && cell is HandoverCell.Xl or HandoverCell.Moi)
                        || (okq > 0 && tfc is HandoverCell.Loi or HandoverCell.Sua && cell is HandoverCell.Xl or HandoverCell.Moi) || (tfc == HandoverCell.Xl && cell is not (HandoverCell.Xl or HandoverCell.Loi))))
                    { Inc(ok ? "g16.recv.LOT" : "g16.recv.chan"); if (ok) fails.Add($"[SUA-QUA-KCS nhận đổi ô hàng lỗi / hàng sửa vào ô hàng đạt lọt] PO{po} op{op} {desc}"); }
                    else if (!ok && (r.Error.StartsWith("Workflow ON: phiếu") || r.Error.StartsWith("Workflow ON: không đổi ô")))   // rà độc lập Gói 16 vòng 2 L4: chặn oan
                        fails.Add($"[SUA-QUA-KCS nhận bị chặn oan] PO{po} op{op} {desc}");
                    if (row.ApplyWorkflow && HandoverCell.IsTraVe(t.ToCell) && pickCell != null)
                    {   // [N18-TRAVE] đáp án: Workflow ON, phiếu tự trả chiếc sửa chưa đạt — bên nhận đổi ô → phải chặn (ô Hàng lỗi đã xử lý / Hàng mới: lời SUA-QUA-KCS; ô Hàng sửa: lời N18)
                        Inc(ok ? "n18.recv.doio.LOT" : "n18.recv.doio.chan");
                        if (ok) fails.Add($"[N18 nhận phiếu tự trả đổi ô lọt] PO{po} op{op} {desc}");
                        else if (pickCell == HandoverCell.Sua && r.Error != HandoverService.TraVeOnlyLoiMsg && !r.Error.Contains("làm hộ")) fails.Add($"[N18 nhận phiếu tự trả chặn sai lời] PO{po} op{op} {desc}");
                    }
                    if (ok && HandoverCell.IsTraVe(t.ToCell)) Inc(pickCell == null ? "n18.recv.loi" : "n18.recv.off.doio");
                    if (ok && HandoverCell.IsTraVe(t.ToCell) && pickCell == null)
                    {   // [N18-TRAVE rà độc lập T2] bên nhận: Nhận · Hàng lỗi không đổi, cột Hàng sửa trả về chưa đạt + số nhận, Tồn hàng lỗi + số nhận
                        var aR = (await led.GetLedgerForDetailAsync(1))!; var gT = t.ToGroupCode;
                        checks++;
                        if (aR.G(gT).NhanLoi != row.G(gT).NhanLoi || aR.G(gT).NhanLoiVe != row.G(gT).NhanLoiVe + q || aR.G(gT).LoiGiu != row.G(gT).LoiGiu + q)
                            fails.Add($"[N18 nhận phiếu tự trả sai ô] PO{po} op{op} {desc}: nl {row.G(gT).NhanLoi}→{aR.G(gT).NhanLoi} nlv {row.G(gT).NhanLoiVe}→{aR.G(gT).NhanLoiVe} loi {row.G(gT).LoiGiu}→{aR.G(gT).LoiGiu}");
                    }
                    if (row.ApplyWorkflow && carryR && t.ToGroupCode != "GC" && cell == HandoverCell.Sua && t.NgCaseId is long rlv && row.Cases.TryGetValue(rlv, out var rlvC) && rlvC.IsLamHo)
                    {   // [LAMHO-NHO-SUA 2026-11-08] đáp án: nhận vụ làm hộ vào ô Hàng sửa nhóm khác Gia công → phải chặn
                        Inc(ok ? "lamho.nhosua.recv.LOT" : "lamho.nhosua.recv.chan");
                        if (ok) fails.Add($"[LAMHO-NHO-SUA nhận vụ làm hộ vào ô Hàng sửa nhóm khác không bị chặn] PO{po} op{op} {desc}");
                    }
                    if (ok && ng > 0 && cell is not (HandoverCell.Loi or HandoverCell.Sua) && t.SourceReceiveId == null)
                    {   // [TH23-KN 2026-12-11] đáp án độc lập (đọc bảng + sổ trước): luật mới — không lập phiếu trả, chiếc lỗi ở lại ô Hàng lỗi bên giao, bảng không cộng chiếc đó;
                        //   kiểu cũ (dữ liệu trước 11/12) — có đúng 1 phiếu trả tự lập
                        checks++;
                        var aK = (await led.GetLedgerForDetailAsync(1))!; var sG = t.FromGroupCode; var rG = t.ToGroupCode;
                        var rcvK = db.HandoverReceives.List.Last();
                        int nBack = db.HandoverTransactions.List.Count(x => x.SourceReceiveId == rcvK.ReceiveId && !x.IsVoided);
                        if (knR)
                        {
                            Inc("kn.recv");
                            bool tp = sG == "PKG" && rG == "KHO" && (tfc ?? HandoverCell.Moi) == HandoverCell.Moi && cell == HandoverCell.Moi;   // thành phẩm: Kho không ghi ô của mình
                            var bad = new List<string>();
                            if (nBack != 0 || db.HandoverTransactions.List.Count != nTxR) bad.Add($"lập thêm phiếu ({nBack} phiếu trả)");
                            if (aK.G(sG).LoiGiu != row.G(sG).LoiGiu + ng) bad.Add($"{sG} Tồn hàng lỗi {row.G(sG).LoiGiu}→{aK.G(sG).LoiGiu} (≠ +{ng})");
                            bool tvK = HandoverCell.IsTraVe(t.ToCell);   // phiếu tự trả "Sửa chưa đạt" (OFF đổi ô): bên giao giữ như sổ (N18 đã trừ ở Nhận · Hàng lỗi)
                            if (!tvK && aK.G(sG).HienNhanLoi != row.G(sG).HienNhanLoi) bad.Add($"{sG} Nhận · Hàng lỗi hiện {row.G(sG).HienNhanLoi}→{aK.G(sG).HienNhanLoi} (phải giữ)");
                            if (!tvK && aK.G(sG).HienGiaoTong != row.G(sG).HienGiaoTong - ng) bad.Add($"{sG} Tổng Giao hiện {row.G(sG).HienGiaoTong}→{aK.G(sG).HienGiaoTong} (≠ −{ng})");
                            if (!tp && aK.G(rG).HienNhanTong != row.G(rG).HienNhanTong + okq) bad.Add($"{rG} Tổng Nhận hiện {row.G(rG).HienNhanTong}→{aK.G(rG).HienNhanTong} (≠ +{okq})");
                            if (!tp && aK.G(rG).HienGiaoLoi != row.G(rG).HienGiaoLoi) bad.Add($"{rG} Giao · Hàng lỗi hiện {row.G(rG).HienGiaoLoi}→{aK.G(rG).HienGiaoLoi} (phải giữ)");
                            if (bad.Any()) fails.Add($"[TH23-KN lỗi lúc nhận ở lại bên giao sai] PO{po} op{op} {desc}: {string.Join("; ", bad)}");
                        }
                        else if (HandoverService.TuLapPhieuTraNg && nBack != 1) fails.Add($"[TH23-KN kiểu cũ thiếu phiếu trả tự lập] PO{po} op{op} {desc}");
                    }
                    if (ok && needCat && rcat == null) fails.Add($"[Nhận sinh vụ không có loại lỗi] PO{po} op{op} {desc}");
                    if (!ok && !needCat && r.Error == NgCaseService.MsgPickCategory) fails.Add($"[Nhận phiếu mang vụ bị bắt chọn lỗi] PO{po} op{op} {desc}");
                    if (ok)
                    {
                        var rr0 = db.HandoverReceives.List.Last();
                        if (needCat && (rr0.NgCaseId == null || db.NgCases.List.First(x => x.NgCaseId == rr0.NgCaseId).NgCategoryId != rcat)) fails.Add($"[Lần nhận sinh vụ sai] PO{po} op{op} {desc}");
                        if (!needCat && rr0.NgCaseId != (HandoverCell.IsBuVu(t.ToCell) ? null : t.NgCaseId)) fails.Add($"[Lần nhận không theo vụ phiếu] PO{po} op{op} {desc}");   // [N19-BU-VU] phiếu bù theo vụ: lần nhận không mang vụ (vụ đã bù xong tính theo phiếu; NG lúc nhận = vụ mới)
                        if (ok && pickCell != null) Inc("vu.recv.doio");
                        // [NHAN-DOI-O-NC] NC lưu trên lần nhận = NC chọn / mặc định theo vụ; không bao giờ sau công đoạn vụ đã tới; lý do lùi vào Ghi chú
                        var wantNc = ncApp ? (pickNc ?? defR) : null;
                        if (!string.Equals(rr0.ToNC, wantNc, StringComparison.OrdinalIgnoreCase) || (ncWhyR != null && !(rr0.Notes ?? "").Contains(ncWhyR)))
                            fails.Add($"[Nhận đổi ô lưu sai NC (K2)] PO{po} op{op} {desc}: {rr0.ToNC ?? "null"} ≠ {wantNc ?? "null"} · {rr0.Notes}");
                        if (ncApp && rr0.ToNC != null)
                        {
                            Inc("recv.nc.luu");
                            var mxR = FormHelp.MaxReachIdx(db, 1, caseK, "GC");
                            var tiR = ncsR.FindIndex(x => x.Equals(rr0.ToNC, StringComparison.OrdinalIgnoreCase));
                            if (mxR != null && tiR > mxR) fails.Add($"[Nhận đổi ô vào NC sau công đoạn đã tới] PO{po} op{op} {desc}: {rr0.ToNC} (#{tiR}) > #{mxR}");
                        }
                    }
                    break;
                }
                case "wts":
                {
                    var g = new[] { "GC", "HTSP", "KCS", "PKG" }[rnd.Next(4)];
                    var cs = codeOf[g].codes;
                    if (cs.Length == 0) { Inc("skip.wts"); continue; }   // [CHUOI] Part Master không có mã cho nhóm này
                    var c = cs[rnd.Next(cs.Length)];
                    string pg = codeOf[g].pg, code = c; string? tnc = null;   // [TARO-NC-MA] mã Taro dùng ở nhiều NC: "TARO|mã|NC"
                    if (g == "HTSP") { var cp0 = c.Split('|'); pg = cp0[0]; code = cp0[1]; tnc = cp0.Length > 2 ? cp0[2] : null; }
                    string CapKey(string cd, string? n) => n == null ? cd : HandoverLedgerService.TaroKey(cd, n);
                    var cap = HandoverLedgerService.WtsCap(row, pg, CapKey(code, tnc));
                    if (smart && (cap.Max == null || cap.Locked || cap.Max <= 0))
                    {
                        // [GN-NG-TRACE] LOI=1: tìm mã CV / NC đang có hàng chờ
                        var all = codeOf.SelectMany(kv => kv.Value.codes.Select(x => (kv.Key, x))).OrderBy(_ => rnd.Next()).ToList();
                        foreach (var (gg, cc) in all)
                        {
                            string p2 = codeOf[gg].pg, c2 = cc; string? n2 = null;
                            if (gg == "HTSP") { var cp2 = cc.Split('|'); p2 = cp2[0]; c2 = cp2[1]; n2 = cp2.Length > 2 ? cp2[2] : null; }
                            var cp = HandoverLedgerService.WtsCap(row, p2, CapKey(c2, n2));
                            if (cp.Max != null && !cp.Locked && cp.Max > 0) { g = gg; pg = p2; code = c2; tnc = n2; cap = cp; break; }
                        }
                    }
                    if (Environment.GetEnvironmentVariable("LAMHO") == "1" && row.LamHoRuns.Any(x => x.HasTaro) && rnd.NextDouble() < 0.6)
                    {   // [TARO-LAMHO-NC] lượt chuoi_lamho: ưu tiên mã Taro làm hộ đang có hàng chờ (để có OK bộ → trả về NC sau đoạn / NG → trả lỗi)
                        foreach (var cc in codeOf["HTSP"].codes.OrderBy(_ => rnd.Next()))
                        {
                            var cp2 = cc.Split('|'); if (cp2[0] != "TARO") continue;
                            var n2 = cp2.Length > 2 ? cp2[2] : null; var k2 = CapKey(cp2[1], n2);
                            if (!row.G("HTSP").Steps.Any(x => x.LamHoNc != null && x.Code == k2)) continue;
                            var cpx = HandoverLedgerService.WtsCap(row, "TARO", k2);
                            if (cpx.Max != null && !cpx.Locked && cpx.Max > 0) { g = "HTSP"; pg = "TARO"; code = cp2[1]; tnc = n2; cap = cpx; break; }
                        }
                    }
                    if (row.G("GC").Steps.Any(x => HandoverLedgerService.IsVao(x.Code)) && rnd.NextDouble() < 0.05)
                    {   // [N3-FIRST] WTS ghi vào "@VAO" phải bị chặn (không phải NC thật)
                        var nWtsVao = db.WtsProductionLogs.List.Count;
                        var bv = await WtsSvcHelp.SaveAsync(db, 1, "GC", HandoverLedgerService.VaoCode, null, 1, 0, Uid("GC"));
                        Inc("vao.wts");
                        if (bv.Ok || db.WtsProductionLogs.List.Count != nWtsVao) fails.Add($"[N3-FIRST WTS ghi vào @VAO không bị chặn] PO{po} op{op}");
                    }
                    if (cap.Max == null || cap.Locked || cap.Max <= 0) { Inc("skip.wts"); continue; }
                    var q = rnd.Next(1, (int)cap.Max.Value + 1);
                    var ng = rnd.NextDouble() < (smart ? 0.4 : 0.2) ? rnd.Next(0, q + 1) : 0;
                    bool cuW = new Random(seed0 * 104729 + po * 977 + op).NextDouble() < ngwCu;   // [N21-NGW] dòng kiểu cũ (sinh vụ) hay luật mới
                    var extra = new List<InWts> { new InWts(-1, DateTime.Now, pg, g == "GC" ? code : null, g == "GC" ? null : code, q - ng, ng, null, ng > 0 && cuW ? -1 : null, StepNC: tnc) };   // [VULOI] dòng mới: vụ mới · [TARO-NC-MA] + NC Taro · [N21-NGW] luật mới: không vụ
                    var after = (await led.GetLedgerForDetailAsync(1, null, extra))!;
                    var bad = HandoverLedgerService.NewNegatives(row, after);
                    desc = $"wts {pg} {code}{(tnc == null ? "" : " NC " + tnc)} ok={q - ng} ng={ng} cap={cap.Max}";
                    if (bad.Any()) { if (Environment.GetEnvironmentVariable("DUMP") == "1") { Console.WriteLine("BEFORE " + desc); Dbg.Dump(row); foreach (var t in db.HandoverTransactions.List) Console.WriteLine($"   tx#{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} {t.Purpose} {t.FromCell}->{t.ToCell} q={t.QtyIssued} cl={t.QtyClosed} st={t.Status} void={t.IsVoided} fnc={t.FromNC} tnc={t.ToNC} src={t.SourceReceiveId} rec={string.Join(",", t.Receives.Select(r => $"#{r.ReceiveId}:{r.QtyOk}/{r.QtyNg}{(r.IsVoided?"x":"")}@{r.ToCell}"))}"); foreach (var w in db.WtsProductionLogs.List) Console.WriteLine($"   wts#{w.WtsLogId} {w.ProcessGroup} {w.NC}{w.WtsCode} {w.QtyOk}/{w.QtyNg} void={w.IsVoided}"); Console.WriteLine("AFTER"); Dbg.Dump(after); } Inc("rej.wts.k5"); fails.Add($"[WTS bị chặn oan dù trong trần] PO{po} op{op} {desc} → {string.Join("; ", bad)}"); continue; }
                    // [WTS-SVC] lưu bằng HÀM THẬT WtsSaveService.SaveGroupAsync (trần + K5 + ghi dòng + vụ lỗi + số chuẩn, 1 giao dịch);
                    //   bộ kiểm đã tự tính trần + K5 ở trên → service phải cho lưu, không thì "chặn oan"
                    var catW = rnd.Next(1, 6);
                    if (tnc != null && rnd.NextDouble() < 0.1)
                    {   // [TARO-NC-MA] mã dùng ở nhiều NC mà không chọn NC / chọn NC lạ → máy chủ PHẢI chặn, không ghi gì
                        var nW0 = db.WtsProductionLogs.List.Count;
                        var bx = await WtsSvcHelp.SaveAsync(db, 1, pg, null, code, q - ng, ng, Uid(g), catW, stepNc: rnd.NextDouble() < 0.5 ? null : "ZZ");
                        Inc("taro.nc.thieu");
                        if (bx.Ok || db.WtsProductionLogs.List.Count != nW0) fails.Add($"[TARO-NC-MA thiếu / sai NC không bị chặn] PO{po} op{op} {desc}");
                    }
                    WtsSaveService.SinhVuWts = cuW;
                    var nVu0 = db.NgCases.List.Count;
                    var sv = await WtsSvcHelp.SaveAsync(db, 1, pg, g == "GC" ? code : null, g == "GC" ? null : code, q - ng, ng, Uid(g), cuW || rnd.NextDouble() < 0.5 ? catW : null, stepNc: tnc);
                    WtsSaveService.SinhVuWts = false;
                    if (ng > 0) Inc(cuW ? "n21.wts.cu" : "n21.wts.moi");
                    if (!sv.Ok) { Inc("rej.wts.svc"); fails.Add($"[WtsSaveService chặn oan dù trong trần + qua K5] PO{po} op{op} {desc} → {sv.Err}"); continue; }
                    if (tnc != null) Inc("taro.nc.wts");
                    if (row.G("HTSP").Steps.Any(x => x.LamHoNc != null && x.Pg == pg && x.Code == CapKey(code, tnc))) Inc(ng > 0 ? "lamho.wts.ng" : "lamho.wts");   // [TARO-LAMHO-NC]   // [TARO-NC-MA] dòng WTS mã Taro dùng chung nhiều NC
                    if (tnc != null && db.WtsProductionLogs.List.First(w => w.WtsLogId == sv.LogId).StepNC != tnc) fails.Add($"[TARO-NC-MA StepNC ghi sai] PO{po} op{op} {desc}");
                    {
                        var wNew = db.WtsProductionLogs.List.First(w => w.WtsLogId == sv.LogId);
                        if (wNew.QtyOk != q - ng || wNew.QtyNg != ng || wNew.IsVoided) fails.Add($"[WtsSaveService ghi sai số] PO{po} op{op} {desc} → ok={wNew.QtyOk} ng={wNew.QtyNg}");
                        if (cuW && ng > 0 && (wNew.NgCaseId == null || db.NgCases.List.First(x => x.NgCaseId == wNew.NgCaseId).NgCategoryId != catW)) fails.Add($"[WtsSaveService không tạo vụ / sai loại lỗi] PO{po} op{op} {desc}");
                        if (!cuW && (wNew.NgCaseId != null || wNew.NgReason != null || db.NgCases.List.Count != nVu0)) fails.Add($"[N21-NGW WTS NG luật mới vẫn sinh vụ / ghi loại lỗi] PO{po} op{op} {desc}");
                        if (ng == 0 && wNew.NgCaseId != null) fails.Add($"[WtsSaveService gắn vụ cho dòng không NG] PO{po} op{op} {desc}");
                        var nStd = db.WtsProductionLogStds.List.Count(x => x.WtsLogId == wNew.WtsLogId);
                        if (nStd != (g == "GC" ? 5 : 1)) fails.Add($"[WtsSaveService số dòng chuẩn sai] PO{po} op{op} {desc} → {nStd}");
                    }
                    ok = true;
                    break;
                }
                case "lhsua":
                {   // [LAMHO-NHO-SUA][LAMHO-NHAN-NG 2026-11-08] vụ làm hộ (Taro làm hộ NG / NG lúc nhận phiếu theo NC) đang giữ ở ô Hàng lỗi một nhóm:
                    //   (a) giao sang nhóm khác Gia công ô Hàng sửa / Hàng lỗi đã xử lý / Hàng mới → phải chặn, không phiếu nào;
                    //   (b) form "Giao / xử lý hàng" nhờ nhóm khác sửa → phải chặn; (c) nhóm khác Gia công giữ vụ: Kết quả sửa → phải chặn;
                    //   (d) giao ô Hàng lỗi sang nhóm khác (được) rồi bên nhận đổi ô sang Hàng sửa → phải chặn; nhận ô Hàng lỗi → được.
                    //   Đáp án độc lập: vụ làm hộ = vụ có chặng phát sinh ở ô LAMHO (WTS Taro làm hộ NG) HOẶC vụ của lần nhận có NG trên phiếu theo NC (đọc DB).
                    bool LamHoVu(LedgerCase x) => LamHoVuDoc(db, x);
                    if (!row.ApplyWorkflow) { Inc("skip.lhsua.off"); continue; }   // [LAMHO-OFF 2026-11-09] OFF không chặn — đáp án lhsua chỉ cho Workflow ON (OFF: kịch bản taro T27)
                    var cands = groups.SelectMany(g => row.CasesHeldAt(g, HandoverCell.Loi).Where(x => x.Id > 0 && LamHoVu(x)).Select(x => (g, x))).ToList();
                    if (!cands.Any())
                    {   // chưa có vụ làm hộ ở ô Hàng lỗi nào: dựng bằng hàm thật — (1) nhận phiếu theo NC đang chờ có đếm NG 1 (sinh vụ NG lúc nhận),
                        //   (2) HTSP trả chiếc Taro làm hộ bị lỗi về Gia công ô Hàng lỗi (form, như T21) rồi Gia công nhận
                        // (0) phiếu trả chiếc làm hộ bị lỗi (ô Hàng lỗi, mang vụ) đang chờ Gia công nhận → nhận vào ô Hàng lỗi
                        var pLoi = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status != "COMPLETED"
                                        && t.Purpose == HandoverPurpose.HelpReturn && t.FromCell == HandoverCell.Loi).ToList();
                        if (pLoi.Any())
                        {
                            var t = pLoi[rnd.Next(pLoi.Count)];
                            var rem = t.QtyIssued - db.HandoverReceives.List.Where(x => x.HandoverTxId == t.HandoverTxId && !x.IsVoided).Sum(x => x.QtyOk + x.QtyNg) - (t.QtyClosed ?? 0);
                            if (rem >= 1)
                            {
                                desc = $"lhsua.dung Gia công nhận #{t.HandoverTxId} chiếc làm hộ bị lỗi {rem}";
                                var r = await svc.ReceiveAsync(t.HandoverTxId, 0, rem, null, Uid("GC"));
                                ok = r.Ok; Inc(ok ? "lhsua.dung.nhanloi" : "lhsua.dung.nhanloi.rej"); if (!ok) desc += " ERR " + r.Error;
                                break;
                            }
                        }
                        var pend = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status != "COMPLETED"
                                        && t.Purpose is HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn && t.FromCell != HandoverCell.Loi).ToList();
                        if (!pend.Any() && row.LamHoRuns.FirstOrDefault(x => x.HasTaro) is { } lr0)
                        {   // (3) chưa có phiếu theo NC chờ nhận: HTSP trả 1 chiếc làm hộ (hàng tốt) về NC sau đoạn → bước sau Gia công nhận có NG
                            var (mx, _) = HandoverLedgerService.IssueCapCase(row, "HTSP", HandoverPurpose.HelpReturn, null, null, null, lr0.NextNc);
                            if (mx >= 1)
                            {
                                var r = await svc.IssueSpecialAsync(1, "HTSP", "GC", 1, Uid("HTSP"), HandoverPurpose.HelpReturn, null, lr0.NextNc, "lhsua tra");
                                desc = $"lhsua.dung HTSP trả 1 về {lr0.NextNc}"; ok = r.Ok; Inc(ok ? "lhsua.dung.trave" : "lhsua.dung.trave.rej"); if (!ok) desc += " ERR " + r.Error;
                                break;
                            }
                        }
                        var lhNgH = row.LamHoNgHeld("HTSP");
                        if (pend.Any())
                        {
                            var t = pend[rnd.Next(pend.Count)];
                            var rem = t.QtyIssued - db.HandoverReceives.List.Where(x => x.HandoverTxId == t.HandoverTxId && !x.IsVoided).Sum(x => x.QtyOk + x.QtyNg) - (t.QtyClosed ?? 0);
                            if (rem < 1) { Inc("skip.lhsua"); continue; }
                            desc = $"lhsua.dung nhận #{t.HandoverTxId} {t.Purpose} NG 1";
                            var r = await svc.ReceiveAsync(t.HandoverTxId, rem - 1, 1, null, Uid(t.ToGroupCode), null, null, null, rnd.Next(1, 6));
                            ok = r.Ok; Inc(ok ? "lhsua.dung.nhan" : "lhsua.dung.nhan.rej"); if (!ok) desc += " ERR " + r.Error;
                            break;
                        }
                        if (lhNgH > 0)
                        {
                            var vl = row.Cases.Values.FirstOrDefault(x => x.Id > 0 && x.HeldAt("HTSP", HandoverCell.LamHo) > 0);
                            if (vl == null) { Inc("skip.lhsua"); continue; }
                            desc = $"lhsua.dung trả {vl.No} về Gia công ô Hàng lỗi";
                            var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = 1, Group = "HTSP", UserId = Uid("HTSP"), Kind = HandoverForm.Loi, Pos = "LAMHOLOI", CaseId = vl.Id, Action = HandoverForm.AGiao, Qty = 1 });
                            ok = f.Ok; Inc(ok ? "lhsua.dung.tra" : "lhsua.dung.tra.rej"); if (!ok) desc += " ERR " + f.Error;
                            break;
                        }
                        Inc("skip.lhsua"); continue;
                    }
                    var (hg, cs) = cands[rnd.Next(cands.Count)];
                    var others = groups.Where(g => g != "GC" && g != hg).ToArray();
                    var to = others[rnd.Next(others.Length)];
                    var n0 = db.HandoverTransactions.List.Count; var k0 = db.HandoverRepairResults.List.Count;
                    var how = Pick(rnd, ("giao", 4), ("form", 2), ("kq", hg == "GC" ? 0 : 2), ("nhan", 3));
                    desc = $"lhsua {how} {cs.No} giữ {hg} → {to}";
                    Inc("lhsua." + how);
                    if (how == "giao")
                    {
                        var tc = Pick(rnd, (HandoverCell.Sua, 3), (HandoverCell.Xl, 2), (HandoverCell.Moi, 1));
                        var r = await svc.IssueByCellAsync(1, hg, to, 1, Uid(hg), HandoverCell.Loi, false, tc, null, null, null, null, null, cs.Id);
                        desc += $" ô {tc}";
                        if (r.Ok || db.HandoverTransactions.List.Count != n0) fails.Add($"[LAMHO gửi vụ làm hộ vào ô {tc} nhóm khác Gia công không bị chặn] PO{po} op{op} {desc}");
                        else if (!(r.Error ?? "").Contains("làm hộ bị lỗi")) fails.Add($"[LAMHO chặn sai lời] PO{po} op{op} {desc}: {r.Error}");
                        ok = false; Inc("lhsua.chan");
                    }
                    else if (how == "form")
                    {
                        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = 1, Group = hg, UserId = Uid(hg), Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs.Id,
                                                                               Action = HandoverForm.AGiao, Purpose = HandoverForm.PNho, ToGroup = to, Qty = 1 });
                        if (f.Ok || db.HandoverTransactions.List.Count != n0) fails.Add($"[LAMHO form nhờ nhóm khác sửa vụ làm hộ không bị chặn] PO{po} op{op} {desc}");
                        ok = false; Inc("lhsua.chan");
                    }
                    else if (how == "kq")
                    {
                        var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = 1, Group = hg, UserId = Uid(hg), Kind = HandoverForm.Loi, Pos = "TONLOI", CaseId = cs.Id,
                                                                               Action = HandoverForm.ASua, Pass = 1, Notes = "sua" });
                        if (f.Ok || db.HandoverRepairResults.List.Count != k0) fails.Add($"[LAMHO {hg} ghi Kết quả sửa vụ làm hộ không bị chặn] PO{po} op{op} {desc}");
                        ok = false; Inc("lhsua.chan");
                    }
                    else
                    {   // giao ô Hàng lỗi (được) → bên nhận đổi ô sang Hàng sửa (chặn) → nhận ô Hàng lỗi (được)
                        var r = await svc.IssueByCellAsync(1, hg, to, 1, Uid(hg), HandoverCell.Loi, false, HandoverCell.Loi, null, null, null, null, null, cs.Id);
                        if (!r.Ok) { Inc("lhsua.nhan.skip"); desc += " giao ô Hàng lỗi bị từ chối: " + r.Error; ok = false; break; }
                        var tid = db.HandoverTransactions.List.Last().HandoverTxId;
                        var r1 = await svc.ReceiveAsync(tid, 1, 0, null, Uid(to), null, HandoverCell.Sua, "doi o lhsua");
                        if (r1.Ok) fails.Add($"[LAMHO nhận đổi ô vụ làm hộ sang Hàng sửa {to} không bị chặn] PO{po} op{op} {desc}");
                        else Inc("lhsua.nhan.chan");
                        if (rnd.NextDouble() < 0.6)
                        {
                            var r2 = await svc.ReceiveAsync(tid, 0, 1, null, Uid(to));
                            if (!r2.Ok) fails.Add($"[LAMHO nhận vụ làm hộ vào ô Hàng lỗi {to} bị chặn] PO{po} op{op} {desc}: {r2.Error}");
                        }
                        ok = true;
                    }
                    break;
                }
                case "wtsvoid":
                {
                    var ws = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided).ToList();   // [CHUOI] chỉ PO 1
                    if (!ws.Any()) { Inc("skip.wtsvoid"); continue; }
                    var w = ws[rnd.Next(ws.Count)];
                    var bad = await WtsVoidBad(led, w.WtsLogId);   // [K5-VONG-HO-WTS] + K5 theo thời gian hàng sửa trả về (như máy chủ)
                    desc = $"wtsvoid #{w.WtsLogId} {w.ProcessGroup} {w.NC ?? w.WtsCode}";
                    if (bad.Any())
                    {
                        Inc("rej.wtsvoid");
                        var wid = w.WtsLogId;
                        // [WTS-SVC] service cũng phải chặn (K5) — chặn + lời báo có gợi ý gỡ [GN-WHY]
                        var vb = await WtsSvcHelp.VoidAsync(db, wid, 1, w.WorkerId);
                        if (vb.Ok) fails.Add($"[WtsSaveService cho xoá dù K5 âm] PO{po} op{op} {desc} → {string.Join("; ", bad)}");
                        else if (!vb.Err!.StartsWith("Không xoá được")) fails.Add($"[WtsSaveService chặn xoá sai lời] PO{po} op{op} {desc} → {vb.Err}");
                        await WhyCheck(db, svc, led, HandoverWhy.OpWts(new List<long> { wid }), new HashSet<string> { "W:" + wid },
                            async () => await WtsVoid(db, led, wid), null, rnd, po, op, desc, null, loop: true);   // [K5-VONG-HO-WTS]
                        continue;
                    }
                    {   // [WTS-SVC] xoá bằng hàm thật
                        var vd = await WtsSvcHelp.VoidAsync(db, w.WtsLogId, 1, w.WorkerId);
                        if (!vd.Ok) { Inc("rej.wtsvoid.svc"); fails.Add($"[WtsSaveService chặn xoá oan] PO{po} op{op} {desc} → {vd.Err}"); continue; }
                        if (!w.IsVoided || w.VoidReason != "Xóa dòng") fails.Add($"[WtsSaveService xoá không ghi cờ] PO{po} op{op} {desc}");
                    }
                    ok = true;
                    break;
                }
                case "vrecv":
                {
                    var rs = db.HandoverReceives.List.Where(r => r.Transaction.KhPlanDetailId == 1 && !r.IsVoided && !r.Transaction.IsVoided).ToList();   // [CHUOI] chỉ PO 1
                    if (!rs.Any()) { Inc("skip.vrecv"); continue; }
                    var r0 = rs[rnd.Next(rs.Count)];
                    desc = $"vrecv #{r0.ReceiveId} (phiếu #{r0.HandoverTxId} {r0.Transaction.FromGroupCode}->{r0.Transaction.ToGroupCode} ok={r0.QtyOk} ng={r0.QtyNg})";
#if NEWAPI
                    // người không có quyền: phải bị chặn
                    var wrong = groups.Where(x => x != r0.Transaction.ToGroupCode).ToList();
                    var deny = await svc.VoidReceiveAsync(r0.ReceiveId, "huy thu", 99, wrong);
                    if (deny.Ok) fails.Add($"[Quyền] PO{po} op{op} người ngoài nhóm nhận huỷ được lần nhận #{r0.ReceiveId}");
                    var res = await svc.VoidReceiveAsync(r0.ReceiveId, "huy thu", Uid(r0.Transaction.ToGroupCode), new List<string> { r0.Transaction.ToGroupCode });
#else
                    var res = await svc.VoidReceiveAsync(r0.ReceiveId, "huy thu", 1);
#endif
                    ok = res.Ok; if (!ok) Inc("rej.vrecv");
#if NEWAPI
                    if (!ok && res.Error.StartsWith("Không lưu"))
                    {
                        var rid = r0.ReceiveId; var grp = r0.Transaction.ToGroupCode;
                        await WhyCheck(db, svc, led, HandoverWhy.OpVoidReceive(rid), RecvOpDocs((await led.GetInputForDetailAsync(1))!, rid),   // [H10] tập bỏ qua như máy chủ
                            async () => (await svc.VoidReceiveAsync(rid, "thu lai", Uid(grp), All)).Ok, null, rnd, po, op, desc, res.Error, loop: true);
                    }
#endif
                    break;
                }
                case "vissue":
                {
                    var ts = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided).ToList();   // [CHUOI] chỉ PO 1
                    if (!ts.Any()) { Inc("skip.vissue"); continue; }
                    var t = ts[rnd.Next(ts.Count)];
                    desc = $"vissue #{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} {t.Purpose} st={t.Status} auto={t.SourceReceiveId}";
#if NEWAPI
                    var wrong = groups.Where(x => x != t.FromGroupCode).ToList();
                    var deny = await svc.VoidIssueAsync(t.HandoverTxId, "huy thu", 99, wrong);
                    if (deny.Ok) fails.Add($"[Quyền] PO{po} op{op} người ngoài nhóm giao huỷ được phiếu #{t.HandoverTxId}");
                    // người lập phiếu (không cần quyền nhóm) huỷ được
                    var res = await svc.VoidIssueAsync(t.HandoverTxId, "huy thu", t.IssuedBy, new List<string>());
#else
                    var res = await svc.VoidIssueAsync(t.HandoverTxId, "huy thu", 1);
#endif
                    ok = res.Ok; if (!ok) Inc("rej.vissue");
                    if (ok && t.SourceReceiveId != null) Inc("ok.vissue.auto");
                    {   // [KHACH-GUI-LAI 2026-11-11] đáp án độc lập: phiếu Trả khách / Huỷ của vụ đã được bù — huỷ làm bù vượt (trả khách + huỷ còn lại) phải bị chặn, kể cả Workflow OFF
                        bool isOut = t.Purpose is HandoverPurpose.Scrap or HandoverPurpose.CustReturn;
                        var bc = t.NgCaseId ?? 0;
                        bool buMust = isOut && bc > 0 && BuOf(db, bc) > BuOutOf(db, bc) - (ok ? 0 : t.QtyIssued);   // (ok: bảng đã trừ phiếu này)
                        bool buMsg = !ok && res.Error.Contains("Huỷ phiếu khách gửi bù trước");
                        checks++;
                        if (isOut && bc > 0 && BuOf(db, bc) > 0) Inc("g14.vissue.out." + (ok ? "ok" : buMsg ? "chan" : "khac"));
                        if (ok && isOut && bc > 0 && BuOf(db, bc) > BuOutOf(db, bc)) fails.Add($"[KHACH-GUI-LAI huỷ phiếu trả khách / huỷ làm bù vượt lọt] PO{po} op{op} {desc}");
                        if (buMsg && !buMust) fails.Add($"[KHACH-GUI-LAI chặn oan huỷ phiếu trả khách / huỷ] PO{po} op{op} {desc}: {res.Error}");
                        if (!ok && buMust && !buMsg) fails.Add($"[KHACH-GUI-LAI huỷ phiếu trả khách / huỷ làm bù vượt không báo phiếu bù] PO{po} op{op} {desc}: {res.Error}");
                    }
#if NEWAPI
                    if (!ok && (res.Error.StartsWith("Không lưu") || res.Error.StartsWith("Phiếu đã có bên nhận")))
                    {
                        var tid = t.HandoverTxId; var issuer = t.IssuedBy;
                        Action<LedgerInput> opFn; var opDocs = new HashSet<string>(); Func<Task<bool>>? pre = null;
                        if (t.SourceReceiveId != null) { opFn = HandoverWhy.OpVoidReceive(t.SourceReceiveId.Value); opDocs.Add("R:" + t.SourceReceiveId.Value); }
                        else
                        {
                            opFn = HandoverWhy.OpVoidIssue(tid); opDocs.Add("T:" + tid);
                            var own = t.Receives.Where(x => !x.IsVoided).OrderByDescending(x => x.ReceivedAt).ThenByDescending(x => x.ReceiveId).Select(x => x.ReceiveId).ToList();
                            foreach (var rr in own)
                            {
                                opDocs.Add("R:" + rr);
                                foreach (var b in db.HandoverTransactions.List.Where(b => !b.IsVoided && b.SourceReceiveId == rr))
                                { opDocs.Add("T:" + b.HandoverTxId); foreach (var br in b.Receives.Where(x => !x.IsVoided)) opDocs.Add("R:" + br.ReceiveId); }
                            }
                            if (own.Any()) pre = async () =>
                            {
                                foreach (var rr in own)
                                {
                                    // [N22-FUZZ 2026-11-25] lần nhận đã sửa (nhóm dòng [N22#gốc]): huỷ 1 dòng đã huỷ cả nhóm → dòng sau đã huỷ, bỏ qua (kiem trạm 25/11 23:16 loi_phoi seed 22171 PO44,
                                    //   vu_suawts seed 22172 PO15: "Bản ghi nhận không tồn tại hoặc đã bị huỷ" — giới hạn bộ kiểm, máy chủ đúng)
                                    if (db.HandoverReceives.List.FirstOrDefault(x => x.ReceiveId == rr) is { IsVoided: true }) continue;
                                    foreach (var b in db.HandoverTransactions.List.Where(b => !b.IsVoided && b.SourceReceiveId == rr).ToList())
                                        foreach (var br in b.Receives.Where(x => !x.IsVoided).OrderByDescending(x => x.ReceivedAt).Select(x => x.ReceiveId).ToList())
                                        { var vr = await VoidRecvDeep(db, svc, led, br, 0); if (!vr.Ok) { lastErr = "auto-recv #" + br + ": " + vr.Error; if (Environment.GetEnvironmentVariable("WHYDBG") == "1") { foreach (var tt in db.HandoverTransactions.List) Console.WriteLine($"   tx#{tt.HandoverTxId} {tt.FromGroupCode}->{tt.ToGroupCode} {tt.Purpose} {tt.FromCell}->{tt.ToCell} q={tt.QtyIssued} void={tt.IsVoided} src={tt.SourceReceiveId} rec={string.Join(",", tt.Receives.Select(r => $"#{r.ReceiveId}:{r.QtyOk}/{r.QtyNg}{(r.IsVoided?"x":"")}@{r.ToCell}"))}"); Console.WriteLine("   phoi=" + db.KhoVatLieus.List.First().SoLuongThucNhan); } return false; } }
                                    var rv = await VoidRecvDeep(db, svc, led, rr, 0);   // [FUZZ-PRE-DEEP] bị chặn thì làm theo gợi ý gỡ của phần mềm (đệ quy) rồi thử lại
                                    if (!rv.Ok) { lastErr = rv.Error; return false; }
                                }
                                return true;
                            };
                        }
                        await WhyCheck(db, svc, led, opFn, opDocs,
                            async () => (await svc.VoidIssueAsync(tid, "thu lai", issuer, new List<string>())).Ok, pre, rnd, po, op, desc, res.Error, loop: true);
                    }
#endif
                    break;
                }
                case "wtsedit":   // [VULOI] sửa dòng WTS (void + dòng mới; 70% tổng OK + NG giữ nguyên, 30% đổi tổng ±1 [WTS-SUA-PHAN]): dòng mới giữ vụ cũ; NG giảm mà vụ đã đi tiếp → K5 chặn
                {
                    var ws = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided && w.QtyDone > 0).ToList();   // [CHUOI] chỉ PO 1
                    if (!ws.Any()) { Inc("skip.wtsedit"); continue; }
                    var w = ws[rnd.Next(ws.Count)];
                    var tot = w.QtyDone;
                    if (rnd.NextDouble() < 0.3) tot = Math.Max(1, tot + rnd.Next(-1, 2));   // [WTS-SUA-PHAN 2026-11-05] 30%: sửa đổi cả tổng (tăng / giảm 1) — rà độc lập lần 2
                    var ng2 = (decimal)rnd.Next(0, (int)tot + 1);
                    var keep = ng2 > 0 ? w.NgCaseId : null;
                    bool cuE = new Random(seed0 * 104729 + po * 977 + op).NextDouble() < ngwCu;   // [N21-NGW] dòng sửa không vụ: kiểu cũ (thêm NG → vụ mới) hay luật mới (không vụ)
                    var extra = new List<InWts> { new InWts(-1, DateTime.Now, w.ProcessGroup, w.NC, w.WtsCode, tot - ng2, ng2, null, ng2 > 0 ? (keep ?? (cuE ? -1 : null)) : null, StepNC: w.StepNC,
                                                                    NgwAt: (await led.GetInputForDetailAsync(1))!.Wts.FirstOrDefault(x => x.Id == w.WtsLogId)?.Saved) };   // [TARO-NC-MA] giữ NC Taro · [N21-NGW rà độc lập C1] như máy chủ: giờ lưu gốc
                    var after = (await led.GetLedgerForDetailAsync(1, new List<long> { w.WtsLogId }, extra))!;
                    var bad = HandoverLedgerService.NewNegatives(row, after);
                    desc = $"wtsedit #{w.WtsLogId} {w.ProcessGroup} {w.NC ?? w.WtsCode} NG {w.QtyNg}->{ng2} vu={w.NgCaseId}";
                    if (bad.Any()) { Inc("rej.wtsedit"); if (w.NgCaseId != null && bad.Any(b => b.Contains("VL"))) Inc("vu.k5.wtsedit"); continue; }
                    {   // [WTS-SVC] trần L3 khi sửa như trang: sổ bỏ dòng đang sửa, OK + NG mới ≤ Chưa làm (dòng mồ côi do lần nhận đã huỷ → "chưa nhận hàng")
                        var basis = (await led.GetLedgerForDetailAsync(1, new List<long> { w.WtsLogId }))!;
                        var capE = HandoverLedgerService.WtsCap(basis, w.ProcessGroup, HandoverLedgerService.WtsKey(basis, w.ProcessGroup, w.NC ?? w.WtsCode, w.StepNC) ?? (w.NC ?? w.WtsCode));   // [TARO-NC-MA] khoá (mã, NC)
                        if (capE.Max != null && (capE.Locked || tot > capE.Max.Value))
                        {
                            WtsSaveService.SinhVuWts = cuE;
                            var seB = await WtsSvcHelp.SaveAsync(db, 1, w.ProcessGroup, w.NC, w.WtsCode, tot - ng2, ng2, w.WorkerId, w.NgCaseId != null ? db.NgCases.List.First(x => x.NgCaseId == w.NgCaseId).NgCategoryId : 1, keep, w.WtsLogId, stepNc: w.StepNC);
                            WtsSaveService.SinhVuWts = false;
                            if (seB.Ok) fails.Add($"[WtsSaveService cho sửa vượt trần L3] PO{po} op{op} {desc} cap={capE.Max} locked={capE.Locked}");
                            else if (!seB.Err!.StartsWith("PO ")) fails.Add($"[WtsSaveService chặn sửa sai lời] PO{po} op{op} {desc} → {seB.Err}");
                            Inc("rej.wtsedit.cap"); continue;
                        }
                    }
                    {   // [K5-VONG-HO-WTS-SUA 2026-11-05] (sau trần L3 — cùng thứ tự máy chủ, rà độc lập lần 2 Thấp 3) sửa dòng = huỷ chứng từ nguồn: máy chủ xét thêm K5 theo thời gian hàng sửa trả về
                        //   (dòng thay cùng NC / mã / người → mang giờ lưu gốc của dòng cũ). Có vòng tròn mới → máy chủ PHẢI chặn, dòng cũ giữ nguyên.
                        // [WTS-SUA-PHAN] đáp án độc lập: giờ + các bản của mọi dòng sửa dựng lại từ editPrev (bộ kiểm tự ghi), không dùng EditOrigins của sổ
                        var bi = Retime((await led.GetInputForDetailAsync(1))!, db, editPrev);
                        var ai = Retime((await led.GetInputForDetailAsync(1))!, db, editPrev);
                        var oldW = bi.Wts.First(x => x.Id == w.WtsLogId);
                        ai.Wts = ai.Wts.Where(x => x.Id != w.WtsLogId).ToList();
                        var oldVers = TrackedVers(db, editPrev, w.WtsLogId);
                        ai.Wts.AddRange(extra.Select(x => x with { Saved = oldW.Saved,
                            Vers = oldVers.Append(new WtsVer(DateTime.MaxValue, x.Ok, x.Ng)).ToList() }));   // bản mới = mới nhất
                        var loopBad = bi.ApplyWorkflow ? HandoverLedgerService.NewLoopKeys(bi, HandoverLedgerService.Compute(bi), ai) : new();
                        if (loopBad.Any())
                        {
                            var catL = db.NgCases.List.FirstOrDefault(x => x.NgCaseId == keep)?.NgCategoryId ?? 1;
                            WtsSaveService.SinhVuWts = cuE;
                            var seL = await WtsSvcHelp.SaveAsync(db, 1, w.ProcessGroup, w.NC, w.WtsCode, tot - ng2, ng2, w.WorkerId, catL, keep, w.WtsLogId, stepNc: w.StepNC);
                            WtsSaveService.SinhVuWts = false;
                            if (seL.Ok) fails.Add($"[WtsSaveService cho sửa lọt vòng tròn theo thời gian] PO{po} op{op} {desc}");
                            else if (!(seL.Err ?? "").Contains("theo thứ tự thời gian")) fails.Add($"[WtsSaveService chặn sửa (vòng) sai lời] PO{po} op{op} {desc} → {seL.Err}");
                            if (db.WtsProductionLogs.List.First(x => x.WtsLogId == w.WtsLogId).IsVoided) fails.Add($"[Sửa bị chặn mà dòng cũ đã huỷ] PO{po} op{op} {desc}");
                            Inc("rej.wtsedit.loop"); continue;
                        }
                    }
                    // 30%: đổi loại lỗi của vụ cũ — [N22-SUA 2026-11-25] đáp án đổi: được khi vụ chưa giao HOẶC đã giao mà bên nhận chưa nhận
                    //   (chặn: phiếu mang vụ đã có lần nhận, vụ Huỷ / Trả khách, vụ có Kết quả sửa). Trước: vụ có bất kỳ phiếu nào là chặn.
                    if (keep != null && rnd.NextDouble() < 0.3)
                    {
                        var moved = N22Moved(db, keep.Value);
                        var cs0 = db.NgCases.List.First(x => x.NgCaseId == keep);
                        var newCat = cs0.NgCategoryId % 5 + 1;
                        var err = await NgCaseService.ChangeCaseCategoryAsync(db, keep.Value, newCat);
                        if (moved && err == null) fails.Add($"[Đổi loại lỗi vụ đã đi phiếu] PO{po} op{op} {desc}");
                        if (!moved && (err != null || cs0.NgCategoryId != newCat)) fails.Add($"[Không đổi được loại lỗi vụ chưa đi] PO{po} op{op} {desc}: {err}");
                        if (err == null) Inc("vu.doiloai");
                    }
                    {   // [WTS-SVC] sửa dòng bằng hàm thật: huỷ dòng cũ (Sửa lại) + ghi dòng mới giữ vụ, cùng giao dịch
                        var catE = db.NgCases.List.FirstOrDefault(x => x.NgCaseId == keep)?.NgCategoryId ?? rnd.Next(1, 6);
                        var oldId = w.WtsLogId;
                        // [WTS-SUA-NHANH 2026-11-20] Gói 25b: QUICK (mặc định 0.3) phần lần sửa đi đường "Sửa nhanh" của Admin (EditRowCuAsync — máy chủ dựng nhóm từ dòng cũ).
                        //   Rút số bằng Random RIÊNG (seed + PO + op) → dãy thao tác các seed cũ không đổi. Cùng mọi đáp án dưới (số, vụ, chuỗi sửa sổ);
                        //   thêm: dòng mới giữ người làm / nhóm / mã / NC Taro, dòng cũ VoidedBy = Admin. QUICK=0 tắt.
                        double qp = double.TryParse(Environment.GetEnvironmentVariable("QUICK"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qv) ? qv : 0.3;
                        bool quick = new Random(seed0 * 7919 + po * 131 + op).NextDouble() < qp;
                        (bool Ok, string? Err, long? LogId) se;
                        WtsSaveService.SinhVuWts = cuE;   // [N21-NGW] (trả lại false ngay sau lần lưu)
                        if (quick)
                        {
                            long maxId = db.WtsProductionLogs.List.Max(x => x.WtsLogId);
                            var qr = await new WtsSaveService(db, new HandoverLedgerService(db)).EditRowCuAsync(new WtsSaveService.WtsQuickEdit
                            {
                                WtsLogId = oldId, UserId = 1, StartTime = w.StartTime, EndTime = w.EndTime, QtyOk = tot - ng2, QtyNg = ng2, NgCategoryId = catE,
                                ActualTimePerPc = w.ActualTimePerPc ?? 1, SetupTime_Actual = w.SetupTime_Actual ?? 1, MachiningTime_Actual = w.MachiningTime_Actual ?? 1,
                                InspectionTime_Actual = w.InspectionTime_Actual ?? 1, PreparationTime_Actual = w.PreparationTime_Actual, TrialRunTime_Actual = w.TrialRunTime_Actual,
                                Reason = "fuzz sửa nhanh",
                            });
                            db.Fixup();
                            var nq = db.WtsProductionLogs.List.Where(x => x.WtsLogId > maxId && !x.IsVoided).OrderByDescending(x => x.WtsLogId).FirstOrDefault();
                            se = (qr.Ok, qr.ErrorMsg, nq?.WtsLogId);
                            if (qr.Ok && nq == null) { fails.Add($"[Sửa nhanh báo xong mà không có dòng mới] PO{po} op{op} {desc}"); continue; }
                            if (qr.Ok && (nq!.WorkerId != w.WorkerId || nq.ProcessGroup != w.ProcessGroup || nq.NC != w.NC || nq.WtsCode != w.WtsCode || nq.StepNC != w.StepNC || nq.HtspSubGroup != w.HtspSubGroup || nq.CaId != w.CaId))
                                fails.Add($"[Sửa nhanh đổi người / nhóm / mã / ca] PO{po} op{op} {desc} → {nq.WorkerId} {nq.ProcessGroup} {nq.NC} {nq.WtsCode} {nq.StepNC} ca {nq.CaId}");
                            if (qr.Ok) Inc("wtsedit.quick");
                        }
                        else se = await WtsSvcHelp.SaveAsync(db, 1, w.ProcessGroup, w.NC, w.WtsCode, tot - ng2, ng2, w.WorkerId, catE, keep, oldId, stepNc: w.StepNC);
                        WtsSaveService.SinhVuWts = false;
                        if (!se.Ok) { Inc("rej.wtsedit.svc"); fails.Add($"[WtsSaveService chặn sửa oan dù qua K5{(quick ? " — sửa nhanh" : "")}] PO{po} op{op} {desc} → {se.Err}"); continue; }
                        var wOld = db.WtsProductionLogs.List.First(x => x.WtsLogId == oldId);
                        var wNew = db.WtsProductionLogs.List.First(x => x.WtsLogId == se.LogId);
                        bool cuQ = quick;   // [QUICK-CU-MINH 2026-11-20] ĐÁP ÁN ĐỔI Gói 28 (câu B2): Sửa nhanh LUÔN đi đường quyền cao hơn kể cả dòng của chính user 1 hôm nay → VoidReason ghi lý do (trước: dòng của mình hôm nay "Sửa lại"). Lộ ở kiem trạm 21/11 00:24 seed 14784 PO44 op32
                        if (!wOld.IsVoided || wOld.VoidReason != (cuQ ? "Sửa lại (quyền cao hơn): fuzz sửa nhanh" : "Sửa lại") || (quick && wOld.VoidedBy != 1)) fails.Add($"[WtsSaveService sửa không huỷ dòng cũ / sai lý do] PO{po} op{op} {desc} → '{wOld.VoidReason}' by {wOld.VoidedBy}");
                        if (wNew.QtyOk != tot - ng2 || wNew.QtyNg != ng2) fails.Add($"[WtsSaveService sửa ghi sai số] PO{po} op{op} {desc}");
                        if (ng2 > 0 && keep != null && wNew.NgCaseId != keep) fails.Add($"[WtsSaveService sửa không giữ vụ] PO{po} op{op} {desc} → {wNew.NgCaseId}");
                        if (cuE && ng2 > 0 && keep == null && wNew.NgCaseId == null) fails.Add($"[WtsSaveService sửa thêm NG không tạo vụ] PO{po} op{op} {desc}");
                        if (!cuE && ng2 > 0 && keep == null && (wNew.NgCaseId != null || wNew.NgReason != null)) fails.Add($"[N21-NGW sửa dòng không vụ (luật mới) vẫn sinh vụ / loại lỗi] PO{po} op{op} {desc}");
                        if (ng2 == 0 && wNew.NgCaseId != null) fails.Add($"[WtsSaveService sửa hết NG vẫn gắn vụ] PO{po} op{op} {desc}");
                        // [WTS-SUA-PHAN] sổ ghép dòng sửa (EditOrigins) phải khớp đúng chuỗi bộ kiểm tự ghi: giờ gốc + từng bản (giờ, OK, NG)
                        editPrev[se.LogId!.Value] = oldId;
                        var chk = (await led.GetInputForDetailAsync(1))!.Wts.First(x => x.Id == se.LogId);
                        var tv = TrackedVers(db, editPrev, se.LogId.Value);
                        if (chk.Vers == null || chk.Saved != tv[0].At || chk.Vers.Count != tv.Count || !chk.Vers.SequenceEqual(tv))
                            fails.Add($"[Sổ ghép dòng sửa sai chuỗi] PO{po} op{op} {desc} sổ={string.Join(",", chk.Vers ?? new List<WtsVer>())} kiểm={string.Join(",", tv)}");
                    }
                    ok = true;
                    break;
                }
                case "ngrep":   // [GN-NG-AFTER] báo hàng lỗi phát hiện sau khi nhận (hàm thật ReportNgAfterReceiveAsync)
                {
                    var g = groups[rnd.Next(groups.Length)];
                    var G = row.G(g);
                    var srcs = g == "KHO" ? new[] { HandoverNgSource.Phoi } : new[] { HandoverNgSource.Chua, HandoverNgSource.Da };
                    var src = srcs[rnd.Next(srcs.Length)];
                    string? nc = null;
                    // [N21-NGW 2026-11-25] có NG ở WTS chưa báo lỗi → 50% báo lỗi từ đó (nguồn NGW; Gia công theo NC, HTSP làm hộ theo đoạn)
                    var ngwKeys = row.NgPend.Where(x => x.Key.StartsWith(g + "|") && x.Value > 0).Select(x => x.Key[(g.Length + 1)..])
                        .Concat(g == "HTSP" ? row.LamHoNgPend.Where(x => x.Value > 0).Select(x => x.Key) : Enumerable.Empty<string>()).ToList();
                    if (g != "KHO" && ngwKeys.Count > 0 && new Random(seed0 * 7907 + po * 31 + op).NextDouble() < 0.5)
                    {
                        src = HandoverNgSource.NgW; var k0 = ngwKeys[rnd.Next(ngwKeys.Count)]; nc = k0 == "" ? null : k0;
                        Inc("n21.ngrep");
                    }
                    if (g == "GC" && src == HandoverNgSource.Chua)
                    {
                        var cand = G.Steps.Where(x => !x.IsExcluded && (x.Waiting ?? 0) > 0).ToList();
                        if (!cand.Any()) { Inc("skip.ngrep"); continue; }
                        nc = cand[rnd.Next(cand.Count)].Code;
                    }
                    var cap = HandoverLedgerService.NgReportCap(row, g, src, nc).Max;
                    if (cap <= 0) { Inc("skip.ngrep"); continue; }
                    var over = rnd.NextDouble() < 0.1;
                    var q = over ? cap + 1 : rnd.Next(1, (int)Math.Max(1, cap) + 1);
                    if (q > cap && !over) q = cap;
                    var origin = rnd.NextDouble() < 0.5 ? HandoverNgSource.DauVao : HandoverNgSource.DauRa;
                    var cause = origin == HandoverNgSource.DauVao ? (g == "KHO" ? "KHACH" : groups[Math.Max(0, Array.IndexOf(groups, g) - 1)]) : null;
                    desc = $"ngrep {g} {src} {nc} q={q} cap={cap} {origin}";
                    var deny = await svc.ReportNgAfterReceiveAsync(1, g, src, nc, Math.Min(q, cap), origin, cause, "loi test", null, 99, groups.Where(x => x != g).ToList(), 1);
                    if (deny.Ok) fails.Add($"[Quyền báo lỗi] PO{po} op{op} người ngoài nhóm báo lỗi được cho {g}");
                    // [VULOI] loại lỗi bắt buộc chọn từ danh mục đang dùng: thử bỏ trống / loại đã ngưng → phải bị chặn
                    if (rnd.NextDouble() < 0.05)
                    {
                        var noCat = await svc.ReportNgAfterReceiveAsync(1, g, src, nc, Math.Min(q, cap), origin, cause, "loi test", null, Uid(g), new List<string> { g }, rnd.NextDouble() < 0.5 ? null : 6);
                        if (noCat.Ok) fails.Add($"[Báo lỗi không có loại lỗi] PO{po} op{op} {desc}");
                    }
                    var bcat = rnd.Next(1, 6);
                    var res = await svc.ReportNgAfterReceiveAsync(1, g, src, nc, q, origin, cause, "loi test", null, Uid(g), new List<string> { g }, bcat);
                    ok = res.Ok; if (!ok) Inc("rej.ngrep");
                    if (ok)
                    {
                        var bb = db.HandoverNgReports.List.Last(); var vc = db.NgCases.List.FirstOrDefault(x => x.NgCaseId == bb.NgCaseId);
                        if (vc == null || vc.NgCategoryId != bcat || vc.OriginKind != (src == HandoverNgSource.NgW ? NgOrigin.WtsBao : NgOrigin.BaoLoi) || vc.DetectGroupCode != g || bb.NgReason != VuHelp.Label(db, bcat)
                            || bb.SourceCell != src || (src == HandoverNgSource.NgW && !string.Equals(bb.NC ?? "", nc ?? "", StringComparison.OrdinalIgnoreCase)))   // [N21-NGW]
                            fails.Add($"[Vụ báo lỗi sai nhãn] PO{po} op{op} {desc}");
                    }
                    if (over && ok) fails.Add($"[Báo lỗi vượt trần] PO{po} op{op} {desc}");
                    // [GC-LOI-TRUOC-NCDAU 2026-11-10] đáp án độc lập (FormHelp.GcPrevNcs): Workflow ON, Gia công báo lỗi ĐẦU VÀO từ hàng đã gia công (NC khác NC đầu / sau máy loại trừ,
                    //   hoặc "đã làm") → phải chặn đúng lời; lộ ở fuzz sandbox 10/11 seed 1304 PO11 / 1305 PO6 (trước: thiếu đáp án)
                    bool gcPrevBad = row.ApplyWorkflow && g == "GC" && origin == HandoverNgSource.DauVao && G.Steps.Any(x => !x.IsExcluded)
                                     && (src is HandoverNgSource.Da or HandoverNgSource.NgW || nc == null || !FormHelp.GcPrevNcs(db, 1).Contains(nc))   // [N21-NGW] NG ở WTS = đã gia công
                                     && (src == HandoverNgSource.NgW || cause != "KHACH");   // [N19-KHACH-SAUGC 2026-11-26] phôi khách lỗi lộ ra sau gia công: báo được (mockup TH1b bước 1)
                    if (gcPrevBad) { Inc(ok ? "g13.ngrep.LOT" : "g13.ngrep.chan"); if (ok) fails.Add($"[GC-LOI-TRUOC-NCDAU báo lỗi đầu vào ở hàng đã gia công lọt] PO{po} op{op} {desc}"); }
                    if (!over && !ok && !res.Error.StartsWith("Không lưu") && !(gcPrevBad && (res.Error == HandoverForm.GcPrevMsg || res.Error == HandoverForm.GcPrevKhachMsg))) fails.Add($"[Báo lỗi trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                    break;
                }
                case "kqsua":   // [GC-SUA-TAI-CHO] ghi Kết quả sửa (hàm thật CreateRepairResultAsync)
                {
                    var cands = new List<(string g, string cell, long id)>();
                    foreach (var g0 in groups) foreach (var c0 in new[] { HandoverCell.Sua, HandoverCell.Loi })
                        foreach (var cs0 in row.CasesHeldAt(g0, c0)) cands.Add((g0, c0, cs0.Id));
                    if (!cands.Any()) { Inc("skip.kqsua"); continue; }
                    var (g, cell, cid) = cands[rnd.Next(cands.Count)];
                    long? caseId = cid == 0 ? null : cid;
                    var cap = HandoverLedgerService.RepairCap(row, g, cell, caseId).Max;
                    if (cap <= 0) { Inc("skip.kqsua"); continue; }
                    var over = rnd.NextDouble() < 0.1;
                    var tot = over ? cap + 1 : rnd.Next(1, (int)Math.Max(1, cap) + 1);
                    if (!over && tot > cap) tot = cap;
                    var fail = cell == HandoverCell.Sua ? rnd.Next(0, (int)tot + 1) : 0;
                    var pass = tot - fail;
                    string? toNc = null; string? ncWhy = null; string? badLater = null; string? earlyOn = null;
                    // [SUA-XL-GIU][SUA-OK-NC 2026-11-10] đích hàng sửa đạt: đáp án độc lập FormHelp.ExpectRepairTarget (đọc DB) = HandoverForm.RepairTarget (sổ)
                    var lhq0 = caseId is long lq0 && row.Cases.TryGetValue(lq0, out var lq0C) && (lq0C.IsLamHo || !string.IsNullOrEmpty(lq0C.HelpFromNc));
                    var tgt0 = pass > 0 ? FormHelp.ExpectRepairTarget(db, 1, cid, g, lhq0) : null;
                    if (pass > 0)
                    {
                        checks++;
                        var tSo = HandoverForm.RepairTarget(row, cid, g);
                        if (tSo != tgt0) fails.Add($"[SUA-XL-GIU đích sửa đạt ≠ đáp án] PO{po} op{op} vụ {cid} nhóm {g}: sổ {tSo} ≠ đáp án {tgt0}");
                        if (tgt0 is "@XONG" or "@OK" or "@TOT") Inc("g15.dich." + tgt0);   // [PH1112D-TU-SUA-MOI] + @TOT
                    }
                    if (g != "GC" && pass > 0 && tgt0 is "@XONG" or "@TOT") toNc = tgt0;   // nhóm khác: máy chủ tự gắn dấu (không chọn NC) · [PH1112D-TU-SUA-MOI] + @TOT
                    if (g == "GC" && pass > 0)
                    {
                        // [GN-FORM1][K2] NC làm tiếp: mặc định = NC của vụ (đáp án độc lập FormHelp), 25% làm lại NC trước + lý do, 10% thử NC sau (phải bị chặn).
                        //   Trước: chọn NC bất kỳ 70% (luật cũ cho mọi NC).
                        var (ncs0, vao0) = FormHelp.Chain(db, 1);
                        var def0 = FormHelp.ExpectNextNc(db, 1, cid, g);
                        if (HandoverForm.CaseNextNc(row, cid, g) != def0) fails.Add($"[NC làm tiếp mặc định ≠ đáp án] PO{po} op{op} vụ {cid}: {HandoverForm.CaseNextNc(row, cid, g)} ≠ {def0}");
                        var di0 = FormHelp.Idx(ncs0, vao0, def0);
                        var earlier = ncs0.Where((c, i) => i < di0).Select(c => (string?)c).ToList();
                        if (vao0 && di0 >= 0 && def0 != null) earlier.Add(null);
                        var later = ncs0.Where((c, i) => i > di0).ToList();
                        toNc = tgt0 is "@XONG" or "@OK" or "@TOT" ? tgt0 : def0;   // [SUA-XL-GIU][SUA-OK-NC] dấu thay NC mặc định · [PH1112D-TU-SUA-MOI] + @TOT
                        if (earlier.Any() && rnd.NextDouble() < 0.25)
                        {   // [SUA-KHONG-LUI 2026-11-10] Workflow ON: làm lại NC trước bị chặn (vụ có mã); OFF / hàng cũ chưa mã: như cũ (lùi + lý do)
                            var e0 = earlier[rnd.Next(earlier.Count)];
                            if (row.ApplyWorkflow && cid != 0) earlyOn = e0;
                            else { toNc = e0; ncWhy = "lam lai NC truoc"; }
                        }
                        if (later.Any() && rnd.NextDouble() < 0.1) badLater = later[rnd.Next(later.Count)];
                    }
                    desc = $"kqsua {g} {cell} vu={cid} dat={pass} khong={fail} cap={cap} nc={toNc}";
                    // [TARO-LAMHO-NC] đáp án: vụ hàng Taro làm hộ bị lỗi chỉ sửa ở Gia công (HandoverService.KetQuaSua) — nhóm khác đang giữ vụ đó ở ô Hàng sửa / Hàng lỗi
                    //   (Gia công gửi nhờ sửa) thì ghi Kết quả sửa phải bị chặn, chỉ trả lại nơi gửi. Kiem trạm 08/11 seed 23980 PO19: đáp án cũ coi là "trong trần bị từ chối"
                    //   (có từ Gói 6, 2cdcd14 y hệt). Đường gửi nhờ sửa vụ làm hộ sang nhóm khác: sổ dòng LAMHO-NHO-SUA (Thấp).
                    if (row.ApplyWorkflow && g != "GC" && caseId is long lhq && row.Cases.TryGetValue(lhq, out var lhqC) && lhqC.IsLamHo)   // [LAMHO-OFF] chỉ ON
                    {
                        var lhr = await svc.CreateRepairResultAsync(1, g, cell, caseId, pass, fail, null, null, Uid(g));
                        checks++;
                        if (lhr.Ok || !(lhr.Error ?? "").Contains("làm hộ bị lỗi")) fails.Add($"[Kết quả sửa vụ làm hộ ngoài Gia công không bị chặn đúng] PO{po} op{op} {desc}: {lhr.Error}");
                        Inc("lamho.kqsua.chan"); continue;
                    }
                    if (badLater != null)
                    {
                        var bl = await svc.CreateRepairResultAsync(1, g, cell, caseId, Math.Max(1, Math.Min(pass, cap)), 0, badLater, null, Uid(g), "thu NC sau");
                        if (bl.Ok) fails.Add($"[K2 NC sau lọt] PO{po} op{op} {desc} → {badLater}");
                    }
                    if (earlyOn != null)
                    {   // [SUA-KHONG-LUI] phải bị chặn, không ghi gì
                        var eo = await svc.CreateRepairResultAsync(1, g, cell, caseId, Math.Max(1, Math.Min(pass, cap)), 0, earlyOn, null, Uid(g), "thu lam lai NC truoc");
                        checks++;
                        if (eo.Ok || !(eo.Error ?? "").Contains("Không làm lại NC")) fails.Add($"[SUA-KHONG-LUI làm lại NC trước lọt khi Workflow ON] PO{po} op{op} {desc} → {earlyOn}: {eo.Error}");
                        else Inc("g15.khonglui.chan");
                    }
                    var deny = await svc.CreateRepairResultAsync(1, g, cell, caseId, Math.Min(pass, cap), 0, toNc, null, 99);
                    if (deny.Ok) fails.Add($"[Quyền Kết quả sửa] PO{po} op{op} người ngoài nhóm ghi được cho {g}");
                    // Chỉ Gia công lưu NC làm tiếp (nhóm khác máy chủ bỏ ToNC → lệnh thử sẽ GHI THẬT, ăn mất trần của lệnh chính — kiem máy Hùng 04/11 22:08 seed 31975 / 31976)
                    if (g == "GC" && rnd.NextDouble() < 0.05)
                    {
                        var badNc = await svc.CreateRepairResultAsync(1, g, cell, caseId, Math.Max(1, Math.Min(pass, cap)), 0, rnd.NextDouble() < 0.5 ? HandoverLedgerService.VaoCode : "NCX", null, Uid(g));
                        if (badNc.Ok) fails.Add($"[Kết quả sửa NC lạ] PO{po} op{op} {desc}");
                    }
                    if (cell == HandoverCell.Loi && rnd.NextDouble() < 0.05)
                    {
                        var fl = await svc.CreateRepairResultAsync(1, g, cell, caseId, 0, 1, null, null, Uid(g));
                        if (fl.Ok) fails.Add($"[Kết quả sửa không đạt từ ô Hàng lỗi] PO{po} op{op} {desc}");
                    }
                    // [N17-KCS-BO 2026-11-23] 30% ghi Kết quả sửa KIỂU CŨ (dữ liệu trước 23/11: đạt chờ KCS) để thao tác KCS xác nhận / huỷ xác nhận vẫn được thử;
                    //   70% kiểu mới (đạt tự xác nhận, không qua KCS)
                    var cuK = rnd.NextDouble() < 0.3;
                    // [DONG17-GHI-DU] ghi giờ sửa (xác suất DONG17) + đáp án độc lập "ghi đủ giờ sửa mới giao" — chỉ khi không vượt trần (trần chặn trước)
                    var rq17 = new FormGiaoRequest { KhPlanDetailId = 1, Group = g, Action = HandoverForm.ASua, Pass = pass, Fail = fail, CaseId = caseId };
                    await Dong17Prep(db, rq17, false, po, op);
                    var d17k = over ? null : FormHelp.Dong17Blocked(db, row, rq17, false);
                    if (d17k != null) Inc("dong17.kqsua.chan");
                    var repMaxK = FormHelp.MaxRepId(db);
                    var preCellsK = FormHelp.Cells(row);
                    HandoverService.TuXacNhanSuaDat = !cuK;
                    (bool Ok, string Error) res;
                    try { res = await svc.CreateRepairResultAsync(1, g, cell, caseId, pass, fail, toNc, null, Uid(g), ncWhy); }
                    finally { HandoverService.TuXacNhanSuaDat = true; }
                    ok = res.Ok; if (!ok) Inc("rej.kqsua"); else Inc(cuK ? "n17.kqsua.cu" : "n17.kqsua.moi");
                    if (ok && !cuK)
                    {   // [N17-KCS-BO] đạt tự xác nhận đúng + không vào Chờ KCS
                        checks++;
                        var afterK = (await led.GetLedgerForDetailAsync(1))!;
                        if (FormHelp.AutoOkCheck(db, repMaxK, preCellsK, FormHelp.Cells(afterK)) is string auK) fails.Add($"[N17 Kết quả sửa dòng tự xác nhận sai] PO{po} op{op} {desc}: {auK}");
                    }
                    if (ok && cuK && pass > 0 && FormHelp.AutoOkCheck(db, repMaxK, preCellsK, preCellsK) == null) fails.Add($"[N17 kiểu cũ lại có dòng tự xác nhận] PO{po} op{op} {desc}");
                    if (ok && g != "GC" && pass > 0)
                    {   // [SUA-XL-GIU] nhóm khác: dấu đúng đáp án
                        var kr0 = db.HandoverRepairResults.List.Last();
                        checks++;
                        if (kr0.ToNC != toNc) fails.Add($"[SUA-XL-GIU dấu Kết quả sửa nhóm khác sai] PO{po} op{op} {desc}: {kr0.ToNC} ≠ {toNc}");
                    }
                    if (ok && g == "GC" && pass > 0)
                    {   // [GN-FORM1][K2] lưu đúng NC đã chọn; làm lại NC trước thì lý do nằm trong Ghi chú
                        var kr = db.HandoverRepairResults.List.Last();
                        if (kr.ToNC != toNc || (ncWhy != null && !(kr.Notes ?? "").Contains(ncWhy))) fails.Add($"[K2 lưu sai NC / thiếu lý do] PO{po} op{op} {desc}: {kr.ToNC} · {kr.Notes}");
                        var (ncsB, _) = FormHelp.Chain(db, 1);
                        var mxB = FormHelp.MaxReachIdx(db, 1, kr.NgCaseId ?? 0, "GC");
                        var tiB = kr.ToNC == null ? -1 : ncsB.FindIndex(x => x.Equals(kr.ToNC, StringComparison.OrdinalIgnoreCase));
                        if (mxB != null && tiB > mxB) fails.Add($"[Sửa đạt vào NC sau công đoạn đã tới] PO{po} op{op} {desc}: {kr.ToNC} (#{tiB}) > xa nhất #{mxB}");
                    }
                    if (over && ok) fails.Add($"[Kết quả sửa vượt trần] PO{po} op{op} {desc}");
                    // [GC-SUA-TAI-CHO] rà độc lập V3: vượt trần (theo vụ) phải bị TRẦN chặn ("tối đa"), không được để K5 chặn thay (Workflow OFF thì K5 không chặn)
                    if (over && !ok && !res.Error.Contains("tối đa")) fails.Add($"[Kết quả sửa vượt trần không bị trần chặn] PO{po} op{op} {desc}: {res.Error}");
                    if (!over && !ok && d17k == null && !res.Error.StartsWith("Không lưu")) fails.Add($"[Kết quả sửa trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                    if (d17k != null && ok) fails.Add($"[DONG17 Kết quả sửa lọt (chưa ghi đủ giờ sửa)] PO{po} op{op} {desc}");   // [DONG17-GHI-DU]
                    if (d17k != null && !ok && !res.Error.Contains("ghi giờ sửa") && !res.Error.StartsWith("Không lưu")) fails.Add($"[DONG17 chặn sai lời] PO{po} op{op} {desc}: {res.Error}");
                    break;
                }
                case "form":   // [GN-FORM1] form "Giao / xử lý hàng" (hàm thật SaveFormAsync) — đáp án độc lập FormHelp: chứng từ + ô sổ; bị chặn thì y nguyên
                {
                    var g = groups[rnd.Next(groups.Length)];
                    bool tot = rnd.NextDouble() < 0.4;
                    {   // [N21-NGW 2026-11-25] PO có NG ở WTS chưa báo lỗi → NGWF (mặc định 0.5) phần lượt form chọn nhóm đó, Hàng lỗi (Random riêng)
                        double nwf = double.TryParse(Environment.GetEnvironmentVariable("NGWF"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var nwfv) ? nwfv : 0.5;
                        var gp = groups.Where(x => row.G(x).NgChuaBao > 0 || (x == "HTSP" && row.LamHoNgPendOf(x) > 0)).ToList();
                        var rr = new Random(seed0 * 4421 + po * 13 + op);
                        if (gp.Count > 0 && rr.NextDouble() < nwf) { g = gp[rr.Next(gp.Count)]; tot = false; }
                    }
                    {   // [N19-BU-VU 2026-11-26] PO còn phôi bù chờ giao theo mã vụ → BUVUF (mặc định 0.35) phần lượt form chọn Kho · Hàng tốt (Random riêng — dãy thao tác seed cũ không đổi khi chưa có)
                        double bvf = double.TryParse(Environment.GetEnvironmentVariable("BUVUF"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var bvfv) ? bvfv : 0.35;
                        if (FormHelp.BuVuDb(db, 1).Any(x => x.Value.Moi - x.Value.Giao > 0) && row.G("KHO").ConGiao > 0 && new Random(seed0 * 3571 + po * 7 + op).NextDouble() < bvf) { g = "KHO"; tot = true; Inc("n19.form.kho"); }
                    }
                    var poss = HandoverForm.FormPositions(row, g, tot).Where(p => p.Have > 0).ToList();
                    if (!poss.Any()) { Inc("skip.form"); continue; }
                    var pos = poss[rnd.Next(poss.Count)];
                    {   // [N21-NGW 2026-11-25] có dòng "NG ở WTS chưa báo lỗi" → 50% chọn dòng đó (Random riêng — dãy thao tác seed cũ không đổi)
                        var nwPos = poss.Where(p => p.NgSource == HandoverNgSource.NgW).ToList();
                        if (nwPos.Count > 0 && new Random(seed0 * 6151 + po * 17 + op).NextDouble() < 0.5) { pos = nwPos[op % nwPos.Count]; Inc("n21.form.ngw"); }
                    }
                    var G = row.G(g);
                    // [TARO-LAMHO-NC] LAMHO = Tồn hàng giao theo NC − chiếc làm hộ bị lỗi (Workflow ON, HTSP 1 đoạn Taro: ≤ OK bộ − đã trả); LAMHOLOI = chiếc làm hộ bị lỗi
                    var lhNgH = row.Cases.Values.Sum(x => x.HeldAt(g, HandoverCell.LamHo));
                    var lhRuns = row.LamHoRuns.Where(x => x.HasTaro).ToList();
                    decimal lhGood = row.ApplyWorkflow && lhRuns.Count > 0 ? row.G("GC").Steps.Where(x => !x.IsExcluded && !HandoverLedgerService.IsVao(x.Code)).Select(x => ExpLamHoRet(row, g, x.Code)).DefaultIfEmpty(0).Max()
                                   : G.LamHoGiu - lhNgH - row.LamHoNgPendOf(g);   // [N21-NGW] − NG Taro làm hộ chưa báo lỗi
                    decimal? want = pos.Id switch { "PHOI" or "DA" => G.ConGiao, "CHUA" => G.ChuaLam, "TONLOI" => G.LoiGiu, "TONSUA" => G.SuaGiu, "LAMHO" => lhGood, "LAMHOLOI" => lhNgH, "TONXL" => G.XlGiu /* [SUA-XL-GIU] */,
                                                    "LHKHO" => HandoverLedgerService.KhoTaroRun(row) is { } kw ? Math.Min(KttChuaDoc(db) ?? kw.Chua ?? 0, kw.Held) : -1 /* [KTT-PHOILOI] Chưa làm: đáp án đọc bảng (Thấp 3) */, _ => null };
                    bool kttF = g == "KHO" && pos.Id == "PHOI" && FormHelp.KhoTaroPo(db, 1);   // [KHO-TARO-THANG] đáp án độc lập (snapshot)
                    if (pos.Id == "LHKHO" && !FormHelp.KhoTaroPo(db, 1)) fails.Add($"[KTT-PHOILOI dòng form ở PO không có Taro đầu chuỗi] PO{po} op{op}");
                    if (pos.Id.StartsWith("NC:")) { var st0 = G.Steps.First(x => x.Code == pos.Id[3..]); want = Math.Min(st0.Waiting ?? 0, G.ChuaLam); }
                    if (want != null && Math.Max(0, want.Value) != pos.Have) fails.Add($"[Form số dòng ≠ ô sổ] PO{po} op{op} {g} {pos.Id}: {pos.Have} ≠ {want}");
                    var req = new FormGiaoRequest { KhPlanDetailId = 1, Group = g, UserId = Uid(g), Kind = tot ? HandoverForm.Tot : HandoverForm.Loi, Pos = pos.Id };
                    var others = groups.Where(x => x != g).ToArray();
                    var (fncs, fvao) = FormHelp.Chain(db, 1);
                    string? RndNc() => fncs.Count == 0 ? null : fncs[rnd.Next(fncs.Count)];
                    string? expErr = null;   // cố ý sai: "" = bị chặn bất kỳ lời nào, khác "" = lời báo phải chứa
                    bool over = rnd.NextDouble() < 0.08;
                    decimal have = pos.Have;
                    int Q(decimal max) => over ? (int)Math.Floor(max) + 1 : rnd.Next(1, (int)Math.Max(1, Math.Floor(max)) + 1);
                    string? expNc = null; bool chkNc = false; string? ncWhy = null;
                    void PickNc(long? caseKey, string? defFresh, string? posFresh = null)
                    {   // [K2] NC làm tiếp (GC, sửa đạt) · [SUA-XL-GIU][SUA-OK-NC][SUA-KHONG-LUI 2026-11-10] đích theo đáp án độc lập; Workflow ON không làm lại NC trước
                        if (req.Pass <= 0) return;
                        var lhK = caseKey is long ck && row.Cases.TryGetValue(ck, out var ckC) && (ckC.IsLamHo || !string.IsNullOrEmpty(ckC.HelpFromNc));
                        var tgtF = caseKey != null ? FormHelp.ExpectRepairTarget(db, 1, caseKey.Value, g, lhK) : FormHelp.ExpectFreshTarget(db, 1, g, posFresh ?? "");
                        bool mark = tgtF is "@XONG" or "@OK" or "@TOT";   // [PH1112D-TU-SUA-MOI] + @TOT
                        if (g != "GC") { chkNc = true; expNc = tgtF is "@XONG" or "@TOT" ? tgtF : null; return; }
                        if (fncs.Count == 0) return;
                        bool onK = row.ApplyWorkflow && caseKey != 0;   // vụ có mã (vụ mới cũng có mã); hàng cũ chưa mã: như cũ
                        var def0 = caseKey != null ? FormHelp.ExpectNextNc(db, 1, caseKey.Value, g) : defFresh;
                        var di0 = FormHelp.Idx(fncs, fvao, def0);
                        var earlier = fncs.Where((c, i) => i < di0).Select(c => (string?)c).ToList();
                        if (fvao && di0 >= 0 && def0 != null) earlier.Add(null);
                        var later = fncs.Where((c, i) => i > di0).ToList();
                        chkNc = true; expNc = mark ? tgtF : def0;
                        if (mark) Inc("g15.form.dich." + tgtF);
                        var x = rnd.NextDouble();
                        if (x < 0.15 && earlier.Any())
                        {
                            var e0 = earlier[rnd.Next(earlier.Count)]; req.NcNext = e0 ?? HandoverService.FormNewNc;
                            if (onK) { expErr ??= "Không làm lại NC"; Inc("g15.form.khonglui"); }
                            else { expNc = e0; req.NcReason = ncWhy = "lam lai NC truoc"; }
                        }
                        else if (x < 0.22 && earlier.Any()) { req.NcNext = earlier[rnd.Next(earlier.Count)] ?? HandoverService.FormNewNc; expErr ??= onK ? "Không làm lại NC" : "lý do"; }
                        else if (x < 0.3 && later.Any() && caseKey == 0)
                        {   // vòng 3 C1b: hàng cũ chưa mã vụ — NC sau được, kèm lý do; thiếu lý do thì chặn
                            if (rnd.NextDouble() < 0.7) { expNc = later[rnd.Next(later.Count)]; req.NcNext = expNc; req.NcReason = ncWhy = "da qua NC do"; }
                            else { req.NcNext = later[rnd.Next(later.Count)]; expErr ??= "lý do"; }
                        }
                        else if (x < 0.3 && later.Any()) { req.NcNext = later[rnd.Next(later.Count)]; req.NcReason = "abc"; expErr ??= mark && onK ? "Không làm lại NC" : "không bỏ qua NC"; }
                    }
                    if (pos.Id == "TONXL")
                    {   // [SUA-XL-GIU][XL-TRA-LAI][XL-VUOT-CHAN 2026-11-10] hàng đã sửa (theo vụ): Hàng tốt → trả tiếp nơi phát hiện (ON chỉ xuôi, không vượt), Hàng lỗi → trả lại ô Hàng lỗi
                        var casesX = row.CasesHeldAt(g, HandoverCell.Xl);
                        if (!casesX.Any()) { Inc("skip.form"); continue; }
                        var cx0 = casesX[rnd.Next(casesX.Count)]; req.CaseId = cx0.Id; req.Action = HandoverForm.AGiao;
                        var dx = db.NgCases.List.FirstOrDefault(v => v.NgCaseId == cx0.Id)?.DetectGroupCode;
                        req.ToGroup = tot && dx != null && dx != g && rnd.NextDouble() < 0.7 ? dx : others[rnd.Next(others.Length)];
                        req.Qty = Q(cx0.HeldAt(g, HandoverCell.Xl)); have = cx0.HeldAt(g, HandoverCell.Xl);
                        if (tot && row.ApplyWorkflow && !FormHelp.XlDung(db, cx0.Id, g, req.ToGroup, HandoverLedgerService.HtspOnlyLamHo(row))) { expErr ??= FormHelp.XlDung(db, cx0.Id, g, req.ToGroup) ? "chỉ làm Taro làm hộ" : "giao xuôi"; Inc("g15.xl.vuot.chan"); }
                        if (!tot && row.ApplyWorkflow && FormHelp.XlNhomSua(db, cx0.Id, g) is { Count: > 0 } nsF && !nsF.Contains(req.ToGroup ?? "")) { expErr ??= "nhóm đã sửa"; Inc("g15.xl.tralai.sainhom"); }   // [XL-TRA-NHOMSUA]
                        Inc(tot ? "g15.form.xl.tot" : "g15.form.xl.loi");
                    }
                    else if (tot)
                    {
                        req.Action = HandoverForm.AGiao;
                        if (pos.LamHo)
                        {
                            req.ToGroup = "GC"; if (rnd.NextDouble() < 0.9) req.ToNC = RndNc();
                            // [TARO-LAMHO-NC] trả về NC sau đoạn Taro làm hộ (đường của khách); trần theo NC nhận đã chọn (câu 1)
                            if (g == "HTSP" && lhRuns.Count > 0 && rnd.NextDouble() < 0.7) req.ToNC = lhRuns[0].NextNc;
                            if (req.ToNC == null) expErr ??= "K3";
                            if (req.ToNC != null) have = ExpLamHoRet(row, g, req.ToNC);
                        }
                        else
                        {
                            var nx = kttF ? "HTSP" : HandoverForm.NextGroup(g);   // [KHO-TARO-THANG] NC đầu Taro: Kho mặc định giao Taro (khách 12/11 b = A)
                            req.ToGroup = rnd.NextDouble() < 0.7 && nx != "" ? nx : others[rnd.Next(others.Length)];
                            if (pos.HelpFrom != null && rnd.NextDouble() < 0.9) req.Notes = "lam ho";   // [N20-GHICHU] đáp án đổi 23/11 theo khách: thiếu ghi chú vẫn lưu được (trước: expErr "ghi chú")
                            if (pos.HelpFrom != null && row.ApplyWorkflow && req.ToGroup != "HTSP" && row.LamHoRuns.Any(x => x.HasTaro && x.FromNc == pos.HelpFrom)) expErr ??= "HTSP";   // [TARO-LAMHO-NC] đoạn sau có Taro: chỉ HTSP
                            else if (kttF && req.ToGroup == "HTSP")
                            {   // [KHO-TARO-THANG] Kho phôi còn → HTSP = Kho giao thẳng Taro (không ô nhận, không NC nhận; ô nhận chọn → chặn)
                                Inc("ktt.form.giao");
                                if (rnd.NextDouble() < 0.1) { req.ToCell = HandoverCell.ReceiveCells[rnd.Next(HandoverCell.ReceiveCells.Length)]; expErr ??= "không chọn ô nhận"; }
                            }
                            else
                            {
                                if (rnd.NextDouble() < 0.15) req.ToCell = HandoverCell.ReceiveCells[rnd.Next(HandoverCell.ReceiveCells.Length)];
                                if (req.ToGroup == "GC" && (req.ToCell ?? HandoverCell.Moi) is HandoverCell.Moi or HandoverCell.Xl && rnd.NextDouble() < 0.5) req.ToNC = RndNc();
                                // [GOI12-FUZZ-HTSPLH 2026-11-09] đáp án còn thiếu từ Gói 6 (TARO-LAMHO-NC, HandoverService ~dòng 671): Workflow ON, HTSP chỉ có mã Taro làm hộ
                                //   → giao Hàng mới cho HTSP bị chặn ("chỉ làm Taro làm hộ"). Lộ ở kiem trạm 09/11 10:31 seed 15504 PO5 op115 (Kho → HTSP);
                                //   bản 719c14c y hệt (không phải lỗi Gói 12). Đáp án độc lập: mọi mã HTSP chính (không chuẩn bị) đều là mã Taro ở NC của một đoạn làm hộ có Taro.
                                //   Chỉ phiếu thường (giao theo NC làm hộ không phải Hàng mới — kiem trạm 09/11 11:21 seed 28904 PO9).
                                if (pos.HelpFrom == null && row.ApplyWorkflow && req.ToGroup == "HTSP" && HandoverCell.ResolveCells(HandoverCell.Moi, false, req.ToCell ?? HandoverCell.Moi).Item1 == HandoverPurpose.New
                                    && row.G("HTSP").Steps.Where(s => !s.IsPrep).ToList() is { Count: > 0 } hm && hm.All(s => s.Pg == "TARO" && s.LamHoNc != null
                                        && row.LamHoRuns.Any(r => r.HasTaro && r.Ncs.Contains(s.LamHoNc, StringComparer.OrdinalIgnoreCase))))
                                    expErr ??= "chỉ làm Taro làm hộ";
                                // [GÓI 13 2026-11-10] đáp án độc lập: Workflow ON — Hàng tốt giao ngược chặn; Kho → Gia công chỉ NC đầu (KHO-NC-DAU).
                                //   Đặt SAU luật "HTSP chỉ làm Taro làm hộ" — đúng thứ tự máy chủ kiểm (rà độc lập Gói 13 T5)
                                // [KTT-CHI-TARO 2026-11-12] Workflow ON, NC đầu là Taro: Kho phôi → Gia công ô Hàng mới / Hàng lỗi đã xử lý bị chặn (trước luật NC đầu — đúng thứ tự máy chủ)
                                if (kttF && row.ApplyWorkflow && req.ToGroup == "GC" && (req.ToCell ?? HandoverCell.Moi) is HandoverCell.Moi or HandoverCell.Xl) { expErr ??= "Kho giao phôi thẳng cho Taro"; Inc("ktt.form.chigc"); }
                                if (pos.HelpFrom == null && row.ApplyWorkflow && FormHelp.Nguoc(g, req.ToGroup!)) { expErr ??= "giao ngược"; Inc("g13.form.nguoc"); }
                                else if (pos.HelpFrom == null && row.ApplyWorkflow && g == "KHO" && req.ToGroup == "GC" && fncs.Count > 0 && !FormHelp.KhoNcDung(db, 1, req.ToNC)) { expErr ??= "NC đầu"; Inc("g13.form.khonc"); }
                            }
                        }
                        req.Qty = Q(have);
                        if (req.Qty > have) over = true;   // trần đổi theo NC nhận (trả hàng làm hộ) — rà vòng 2 L6
                        if (g == "KHO" && pos.Id == "PHOI" && !kttF && !pos.LamHo)
                        {   // [N19-BU-VU 2026-11-26] đáp án độc lập (FormHelp.BuVuDb đọc bảng): còn phôi bù chờ giao theo mã vụ → 60% chọn "Bù cho mã vụ" (Random riêng — dãy
                            //   thao tác seed cũ không đổi tới khi có vụ chờ bù); phiếu thường Workflow ON không lấy phần phôi bù chờ theo vụ. Nguồn: KHÁCH 23/11 (TH1b); HÙNG 26/11 03:49.
                            var bvF = FormHelp.BuVuDb(db, 1).Where(x => x.Value.Moi - x.Value.Giao > 0).ToList();
                            var hold = bvF.Sum(x => x.Value.Moi - x.Value.Giao);
                            var bvR = new Random(seed0 * 7919 + po * 31 + op);
                            var con0 = G.ConGiao;
                            if (bvF.Count > 0 && bvR.NextDouble() < 0.6)
                            {
                                bool sai = bvR.NextDouble() < 0.08;
                                var pk = bvF[bvR.Next(bvF.Count)];
                                req.CaseId = sai ? db.NgCases.List.Where(v => v.KhPlanDetailId == 1 && !bvF.Any(b => b.Key == v.NgCaseId)).Select(v => (long?)v.NgCaseId).FirstOrDefault() ?? 99999 : pk.Key;
                                req.ToGroup = bvR.NextDouble() < 0.9 ? "GC" : others[bvR.Next(others.Length)];
                                req.ToCell = bvR.NextDouble() < 0.08 ? HandoverCell.Moi : bvR.NextDouble() < 0.1 ? HandoverCell.Xl : null;
                                req.ToNC = null; expErr = null;
                                have = sai ? 0 : Math.Max(0, Math.Min(pk.Value.Moi - pk.Value.Giao, con0));
                                over = bvR.NextDouble() < 0.1;
                                req.Qty = over ? (int)have + 1 : bvR.Next(1, (int)Math.Max(1, have) + 1);
                                over = req.Qty > have;
                                if (req.ToGroup != "GC") expErr = "giao Gia công";
                                else if (req.ToCell == HandoverCell.Moi) expErr = "Hàng lỗi đã xử lý";
                                else if (sai) { expErr = "không có phôi khách gửi bù chờ giao"; over = false; }
                                Inc(sai ? "n19.form.bvu.sai" : "n19.form.bvu");
                            }
                            else if (row.ApplyWorkflow && hold > 0 && req.Qty > Math.Max(0, con0 - hold) && !over)
                            { expErr ??= "phải giao Gia công theo mã vụ"; Inc("n19.form.giuCho"); }
                            else if (row.ApplyWorkflow && hold > 0 && over) { expErr ??= "phải giao Gia công theo mã vụ"; over = false; Inc("n19.form.giuCho.over"); }
                        }
                    }
                    else if (pos.TaroPhoi)
                    {   // [KTT-PHOILOI 2026-11-12] phôi lỗi Taro phát hiện khi đang làm: chỉ "Giao" về Kho, tích Lỗi công đoạn trước, nơi gây lỗi Khách hàng
                        req.Prev = rnd.NextDouble() < 0.92; if (!req.Prev) expErr ??= "tích";
                        req.Cause = rnd.NextDouble() < 0.93 ? "KHACH" : rnd.NextDouble() < 0.5 ? null : "GC";
                        if (req.Prev && req.Cause == "GC") expErr ??= "Khách hàng";
                        req.Action = rnd.NextDouble() < 0.92 ? HandoverForm.AGiao : Pick(rnd, (HandoverForm.ASua, 1), (HandoverForm.AGiu, 1), (HandoverForm.AHuy, 1), (HandoverForm.AKhach, 1));
                        if (req.Action != HandoverForm.AGiao) { expErr = "chỉ trả về Kho"; req.Pass = 1; }
                        req.ToGroup = rnd.NextDouble() < 0.9 ? "KHO" : rnd.NextDouble() < 0.5 ? null : new[] { "GC", "KCS" }[rnd.Next(2)];
                        if (req.ToGroup is "GC" or "KCS") expErr ??= "chỉ trả về Kho";
                        var cx = rnd.NextDouble();
                        req.CatId = cx < 0.03 ? null : cx < 0.05 ? 6 : rnd.Next(1, 6);
                        if (req.CatId == null || req.CatId == 6) expErr ??= "";
                        req.Qty = Q(have);
                        Inc("ktt.form.phoiloi");
                    }
                    else if (pos.HeldCell != null)
                    {
                        var cases = row.CasesHeldAt(g, pos.HeldCell);
                        if (!cases.Any()) { Inc("skip.form"); continue; }
                        var cs = cases[rnd.Next(cases.Count)]; req.CaseId = cs.Id;
                        var ch = cs.HeldAt(g, pos.HeldCell);
                        var acts = pos.HeldCell == HandoverCell.Loi ? new[] { HandoverForm.AGiao, HandoverForm.ASua, HandoverForm.AHuy, HandoverForm.AKhach }
                                 : pos.HeldCell == HandoverCell.LamHo ? new[] { HandoverForm.AGiao, HandoverForm.AGiao, HandoverForm.AGiao, HandoverForm.AHuy }   // [TARO-LAMHO-NC] chỉ trả Gia công (Huỷ phải bị chặn)
                                                                    : new[] { HandoverForm.ASua, HandoverForm.ATraLai, HandoverForm.ASuaXong };
                        req.Action = acts[rnd.Next(acts.Length)];
                        if (req.Action == HandoverForm.ASua)
                        {
                            var n = Q(ch);
                            req.Fail = pos.HeldCell == HandoverCell.Sua ? rnd.Next(0, n + 1) : 0; req.Pass = n - req.Fail;
                            PickNc(cs.Id, null);
                            // [LAMHO-NHAN-NG] (rà độc lập Gói 11 vòng 2 Tr1) vụ làm hộ ở nhóm khác Gia công: Sửa tại nhóm phải bị chặn (KetQuaSua) — đáp án độc lập
                            if (row.ApplyWorkflow && g != "GC" && LamHoVuDoc(db, cs)) { expErr ??= "làm hộ bị lỗi"; Inc("lamho.form.asua.chan"); }
                        }
                        else
                        {
                            req.Qty = Q(ch);
                            if (pos.HeldCell == HandoverCell.LamHo)
                            {   // [TARO-LAMHO-NC] trả lỗi hàng làm hộ: chỉ về Gia công (nhóm khác → chặn); Huỷ → chặn
                                if (req.Action == HandoverForm.AHuy) expErr ??= "";
                                else if (rnd.NextDouble() < 0.1) { req.ToGroup = others.Where(x => x != "GC").DefaultIfEmpty("KCS").First(); expErr ??= "Gia công"; }
                                else req.ToGroup = rnd.NextDouble() < 0.5 ? "GC" : null;
                            }
                            else if (req.Action == HandoverForm.AGiao)
                            {
                                var cg = HandoverForm.CaseCauseGroup(cs, g);
                                req.Purpose = cg != null && rnd.NextDouble() < 0.5 ? HandoverForm.PTra : HandoverForm.PNho;
                                req.ToGroup = req.Purpose == HandoverForm.PTra && rnd.NextDouble() < 0.8 ? cg : others[rnd.Next(others.Length)];
                                if (rnd.NextDouble() < 0.1) req.ToCell = HandoverCell.ReceiveCells[rnd.Next(HandoverCell.ReceiveCells.Length)];
                                // [LAMHO-NHO-SUA 2026-11-08] đáp án: vụ Taro làm hộ bị lỗi sang nhóm khác Gia công — ô Hàng sửa chặn (chỉ Gia công sửa),
                                //   ô hàng đạt chặn (Gói 6 vòng 3 T2 — trước gói này bộ kiểm chưa đặt đáp án cho nhánh ô hàng đạt), ô Hàng lỗi được
                                var tcLh = req.ToCell ?? (req.Purpose == HandoverForm.PTra ? HandoverCell.Loi : HandoverCell.Sua);
                                if (row.ApplyWorkflow && LamHoVuDoc(db, cs) && req.ToGroup != null && req.ToGroup != "GC")   // [LAMHO-OFF] chỉ ON   // [LAMHO-NHAN-NG] đáp án độc lập (rà độc lập Gói 11 T1 phụ)
                                {
                                    if (tcLh == HandoverCell.Sua) { expErr ??= "chỉ Gia công sửa"; Inc("lamho.nhosua.form"); }
                                    else if (tcLh is HandoverCell.Moi or HandoverCell.Xl) expErr ??= "làm hộ bị lỗi";   // [LAMHO-NHAN-NG] chữ theo loại vụ (vụ NG lúc nhận: "hàng làm hộ bị lỗi — NG lúc nhận …")
                                }
                            }
                            else if (req.Action is HandoverForm.ATraLai or HandoverForm.ASuaXong)
                            {
                                req.ToGroup = HandoverForm.CaseSender(cs, g) ?? others[rnd.Next(others.Length)];
                                // [FUZZ-32514 2026-11-23] đáp án độc lập: Workflow ON, vụ làm hộ bị lỗi (đọc bảng — LamHoVuDoc) "Sửa xong, trả nơi gửi" sang nhóm khác
                                //   Gia công (ô Hàng lỗi đã xử lý) → máy chủ chặn bằng luật vụ làm hộ [TARO-LAMHO-NC] (kiểm TRƯỚC luật chung [SUA-QUA-KCS]) — câu báo
                                //   "… là hàng làm hộ bị lỗi …: sửa xong trả về Gia công". Trước: đáp án chỉ biết luật chung → "Form chặn sai lời" (app chặn đúng).
                                //   Nguồn: CLAUDE (trạm kiem 22/11 18:40 seed 32514 PO35 op106, sổ dòng FUZZ-32514); HÙNG 23/11 13:03 OK sửa đáp án.
                                if (req.Action == HandoverForm.ASuaXong && row.ApplyWorkflow && req.ToGroup != "GC" && LamHoVuDoc(db, cs)) { expErr ??= "làm hộ bị lỗi"; Inc("lamho.form.suaxong.chan"); }
                            }
                        }
                    }
                    else if (pos.LamHoNgW)
                    {   // [N21-NGW 2026-11-25] NG ở WTS Taro làm hộ chưa báo lỗi: chỉ báo lỗi (Giữ) hoặc báo lỗi + trả Gia công ô Hàng lỗi; việc khác / nơi khác → chặn
                        req.CatId = rnd.NextDouble() < 0.03 ? null : rnd.Next(1, 6);
                        if (req.CatId == null) expErr ??= "";
                        req.Action = Pick(rnd, (HandoverForm.AGiao, 4), (HandoverForm.AGiu, 2), (HandoverForm.AHuy, 1));
                        if (req.Action == HandoverForm.AHuy) expErr ??= "chỉ trả về Gia công";
                        req.Qty = Q(have);
                        if (req.Action == HandoverForm.AGiao) { req.ToGroup = rnd.NextDouble() < 0.85 ? "GC" : "KCS"; if (req.ToGroup != "GC") expErr ??= "chỉ trả về Gia công"; }
                        Inc("n21.form.lhngw");
                    }
                    else
                    {
                        req.Prev = rnd.NextDouble() < 0.5;
                        // [GC-LOI-TRUOC-NCDAU 2026-11-10] đáp án độc lập: Workflow ON, Gia công tích ở dòng hàng đã gia công (NC khác NC đầu / sau máy loại trừ, hoặc đã xong NC cuối) → chặn
                        bool gcWorked = req.Prev && g == "GC" && row.ApplyWorkflow && fncs.Count > 0 && !(pos.Id.StartsWith("NC:") && FormHelp.GcPrevNcs(db, 1).Contains(pos.Id[3..]));
                        bool gcNgw = gcWorked && pos.NgSource == HandoverNgSource.NgW;   // [N21-NGW] NG ở WTS = chiếc Gia công làm: không tích (kể cả Khách hàng)
                        bool causeNull = false;
                        if (req.Prev && g != "KHO")
                        {
                            var pg0 = HandoverForm.PrevGroup(g);
                            var causes = new[] { "KHACH" }.Concat(others).ToArray();
                            req.Cause = rnd.NextDouble() < 0.7 && pg0 != "" ? pg0 : causes[rnd.Next(causes.Length)];
                            if (gcWorked && rnd.NextDouble() < 0.45) req.Cause = "KHACH";   // [N19-KHACH-SAUGC] thử nhiều đường phôi khách lỗi lộ ra sau gia công
                            // [CAUSE-BAT-BUOC 2026-11-10] bỏ trống nơi gây lỗi → máy chủ chặn (trước [T4]: lấy nhóm trước). Nguồn: HÙNG 10/11 16:52
                            if (rnd.NextDouble() < 0.15) { req.Cause = rnd.NextDouble() < 0.3 ? " " : null; causeNull = true; Inc("g13.form.causenull"); }   // (rà Thấp 4) có cả chuỗi trắng
                        }
                        // [GC-LOI-TRUOC-NCDAU 2026-11-10] đáp án độc lập: Workflow ON, Gia công tích ở dòng hàng đã gia công (NC khác NC đầu / sau máy loại trừ, hoặc đã xong NC cuối) → chặn
                        //   [N19-KHACH-SAUGC 2026-11-26] trừ nơi làm lỗi Khách hàng (mockup TH1b bước 1; HÙNG 26/11 04:03) — máy chủ kiểm trước "nơi gây lỗi bắt buộc"
                        if (gcWorked && (gcNgw || (req.Cause ?? "").Trim() != "KHACH")) { expErr ??= "chưa gia công"; Inc("g13.form.gcprev"); }
                        else if (gcWorked) Inc("n19.form.khachsaugc");
                        if (causeNull) expErr ??= "nơi gây lỗi";
                        var cx = rnd.NextDouble();
                        req.CatId = cx < 0.02 ? null : cx < 0.04 ? 6 : rnd.Next(1, 6);
                        if (req.CatId == null || req.CatId == 6) expErr ??= "";
                        req.Action = Pick(rnd, (HandoverForm.AGiao, 4), (HandoverForm.ASua, 3), (HandoverForm.AGiu, 2), (HandoverForm.AHuy, 1), (HandoverForm.AKhach, 1));
                        if (req.Action == HandoverForm.ASua)
                        {
                            var n = Q(have);
                            req.Fail = rnd.Next(0, n + 1); req.Pass = n - req.Fail;
                            if (req.Pass <= 0 && req.CatId is null or 6) expErr = "";
                            var defF = FormHelp.ExpectFreshNc(db, 1, g, pos.Id);
                            var oriF = pos.NgSource == HandoverNgSource.NgW ? NgOrigin.WtsBao : NgOrigin.BaoLoi;   // [N21-NGW] như trang
                            if (g == "GC" && HandoverForm.CaseNextNc(row, "GC", pos.NgNc, oriF) != defF)
                                fails.Add($"[NC làm tiếp mặc định (lỗi mới) ≠ đáp án] PO{po} op{op} {pos.Id}: {HandoverForm.CaseNextNc(row, "GC", pos.NgNc, oriF)} ≠ {defF}");
                            if (pos.NgSource == HandoverNgSource.NgW) Inc("n21.form.sua");
                            PickNc(null, defF, pos.Id);
                        }
                        else
                        {
                            req.Qty = Q(have);
                            if (req.Action == HandoverForm.AGiao)
                            {
                                var cg = req.Prev && g != "KHO" && req.Cause != "KHACH" && req.Cause != g ? req.Cause : null;
                                req.Purpose = g == "KHO" ? HandoverForm.PNho : cg != null && rnd.NextDouble() < 0.6 ? HandoverForm.PTra : HandoverForm.PNho;
                                req.ToGroup = req.Purpose == HandoverForm.PTra && rnd.NextDouble() < 0.8 ? cg : others[rnd.Next(others.Length)];
                                if (rnd.NextDouble() < 0.1) req.ToCell = HandoverCell.ReceiveCells[rnd.Next(HandoverCell.ReceiveCells.Length)];
                            }
                        }
                    }
                    // [SUA-QUA-KCS 2026-11-11] đáp án độc lập: Workflow ON, hàng lỗi (Tồn hàng lỗi / Tồn hàng sửa / lỗi mới) giao thẳng vào ô Hàng lỗi đã xử lý / Hàng mới bên nhận,
                    //   hoặc "Sửa xong, trả nơi gửi" → phải chặn (phải ghi Kết quả sửa + KCS xác nhận). Hàng đã sửa (ô XL) / hàng làm hộ bị lỗi (ô LAMHO) không thuộc luật này.
                    if (row.ApplyWorkflow && !tot && pos.HeldCell is not (HandoverCell.Xl or HandoverCell.LamHo)
                        && (req.Action == HandoverForm.ASuaXong || (req.Action == HandoverForm.AGiao && req.ToCell is HandoverCell.Xl or HandoverCell.Moi)))
                    { expErr ??= "Workflow ON: hàng lỗi / hàng sửa không giao thẳng"; Inc("g16.form.chan"); }
                    var exp = FormHelp.Build(row, req, kttF);   // [KHO-TARO-THANG]
                    if (exp.ToNcByCase && fncs.Count > 0 && expErr == null)
                    {   // [GN-FORM1] rà độc lập V3: hàng của vụ vào Gia công → NC theo vụ; 15% làm lại NC trước + lý do, 5% thiếu lý do, 5% NC sau (phải bị chặn)
                        var defC = FormHelp.CaseNcFor(db, req);
                        var diC = FormHelp.Idx(fncs, fvao, defC);
                        var earC = fncs.Where((c, i) => i < diC).Select(c => (string?)c).ToList();
                        if (fvao && diC >= 0 && defC != null) earC.Add(null);
                        var latC = fncs.Where((c, i) => i > diC).ToList();
                        var y = rnd.NextDouble();
                        bool onC = row.ApplyWorkflow && req.CaseId != 0;   // [SUA-KHONG-LUI] Workflow ON: không lùi NC (vụ có mã / vụ mới)
                        if (y < 0.15 && earC.Any()) { req.ToNC = earC[rnd.Next(earC.Count)] ?? HandoverService.FormNewNc; req.NcReason = "lam lai NC truoc"; if (onC) expErr = "Không làm lại NC"; }
                        else if (y < 0.2 && earC.Any()) { req.ToNC = earC[rnd.Next(earC.Count)] ?? HandoverService.FormNewNc; expErr = onC ? "Không làm lại NC" : "lý do"; }
                        else if (y < 0.25 && latC.Any() && req.CaseId == 0)
                        {   // vòng 3 C1b: hàng cũ chưa mã vụ
                            req.ToNC = latC[rnd.Next(latC.Count)];
                            if (rnd.NextDouble() < 0.7) req.NcReason = "da qua NC do"; else expErr = "lý do";
                        }
                        else if (y < 0.25 && latC.Any()) { req.ToNC = latC[rnd.Next(latC.Count)]; req.NcReason = "abc"; expErr = "không bỏ qua NC"; }
                        // [KHO-NC-DAU 2026-11-10] đáp án độc lập: Workflow ON, Kho giao Gia công hàng "như hàng mới" (NC mặc định trống) chỉ NC đầu — lệnh NC khác (kể cả hàng cũ vụ 0 + lý do) bị chặn
                        if (g == "KHO" && row.ApplyWorkflow && defC == null && expErr == null && req.ToNC != HandoverService.FormNewNc && !FormHelp.KhoNcDung(db, 1, req.ToNC)) { expErr = "NC đầu"; Inc("g13.form.khonc.vu"); }
                    }
                    var caseNcExp = exp.ToNcByCase ? FormHelp.CaseNcFor(db, req) : null;
                    desc = $"form {g} {req.Kind} {pos.Id} {req.Action} q={req.Qty} p={req.Pass}/{req.Fail} to={req.ToGroup} {req.Purpose} cell={req.ToCell} nc={req.NcNext} tonc={req.ToNC} vu={req.CaseId} prev={req.Prev}:{req.Cause} cat={req.CatId} have={have} over={over} exp={expErr}";
                    var preCells = FormHelp.Cells(row); var preDocs = FormHelp.Docs(db, 1); var preSig = ChuoiHelp.LedgerSig(row);
                    int tx0 = db.HandoverTransactions.List.Count, bl0 = db.HandoverNgReports.List.Count, kq0 = db.HandoverRepairResults.List.Count, vu0 = db.NgCases.List.Count;
                    var repMax0 = FormHelp.MaxRepId(db);   // [N17-KCS-BO]
                    if (rnd.NextDouble() < 0.03)
                    {   // người không có quyền nhóm → chặn, không ghi
                        var r99 = new FormGiaoRequest { KhPlanDetailId = 1, Group = req.Group, UserId = 99, Kind = req.Kind, Pos = req.Pos, Action = req.Action, Qty = req.Qty, Pass = req.Pass, Fail = req.Fail,
                                                        ToGroup = req.ToGroup, Purpose = req.Purpose, CaseId = req.CaseId, Prev = req.Prev, Cause = req.Cause, CatId = req.CatId, ToCell = req.ToCell, ToNC = req.ToNC, Notes = req.Notes };
                        var d99 = await svc.SaveFormAsync(r99);
                        if (d99.Ok || FormHelp.Docs(db, 1) != preDocs) fails.Add($"[Form quyền] PO{po} op{op} người ngoài nhóm lưu được / ghi dở: {desc}");
                    }
                    await Dong17Prep(db, req, pos.Fresh, po, op); if (!over && FormHelp.Dong17Blocked(db, row, req, pos.Fresh) is string d17) { expErr = expErr == null ? d17 : ""; Inc("dong17.chan"); }   // [DONG17-GHI-DU]
                    if (FormHelp.XxnNgBlocked(db, row, req) is string xnb) { expErr = expErr == null ? xnb : ""; Inc("xxnt3.chan"); }   // [XXN-T3 2026-12-14] chiếc khách NG ở KCS chỉ Trả khách
                    var res = await svc.SaveFormAsync(req);
                    ok = res.Ok;
                    if (pos.Id is "LAMHO" or "LAMHOLOI") Inc($"lamho.form.{pos.Id}.{(ok ? "ok" : "rej")}");   // [TARO-LAMHO-NC]
                    var after = (await led.GetLedgerForDetailAsync(1))!;
                    if (!ok)
                    {
                        Inc("rej.form");
                        if (FormHelp.Docs(db, 1) != preDocs || ChuoiHelp.LedgerSig(after) != preSig) fails.Add($"[Form bị chặn mà ghi dở] PO{po} op{op} {desc}: {res.Error} · {preDocs} → {FormHelp.Docs(db, 1)}");
                        if (over && !res.Error.Contains("tối đa") && expErr == null) fails.Add($"[Form vượt trần không bị trần chặn] PO{po} op{op} {desc}: {res.Error}");
                        if (!over && expErr == null && !res.Error.StartsWith("Không lưu")) fails.Add($"[Form trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                        if (expErr is string ee && ee != "" && !over && !res.Error.Contains(ee)) fails.Add($"[Form chặn sai lời] PO{po} op{op} {desc}: cần \"{ee}\" · {res.Error}");
                        break;
                    }
                    if (over || expErr != null) { fails.Add($"[Form lọt] PO{po} op{op} {desc}"); break; }
                    int dTx = db.HandoverTransactions.List.Count - tx0, dBl = db.HandoverNgReports.List.Count - bl0, dKq = db.HandoverRepairResults.List.Count - kq0, dVu = db.NgCases.List.Count - vu0;
                    if (dTx != exp.Tx || dBl != exp.Bl || dKq != exp.Kq || dVu != exp.Vu)
                        fails.Add($"[Form sai số chứng từ] PO{po} op{op} {desc}: phiếu {dTx}/{exp.Tx} báo lỗi {dBl}/{exp.Bl} KQ {dKq}/{exp.Kq} vụ {dVu}/{exp.Vu}");
                    if (exp.Tx == 1 && dTx == 1)
                    {
                        var t = db.HandoverTransactions.List.Last();
                        if ((exp.Purpose != null && t.Purpose != exp.Purpose) || (exp.FromCell != null && t.FromCell != exp.FromCell) || (exp.ToCell != null && t.ToCell != exp.ToCell))
                            fails.Add($"[Form sai loại phiếu / ô] PO{po} op{op} {desc}: {t.Purpose} {t.FromCell}→{t.ToCell} cần {exp.Purpose} {exp.FromCell}→{exp.ToCell}");
                        if (exp.Bl == 1 && t.NgCaseId != db.HandoverNgReports.List.Last().NgCaseId) fails.Add($"[Form phiếu kèm sai vụ] PO{po} op{op} {desc}");
                    }
                    if (chkNc && dKq == 1)
                    {
                        var kr = db.HandoverRepairResults.List.Last();
                        if (kr.ToNC != expNc || (ncWhy != null && !(kr.Notes ?? "").Contains(ncWhy))) fails.Add($"[Form K2 lưu sai NC] PO{po} op{op} {desc}: {kr.ToNC} cần {expNc} · {kr.Notes}");
                        var mxF = FormHelp.MaxReachIdx(db, 1, kr.NgCaseId ?? 0, "GC");
                        var tiF = kr.ToNC == null ? -1 : fncs.FindIndex(x => x.Equals(kr.ToNC, StringComparison.OrdinalIgnoreCase));
                        if (mxF != null && tiF > mxF) fails.Add($"[Form sửa đạt vào NC sau công đoạn đã tới] PO{po} op{op} {desc}: {kr.ToNC} (#{tiF}) > xa nhất #{mxF}");
                    }
                    // [N17-KCS-BO 2026-11-23] đáp án độc lập cũ (đạt → Chờ KCS) so ở góc nhìn kiểu cũ (bỏ dòng tự xác nhận của Kết quả sửa vừa ghi) + kiểm dòng tự xác nhận riêng
                    var badCells = FormHelp.CheckCells(preCells, await FormHelp.CellsKieuCu(db, 1, repMax0), exp);
                    if (badCells != null) fails.Add($"[Form ô sổ sai đáp án] PO{po} op{op} {desc}: {badCells}");
                    if (exp.Kq == 1 && FormHelp.AutoOkCheck(db, repMax0, preCells, FormHelp.Cells(after)) is string auF) fails.Add($"[N17 Form dòng tự xác nhận sai] PO{po} op{op} {desc}: {auF}");
                    if (dTx == exp.Tx && dBl == exp.Bl)
                    {   // [GN-FORM1] rà độc lập T4: truy vết (NC phiếu theo vụ, nguồn / nơi gây lỗi / NC của báo lỗi, vụ phát hiện)
                        var tr = FormHelp.CheckTrace(db, exp, g, caseNcExp);
                        if (tr != null) fails.Add($"[Form truy vết sai] PO{po} op{op} {desc}: {tr}");
                        // [GN-FORM1] vòng 2 T3: bất biến không theo luật mặc định — chiếc của vụ không chờ ở NC sau công đoạn xa nhất đã tới
                        if (exp.ToNcByCase && fncs.Count > 0 && dTx == 1)
                        {
                            var tN = db.HandoverTransactions.List.Last();
                            var mx = FormHelp.MaxReachIdx(db, 1, tN.NgCaseId ?? 0, g);
                            var ti = tN.ToNC == null ? -1 : fncs.FindIndex(x => x.Equals(tN.ToNC, StringComparison.OrdinalIgnoreCase));
                            if (mx != null && ti > mx) fails.Add($"[Vụ vào Gia công ở NC sau công đoạn đã tới] PO{po} op{op} {desc}: ToNC {tN.ToNC} (#{ti}) > xa nhất #{mx}");
                        }
                        if (exp.ToNcByCase && fncs.Count > 0 && req.NcReason is "lam lai NC truoc" or "da qua NC do" && !(db.HandoverTransactions.List.Last().Notes ?? "").Contains(req.NcReason))
                            fails.Add($"[Form V3 thiếu lý do lùi NC trong Ghi chú phiếu] PO{po} op{op} {desc}");
                    }
                    break;
                }
                case "xxn":   // [XXN-FUZZ 2026-12-13] nút "Xin xác nhận KH (XXN)" (vụ đang giữ) — đáp án độc lập đọc bảng NgCases + chứng từ
                {
                    var cand = row.Cases.Values.Where(c => c.Id > 0).SelectMany(c => row.Groups.Keys.SelectMany(g0 => new[] { (c, g0, HandoverCell.Loi), (c, g0, HandoverCell.Sua) }))
                                  .Where(x => x.c.HeldAt(x.g0, x.Item3) > 0).ToList();
                    if (!cand.Any()) { Inc("skip.xxn"); continue; }
                    var rr = rnd.NextDouble();
                    var candS = cand.Where(x => x.Item3 == HandoverCell.Sua).ToList();   // [XXN-3A] 3a: ưu tiên ô Hàng sửa (a.1 hiếm trong fuzz)
                    var (cs, g, cell) = rr >= 0.7 && candS.Count > 0 && rnd.NextDouble() < 0.7 ? candS[rnd.Next(candS.Count)] : cand[rnd.Next(cand.Count)];
                    var held = cs.HeldAt(g, cell);
                    var vc = db.NgCases.List.Single(v => v.NgCaseId == cs.Id);
                    var opt = rr < 0.4 ? HandoverForm.XxnOk : rr < 0.7 ? HandoverForm.XxnSauB : HandoverForm.XxnSauA;   // [XXN-3A] 3a dùng được (khách 13/12)
                    bool over = rnd.NextDouble() < 0.06;
                    int n = over ? (int)held + 1 : rnd.Next(1, (int)held + 1);
                    bool lhK = LamHoVuDoc(db, cs);
                    string? expErr = null;
                    bool a1 = opt == HandoverForm.XxnSauA && cell == HandoverCell.Sua;   // [XXN-3A] a.1: sửa xong tự trả nơi báo lỗi ô LOIV
                    bool choL = opt == HandoverForm.XxnSauB || opt == HandoverForm.XxnSauA && !a1;   // 3b / 3a ở ô Hàng lỗi (a.2)
                    if (a1 && row.ApplyWorkflow && g != "GC" && lhK) expErr = "";
                    else if (a1 && lhK) expErr = "theo luật làm hộ";
                    else if (a1 && vc.DetectGroupCode == g) expErr = "nơi báo lỗi là chính bộ phận mình";
                    else if (opt == HandoverForm.XxnSauB && cell != HandoverCell.Loi) expErr = "chỉ cho Kho / Gia công / HTSP";   // [XXN-KHO 2026-12-14] chữ + Kho
                    else if (opt == HandoverForm.XxnSauB && g is not ("KHO" or "GC" or "HTSP")) expErr = "chỉ cho Kho / Gia công / HTSP";   // [XXN-KHO] khách 14/12 ô 3: 3b cả Kho
                    else if (choL && opt == HandoverForm.XxnSauA && g is not ("GC" or "HTSP")) expErr = "chỉ cho Gia công / HTSP";   // 3a a.2 vẫn Gia công / HTSP
                    else if (choL && (vc.DetectGroupCode != g || lhK || !string.IsNullOrEmpty(cs.HelpFromNc) && lhK)) expErr = "bộ phận mình phát hiện";
                    else if (row.ApplyWorkflow && g != "GC" && lhK) expErr = "";   // [TARO-LAMHO-NC] vụ làm hộ: chỉ Gia công
                    var req = new FormGiaoRequest { KhPlanDetailId = 1, Group = g, UserId = Uid(g), Kind = HandoverForm.Loi, Pos = cell == HandoverCell.Loi ? "TONLOI" : "TONSUA",
                                                    CaseId = cs.Id, Action = HandoverForm.AXxn, XxnOpt = opt, Qty = n };
                    var cho0 = FormHelp.ChoXxnDb(db, 1, cs.Id);
                    desc = $"xxn {g} {cell} vu={cs.Id} opt={opt} n={n} held={held} over={over} detect={vc.DetectGroupCode} lh={lhK} exp={expErr}";
                    var preDocs = FormHelp.Docs(db, 1); var preSig = ChuoiHelp.LedgerSig(row);
                    int kq0 = db.HandoverRepairResults.List.Count;
                    await Dong17Prep(db, req, false, po, op); if (!over && FormHelp.Dong17Blocked(db, row, req, false) is string d17) { expErr = expErr == null ? d17 : ""; Inc("dong17.chan"); }   // [DONG17-GHI-DU]
                    if (FormHelp.XxnNgBlocked(db, row, req) is string xnb) { expErr = expErr == null ? xnb : ""; Inc("xxnt3.chan"); }   // [XXN-T3 2026-12-14] chiếc khách NG ở KCS chỉ Trả khách
                    var res = await svc.SaveFormAsync(req);
                    ok = res.Ok;
                    if (!ok)
                    {
                        Inc("rej.xxn");
                        if (FormHelp.Docs(db, 1) != preDocs || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != preSig) fails.Add($"[XXN form bị chặn mà ghi dở] PO{po} op{op} {desc}: {res.Error}");
                        if (!over && expErr == null && !res.Error.StartsWith("Không lưu") && !res.Error.Contains("NC")) fails.Add($"[XXN form trong đáp án bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                        if (over && expErr == null && !res.Error.Contains("tối đa")) fails.Add($"[XXN form vượt trần không bị trần chặn] PO{po} op{op} {desc}: {res.Error}");
                        if (expErr is string ee && ee != "" && !res.Error.Contains(ee)) fails.Add($"[XXN form chặn sai lời] PO{po} op{op} {desc}: cần \"{ee}\" · {res.Error}");
                        break;
                    }
                    Inc("xxn.form." + opt + "." + g);
                    if (over || expErr != null) { fails.Add($"[XXN form lọt] PO{po} op{op} {desc}"); break; }
                    checks++;
                    var kr = db.HandoverRepairResults.List.Last();
                    var expKind = opt == HandoverForm.XxnOk ? HandoverRepairKind.Xxn : opt == HandoverForm.XxnSauA ? HandoverRepairKind.SuaCho : HandoverRepairKind.XxnCho;
                    if (db.HandoverRepairResults.List.Count != kq0 + 1 || kr.Kind != expKind || kr.QtyPass != (a1 ? 0 : n) || kr.QtyFail != (a1 ? n : 0) || kr.NgCaseId != cs.Id || kr.SourceCell != cell)
                        fails.Add($"[XXN Kết quả sửa sai] PO{po} op{op} {desc}: {kr.Kind} {kr.QtyPass}/{kr.QtyFail} vụ {kr.NgCaseId} ô {kr.SourceCell}");
                    if (a1)
                    {   // [XXN-3A] phiếu tự trả nơi báo lỗi (đọc bảng NgCases — độc lập với sổ)
                        var tvx = db.HandoverTransactions.List.Last();
                        if (!HandoverCell.IsTraVe(tvx.ToCell) || tvx.FromGroupCode != g || tvx.ToGroupCode != vc.DetectGroupCode || tvx.QtyIssued != n || tvx.NgCaseId != cs.Id || tvx.FromCell != HandoverCell.Loi)
                            fails.Add($"[XXN 3a phiếu tự trả sai] PO{po} op{op} {desc}: #{tvx.HandoverTxId} {tvx.FromGroupCode}->{tvx.ToGroupCode} {tvx.ToCell} {tvx.QtyIssued}");
                        Inc("xxn.a1");
                    }
                    var ax = (await led.GetLedgerForDetailAsync(1))!;
                    var expCho = cho0 + (choL ? n : 0);
                    if (ax.Cases[cs.Id].ChoXxn != expCho || FormHelp.ChoXxnDb(db, 1, cs.Id) != expCho)
                        fails.Add($"[XXN chờ XXN sai] PO{po} op{op} {desc}: sổ {ax.Cases[cs.Id].ChoXxn} · bảng {FormHelp.ChoXxnDb(db, 1, cs.Id)} · cần {expCho}");
                    if (ax.Cases[cs.Id].HeldAt(g, cell) != held - n) fails.Add($"[XXN vụ còn giữ sai] PO{po} op{op} {desc}: {ax.Cases[cs.Id].HeldAt(g, cell)}/{held - n}");
                    break;
                }
                case "xxnkq":   // [XXN-FUZZ] KCS bấm Kết quả XXN (8.3 A, 8.4 A)
                {
                    var cand = row.Cases.Values.Where(c => c.Id > 0 && c.ChoXxn > 0).ToList();
                    if (!cand.Any()) { Inc("skip.xxnkq"); continue; }
                    var cs = cand[rnd.Next(cand.Count)];
                    var cho = FormHelp.ChoXxnDb(db, 1, cs.Id);
                    var xk = rnd.NextDouble() < 0.5 ? HandoverRepairKind.KqOk : HandoverRepairKind.KqNg;
                    var src = xk == HandoverRepairKind.KqOk ? null : rnd.NextDouble() < 0.5 ? HandoverRepairKind.SrcChua : HandoverRepairKind.SrcDa;
                    var K = row.G("KCS");
                    var cellHave = src == HandoverRepairKind.SrcChua ? K.ChuaLam : src == HandoverRepairKind.SrcDa ? K.ConGiao : decimal.MaxValue;
                    var cap = xk == HandoverRepairKind.KqOk || !row.ApplyWorkflow ? cho : Math.Max(0, Math.Min(cho, cellHave));
                    bool over = rnd.NextDouble() < 0.08;
                    int n = over ? (int)cap + 1 : cap <= 0 ? 1 : rnd.Next(1, (int)cap + 1);
                    bool wrongUser = rnd.NextDouble() < 0.05;
                    var uid = wrongUser ? FuzzPerm.GcOnlyUser(db) : Uid("KCS");
                    desc = $"xxnkq vu={cs.Id} {xk} {src} n={n} cho={cho} cap={cap} cell={cellHave} wrongUser={wrongUser}";
                    var preDocs = FormHelp.Docs(db, 1); int x0 = db.HandoverXxns.List.Count;
                    var res = await svc.SaveXxnResultAsync(1, cs.Id, xk, n, src, null, uid);
                    ok = res.Ok;
                    bool expOk = !wrongUser && n <= cap;
                    if (!ok)
                    {
                        Inc("rej.xxnkq");
                        if (FormHelp.Docs(db, 1) != preDocs || db.HandoverXxns.List.Count != x0) fails.Add($"[Kết quả XXN bị chặn mà ghi dở] PO{po} op{op} {desc}: {res.Error}");
                        if (expOk && !res.Error.StartsWith("Không lưu")) fails.Add($"[Kết quả XXN trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                        if (wrongUser && !res.Error.Contains("quyền")) fails.Add($"[Kết quả XXN người không quyền chặn sai lời] PO{po} op{op} {desc}: {res.Error}");
                        break;
                    }
                    Inc("xxn.kq." + xk + (src ?? ""));
                    if (!expOk) { fails.Add($"[Kết quả XXN lọt] PO{po} op{op} {desc}"); break; }
                    checks++;
                    var ax = (await led.GetLedgerForDetailAsync(1))!;
                    if (ax.Cases[cs.Id].ChoXxn != cho - n || FormHelp.ChoXxnDb(db, 1, cs.Id) != cho - n) fails.Add($"[Kết quả XXN chờ XXN sai] PO{po} op{op} {desc}: {ax.Cases[cs.Id].ChoXxn}/{cho - n}");
                    var expLoi = row.Cases[cs.Id].HeldAt("KCS", HandoverCell.Loi) + (xk == HandoverRepairKind.KqNg ? n : 0);
                    if (ax.Cases[cs.Id].HeldAt("KCS", HandoverCell.Loi) != expLoi) fails.Add($"[Kết quả XXN NG chưa vào ô Hàng lỗi KCS] PO{po} op{op} {desc}");
                    if (ax.Cases[cs.Id].SinhRa != row.Cases[cs.Id].SinhRa) fails.Add($"[Kết quả XXN NG sinh thêm vụ] PO{po} op{op} {desc}");
                    break;
                }
                case "vxxn":   // [XXN-FUZZ] huỷ Kết quả XXN
                {
                    var xs = db.HandoverXxns.List.Where(x => x.KhPlanDetailId == 1 && !x.IsVoided).ToList();
                    if (!xs.Any()) { Inc("skip.vxxn"); continue; }
                    var x = xs[rnd.Next(xs.Count)];
                    var cho = FormHelp.ChoXxnDb(db, 1, x.NgCaseId);
                    desc = $"vxxn #{x.HandoverXxnId} vu={x.NgCaseId} {x.Kind} {x.SourceCell} n={x.Qty} cho={cho}";
                    var deny = await svc.VoidXxnResultAsync(x.HandoverXxnId, "huy thu", FuzzPerm.GcOnlyUser(db));
                    if (deny.Ok) fails.Add($"[Quyền huỷ Kết quả XXN] PO{po} op{op} {desc}");
                    var res = await svc.VoidXxnResultAsync(x.HandoverXxnId, "huy thu", x.CreatedBy);
                    ok = res.Ok;
                    if (!ok) { Inc("rej.vxxn"); if (!res.Error.StartsWith("Không lưu")) fails.Add($"[Huỷ Kết quả XXN bị từ chối lạ] PO{po} op{op} {desc}: {res.Error}"); break; }
                    Inc("xxn.void." + x.Kind);
                    if (FormHelp.ChoXxnDb(db, 1, x.NgCaseId) != cho + x.Qty) fails.Add($"[Huỷ Kết quả XXN chờ XXN sai] PO{po} op{op} {desc}");
                    break;
                }
                case "form23":   // [N23-FUZZ 2026-11-25] Sửa tại bộ phận mình (vụ đang giữ) + giao đến / chưa đạt tự trả — đáp án độc lập đọc bảng NgCases + chứng từ
                {
                    var cand = row.Cases.Values.Where(c => c.Id > 0).SelectMany(c => row.Groups.Keys.SelectMany(g0 => new[] { (c, g0, HandoverCell.Loi), (c, g0, HandoverCell.Sua) }))
                                  .Where(x => x.c.HeldAt(x.g0, x.Item3) > 0).ToList();
                    if (!cand.Any()) { Inc("skip.form23"); continue; }
                    var (cs, g, cell) = cand[rnd.Next(cand.Count)];
                    var held = cs.HeldAt(g, cell);
                    var vc = db.NgCases.List.Single(v => v.NgCaseId == cs.Id);
                    static int PI(string? x) => x switch { "GC" => 1, "HTSP" => 2, "KCS" => 3, "PKG" => 4, _ => -1 };
                    bool lhK = LamHoVuDoc(db, cs) || !string.IsNullOrEmpty(cs.HelpFromNc);
                    var tgt = FormHelp.ExpectRepairTarget(db, 1, cs.Id, g, lhK);
                    bool giu = tgt == "@XONG" && vc.DetectGroupCode != g && (PI(vc.DetectGroupCode) > 0 && (PI(g) > 0 || g == "KHO")
                                || vc.DetectGroupCode == "KHO" && PI(g) > 0);   // [TH23-KHO-NHO 2026-12-11] + Kho tự phát hiện, bộ phận sản xuất sửa giúp: giữ ô XL rồi trả Kho. Nguồn: KHÁCH PH1112_TH2; HÙNG 11/12 14:30.
                    bool tuMoi = tgt == "@TOT";   // [PH1112D-TU-SUA-MOI] bộ phận sản xuất là bên giao tự sửa chiếc bên nhận không nhận → phiếu Hàng mới (như Kho)
                    bool khoMoi = !giu && (g == "KHO" || tuMoi);
                    bool over = rnd.NextDouble() < 0.06;
                    int n = over ? (int)held + 1 : rnd.Next(1, (int)held + 1);
                    int fail = cell == HandoverCell.Sua ? rnd.Next(0, n + 1) : 0, pass = n - fail;
                    var others = groups.Where(x => x != g).ToArray();
                    string? suaTo = pass > 0 && rnd.NextDouble() < 0.75 ? (rnd.NextDouble() < 0.7 && vc.DetectGroupCode != null && vc.DetectGroupCode != g ? vc.DetectGroupCode : others[rnd.Next(others.Length)]) : null;
                    if (rnd.NextDouble() < 0.03) suaTo = g;
                    bool failTra = cell == HandoverCell.Sua && rnd.NextDouble() < 0.8;
                    // nơi tự trả chiếc chưa đạt: nơi làm lỗi (nhóm khác mình) → nơi gửi (lần nhận gần nhất vào ô Hàng sửa của nhóm) — đọc bảng
                    string? sender = db.HandoverTransactions.List.Where(t => !t.IsVoided && t.ToGroupCode == g && t.NgCaseId == cs.Id && t.Receives.Any(r => !r.IsVoided && (r.ToCell ?? t.ToCell) == HandoverCell.Sua))
                                       .OrderBy(t => t.Receives.Where(r => !r.IsVoided).Max(r => r.ReceivedAt)).LastOrDefault()?.FromGroupCode;
                    string? failTo = !failTra || fail <= 0 ? null : vc.CauseGroupCode is string cg && cg != g && groups.Contains(cg) ? cg : sender is string sd2 && sd2 != g ? sd2 : null;
                    string? expErr = null;
                    if (suaTo == g) expErr = "khác bộ phận mình";
                    else if (row.ApplyWorkflow && g != "GC" && LamHoVuDoc(db, cs) && pass > 0) expErr = "";   // [TARO-LAMHO-NC] vụ làm hộ: chỉ Gia công sửa
                    else if (suaTo != null && !giu && !khoMoi) expErr = "không vào Tồn hàng lỗi đã xử lý";
                    else if (suaTo != null && giu && row.ApplyWorkflow && !FormHelp.XlDung(db, cs.Id, g, suaTo, HandoverLedgerService.HtspOnlyLamHo(row))) expErr = "";   // [XL-VUOT-CHAN]
                    else if (suaTo != null && khoMoi && !tuMoi && row.ApplyWorkflow && (FormHelp.KhoTaroPo(db, 1) && suaTo is "GC" or "HTSP" || FormHelp.Nguoc("KHO", suaTo))) expErr = "";
                    else if (suaTo != null && tuMoi && row.ApplyWorkflow && FormHelp.Nguoc(g, suaTo)) expErr = "ngược";   // [PH1112D-TU-SUA-MOI] phiếu Hàng mới ngược (GN-NGUOC-CHAN)
                    else if (suaTo != null && khoMoi && row.ApplyWorkflow && suaTo == "HTSP" && HandoverLedgerService.HtspOnlyLamHo(row)) expErr = "";
                    else if (suaTo != null && khoMoi && !tuMoi && row.ApplyWorkflow && FormHelp.BuVuDb(db, 1).Sum(x => Math.Max(0, x.Value.Moi - x.Value.Giao)) is decimal bvh && bvh > 0
                             && row.G("KHO").ConGiao + pass - bvh < pass) { expErr = "Chưa giao"; Inc("n19.form23.giuCho"); }   // [N19-BU-VU] Kho sửa → phôi còn → Hàng mới: giữ chỗ phôi bù theo vụ (đáp án đọc bảng)
                    var req = new FormGiaoRequest { KhPlanDetailId = 1, Group = g, UserId = Uid(g), Kind = HandoverForm.Loi, Pos = cell == HandoverCell.Loi ? "TONLOI" : "TONSUA",
                                                    CaseId = cs.Id, Action = HandoverForm.ASua, Pass = pass, Fail = fail, SuaTo = suaTo, SuaFailTra = failTra };
                    desc = $"form23 {g} {cell} vu={cs.Id} p={pass}/{fail} to={suaTo} failTra={failTra}→{failTo} giu={giu} khoMoi={khoMoi} tuMoi={tuMoi} tgt={tgt} held={held} over={over} exp={expErr}";
                    var preDocs = FormHelp.Docs(db, 1); var preSig = ChuoiHelp.LedgerSig(row);
                    int tx0 = db.HandoverTransactions.List.Count, kq0 = db.HandoverRepairResults.List.Count;
                    await Dong17Prep(db, req, false, po, op); if (!over && FormHelp.Dong17Blocked(db, row, req, false) is string d17) { expErr = expErr == null ? d17 : ""; Inc("dong17.chan"); }   // [DONG17-GHI-DU]
                    if (FormHelp.XxnNgBlocked(db, row, req) is string xnb) { expErr = expErr == null ? xnb : ""; Inc("xxnt3.chan"); }   // [XXN-T3 2026-12-14] chiếc khách NG ở KCS chỉ Trả khách
                    var res = await svc.SaveFormAsync(req);
                    ok = res.Ok;
                    if (!ok)
                    {
                        Inc("rej.form23");
                        if (FormHelp.Docs(db, 1) != preDocs || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != preSig) fails.Add($"[N23 form bị chặn mà ghi dở] PO{po} op{op} {desc}: {res.Error}");
                        // chặn ngoài đáp án: trần (over), lời đã biết; còn lại chỉ chấp nhận khi lời K5 / làm hộ / NC (luật cũ ngoài phạm vi đáp án này) — ghi để xem
                        if (!over && expErr == null && !res.Error.StartsWith("Không lưu")) fails.Add($"[N23 form trong đáp án bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                        if (over && !res.Error.Contains("tối đa") && expErr == null) fails.Add($"[N23 form vượt trần không bị trần chặn] PO{po} op{op} {desc}: {res.Error}");
                        if (!over && expErr is string ee && ee != "" && !res.Error.Contains(ee)) fails.Add($"[N23 form chặn sai lời] PO{po} op{op} {desc}: cần \"{ee}\" · {res.Error}");
                        break;
                    }
                    Inc("n23.form23." + (suaTo == null ? "khonggiao" : giu ? "giu" : tuMoi ? "tumoi" : "khomoi") + (failTo != null ? ".tra" : ""));   // [PH1112D-TU-SUA-MOI]
                    if (over || expErr != null) { fails.Add($"[N23 form lọt] PO{po} op{op} {desc}"); break; }
                    var newTx = db.HandoverTransactions.List.Skip(tx0).ToList();
                    int dKq = db.HandoverRepairResults.List.Count - kq0;
                    int expTx = (suaTo != null ? 1 : 0) + (failTo != null ? 1 : 0);
                    int expKq = 1;   // [N23-SUA-CHUADAT rà độc lập T4] luôn ghi Kết quả sửa (cả số chưa đạt)
                    checks++;
                    if (newTx.Count != expTx || dKq != expKq) { fails.Add($"[N23 form sai số chứng từ] PO{po} op{op} {desc}: phiếu {newTx.Count}/{expTx} KQ {dKq}/{expKq}"); break; }
                    if (expKq == 1)
                    {
                        var kr = db.HandoverRepairResults.List.Last();
                        if (kr.QtyPass != pass || kr.QtyFail != fail || kr.NgCaseId != cs.Id || kr.SourceCell != cell)
                            fails.Add($"[N23 Kết quả sửa sai] PO{po} op{op} {desc}: {kr.QtyPass}/{kr.QtyFail} vụ {kr.NgCaseId} ô {kr.SourceCell}");
                    }
                    if (suaTo != null && !newTx.Any(t => t.FromGroupCode == g && t.ToGroupCode == suaTo && t.QtyIssued == pass
                                                         && t.FromCell == (giu ? HandoverCell.Xl : HandoverCell.Moi) && t.ToCell == (giu ? HandoverCell.Xl : HandoverCell.Moi) && (!giu || t.NgCaseId == cs.Id)
                                                         && (!tuMoi || t.NgCaseId == null && t.Purpose == HandoverPurpose.New)))   // [PH1112D-TU-SUA-MOI rà độc lập L-6] phiếu Hàng mới không mang vụ
                        fails.Add($"[N23 phiếu giao kèm sai] PO{po} op{op} {desc}: {string.Join(";", newTx.Select(t => $"{t.FromGroupCode}→{t.ToGroupCode} {t.FromCell}→{t.ToCell} {t.QtyIssued} vụ {t.NgCaseId}"))}");
                    if (failTo != null && !newTx.Any(t => t.FromGroupCode == g && t.ToGroupCode == failTo && t.QtyIssued == fail && t.FromCell == HandoverCell.Loi && t.ToCell == HandoverCell.LoiVe && t.NgCaseId == cs.Id))   // [N18-TRAVE] đáp án đổi (G-E): ô chỉ định LOIV (trước LOI)
                        fails.Add($"[N23 phiếu trả chưa đạt sai] PO{po} op{op} {desc}: {string.Join(";", newTx.Select(t => $"{t.FromGroupCode}→{t.ToGroupCode} {t.FromCell}→{t.ToCell} {t.QtyIssued} vụ {t.NgCaseId}"))}");
                    var a23 = (await led.GetLedgerForDetailAsync(1))!;
                    // [N18-TRAVE rà độc lập T2] Cách Y phía bên sửa: phần chưa đạt tự trả không vào Nhận / Giao · Hàng lỗi của nhóm sửa
                    if (failTo != null && (a23.G(g).NhanLoi != row.G(g).NhanLoi || a23.G(g).GiaoLoi != row.G(g).GiaoLoi))
                        fails.Add($"[N18 bên sửa đổi Nhận / Giao · Hàng lỗi] PO{po} op{op} {desc}: nl {row.G(g).NhanLoi}→{a23.G(g).NhanLoi} gl {row.G(g).GiaoLoi}→{a23.G(g).GiaoLoi}");
                    if (failTo != null) Inc("n18.form23.benSua");
                    var h1 = a23.Cases[cs.Id].HeldAt(g, cell);
                    var expH = cell == HandoverCell.Loi ? held - pass : held - pass - fail;
                    var expLoiG = row.Cases[cs.Id].HeldAt(g, HandoverCell.Loi) + (cell == HandoverCell.Sua && failTo == null ? fail : 0) - (cell == HandoverCell.Loi ? pass : 0);
                    if (h1 != expH || a23.Cases[cs.Id].HeldAt(g, HandoverCell.Loi) != expLoiG) fails.Add($"[N23 vụ còn giữ sai] PO{po} op{op} {desc}: ô {h1}/{expH} · Hàng lỗi {a23.Cases[cs.Id].HeldAt(g, HandoverCell.Loi)}/{expLoiG}");
                    if (tuMoi && pass > 0 && a23.G(g).ConGiao != row.G(g).ConGiao + (suaTo == null ? pass : 0))   // [PH1112D-TU-SUA-MOI rà độc lập L-6] đạt vào Đã làm chưa giao bên giao
                        fails.Add($"[PH1112D Đã làm chưa giao bên giao sai] PO{po} op{op} {desc}: {row.G(g).ConGiao}→{a23.G(g).ConGiao}");
                    if (tuMoi && pass > 0) Inc("ph1112d.form23.tumoi");
                    if (suaTo != null && giu && a23.Cases[cs.Id].HeldAt(g, HandoverCell.Xl) != row.Cases[cs.Id].HeldAt(g, HandoverCell.Xl))
                        fails.Add($"[N23 giao kèm mà còn giữ Tồn hàng lỗi đã xử lý] PO{po} op{op} {desc}");
                    break;
                }
                case "xnsua":   // [GC-SUA-TAI-CHO] KCS xác nhận (hàm thật ConfirmRepairAsync)
                {
                    var reps = db.HandoverRepairResults.List.Where(r => r.KhPlanDetailId == 1 && !r.IsVoided).ToList();
                    var wait = reps.Select(r => (r, w: r.QtyPass - db.HandoverRepairChecks.List.Where(c => c.HandoverRepairResultId == r.HandoverRepairResultId && !c.IsVoided).Sum(c => c.QtyOk + c.QtyNg)))
                                   .Where(x => x.w > 0).ToList();
                    if (!wait.Any()) { Inc("skip.xnsua"); continue; }
                    var (rp, w) = wait[rnd.Next(wait.Count)];
                    var over = rnd.NextDouble() < 0.1;
                    var tot = over ? w + 1 : rnd.Next(1, (int)w + 1);
                    var ngq = rnd.NextDouble() < 0.35 ? rnd.Next(0, (int)tot + 1) : 0;
                    var okq = tot - ngq;
                    var checker = Uid("KCS") == rp.CreatedBy ? 6 : Uid("KCS");
                    desc = $"xnsua #{rp.HandoverRepairResultId} {rp.GroupCode} dat={okq} loai={ngq} cho={w}";
                    var self = await svc.ConfirmRepairAsync(rp.HandoverRepairResultId, Math.Min(okq, w), 0, null, rp.CreatedBy);
                    if (self.Ok) fails.Add($"[KCS tự xác nhận hàng mình ghi] PO{po} op{op} {desc}");
                    var res = await svc.ConfirmRepairAsync(rp.HandoverRepairResultId, okq, ngq, null, checker);
                    ok = res.Ok; if (!ok) Inc("rej.xnsua");
                    if (over && ok) fails.Add($"[KCS xác nhận vượt số chờ] PO{po} op{op} {desc}");
                    if (over && !ok && !res.Error.Contains("Còn chờ")) fails.Add($"[KCS xác nhận vượt số chờ không bị trần chặn] PO{po} op{op} {desc}: {res.Error}");
                    if (!over && !ok && !res.Error.StartsWith("Không lưu")) fails.Add($"[KCS xác nhận trong số chờ bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                    break;
                }
                case "xlgiao":   // [SUA-XL-GIU][XL-VUOT-CHAN][XL-TRA-LAI 2026-11-10] phiếu từ ô Hàng lỗi đã xử lý: trả tiếp nơi phát hiện (ô XL) / trả lại (ô Hàng lỗi)
                {
                    var cands = new List<(string g, long id, decimal q)>();
                    foreach (var g0 in groups) foreach (var cs0 in row.CasesHeldAt(g0, HandoverCell.Xl)) cands.Add((g0, cs0.Id, cs0.HeldAt(g0, HandoverCell.Xl)));
                    if (!cands.Any()) { Inc("skip.xlgiao"); continue; }
                    var (g, cid, q) = cands[rnd.Next(cands.Count)];
                    var dg = db.NgCases.List.FirstOrDefault(v => v.NgCaseId == cid)?.DetectGroupCode;
                    var others = groups.Where(x => x != g).ToArray();
                    bool back = rnd.NextDouble() < 0.15;
                    var nsT = back ? FormHelp.XlNhomSua(db, cid, g) : new List<string>();
                    var to = !back && dg != null && dg != g && rnd.NextDouble() < 0.6 ? dg
                           : back && nsT.Count > 0 && rnd.NextDouble() < 0.6 ? nsT[rnd.Next(nsT.Count)] : others[rnd.Next(others.Length)];   // [XL-TRA-NHOMSUA] trả lại: phần lớn đúng nhóm sửa
                    var over = rnd.NextDouble() < 0.1;
                    var n = over ? q + 1 : rnd.Next(1, (int)q + 1);
                    var tc = back ? HandoverCell.Loi : HandoverCell.Xl;
                    bool vuot = !back && row.ApplyWorkflow && !FormHelp.XlDung(db, cid, g, to, HandoverLedgerService.HtspOnlyLamHo(row))   // [XL-HTSP-LAMHO]
                             || back && row.ApplyWorkflow && FormHelp.XlNhomSua(db, cid, g) is { Count: > 0 } nsX && !nsX.Contains(to);   // [XL-TRA-NHOMSUA] trả lại sai nhóm sửa
                    desc = $"xlgiao {g}->{to} vu={cid} q={n}/{q} o={tc} vuot={vuot} over={over}";
                    if (rnd.NextDouble() < 0.05)
                    {   // ô nhận sai (Hàng mới / Hàng sửa) → phải chặn
                        var bad = await svc.IssueByCellAsync(1, g, to, Math.Min(n, q), Uid(g), HandoverCell.Xl, false, rnd.NextDouble() < 0.5 ? HandoverCell.Moi : HandoverCell.Sua, ngCaseId: cid);
                        checks++;
                        if (bad.Ok) fails.Add($"[SUA-XL-GIU hàng đã sửa giao vào ô Hàng mới / Hàng sửa lọt] PO{po} op{op} {desc}");
                    }
                    var res = await svc.IssueByCellAsync(1, g, to, n, Uid(g), HandoverCell.Xl, false, tc, ngCaseId: cid);
                    ok = res.Ok;
                    checks++;
                    if (vuot) { Inc(ok ? "g15.xl.vuot.LOT" : "g15.xl.vuot.chan"); if (ok) fails.Add($"[XL-VUOT-CHAN giao vượt / ngược lọt] PO{po} op{op} {desc}"); }
                    else if (over) { if (ok) fails.Add($"[SUA-XL-GIU vượt trần lọt] PO{po} op{op} {desc}"); else if (!res.Error.Contains("tối đa")) fails.Add($"[SUA-XL-GIU vượt trần không bị trần chặn] PO{po} op{op} {desc}: {res.Error}"); }
                    else if (!ok && !res.Error.StartsWith("Không lưu")) fails.Add($"[SUA-XL-GIU giao hàng đã sửa trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                    if (ok && !back && FormHelp.Nguoc(g, to)) Inc("g16.xl.nguoc." + g + "." + to);   // [SUA-HO-TRA-NGUOC] độ phủ: trả ngược về nơi phát hiện
                    if (ok && !back && to == "GC" && row.ApplyWorkflow)
                    {   // [SUA-HO-TRA-NGUOC] rà độc lập L3: NC phiếu trả về Gia công = đáp án độc lập (FormHelp.ExpectGcBack)
                        checks++;
                        var tNc = db.HandoverTransactions.List.Last().ToNC; var eNc = FormHelp.ExpectGcBack(db, 1, cid);
                        if (!string.Equals(tNc, eNc, StringComparison.OrdinalIgnoreCase)) fails.Add($"[SUA-HO-TRA-NGUOC NC phiếu trả về Gia công ≠ đáp án] PO{po} op{op} {desc}: {tNc ?? "null"} ≠ {eNc ?? "null"}");
                        Inc("g16.xl.gc.nc." + (eNc == null ? "xong" : "cho"));
                    }
                    if (ok) Inc(back ? "g15.xl.tralai" : "g15.xl.giao." + to); else Inc("g15.xl.tuchoi." + (vuot ? "vuot" : over ? "tran" : "khac"));   // độ phủ
                    break;
                }
                case "bu":   // [KHACH-GUI-LAI 2026-11-11] Kho nhận phôi khách gửi bù (hàm thật ReceiveReplacementAsync) — đáp án độc lập đọc thẳng bảng
                {
                    var caseIds = db.NgCases.List.Where(v => v.KhPlanDetailId == 1).Select(v => v.NgCaseId).ToList();
                    var cands = caseIds.Where(c => BuOutOf(db, c) - BuOf(db, c) > 0).ToList();
                    bool zero = rnd.NextDouble() < 0.08 || !cands.Any();
                    var zeros = caseIds.Where(c => BuOutOf(db, c) - BuOf(db, c) <= 0).ToList();
                    long cid = !zero ? cands[rnd.Next(cands.Count)] : zeros.Count > 0 && rnd.NextDouble() < 0.7 ? zeros[rnd.Next(zeros.Count)] : 99999;
                    {   // [N19-BU-VU 2026-11-26] N19BU (mặc định 0.6) phần lượt bù đổi sang vụ đã qua Gia công nếu có (Random riêng — dãy rnd không đổi)
                        double nb = double.TryParse(Environment.GetEnvironmentVariable("N19BU"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var nbv) ? nbv : 0.6;
                        var quaC = !zero ? cands.Where(c => FormHelp.QuaGcDb(db, 1, c)).ToList() : new List<long>();
                        var rq = new Random(seed0 * 4231 + po * 13 + op);
                        if (quaC.Count > 0 && rq.NextDouble() < nb) { cid = quaC[rq.Next(quaC.Count)]; Inc("n19.bu.qua"); }
                    }
                    var cap = BuOutOf(db, cid) - BuOf(db, cid);
                    bool over = !zero && rnd.NextDouble() < 0.1;
                    var n = zero ? rnd.Next(1, 3) : over ? cap + rnd.Next(1, 3) : rnd.Next(1, (int)cap + 1);
                    desc = $"bu vu={cid} q={n} tran={cap} over={over} zero={zero}";
                    var con0 = row.G("KHO").ConGiao; var bu0 = row.Bu; var nRows = db.HandoverReplacements.List.Count;
                    var deny = await svc.ReceiveReplacementAsync(1, cid, n, null, FuzzPerm.GcOnlyUser(db));   // người có quyền nhưng chỉ Sửa Gia công (rà độc lập Gói 14 L5: uid 99 chỉ thử tài khoản không có)
                    checks++;
                    if (deny.Ok) fails.Add($"[KHACH-GUI-LAI người ngoài Kho nhận bù được] PO{po} op{op} {desc}");
                    var res = await svc.ReceiveReplacementAsync(1, cid, n, rnd.NextDouble() < 0.3 ? "PX-" + op : null, Uid("KHO"));
                    ok = res.Ok; checks++;
                    if (zero || over) { if (ok) fails.Add($"[KHACH-GUI-LAI bù vượt trần lọt] PO{po} op{op} {desc}"); else if (!res.Error.Contains("tối đa")) fails.Add($"[KHACH-GUI-LAI bù vượt không bị trần chặn] PO{po} op{op} {desc}: {res.Error}"); }
                    else if (!ok) fails.Add($"[KHACH-GUI-LAI bù trong trần bị từ chối] PO{po} op{op} {desc}: {res.Error}");
                    if (ok)
                    {
                        var r2 = (await led.GetLedgerForDetailAsync(1))!; checks++;
                        if (r2.G("KHO").ConGiao != con0 + n || r2.Bu != bu0 + n || db.HandoverReplacements.List.Count != nRows + 1)
                            fails.Add($"[KHACH-GUI-LAI bù không vào Kho phôi còn] PO{po} op{op} {desc}: phôi còn {con0}→{r2.G("KHO").ConGiao}, bù {bu0}→{r2.Bu}");
                    }
                    else if (db.HandoverReplacements.List.Count != nRows) fails.Add($"[KHACH-GUI-LAI bị chặn mà vẫn ghi] PO{po} op{op} {desc}");
                    Inc(ok ? "g14.bu.ok" : "g14.bu.chan." + (zero ? "zero" : over ? "over" : "khac"));
                    break;
                }
                case "kttloi":   // [KTT-PHOILOI 2026-11-12] Taro trả phôi lỗi (hàng đoạn đầu chuỗi chưa xong bộ Taro) về Kho — hàm thật IssueByCellAsync / SaveFormAsync
                {
                    var kr = HandoverLedgerService.KhoTaroRun(row)!;
                    var chuaD = KttChuaDoc(db);   // [KTT-PHOILOI] rà độc lập Gói 18 Thấp 3: Chưa làm bộ Taro đọc thẳng bảng
                    Inc(chuaD == null ? "ktt.chua.skip" : "ktt.chua.doc"); checks++;
                    if (chuaD != null && chuaD != (kr.Chua ?? 0)) fails.Add($"[KTT-PHOILOI Chưa làm bộ Taro ≠ đáp án đọc bảng] PO{po} op{op}: sổ {kr.Chua} ≠ {chuaD}");
                    var cap = Math.Max(0, Math.Min(chuaD ?? kr.Chua ?? 0, kr.Held));
                    bool over = rnd.NextDouble() < 0.08;
                    var q = over ? (int)cap + 1 : rnd.Next(1, (int)Math.Max(1, cap) + 1);
                    string? exp = null;
                    var to = rnd.NextDouble() < 0.92 ? "KHO" : new[] { "GC", "KCS", "PKG" }[rnd.Next(3)];
                    if (to != "KHO") exp = "chỉ trả về Kho";
                    int? cat = rnd.NextDouble() < 0.05 ? (rnd.NextDouble() < 0.5 ? null : 6) : rnd.Next(1, 6);
                    if (cat is null or 6) exp ??= "";
                    bool viaForm = rnd.NextDouble() < 0.5;
                    var preDocsK = FormHelp.Docs(db, 1); var preSigK = ChuoiHelp.LedgerSig(row);
                    desc = $"kttloi {(viaForm ? "form" : "phieu")} HTSP->{to} q={q} cap={cap} cat={cat} exp={exp}";
                    (bool Ok, string Error) r = viaForm
                        ? await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = 1, Group = "HTSP", UserId = Uid("HTSP"), Kind = HandoverForm.Loi, Pos = "LHKHO",
                                                                         Prev = true, Cause = "KHACH", Action = HandoverForm.AGiao, ToGroup = to, Qty = q, CatId = cat })
                        : await svc.IssueByCellAsync(1, "HTSP", to, q, Uid("HTSP"), HandoverCell.Loi, true, HandoverCell.Loi, HandoverLedgerService.VaoCode, null, null, null, cat);
                    ok = r.Ok; checks++;
                    Inc(ok ? "ktt.loi.ok" : "ktt.loi.rej");
                    if (ok && (over || exp != null)) fails.Add($"[KTT-PHOILOI lọt] PO{po} op{op} {desc}");
                    if (!ok && !over && exp == null) fails.Add($"[KTT-PHOILOI trong trần bị từ chối] PO{po} op{op} {desc}: {r.Error}");
                    if (!ok && exp is string ke && ke != "" && !over && !r.Error.Contains(ke)) fails.Add($"[KTT-PHOILOI chặn sai lời] PO{po} op{op} {desc}: cần \"{ke}\" · {r.Error}");
                    if (!ok && (FormHelp.Docs(db, 1) != preDocsK || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != preSigK)) fails.Add($"[KTT-PHOILOI bị chặn mà ghi dở] PO{po} op{op} {desc}");
                    if (ok)
                    {
                        var t = db.HandoverTransactions.List.Last();
                        var after = (await led.GetLedgerForDetailAsync(1))!;
                        checks++;
                        if (t.FromNC != HandoverLedgerService.VaoCode || t.ToGroupCode != "KHO" || t.Purpose != HandoverPurpose.NgReturn || t.QtyIssued != q)
                            fails.Add($"[KTT-PHOILOI phiếu ghi sai cột] PO{po} op{op} {desc}");
                        // đáp án độc lập (đọc 2 ảnh sổ trước / sau, không công thức): Chưa làm / NG đầu HTSP không đổi; Tồn giao theo NC −q; Kho Chờ nhận +q
                        checks++;
                        if (after.G("HTSP").ChuaLam != row.G("HTSP").ChuaLam || after.G("HTSP").NgDau != row.G("HTSP").NgDau
                            || after.G("HTSP").LamHoGiu != row.G("HTSP").LamHoGiu - q || after.G("KHO").ChoNhan != row.G("KHO").ChoNhan + q)
                            fails.Add($"[KTT-PHOILOI ô sổ sai đáp án] PO{po} op{op} {desc}: HTSP chưa làm {row.G("HTSP").ChuaLam}→{after.G("HTSP").ChuaLam} · tồn theo NC {row.G("HTSP").LamHoGiu}→{after.G("HTSP").LamHoGiu} · Kho chờ nhận {row.G("KHO").ChoNhan}→{after.G("KHO").ChoNhan}");
                    }
                    break;
                }
                case "bvgiao":   // [N19-BU-VU 2026-11-26] Kho → Gia công phôi bù theo mã vụ: đáp án độc lập trần = min(phôi bù vụ chờ giao (bảng), Kho phôi còn)
                {
                    var bv = FormHelp.BuVuDb(db, 1).Where(x => x.Value.Moi - x.Value.Giao > 0).ToList();
                    var (cid, mg) = bv[rnd.Next(bv.Count)];
                    var cho = mg.Moi - mg.Giao; var con = row.G("KHO").ConGiao;
                    var cap = Math.Min(cho, con);
                    bool over = rnd.NextDouble() < 0.15;
                    decimal q = over ? cap + rnd.Next(1, 3) : cap <= 0 ? 1 : rnd.Next(1, (int)cap + 1);
                    string? toCellB = rnd.NextDouble() < 0.1 ? HandoverCell.Moi : null;
                    desc = $"bvgiao vu={cid} q={q} cho={cho} con={con} cell={toCellB}";
                    var nTx = db.HandoverTransactions.List.Count;
                    var f = await svc.SaveFormAsync(new FormGiaoRequest { KhPlanDetailId = 1, Group = "KHO", UserId = Uid("KHO"), Kind = HandoverForm.Tot, Pos = "PHOI",
                        Action = HandoverForm.AGiao, ToGroup = "GC", Qty = q, CaseId = cid, ToCell = toCellB });
                    ok = f.Ok; checks++;
                    bool exp = q <= cap && q > 0 && toCellB == null;
                    if (ok != exp) fails.Add($"[N19-BU-VU giao bù theo vụ {(ok ? "lọt" : "bị chặn sai")}] PO{po} op{op} {desc}: {f.Error}");
                    if (ok)
                    {
                        var t = db.HandoverTransactions.List.Last(); checks++;
                        if (db.HandoverTransactions.List.Count != nTx + 1 || t.ToCell != HandoverCell.BuVu || t.NgCaseId != cid || t.QtyIssued != q || t.FromGroupCode != "KHO" || t.ToGroupCode != "GC")
                            fails.Add($"[N19-BU-VU phiếu bù theo vụ sai] PO{po} op{op} {desc}: #{t.HandoverTxId} {t.FromGroupCode}→{t.ToGroupCode} {t.ToCell} vụ {t.NgCaseId} {t.QtyIssued}");
                    }
                    else if (db.HandoverTransactions.List.Count != nTx) fails.Add($"[N19-BU-VU bị chặn mà vẫn ghi] PO{po} op{op} {desc}");
                    Inc(ok ? "n19.bvgiao.ok" : "n19.bvgiao.chan" + (toCellB != null ? ".o" : over ? ".vuot" : ".khac"));
                    break;
                }
                case "vbu":   // [KHACH-GUI-LAI 2026-11-11] huỷ phiếu khách gửi bù (hàm thật VoidReplacementAsync)
                {
                    var bs = db.HandoverReplacements.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided).ToList();
                    if (!bs.Any()) { Inc("skip.vbu"); continue; }
                    var b = bs[rnd.Next(bs.Count)];
                    var bid = b.ReplacementId; var by = b.ReceivedBy; var bq = b.Qty;
                    var con = row.G("KHO").ConGiao;
                    // [G14-KIEM-THEM 2026-11-12] đáp án độc lập: Kho phôi còn đọc THẲNG bảng (phôi + bù − phiếu Hàng mới Kho giao − báo phôi lỗi) khi PO chưa có
                    //   hàng về Kho / Kho sửa tại chỗ (đường đơn giản — luôn có ở đầu mỗi PO); lệch sổ = SAI. Đường phức tạp: dùng sổ (đếm g14.vbu.dapan.so).
                    //   Nguồn: CLAUDE (rà độc lập Gói 14 L5, sổ G14-KIEM-THEM); HÙNG 12/11 08:11 OK làm.
                    var conTb = KhoConFromTables(db);
                    if (conTb != null) { checks++; if (conTb.Value != con) fails.Add($"[G14-KIEM-THEM Kho phôi còn sổ ≠ bảng] PO{po} op{op}: sổ {con} ≠ bảng {conTb}"); con = conTb.Value; }
                    Inc(conTb != null ? "g14.vbu.dapan.bang" : "g14.vbu.dapan.so");
                    bool must = row.ApplyWorkflow && con - bq < 0;   // đáp án: phôi bù đã giao đi (Kho phôi còn không đủ) → K5 phải chặn
                    // [N19-BU-VU 2026-11-26] đáp án độc lập: phôi bù đã giao Gia công theo mã vụ nhiều hơn phần còn lại sau huỷ → chặn (ON: K5 "Không lưu" + gợi ý gỡ; OFF: lời riêng)
                    var bvMap = FormHelp.BuVuDb(db, 1);
                    bool mustBv = b.ReceivedAt >= HandoverLedgerService.BuVuFrom && bvMap.TryGetValue(b.NgCaseId, out var bvv) && bvv.Giao > bvv.Moi - bq;
                    if (mustBv) { must = row.ApplyWorkflow; Inc("n19.vbu.chan"); }
                    desc = $"vbu #{bid} vu={b.NgCaseId} q={bq} phoicon={con} phaichan={must}";
                    var deny = await svc.VoidReplacementAsync(bid, "huy thu", FuzzPerm.GcOnlyUser(db));   // chỉ Sửa Gia công, không phải người nhập (L5)
                    checks++;
                    if (deny.Ok) fails.Add($"[KHACH-GUI-LAI người ngoài Kho huỷ bù được] PO{po} op{op} {desc}");
                    var res = await svc.VoidReplacementAsync(bid, "huy thu", by);
                    ok = res.Ok; checks++;
                    if (must && ok) fails.Add($"[KHACH-GUI-LAI huỷ bù đã giao đi lọt K5] PO{po} op{op} {desc}");
                    if (mustBv && ok) fails.Add($"[N19-BU-VU huỷ phiếu bù khi phôi bù đã giao theo vụ lọt] PO{po} op{op} {desc}");
                    bool offBv = !row.ApplyWorkflow && mustBv && res.Error.Contains("Huỷ phiếu Kho → Gia công bù theo mã vụ trước");
                    if (!ok && !res.Error.StartsWith("Không lưu") && !offBv) fails.Add($"[KHACH-GUI-LAI huỷ bù bị từ chối lạ] PO{po} op{op} {desc}: {res.Error}");
                    if (ok) { var r2 = (await led.GetLedgerForDetailAsync(1))!; checks++; if (r2.G("KHO").ConGiao != con - bq) fails.Add($"[KHACH-GUI-LAI huỷ bù không trừ Kho phôi còn] PO{po} op{op} {desc}"); }
                    Inc(ok ? "g14.vbu.ok" : "g14.vbu.chan" + (must ? "" : ".tl"));
                    if (!ok && res.Error.StartsWith("Không lưu"))
                        await WhyCheck(db, svc, led, HandoverWhy.OpVoidBu(bid), new HashSet<string> { "U:" + bid },
                            async () => (await svc.VoidReplacementAsync(bid, "thu lai", by)).Ok, null, rnd, po, op, desc, res.Error, loop: true);
                    break;
                }
                case "vkqsua":   // [GC-SUA-TAI-CHO] huỷ Kết quả sửa
                {
                    var reps = db.HandoverRepairResults.List.Where(r => r.KhPlanDetailId == 1 && !r.IsVoided).ToList();
                    if (!reps.Any()) { Inc("skip.vkqsua"); continue; }
                    var rp = reps[rnd.Next(reps.Count)];
                    var rid = rp.HandoverRepairResultId; var by = rp.CreatedBy;
                    // [N17-KCS-BO 2026-11-23] dòng tự xác nhận (chứng từ mới) huỷ cùng Kết quả sửa; chỉ lần KCS bấm thật (chứng từ cũ) mới chặn huỷ
                    var hasAuto = db.HandoverRepairChecks.List.Any(c => c.HandoverRepairResultId == rid && !c.IsVoided && HandoverService.IsAutoCheck(c.CheckedBy, by, c.Notes));
                    var hasChk = db.HandoverRepairChecks.List.Any(c => c.HandoverRepairResultId == rid && !c.IsVoided && !HandoverService.IsAutoCheck(c.CheckedBy, by, c.Notes));
                    desc = $"vkqsua #{rid} {rp.GroupCode} {rp.SourceCell} dat={rp.QtyPass} khong={rp.QtyFail} coXN={hasChk} tuXN={hasAuto}";
                    var deny = await svc.VoidRepairResultAsync(rid, "huy thu", 99);
                    if (deny.Ok) fails.Add($"[Quyền huỷ Kết quả sửa] PO{po} op{op} {desc}");
                    var res = await svc.VoidRepairResultAsync(rid, "huy thu", by);
                    ok = res.Ok; if (!ok) Inc("rej.vkqsua");
                    if (hasChk && ok) fails.Add($"[Huỷ Kết quả sửa còn lần KCS xác nhận] PO{po} op{op} {desc}");
                    if (ok && db.HandoverRepairChecks.List.Any(c => c.HandoverRepairResultId == rid && !c.IsVoided)) fails.Add($"[N17 huỷ Kết quả sửa còn dòng xác nhận chưa huỷ] PO{po} op{op} {desc}");
                    if (!ok && hasAuto && db.HandoverRepairChecks.List.Any(c => c.HandoverRepairResultId == rid && c.IsVoided && HandoverService.IsAutoCheck(c.CheckedBy, by, c.Notes))) fails.Add($"[N17 huỷ bị chặn mà dòng tự xác nhận đã huỷ] PO{po} op{op} {desc}");
                    if (ok) Inc(hasAuto ? "n17.vkqsua.moi.ok" : "n17.vkqsua.cu.ok"); else if (hasAuto) Inc("n17.vkqsua.moi.chan");
                    if (!ok && res.Error.StartsWith("Không lưu"))
                        await WhyCheck(db, svc, led, HandoverWhy.OpVoidRepair(rid), new HashSet<string> { "K:" + rid },
                            async () => (await svc.VoidRepairResultAsync(rid, "thu lai", by)).Ok, null, rnd, po, op, desc, res.Error, loop: hasAuto);   // [N17-KCS-BO] có dòng tự xác nhận = huỷ chứng từ nguồn (K5 theo thời gian)
                    break;
                }
                case "vxnsua":   // [GC-SUA-TAI-CHO] huỷ lần KCS xác nhận
                {
                    var chks = db.HandoverRepairChecks.List.Where(c => !c.IsVoided && c.RepairResult != null && c.RepairResult.KhPlanDetailId == 1).ToList();
                    if (!chks.Any()) { Inc("skip.vxnsua"); continue; }
                    var ck = chks[rnd.Next(chks.Count)];
                    var cid = ck.HandoverRepairCheckId; var by = ck.CheckedBy;
                    var autoX = HandoverService.IsAutoCheck(ck.CheckedBy, ck.RepairResult.CreatedBy, ck.Notes);   // [N17-KCS-BO]
                    desc = $"vxnsua #{cid} (KQ #{ck.HandoverRepairResultId} {ck.RepairResult.GroupCode}) dat={ck.QtyOk} loai={ck.QtyNg} tu={autoX}";
                    if (autoX)
                    {   // [N17-KCS-BO 2026-11-23] dòng tự xác nhận không huỷ riêng — mọi người đều bị chặn, không đổi gì
                        var sigX = ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!);
                        var rx = await svc.VoidRepairCheckAsync(cid, "huy thu", rnd.NextDouble() < 0.5 ? by : 1);
                        checks++; Inc("n17.vxnsua.tu.chan");
                        if (rx.Ok || !rx.Error.Contains("không huỷ riêng") || ck.IsVoided || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != sigX)
                            fails.Add($"[N17 huỷ riêng dòng tự xác nhận không bị chặn đúng] PO{po} op{op} {desc}: {rx.Error}");
                        continue;
                    }
                    var deny = await svc.VoidRepairCheckAsync(cid, "huy thu", 99);
                    if (deny.Ok) fails.Add($"[Quyền huỷ KCS xác nhận] PO{po} op{op} {desc}");
                    var res = await svc.VoidRepairCheckAsync(cid, "huy thu", by);
                    ok = res.Ok; if (!ok) Inc("rej.vxnsua");
                    if (!ok && res.Error.StartsWith("Không lưu"))
                        await WhyCheck(db, svc, led, HandoverWhy.OpVoidRepairCheck(cid), new HashSet<string> { "X:" + cid },
                            async () => (await svc.VoidRepairCheckAsync(cid, "thu lai", by)).Ok, null, rnd, po, op, desc, res.Error, loop: true);
                    break;
                }
                case "vngrep":   // [GN-NG-AFTER] huỷ báo lỗi
                {
                    var bs = db.HandoverNgReports.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided).ToList();   // [CHUOI] chỉ PO 1
                    if (!bs.Any()) { Inc("skip.vngrep"); continue; }
                    var b = bs[rnd.Next(bs.Count)];
                    desc = $"vngrep #{b.HandoverNgReportId} {b.GroupCode} {b.SourceCell} {b.NC} q={b.Qty}";
                    var deny = await svc.VoidNgReportAsync(b.HandoverNgReportId, "huy thu", 99, groups.Where(x => x != b.GroupCode).ToList());
                    if (deny.Ok) fails.Add($"[Quyền huỷ báo lỗi] PO{po} op{op} người ngoài nhóm huỷ được báo lỗi #{b.HandoverNgReportId}");
                    var bid = b.HandoverNgReportId; var by = b.CreatedBy;
                    var res = await svc.VoidNgReportAsync(bid, "huy thu", by, new List<string>());
                    ok = res.Ok; if (!ok) Inc("rej.vngrep");
                    if (!ok && res.Error.StartsWith("Không lưu"))
                        await WhyCheck(db, svc, led, HandoverWhy.OpVoidNgRep(bid), new HashSet<string> { "B:" + bid },
                            async () => (await svc.VoidNgReportAsync(bid, "thu lai", by, new List<string>())).Ok, null, rnd, po, op, desc, res.Error);
                    break;
                }
                case "phoi":   // [KH-GUARD] Kho sửa SL phôi nhận (hàm thật KhoVatLieuService.SaveKhoInputAsync)
                {
                    var kRow = db.KhoVatLieus.List.First(x => x.PlanDetailId == 1 && x.IsActive);
                    var cur = kRow.SoLuongThucNhan ?? 0;
                    var nq = Math.Max(0, cur + rnd.Next(-12, 7));
                    if (nq == cur) { Inc("skip.phoi"); continue; }
                    desc = $"phoi {cur}->{nq}";
                    var kid = kRow.KhoVatLieuId;
                    var res = await kho.SaveKhoInputAsync(1, DateTime.Now, nq, null, null, null, null, null, "sua phoi", 1);
                    ok = res.Success; if (!ok) Inc("rej.phoi");
                    var after = db.KhoVatLieus.List.First(x => x.PlanDetailId == 1 && x.IsActive).SoLuongThucNhan ?? 0;
                    if (!ok && after != cur) fails.Add($"[Phôi không rollback] PO{po} op{op} {desc} còn {after}");
                    if (ok && after != nq) fails.Add($"[Phôi không lưu] PO{po} op{op} {desc} còn {after}");
                    if (!ok && !res.Error!.Contains("Không lưu")) fails.Add($"[Phôi lời báo lạ] PO{po} op{op} {res.Error}");
                    if (!ok && res.Error!.Contains("Không lưu"))
                        await WhyCheck(db, svc, led, HandoverWhy.OpSetPhoi(kid, nq), new HashSet<string>(),
                            async () => (await kho.SaveKhoInputAsync(1, DateTime.Now, nq, null, null, null, null, null, "thu lai", 1)).Success, null, rnd, po, op, desc, res.Error, loop: true);
                    break;
                }
                case "pmedit":   // [CHUOI] sửa Part Master giữa chừng bằng hàm thật: snapshot + sổ PO đang chạy KHÔNG được đổi
                {
                    var before = ChuoiHelp.LedgerSig(row);
                    var pmBefore = ChuoiHelp.Picture(db, pmId).Sig;
                    var what = await ChuoiHelp.MutateAsync(db, rnd, pmId);
                    desc = "pmedit " + what;
                    if (what == "bỏ qua") { Inc("skip.pmedit"); continue; }
                    if (what.StartsWith("bị chặn"))   // [PM-NC-DUP-SVC] mã chính trùng bị service chặn: Part Master + snapshot + sổ không đổi
                    {
                        Inc("pmedit.chan.matrung");
                        if (ChuoiHelp.Picture(db, pmId).Sig != pmBefore) fails.Add($"[Mã trùng bị chặn mà Part Master vẫn đổi] PO{po} op{op} {desc}");
                        if (ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != before) fails.Add($"[Mã trùng bị chặn mà sổ PO đổi] PO{po} op{op} {desc}");
                        if (ChuoiHelp.SnapPicture(db, 1).Sig != snapSig0) fails.Add($"[Mã trùng bị chặn mà snapshot PO đổi] PO{po} op{op} {desc}");
                        if (db.Database.Current != null) { fails.Add($"[Giao dịch treo] PO{po} op{op} {desc}"); db.Database.Current = null; }   // (rà độc lập K1: nhánh này continue trước chỗ kiểm chung)
                        continue;
                    }
                    if (ChuoiHelp.Picture(db, pmId).Sig == pmBefore) fails.Add($"[Sửa Part Master không có tác dụng] PO{po} op{op} {desc}");
                    if (ChuoiHelp.SnapPicture(db, 1).Sig != snapSig0) fails.Add($"[Sửa Part Master làm đổi snapshot PO] PO{po} op{op} {desc}");
                    var after = ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!);
                    if (after != before) fails.Add($"[Sửa Part Master làm đổi sổ PO] PO{po} op{op} {desc}\n   {before}\n   {after}");
                    // [K6-NOTRUN 30/10] như bấm "Lưu & Xác nhận OK": PO chưa chạy tự lấy quy trình mới (Master list mục 13)
                    if (Environment.GetEnvironmentVariable("AUTORT") != "0")
                    {
                        var rowB = (await led.GetLedgerForDetailAsync(1))!;
                        var pmF = db.PartMasters.List.First(x => x.PartId == pmId);   // như bấm "Lưu & Xác nhận OK"
                        pmF.IsPlanConfirmed = pmF.IsMachiningConfirmed = pmF.IsHtspConfirmed = pmF.IsKcsConfirmed = pmF.IsPkgConfirmed = true;
                        var ar = await new KhPlanService(db).AutoRefreshRoutesForPartAsync(pmId, 1, "fuzz luu part master");
                        if (ar.Any(r => r.Status == KhPlanService.AutoRouteResult.Error)) fails.Add($"[Tự cập nhật lỗi hệ thống] PO{po} op{op}: {string.Join("; ", ar.Where(r => r.Status == KhPlanService.AutoRouteResult.Error).Select(r => r.Note))}");
                        db.Fixup();
                        var a1 = ar.FirstOrDefault(r => r.KhPlanDetailId == 1);
                        var hasWts = db.WtsProductionLogs.List.Any(w => w.KhPlanDetailId == 1 && !w.IsVoided);
                        if (a1 != null && a1.Status == KhPlanService.AutoRouteResult.Updated)
                        {
                            Inc("pmedit.auto.upd");
                            if (hasWts) fails.Add($"[Tự cập nhật quy trình PO đã có WTS] PO{po} op{op} {desc}");
                            var dd = ChuoiHelp.Diff(db, 1, ChuoiHelp.Picture(db, pmId), pmId);
                            if (dd != null) fails.Add($"[Tự cập nhật: snapshot ≠ Part Master] PO{po} op{op} {desc}: {dd}");
                            var rowA = (await led.GetLedgerForDetailAsync(1))!;
                            var neg = HandoverLedgerService.NewNegatives(rowB, rowA);
                            if (!rowA.Balanced || neg.Any() || rowA.G("GC").ChuaLam != rowB.G("GC").ChuaLam || rowA.G("KHO").ConGiao != rowB.G("KHO").ConGiao || rowA.TonTong != rowB.TonTong
                                || rowA.G("HTSP").LamHoGiu != rowB.G("HTSP").LamHoGiu || rowA.G("HTSP").ChoNhan != rowB.G("HTSP").ChoNhan)   // [KHO-TARO-THANG] + hàng Kho giao thẳng Taro không trôi
                                fails.Add($"[Tự cập nhật làm đổi sổ PO] PO{po} op{op} {desc}: GC chưa {rowB.G("GC").ChuaLam}→{rowA.G("GC").ChuaLam} · Kho còn {rowB.G("KHO").ConGiao}→{rowA.G("KHO").ConGiao} · âm {string.Join(";", neg)}");
                            // [K6-NOTRUN] hàng đã cấp vào NC chỉ định không được trôi sang NC khác
                            foreach (var pin in db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.ToGroupCode == "GC" && !string.IsNullOrEmpty(t.ToNC)).Select(t => t.ToNC!).Distinct())
                            {
                                var sb = rowB.G("GC").Steps.FirstOrDefault(x => x.Pg == "GC" && x.Code == pin); var sa = rowA.G("GC").Steps.FirstOrDefault(x => x.Pg == "GC" && x.Code == pin);
                                if (sa == null || sa.IsExcluded || (sa.Waiting ?? 0) != (sb?.Waiting ?? 0))
                                    fails.Add($"[Tự cập nhật dời hàng NC {pin}] PO{po} op{op} {desc}: chờ {sb?.Waiting} → {sa?.Waiting}{(sa?.IsExcluded == true ? " (loại trừ)" : "")}");
                            }
                            snapSig0 = ChuoiHelp.SnapPicture(db, 1).Sig;
                            (ncs, codeOf) = ChuoiHelp.CodesFromSnapshot(db, 1);
                        }
                        else
                        {
                            Inc(a1?.Status == KhPlanService.AutoRouteResult.Same ? "pmedit.auto.same" : "pmedit.auto.kept");
                            if (ChuoiHelp.SnapPicture(db, 1).Sig != snapSig0) fails.Add($"[Tự cập nhật bị chặn mà snapshot vẫn đổi] PO{po} op{op} {desc}");
                        }
                        if (nbId > 0 && ar.Any(r => r.KhPlanDetailId == nbId && r.Status == KhPlanService.AutoRouteResult.Updated))
                            fails.Add($"[Tự cập nhật PO hàng xóm đã chạy] PO{po} op{op}");
                    }
                    ok = true;
                    break;
                }
                case "suaphieu":   // [N22-FUZZ 2026-11-25] Sửa phiếu (bên giao, phiếu chưa nhận) — hàm thật EditIssueAsync
                {
                    var ts = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status == "PENDING" && t.SourceReceiveId == null).ToList();
                    if (!ts.Any()) { Inc("skip.suaphieu"); continue; }
                    var t = ts[rnd.Next(ts.Count)];
                    bool blocked = HandoverService.EditIssueBlock(t.Purpose, t.SourceReceiveId, t.ToCell, t.Status, t.Receives.Any(r => !r.IsVoided), t.QtyClosed) != null;
                    var mode = rnd.Next(4);   // 0 giảm số · 1 tăng / giữ số · 2 đổi bộ phận nhận · 3 đổi loại lỗi
                    var nq = mode == 0 ? Math.Max(1, t.QtyIssued - rnd.Next(1, 4)) : mode == 1 ? t.QtyIssued + rnd.Next(0, 4) : t.QtyIssued;
                    var nto = mode == 2 ? All[rnd.Next(All.Count)] : t.ToGroupCode;
                    if (nto == t.FromGroupCode) nto = t.ToGroupCode;
                    int? ncat = null;
                    var cs0 = t.NgCaseId is long tc ? db.NgCases.List.FirstOrDefault(x => x.NgCaseId == tc) : null;
                    if (cs0 != null && (mode == 3 || t.Purpose == HandoverPurpose.NgReturn)) ncat = mode == 3 ? cs0.NgCategoryId % 5 + 1 : cs0.NgCategoryId;
                    if (mode == 3 && cs0 == null) nq = Math.Max(1, t.QtyIssued - 1);
                    desc = $"suaphieu #{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} {t.Purpose} {t.FromCell}->{t.ToCell} q={t.QtyIssued} → {nto} q={nq} cat={ncat}";
                    var sigB = ChuoiHelp.LedgerSig(row); var nT = db.HandoverTransactions.List.Count; var nC = db.NgCases.List.Count;
                    var catB = cs0?.NgCategoryId;
                    var deny = await svc.EditIssueAsync(t.HandoverTxId, nto, nq, ncat, t.ToNC, t.Notes, "sua thu", 99);
                    checks++;
                    if (deny.Ok) fails.Add($"[N22 Quyền] PO{po} op{op} người không có tài khoản sửa được phiếu — {desc}");
                    var res = await svc.EditIssueAsync(t.HandoverTxId, nto, nq, ncat, t.ToNC, t.Notes, "sua thu", t.IssuedBy);
                    ok = res.Ok;
                    var tNow = db.HandoverTransactions.List.First(x => x.HandoverTxId == t.HandoverTxId);
                    if (ok)
                    {
                        Inc("n22.suaphieu.ok." + mode);
                        var nt = db.HandoverTransactions.List.OrderBy(x => x.HandoverTxId).Last();
                        if (blocked) fails.Add($"[N22 Sửa phiếu lọt khi không được sửa] PO{po} op{op} {desc}");
                        if (!tNow.IsVoided || nt.HandoverTxId == t.HandoverTxId || nt.QtyIssued != nq || nt.ToGroupCode != nto || nt.Purpose != t.Purpose || nt.FromCell != t.FromCell
                            || (t.NgCaseId != null && nt.NgCaseId != t.NgCaseId) || db.NgCases.List.Count != nC)
                            fails.Add($"[N22 Sửa phiếu ghi sai chứng từ] PO{po} op{op} {desc} → cũ void={tNow.IsVoided} mới #{nt.HandoverTxId} {nt.ToGroupCode} q={nt.QtyIssued} vụ {nt.NgCaseId} (vụ {nC}→{db.NgCases.List.Count})");
                        if (ncat != null && cs0!.NgCategoryId != ncat) fails.Add($"[N22 Sửa phiếu không đổi loại lỗi] PO{po} op{op} {desc}");
                    }
                    else
                    {
                        Inc("n22.suaphieu.chan");
                        if (tNow.IsVoided || db.HandoverTransactions.List.Count != nT || db.NgCases.List.Count != nC || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != sigB || cs0?.NgCategoryId != catB)
                            fails.Add($"[N22 Sửa phiếu bị chặn mà đã ghi] PO{po} op{op} {desc}: {res.Error}");
                        // đáp án độc lập: phiếu chưa nhận, chỉ GIẢM số (cùng bên nhận, không đổi loại lỗi) → luôn lưu được (bên nhận chưa dùng, bên giao lấy lại hàng)
                        if (!blocked && mode == 0 && nq < t.QtyIssued && res.Error != HandoverService.N22NoChangeMsg)
                            fails.Add($"[N22 Sửa phiếu giảm số bị chặn oan] PO{po} op{op} {desc}: {res.Error}");
                    }
                    break;
                }
                case "suanhan":   // [N22-FUZZ 2026-11-25] Sửa lần nhận — hàm thật EditReceiveAsync; đáp án độc lập: đã dùng sau lần nhận / vượt số giao / giảm NG dưới phần đã được nhận
                {
                    var rs = db.HandoverReceives.List.Where(r => !r.IsVoided && r.Transaction.KhPlanDetailId == 1 && !r.Transaction.IsVoided
                                                             && !HandoverPurpose.IsOut(r.Transaction.Purpose)).ToList();
                    if (!rs.Any()) { Inc("skip.suanhan"); continue; }
                    // 70%: chọn lần nhận bên nhận CHƯA dùng (đường sửa được) — tránh hầu hết lượt rơi vào "đã dùng" (bị chặn)
                    string PgN(string pg) => pg switch { "TARO" or "BAVIA" or "WASHING" => "HTSP", _ => pg };
                    bool UsedR(HandoverReceive r)
                    {
                        var rt = HandoverService.N22Root(r.Notes) ?? r.ReceiveId;
                        var at = r.Transaction.Receives.Where(x => !x.IsVoided && (x.ReceiveId == r.ReceiveId || HandoverService.N22Root(x.Notes) == rt)).Min(x => x.ReceivedAt);
                        var gg = r.Transaction.ToGroupCode;
                        return db.WtsProductionLogs.List.Any(w => w.KhPlanDetailId == 1 && !w.IsVoided && PgN(w.ProcessGroup) == gg && w.CreatedAt > at)
                            || db.HandoverTransactions.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.FromGroupCode == gg && x.SourceReceiveId == null && x.IssuedAt > at)
                            || db.HandoverNgReports.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.GroupCode == gg && x.CreatedAt > at)
                            || db.HandoverRepairResults.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.GroupCode == gg && x.CreatedAt > at);
                    }
                    var free = rs.Where(r => !UsedR(r)).ToList();
                    var r0 = free.Any() && rnd.NextDouble() < 0.7 ? free[rnd.Next(free.Count)] : rs[rnd.Next(rs.Count)];
                    var tx = r0.Transaction;
                    var root = HandoverService.N22Root(r0.Notes) ?? r0.ReceiveId;
                    var grp = tx.Receives.Where(x => !x.IsVoided && (x.ReceiveId == r0.ReceiveId || HandoverService.N22Root(x.Notes) == root)).ToList();
                    decimal o0 = grp.Sum(x => x.QtyOk), g0 = grp.Sum(x => x.QtyNg);
                    var eff = r0.ToCell ?? (tx.SourceReceiveId != null ? HandoverCell.Loi : HandoverCell.IsReceiveCell(HandoverCell.DesigOf(tx.ToCell)) ? HandoverCell.DesigOf(tx.ToCell) : null);
                    decimal nOk = o0, nNg = g0;
                    var mode = rnd.Next(5);   // 0 chuyển 1 OK → NG · 1 chuyển 1 NG → OK · 2 giảm OK · 3 tăng OK · 4 tăng NG (rà độc lập T4)
                    if (mode == 0 && o0 > 0) { nOk--; nNg++; } else if (mode == 1 && g0 > 0) { nOk++; nNg--; } else if (mode == 2 && o0 > 1) nOk--; else if (mode == 4) nNg++; else nOk++;
                    if (eff == HandoverCell.Loi) { nNg += nOk; nOk = 0; }
                    if (eff == HandoverCell.Sua) { nOk += nNg; nNg = 0; }
                    bool bvTx = HandoverCell.IsBuVu(tx.ToCell);   // [N19-BU-VU 2026-11-26] phiếu bù theo mã vụ: mang vụ nhưng KHÔNG chở vụ — NG lúc nhận = vụ mới (cần loại lỗi). Trạm kiem 26/11 20:06 loi_loaitru seed 12258 PO5
                    bool needCat = eff != HandoverCell.Loi && eff != HandoverCell.Sua && nNg > 0 && grp.All(x => x.NgCaseId == null) && (tx.NgCaseId == null || bvTx) && tx.SourceReceiveId == null;
                    desc = $"suanhan #{r0.ReceiveId} (nhóm {grp.Count}) phiếu #{tx.HandoverTxId} {tx.FromGroupCode}->{tx.ToGroupCode} ô {eff} {o0}+{g0} → {nOk}+{nNg}";
                    // đáp án độc lập
                    var at0 = grp.Min(x => x.ReceivedAt); var gT = tx.ToGroupCode;
                    string PgG(string pg) => pg switch { "TARO" or "BAVIA" or "WASHING" => "HTSP", _ => pg };
                    bool used = db.WtsProductionLogs.List.Any(w => w.KhPlanDetailId == 1 && !w.IsVoided && PgG(w.ProcessGroup) == gT && w.CreatedAt > at0)
                             || db.HandoverTransactions.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.FromGroupCode == gT && x.SourceReceiveId == null && x.IssuedAt > at0)
                             || db.HandoverNgReports.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.GroupCode == gT && x.CreatedAt > at0)
                             || db.HandoverRepairResults.List.Any(x => x.KhPlanDetailId == 1 && !x.IsVoided && x.GroupCode == gT && x.CreatedAt > at0);
                    var others = tx.Receives.Where(x => !x.IsVoided && !grp.Contains(x)).Sum(x => x.QtyOk + x.QtyNg);
                    bool over = nOk + nNg > tx.QtyIssued - others;
                    var grpIds = grp.Select(x => (long?)x.ReceiveId).ToHashSet();
                    var backsB = db.HandoverTransactions.List.Where(x => !x.IsVoided && grpIds.Contains(x.SourceReceiveId)).ToList();
                    HandoverService.TuLapPhieuTraNg = false;   // [TH23-KN] sửa lần nhận chạy như phần mềm
                    bool knG = eff != HandoverCell.Loi && eff != HandoverCell.Sua && backsB.Count == 0 && at0 >= HandoverLedgerService.KnFrom;   // [TH23-KN] nhóm lần nhận kiểu mới: không phiếu trả, giảm NG tự do (K5 chặn nếu bên giao đã xử lý)
                    if (knG) desc += " KN";
                    decimal keptNg = knG ? 0m : grp.Where(x => x.QtyNg > 0).Sum(x => backsB.FirstOrDefault(b => b.SourceReceiveId == x.ReceiveId) is { } b
                                        ? (b.Receives.Any(z => !z.IsVoided) || (b.QtyClosed ?? 0) > 0 ? x.QtyNg : 0m) : x.QtyNg);
                    bool belowKept = eff != HandoverCell.Loi && eff != HandoverCell.Sua && nNg < g0 && nNg < keptNg;
                    bool same = nOk == o0 && nNg == g0;
                    var sigB = ChuoiHelp.LedgerSig(row); var nR = db.HandoverReceives.List.Count; var nT = db.HandoverTransactions.List.Count;
                    var deny = await svc.EditReceiveAsync(r0.ReceiveId, nOk, nNg, needCat ? 2 : null, "sua thu", 99);
                    checks++;
                    if (deny.Ok) fails.Add($"[N22 Quyền] PO{po} op{op} người không có tài khoản sửa được lần nhận — {desc}");
                    if (gT != "GC" && r0.ReceivedBy != FuzzPerm.GcOnlyId)   // [rà độc lập T4] người CÓ tài khoản, chỉ quyền Sửa Gia công
                    {
                        var deny2 = await svc.EditReceiveAsync(r0.ReceiveId, nOk, nNg, needCat ? 2 : null, "sua thu", FuzzPerm.GcOnlyUser(db));
                        if (deny2.Ok) fails.Add($"[N22 Quyền] PO{po} op{op} người chỉ có quyền Gia công sửa được lần nhận của {gT} — {desc}");
                    }
                    var caseB = grp.Select(x => x.NgCaseId).FirstOrDefault(x => x != null) ?? (tx.SourceReceiveId != null || (tx.NgCaseId != null && !bvTx) ? tx.NgCaseId : null);   // [N19-BU-VU] phiếu bù: NG thêm = vụ mới
                    var backsSnap = backsB.Select(b => (b.HandoverTxId, b.QtyIssued)).ToList();
                    var res = await svc.EditReceiveAsync(r0.ReceiveId, nOk, nNg, needCat ? 2 : null, "sua thu", Uid(gT));
                    ok = res.Ok;
                    // [N22-FUZZ 2026-11-25] kiem trạm 23:16 thuong seed 22173 PO4: đáp án chưa biết 2 luật rà độc lập L2 / L1 → báo "chặn oan"
                    bool closedLess = (tx.QtyClosed ?? 0) > 0 && nOk + nNg < o0 + g0;   // L2: phiếu đã Huỷ phần chưa nhận không giảm tổng nhận
                    bool kcsTfc = row.ApplyWorkflow && tx.SourceReceiveId == null && nOk > 0 && row.TxFromCell.TryGetValue(tx.HandoverTxId, out var tfcB)
                                  && tfcB is HandoverCell.Loi or HandoverCell.Sua && (eff ?? (tx.Purpose is string ppB ? HandoverCell.ReceiveCellOf(ppB) : null)) is HandoverCell.Xl or HandoverCell.Moi;   // L1 [SUA-QUA-KCS] lúc nhận
                    if (closedLess) Inc("n22.suanhan.closed"); if (kcsTfc) Inc("n22.suanhan.kcs");
                    var mustFail = same || over || belowKept || (used && row.ApplyWorkflow) || closedLess || kcsTfc;
                    if (ok)
                    {
                        Inc("n22.suanhan.ok" + (used ? ".off" : ""));
                        if (mustFail) fails.Add($"[N22 Sửa lần nhận lọt] PO{po} op{op} {desc} (đã dùng {used} vượt {over} dưới phần đã nhận {belowKept} không đổi {same} đã đóng {closedLess} KCS {kcsTfc})");
                        var act = db.HandoverReceives.List.Where(x => x.HandoverTxId == tx.HandoverTxId && !x.IsVoided && HandoverService.N22Root(x.Notes) == root).ToList();
                        var backs = db.HandoverTransactions.List.Where(x => !x.IsVoided && act.Select(a => (long?)a.ReceiveId).Contains(x.SourceReceiveId)).ToList();
                        if (act.Sum(x => x.QtyOk) != nOk || act.Sum(x => x.QtyNg) != nNg || grp.Any(x => !x.IsVoided) || act.Any(x => x.ReceivedAt != at0)
                            || act.Any(a => backs.Count(b => b.SourceReceiveId == a.ReceiveId) > 1)
                            || (eff != HandoverCell.Loi && eff != HandoverCell.Sua && backs.Sum(b => b.QtyIssued + (b.QtyClosed ?? 0)) != (knG ? 0 : nNg)))   // [TH23-KN] kiểu mới: không phiếu trả
                            fails.Add($"[N22 Sửa lần nhận ghi sai chứng từ] PO{po} op{op} {desc} → {string.Join(",", act.Select(a => $"#{a.ReceiveId}:{a.QtyOk}+{a.QtyNg}"))} trả {string.Join(",", backs.Select(b => $"#{b.HandoverTxId}:{b.QtyIssued}"))}");
                        if (used && !res.Error.Contains("Workflow OFF")) fails.Add($"[N22 Sửa lần nhận OFF thiếu cảnh báo] PO{po} op{op} {desc}");
                        // [rà độc lập T4] cùng vụ; NG tăng → phiếu trả cũ còn nguyên (không huỷ, số giữ)
                        if (caseB != null && act.Any(a => a.QtyNg > 0 && a.NgCaseId != caseB)) fails.Add($"[N22 Sửa lần nhận đổi vụ] PO{po} op{op} {desc}");
                        if (caseB != null && backs.Any(b => b.NgCaseId != caseB)) fails.Add($"[N22 phiếu trả không cùng vụ] PO{po} op{op} {desc}");
                        if (nNg >= g0 && backsSnap.Any(b => db.HandoverTransactions.List.First(x => x.HandoverTxId == b.HandoverTxId) is var bx && (bx.IsVoided || bx.QtyIssued != b.QtyIssued)))
                            fails.Add($"[N22 NG tăng mà phiếu trả cũ bị đổi / huỷ] PO{po} op{op} {desc}");
                        Inc("n22.suanhan.mode" + mode);
                    }
                    else
                    {
                        Inc("n22.suanhan.chan");
                        if (db.HandoverReceives.List.Count != nR || db.HandoverTransactions.List.Count != nT || grp.Any(x => x.IsVoided) || ChuoiHelp.LedgerSig((await led.GetLedgerForDetailAsync(1))!) != sigB)
                            fails.Add($"[N22 Sửa lần nhận bị chặn mà đã ghi] PO{po} op{op} {desc}: {res.Error}");
                        if (!mustFail && !res.Error.StartsWith("Không lưu")) fails.Add($"[N22 Sửa lần nhận chặn oan] PO{po} op{op} {desc}: {res.Error}");
                        if (!mustFail && res.Error.StartsWith("Không lưu")) Inc("n22.suanhan.k5");
                        if (used && row.ApplyWorkflow && !same && !over && !res.Error.Contains("Không sửa lần nhận được")) Inc("n22.suanhan.chan.khac");
                    }
                    break;
                }
                case "doiloai":   // [N22-FUZZ 2026-11-25] Đổi loại lỗi (nút ở Lịch sử) — hàm thật ChangeCaseCategoryAsync; đáp án độc lập N22Moved
                {
                    var cs = db.NgCases.List.Where(c => c.KhPlanDetailId == 1).ToList();
                    if (!cs.Any()) { Inc("skip.doiloai"); continue; }
                    var c = cs[rnd.Next(cs.Count)];
                    var nc = c.NgCategoryId % 5 + 1;
                    var moved = N22Moved(db, c.NgCaseId);
                    desc = $"doiloai {NgCaseNo.Format(c.NgCaseId)} {c.NgCategoryId} → {nc} (đã có bên nhận nhận / ra / sửa: {moved})";
                    var b0 = c.NgCategoryId;
                    var res = await svc.ChangeCaseCategoryAsync(c.NgCaseId, nc, "doi thu", c.CreatedBy);
                    ok = res.Ok; checks++;
                    bool expOk = !moved || !row.ApplyWorkflow;
                    if (ok != expOk) fails.Add($"[N22 Đổi loại lỗi {(ok ? "lọt" : "chặn oan")}] PO{po} op{op} {desc}: {res.Error}");
                    if (ok && c.NgCategoryId != nc) fails.Add($"[N22 Đổi loại lỗi báo được mà không đổi] PO{po} op{op} {desc}");
                    if (!ok && c.NgCategoryId != b0) fails.Add($"[N22 Đổi loại lỗi bị chặn mà đã đổi] PO{po} op{op} {desc}");
                    if (ok && moved && !res.Error.Contains("áp cho CẢ vụ")) fails.Add($"[N22 Đổi loại lỗi OFF thiếu cảnh báo] PO{po} op{op} {desc}");
                    if (ok && !db.KhPlanDetailChangeLogs.List.Any(l => l.FieldName == HandoverService.CatLogField(c.NgCaseId) && l.NewValue == db.NgCategories.List.First(x => x.NgCategoryId == nc).Label))
                        fails.Add($"[N22 Đổi loại lỗi không ghi lịch sử] PO{po} op{op} {desc}");
                    Inc("n22.doiloai." + (ok ? "ok" : "chan"));
                    break;
                }
                case "close":
                {
#if NEWAPI
                    var ts = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Status == "PARTIAL").ToList();   // [CHUOI] chỉ PO 1
                    if (!ts.Any()) { Inc("skip.close"); continue; }
                    var t = ts[rnd.Next(ts.Count)];
                    desc = $"close #{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} issued={t.QtyIssued} auto={t.SourceReceiveId}";
                    var closedBefore = t.QtyClosed ?? 0;   // rà độc lập T1: đọc TRƯỚC khi gọi (đối tượng EF giả bị sửa tại chỗ)
                    var deny = await svc.CloseRemainderAsync(t.HandoverTxId, "huy phan con", 99, groups.Where(x => x != t.FromGroupCode).ToList());
                    if (deny.Ok) fails.Add($"[Quyền] PO{po} op{op} người ngoài nhóm giao huỷ được phần chưa nhận #{t.HandoverTxId}");
                    var res = await svc.CloseRemainderAsync(t.HandoverTxId, "huy phan con", Uid(t.FromGroupCode), new List<string> { t.FromGroupCode });
                    ok = res.Ok; if (!ok) Inc("rej.close");
                    // [K5-CLOSE-NHIEU 2026-11-06] ĐÃ SỬA (bảng HandoverTxCloses, mỗi lần huỷ 1 dòng): bỏ đếm riêng ghinhan.K5-CLOSE-NHIEU → bị chặn thì
                    //   kiểm như mọi thao tác (lời khuyên phải gỡ được). Huỷ lần ≥ 2 đếm riêng để biết fuzz có đi qua đường này.
                    if (closedBefore > 0) Inc(ok ? "close.lan2.ok" : "close.lan2.rej");
                    // rà độc lập T1: fuzz gần như không tự đi qua "huỷ nhiều lần" → 35%: huỷ 1 lần nhận (không NG) của phiếu vừa đóng rồi huỷ phần chưa nhận lần nữa
                    if (ok && t.SourceReceiveId == null && rnd.NextDouble() < 0.35)
                    {
                        db.Fixup();
                        var rv = t.Receives.Where(x => !x.IsVoided && x.QtyNg == 0).OrderBy(_ => rnd.Next()).FirstOrDefault();
                        if (rv != null && t.Receives.Count(x => !x.IsVoided) >= 2)
                        {
                            var vr2 = await svc.VoidReceiveAsync(rv.ReceiveId, "nhan nham", Uid(t.ToGroupCode), All);
                            db.Fixup();
                            if (vr2.Ok)
                            {
                                var tid2 = t.HandoverTxId; var fg2 = t.FromGroupCode;
                                var c2 = await svc.CloseRemainderAsync(tid2, "huy lan nua", Uid(fg2), new List<string> { fg2 });
                                Inc(c2.Ok ? "close.chuoi.ok" : "close.chuoi.rej");
                                if (!c2.Ok && c2.Error.StartsWith("Không lưu"))
                                    await WhyCheck(db, svc, led, HandoverWhy.OpCloseRemainder(tid2), new HashSet<string> { "T:" + tid2 },
                                        async () => (await svc.CloseRemainderAsync(tid2, "thu lai", Uid(fg2), All)).Ok, null, rnd, po, op, desc + " (huỷ lần 2)", c2.Error, loop: true);
                                desc += " +vrecv +close2";
                            }
                        }
                    }
                    if (!ok && res.Error.StartsWith("Không lưu"))
                    {
                        var tid = t.HandoverTxId; var fg = t.FromGroupCode;
                        await WhyCheck(db, svc, led, HandoverWhy.OpCloseRemainder(tid), new HashSet<string> { "T:" + tid },
                            async () => (await svc.CloseRemainderAsync(tid, "thu lai", Uid(fg), All)).Ok, null, rnd, po, op, desc, res.Error, loop: true);
                    }
                    if (ok && t.SourceReceiveId != null) fails.Add($"[Đóng phiếu tự lập] PO{po} op{op} #{t.HandoverTxId}");
#else
                    Inc("skip.close"); continue;
#endif
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            fails.Add($"[EXCEPTION] PO{po} op{op} {desc}: {ex.GetType().Name} {ex.Message}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}");
            continue;
        }
        if (db.Database.Current != null) { fails.Add($"[Giao dịch treo] PO{po} op{op} {desc}"); db.Database.Current = null; }
        if (!ok) continue;
        Inc("ok." + kind);
    if (Environment.GetEnvironmentVariable("TRACEPO") == po.ToString()) Console.WriteLine($"   [TRACE] op{op} {desc}");   // [FIX-1028] in từng thao tác thành công của 1 PO để tái hiện lỗi
        await CheckAll(db, led, po, op, desc);
        if (whyAll) await WhyAllCheck(db, led, po, op, desc);   // [H10] WHYALL=1: thử tìm đường gỡ cho MỌI lần nhận / phiếu (chỉ tính trên bản sao, không ghi)
        if (chuoi)
        {   // [CHUOI] snapshot PO đang chạy không đổi; PO hàng xóm cùng phiếu KH: sổ + số chứng từ y nguyên; chứng từ mới chỉ thuộc PO 1
            checks++;
            if (ChuoiHelp.SnapPicture(db, 1).Sig != snapSig0) fails.Add($"[Snapshot PO đổi giữa chừng] PO{po} op{op} sau «{desc}»");
            if (nbId > 0)
            {
                checks++;
                var nbRow = (await led.GetLedgerForDetailAsync(nbId))!;
                if (ChuoiHelp.LedgerSig(nbRow) != sigNb) fails.Add($"[Sổ PO hàng xóm đổi] PO{po} op{op} sau «{desc}»: {ChuoiHelp.LedgerSig(nbRow)} ≠ {sigNb}");
                checks++;
                var nbNow = db.HandoverTransactions.List.Count(t => t.KhPlanDetailId == nbId) + db.HandoverReceives.List.Count(r => r.Transaction.KhPlanDetailId == nbId) + db.WtsProductionLogs.List.Count(w => w.KhPlanDetailId == nbId) + db.NgCases.List.Count(x => x.KhPlanDetailId == nbId) + db.HandoverNgReports.List.Count(b => b.KhPlanDetailId == nbId);
                if (nbNow != nbDocs) fails.Add($"[Chứng từ lẫn sang PO hàng xóm] PO{po} op{op} sau «{desc}»: {nbNow} ≠ {nbDocs}");
                checks++;
                if (db.HandoverNgReports.List.Any(b => b.KhPlanDetailId != 1) || db.NgCases.List.Any(c => c.KhPlanDetailId != 1 && c.KhPlanDetailId != nbId))
                    fails.Add($"[Báo lỗi / vụ lỗi sai PO] PO{po} op{op} sau «{desc}»");
            }
        }
    }
    // [FUZZ-UX] 27/10/2026: báo tiến độ ~5 giây một lần + khi xong, để biết tool đang chạy (không đổi phép kiểm nào)
    var poDone = po - startPo + 1;
    if (poDone == poCount || swProg.Elapsed.TotalSeconds - lastProg >= 5)
    {
        lastProg = swProg.Elapsed.TotalSeconds;
        var conLai = poDone < poCount ? $" · còn khoảng {lastProg / poDone * (poCount - poDone):0} giây" : "";
        Console.WriteLine($"  đã chạy {poDone}/{poCount} PO · sai {fails.Count} · {lastProg:0} giây{conLai}");
    }
}

Console.WriteLine($"PO: {poCount} · thao tác/PO: {opsPerPo} · seed {seed0}");
if (whyMs.Any()) Console.WriteLine($"  [GN-WHY] tìm gốc rễ: {whyMs.Count} lần · trung bình {whyMs.Average():0.0} ms · lâu nhất {whyMs.Max():0.0} ms · số lần tính sổ TB {whyComputes.Average():0.0} / lớn nhất {whyComputes.Max()}");
foreach (var m in whyMiss) Console.WriteLine("  [GN-WHY chưa lần ra hết] " + m);
if (whyAll) Console.WriteLine($"  [H10] thử huỷ mọi lần nhận: gỡ được {(stats.TryGetValue("h10.ok", out var h1) ? h1 : 0)} · hết trần tìm nhưng có đường {(stats.TryGetValue("h10.hettran", out var h2) ? h2 : 0)} (dài nhất {h10MaxSteps} bước) · kẹt {(stats.TryGetValue("h10.ket", out var h3) ? h3 : 0)}");
foreach (var kv in stats.OrderBy(k => k.Key)) Console.WriteLine($"  {kv.Key,-20} {kv.Value}");
Console.WriteLine($"Phép kiểm: {checks}");
// [ISO-FIX 2026-10-31] Chạy ngẫu nhiên cũng kiểm: không hàm nào của phần mềm xin giao dịch Serializable (rò qua kết nối pool trên SQL thật)
Console.WriteLine($"Giao dịch: mặc định {Microsoft.EntityFrameworkCore.DatabaseFacade.IsoDefault} · Serializable {Microsoft.EntityFrameworkCore.DatabaseFacade.IsoSerializable} · mức khác {Microsoft.EntityFrameworkCore.DatabaseFacade.IsoOther}");
if (Microsoft.EntityFrameworkCore.DatabaseFacade.IsoSerializable + Microsoft.EntityFrameworkCore.DatabaseFacade.IsoOther > 0)
    fails.Add($"[ISO-FIX giao dịch xin mức cô lập riêng] Serializable {Microsoft.EntityFrameworkCore.DatabaseFacade.IsoSerializable} · khác {Microsoft.EntityFrameworkCore.DatabaseFacade.IsoOther}");
var groupsFail = fails.GroupBy(f => f.Split(']')[0] + "]").ToList();
Console.WriteLine($"SAI: {fails.Count}");
foreach (var g in groupsFail) { Console.WriteLine($"  {g.Key} × {g.Count()}"); foreach (var f in g.Take(3)) Console.WriteLine("     " + f); }
return fails.Count == 0 ? 0 : 1;

async Task CheckAll(AppDbContext db, HandoverLedgerService led, int po, int op, string desc)
{
    var row = (await led.GetLedgerForDetailAsync(1))!;
    void F(string tag, string msg) => fails.Add($"[{tag}] PO{po} op{op} sau «{desc}»: {msg}");
    checks++;
    if (!row.Balanced) F("Lệch cân PO", $"Phôi {row.Phoi} + bù {row.Bu} ≠ {row.BalanceExplain.Result}");
    checks++; foreach (var x in HienCheck.Bad(row)) F("XL-TU-SUA-HIEN số hiển thị", x);   // [XL-TU-SUA-HIEN 2026-12-11] Hiện Nhận − Hiện Giao = Nhận − Giao, ô hiện không âm, diễn giải = bảng
    {   // [N18-TRAVE 2026-11-25] đáp án độc lập đọc thẳng bảng (Cách Y): phiếu ô chỉ định LOIV chỉ là "Gửi sửa" từ ô Hàng lỗi, mang vụ; cột Hàng sửa trả về chưa đạt
        //   của mỗi nhóm = Σ lần nhận (còn hiệu lực, vào ô Hàng lỗi) của phiếu LOIV tới nhóm đó; bên sửa Nhận · Hàng lỗi không âm; Tồn hàng lỗi = Σ vụ giữ ô Hàng lỗi.
        var txTv = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.ToCell == HandoverCell.LoiVe).ToList();
        foreach (var t in txTv)
        {
            checks++;
            if (t.Purpose != HandoverPurpose.RepairSend || t.FromCell != HandoverCell.Loi || t.SourceReceiveId != null)   // rà độc lập L3: vụ 0 (hàng lỗi cũ chưa mã) cũng tự trả được — không đòi NgCaseId
                F("N18 phiếu LOIV sai kiểu", $"#{t.HandoverTxId} {t.Purpose} {t.FromCell} vụ {t.NgCaseId}");
        }
        foreach (var g in row.Groups.Values)
        {
            checks++;
            var expV = txTv.Where(t => t.ToGroupCode == g.Code).SelectMany(t => t.Receives.Where(r => !r.IsVoided && (r.ToCell ?? HandoverCell.Loi) == HandoverCell.Loi)).Sum(r => r.QtyOk + r.QtyNg);
            if (g.NhanLoiVe != expV) F("N18 cột Hàng sửa trả về chưa đạt ≠ bảng", $"{g.Code}: {g.NhanLoiVe} ≠ {expV}");
            if (g.NhanLoi < 0 && row.ApplyWorkflow) F("N18 Nhận · Hàng lỗi âm", $"{g.Code}: {g.NhanLoi}");
            var heldLoi = row.Cases.Values.Sum(c => c.HeldAt(g.Code, HandoverCell.Loi));
            if (g.LoiGiu != heldLoi) F("N18 Tồn hàng lỗi ≠ Σ vụ giữ ô Hàng lỗi", $"{g.Code}: {g.LoiGiu} ≠ {heldLoi}");
        }
    }
    {   // [N21-NGW 2026-11-25] đáp án độc lập đọc thẳng bảng: NG ở WTS chưa báo lỗi của Gia công (theo NC chính) / KCS / Đóng gói
        //   = Σ_nơi max(0, Σ NG dòng WTS luật N21 (không vụ, không chữ lý do) − Σ phiếu báo lỗi nguồn NGW); mọi nhóm ≥ 0. HTSP (có Taro làm hộ theo đoạn) chỉ kiểm ≥ 0.
        var bk = db.KhPlanRouteSnapshotMachining.List.Where(m => m.KhPlanDetailId == 1 && m.IsBackup && !string.IsNullOrWhiteSpace(m.ParentNC))
                   .GroupBy(m => (m.NC ?? "").Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First().ParentNC!.Trim(), StringComparer.OrdinalIgnoreCase);
        string KeyN(string g, string? nc) => g != "GC" ? "" : bk.TryGetValue((nc ?? "").Trim(), out var mp) ? mp.ToUpperInvariant() : (nc ?? "").Trim().ToUpperInvariant();
        var gcHasNc = row.G("GC").Steps.Any(x => !x.IsExcluded && !HandoverLedgerService.IsVao(x.Code));
        foreach (var g in new[] { "GC", "KCS", "PKG" })
        {
            // [N21-NGW rà độc lập G-D C1] đáp án theo THỜI GIAN: dòng WTS xếp theo giờ lưu của dòng GỐC chuỗi sửa (bộ kiểm tự ghi editPrev — không qua EditOrigins),
            //   phiếu báo theo giờ lập; phiếu chỉ lấy từ NG ghi trước nó (cùng giờ: WTS trước). Trước: gộp cả kỳ (cùng giả định với code — không bắt được lỗi C1).
            DateTime Goc(WtsProductionLog w) { var id = w.WtsLogId; var seen = 0; while (editPrevCur != null && editPrevCur.TryGetValue(id, out var o) && seen++ < 1000) id = o;
                return db.WtsProductionLogs.List.FirstOrDefault(x => x.WtsLogId == id)?.CreatedAt ?? w.CreatedAt; }
            var evs = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided && (w.QtyNg ?? 0) > 0 && w.NgCaseId == null && w.NgReason == null
                                                           && (g == "GC" ? w.ProcessGroup == "GC" : w.ProcessGroup == g))
                         .Select(w => (K: KeyN(g, gcHasNc ? w.NC : null), T: Goc(w), O: 0, Q: w.QtyNg ?? 0))
                      .Concat(db.HandoverNgReports.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided && b.GroupCode == g && b.SourceCell == HandoverNgSource.NgW)
                         .Select(b => (K: KeyN(g, gcHasNc ? b.NC : null), T: b.CreatedAt, O: 1, Q: b.Qty))).ToList();
            decimal exp = 0;
            foreach (var kg in evs.GroupBy(x => x.K))
            {
                decimal pd = 0;
                foreach (var e in kg.OrderBy(x => x.T).ThenBy(x => x.O)) { if (e.O == 0) pd += e.Q; else pd -= Math.Min(pd, e.Q); }
                exp += pd;
            }
            checks++;
            if (row.G(g).NgChuaBao != exp) F("N21 NG ở WTS chưa báo lỗi ≠ bảng", $"{g}: {row.G(g).NgChuaBao} ≠ {exp}");
        }
        foreach (var g in row.Groups.Values) { checks++; if (g.NgChuaBao < 0) F("N21 NG chưa báo lỗi âm", $"{g.Code}: {g.NgChuaBao}"); }
        checks++;
        if (row.LamHoNgPend.Values.Any(v => v < 0)) F("N21 NG làm hộ chưa báo lỗi âm", string.Join(",", row.LamHoNgPend));
    }
    {   // [KHACH-GUI-LAI 2026-11-11] đáp án độc lập đọc thẳng bảng: phôi + bù = vế phải; sổ bù = bảng; mỗi vụ đã bù ≤ Σ phiếu Trả khách / Huỷ còn hiệu lực
        var buAct = db.HandoverReplacements.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided).ToList();
        var phoiDb = db.KhoVatLieus.List.Where(k => k.PlanDetailId == 1 && k.IsActive).Sum(k => (decimal)(k.SoLuongThucNhan ?? 0));
        checks++;
        if (row.Bu != buAct.Sum(b => b.Qty)) F("KHACH-GUI-LAI sổ bù ≠ bảng", $"{row.Bu} ≠ {buAct.Sum(b => b.Qty)}");
        checks++;
        if (phoiDb + buAct.Sum(b => b.Qty) != row.TonTong + row.DangGiao + row.TpNhap + row.DaHuy + row.TraKhach) F("KHACH-GUI-LAI lệch cân phôi + bù (đáp án độc lập)", $"phôi {phoiDb} + bù {buAct.Sum(b => b.Qty)}");
        foreach (var g in buAct.GroupBy(b => b.NgCaseId))
        {
            checks++;
            var outQ = BuOutOf(db, g.Key);
            if (g.Sum(b => b.Qty) > outQ) F("KHACH-GUI-LAI đã bù vượt trả khách + huỷ", $"{NgCaseNo.Format(g.Key)}: bù {g.Sum(b => b.Qty)} > {outQ}");
            if (!row.Cases.TryGetValue(g.Key, out var cB) || cB.DaBu != g.Sum(b => b.Qty)) F("KHACH-GUI-LAI sổ đã bù vụ ≠ bảng", NgCaseNo.Format(g.Key));
        }
    }
    {   // [N19-BU-VU 2026-11-26] đáp án độc lập (FormHelp.BuVuDb đọc thẳng bảng): phôi bù chờ giao theo mã vụ mỗi vụ = sổ (BuVuCho); đã giao theo vụ ≤ đã bù (cả OFF);
        //   sổ "Bù vào" = Σ phiếu XLBU; phiếu XLBU đúng dạng (Kho → Gia công, ô Hàng mới, mang vụ đã qua Gia công, NC nhận = NC đầu / không NC khi có dòng Nhận vào)
        var bvDb = FormHelp.BuVuDb(db, 1);
        foreach (var c in row.Cases.Values.Where(c => c.Id > 0))
        {
            checks++;
            var exp = bvDb.TryGetValue(c.Id, out var e) ? Math.Max(0, e.Moi - e.Giao) : 0m;
            if (HandoverLedgerService.BuVuCho(row, c) != exp) F("N19-BU-VU phôi bù chờ giao theo vụ sổ ≠ bảng", $"{c.No}: sổ {HandoverLedgerService.BuVuCho(row, c)} · bảng {exp}");
            var giaoDb = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.NgCaseId == c.Id && t.ToCell == HandoverCell.BuVu).Sum(t => t.QtyIssued);
            if (c.BuVao != giaoDb) F("N19-BU-VU sổ Bù vào ≠ phiếu", $"{c.No}: sổ {c.BuVao} · bảng {giaoDb}");
            if (c.BuVao > c.DaBuMoi) F("N19-BU-VU đã giao theo vụ vượt phôi bù", $"{c.No}: giao {c.BuVao} > bù {c.DaBuMoi}");
        }
        var (bvNcs, bvVao) = FormHelp.Chain(db, 1);
        foreach (var t in db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.ToCell == HandoverCell.BuVu))
        {
            checks++;
            var expNc = bvVao || bvNcs.Count == 0 ? null : bvNcs[0];
            if (t.FromGroupCode != "KHO" || t.ToGroupCode != "GC" || t.FromCell != HandoverCell.Moi || t.Purpose != HandoverPurpose.New || t.NgCaseId is not long tcv
                || !bvDb.ContainsKey(tcv) || !string.Equals(t.ToNC, expNc, StringComparison.OrdinalIgnoreCase))
                F("N19-BU-VU phiếu bù theo vụ sai dạng", $"#{t.HandoverTxId} {t.FromGroupCode}→{t.ToGroupCode} {t.FromCell} {t.Purpose} vụ {t.NgCaseId} NC {t.ToNC} (cần {expNc})");
        }
    }
    {   // [KHO-TARO-THANG][KTT-PHOILOI 2026-11-12] đáp án độc lập đọc thẳng bảng (không dùng công thức sổ):
        //   đoạn Taro đầu chuỗi: vào = Σ phần tốt lần nhận phiếu theo NC từ "@VAO" (Kho giao thẳng + Gia công giao từ Nhận vào) tới HTSP;
        //   phôi lỗi trả Kho = Σ phiếu Hàng lỗi công đoạn trước HTSP → Kho có NC nguồn @VAO (số tính giao); dòng "Nhận vào" Gia công: đã giao theo NC
        //   = Σ nhận (tốt + NG) phiếu Kho giao thẳng + Σ giao phiếu Gia công giao theo NC từ @VAO; vụ phôi lỗi Taro: nơi gây lỗi Khách hàng, phát hiện HTSP;
        //   vụ NG lúc Taro nhận phôi Kho giao thẳng: không phải vụ làm hộ. Nguồn: KHÁCH 12/11 (3.3 a = A, b = A); HÙNG 12/11 14:00.
        var txK = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided).ToList();
        decimal RecQ(long id, bool okOnly) => db.HandoverReceives.List.Where(r => r.HandoverTxId == id && !r.IsVoided).Sum(r => okOnly ? r.QtyOk : r.QtyOk + r.QtyNg);
        decimal GiaoQ(HandoverTransaction t) => t.Status == "COMPLETED" ? RecQ(t.HandoverTxId, false) : Math.Max(t.QtyIssued, RecQ(t.HandoverTxId, false));
        bool Vao(string? c) => c != null && c.Trim().Equals("@VAO", StringComparison.OrdinalIgnoreCase);
        var khoT = txK.Where(t => t.FromGroupCode == "KHO" && t.Purpose == HandoverPurpose.HelpSend).ToList();
        var gcV = txK.Where(t => t.FromGroupCode == "GC" && t.Purpose == HandoverPurpose.HelpSend && Vao(t.FromNC)).ToList();
        var lhK = txK.Where(t => t.FromGroupCode == "HTSP" && t.Purpose == HandoverPurpose.NgReturn && t.SourceReceiveId == null && Vao(t.FromNC)).ToList();
        if (khoT.Count + lhK.Count > 0)
        {
            Inc("ktt.kiem");
            var run0 = row.LamHoRuns.FirstOrDefault(x => Vao(x.FromNc));
            checks++;
            if (run0 == null) F("KHO-TARO-THANG có phiếu mà sổ không có đoạn @VAO", $"{khoT.Count} phiếu Kho giao thẳng · {lhK.Count} phiếu trả phôi lỗi");
            else
            {
                var inT = khoT.Concat(gcV.Where(t => t.ToGroupCode == "HTSP")).Sum(t => RecQ(t.HandoverTxId, true));
                var traT = lhK.Sum(GiaoQ);
                checks++;
                if (run0.In != inT || run0.TraKho != traT) F("KHO-TARO-THANG đoạn @VAO sổ ≠ bảng", $"vào {run0.In}/{inT} · trả Kho {run0.TraKho}/{traT}");
            }
            var vline = row.G("GC").Steps.FirstOrDefault(x => Vao(x.Code));
            var outT = khoT.Sum(t => RecQ(t.HandoverTxId, false)) + gcV.Sum(GiaoQ);
            checks++;
            if (vline == null || vline.HelpOut != outT) F("KHO-TARO-THANG dòng Nhận vào: đã giao theo NC ≠ bảng", $"sổ {vline?.HelpOut} · bảng {outT}");
            foreach (var t in lhK)
            {
                checks++;
                var vc = db.NgCases.List.FirstOrDefault(c => c.NgCaseId == t.NgCaseId);
                if (t.ToGroupCode != "KHO" || vc == null || vc.CauseGroupCode != "KHACH" || vc.DetectGroupCode != "HTSP")
                    F("KTT-PHOILOI phiếu / vụ sai nhãn", $"#{t.HandoverTxId} → {t.ToGroupCode} · vụ {vc?.NgCaseId} gây {vc?.CauseGroupCode} phát hiện {vc?.DetectGroupCode}");
            }
            var khoIds = khoT.Select(t => t.HandoverTxId).ToHashSet();
            foreach (var r in db.HandoverReceives.List.Where(r => khoIds.Contains(r.HandoverTxId) && !r.IsVoided && r.QtyNg > 0 && r.NgCaseId is long))
            {
                checks++;
                if (row.Cases.TryGetValue(r.NgCaseId!.Value, out var cK) && cK.IsLamHo) F("KHO-TARO-THANG NG lúc Taro nhận phôi thành vụ làm hộ", NgCaseNo.Format(r.NgCaseId.Value));
            }
        }
    }
    checks++;
    var neg = HandoverLedgerService.NegativeCells(row);
    if (neg.Any()) F("Ô âm", string.Join("; ", neg.Values.Select(v => $"{v.Text}={v.Value}")));
    // WTS từng mã CV / NC không vượt hàng thật (độc lập với NegativeCells: đọc thẳng Waiting của mọi dòng)
    foreach (var G in row.Groups.Values)
        foreach (var s in G.Steps.Where(s => !s.IsPrep && !s.IsExcluded && s.Waiting.HasValue))
        {
            checks++;
            if (s.Waiting!.Value < 0) F("WTS vượt hàng thật", $"{G.Label} {s.Pg} {s.Code}: chờ {s.Waiting} (OK {s.Ok} NG {s.Ng})");
        }
    foreach (var G in row.Groups.Values)
        foreach (var w in G.Warnings.Where(w => w.Contains("WTS nhập vượt")))
        { checks++; F("WTS vượt hàng thật", w); }
    // [K5-CLOSE-NHIEU 2026-11-06] mỗi phiếu: Σ dòng HandoverTxCloses = QtyClosed (code mới luôn ghi cả 2 cùng giao dịch); mỗi dòng > 0;
    //   số dòng = số lần huỷ thành công (đếm ở thao tác close) — đọc thẳng bảng, độc lập với sổ
    foreach (var t in db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1))
    {
        checks++;
        var rows = db.HandoverTxCloses.List.Where(c => c.HandoverTxId == t.HandoverTxId).ToList();
        if (rows.Sum(c => c.Qty) != (t.QtyClosed ?? 0) || rows.Any(c => c.Qty <= 0))
            F("Huỷ phần chưa nhận ≠ bảng từng lần", $"#{t.HandoverTxId}: phiếu {t.QtyClosed} · bảng {string.Join("+", rows.Select(c => c.Qty))}");
        if (rows.Count > 0 && t.ClosedAt != rows.Max(c => c.ClosedAt))
            F("Giờ huỷ phần chưa nhận lệch", $"#{t.HandoverTxId}: phiếu {t.ClosedAt:HH:mm:ss.fff} · dòng cuối {rows.Max(c => c.ClosedAt):HH:mm:ss.fff}");
    }
    // [GC-SUA-TAI-CHO] Cảnh báo tự kiểm của sổ (Tồn ≠ tổng các phần — gồm Chờ KCS; vụ ≠ ô) không bao giờ được hiện
    foreach (var G in row.Groups.Values)
        foreach (var w in G.Warnings.Where(w => w.Contains("báo lại để kiểm")))
        { checks++; F("Sổ tự kiểm lệch", w); }
    // [GC-SUA-TAI-CHO] Chờ KCS của mỗi nhóm = Σ (đạt − đã xác nhận) các Kết quả sửa còn hiệu lực (đếm thẳng từ bảng, độc lập với sổ)
    foreach (var G in row.Groups.Values)
    {
        checks++;
        var ck = db.HandoverRepairResults.List.Where(r => r.KhPlanDetailId == 1 && !r.IsVoided && r.GroupCode == G.Code)
            .Sum(r => r.QtyPass - db.HandoverRepairChecks.List.Where(c => c.HandoverRepairResultId == r.HandoverRepairResultId && !c.IsVoided).Sum(c => c.QtyOk + c.QtyNg));
        if (ck != G.ChoKcs) F("Chờ KCS ≠ bảng", $"{G.Code}: sổ {G.ChoKcs} · bảng {ck}");
        if (G.ChoKcs < 0) F("Chờ KCS âm", $"{G.Code}: {G.ChoKcs}");
    }
    // [WTS-PANEL-QTY 2026-10-31] Số hiện trên bảng quy trình trang WTS + tab KH (LedgerQtyText) = cộng OK / NG đúng từng dòng WTS
    //   (gồm dòng NC / mã dự phòng gộp vào mã chính), cùng công thức OK dòng cũ (QtyDone − NG) mà 2 trang dùng cho cột OK / NG.
    {
        var wl = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided).ToList();
        // [TARO-NC-MA 2026-11-06] đáp án độc lập (đọc thẳng bảng snapshot Taro, không dùng row.TaroNcs): mã Taro dòng chính dùng ở nhiều NC
        //   → dòng WTS thuộc cặp (mã, StepNC); thiếu / sai NC tính vào NC đầu (thứ tự quy trình) — luật câu B3 Hùng 06/11
        var tSnap = db.KhPlanRouteSnapshotTaro.List.Where(t => t.KhPlanDetailId == 1 && !t.IsBackup).OrderBy(t => t.StepOrder).ToList();
        string TCode(KhPlanRouteSnapshotTaro t) => (string.IsNullOrWhiteSpace(t.WtsTaskCode) ? t.NC : t.WtsTaskCode)!.Trim();
        var tShared = tSnap.Where(t => !HandoverLedgerService.IsPrepCode(TCode(t))).GroupBy(TCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, Ncs: g.Select(t => (t.NC ?? "").Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
            .Where(g => g.Ncs.Count > 1).ToDictionary(g => g.Key, g => g.Ncs, StringComparer.OrdinalIgnoreCase);
        string? WKey(WtsProductionLog w)
        {
            var c = (w.ProcessGroup == "GC" ? w.NC : (w.WtsCode ?? w.NC))?.Trim();
            if (w.ProcessGroup != "TARO" || c == null || !tShared.TryGetValue(c, out var ncs)) return c;
            var n = ncs.FirstOrDefault(x => string.Equals(x, (w.StepNC ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ?? ncs[0];
            return $"{c} (NC {n})";
        }
        foreach (var G in row.Groups.Values)
            foreach (var s in G.Steps.Where(s => !s.IsPrep && !s.IsExcluded))
            {
                checks++;
                var mine = wl.Where(w => w.ProcessGroup == s.Pg && string.Equals(
                    row.CodeMain.TryGetValue(s.Pg + "|" + WKey(w), out var mm) ? mm : WKey(w),
                    s.Code, StringComparison.OrdinalIgnoreCase)).ToList();
                var o = mine.Sum(LedgerQtyText.LogOk); var g = mine.Sum(LedgerQtyText.LogNg);
                if (o != s.Ok || g != s.Ng) F("Bảng quy trình ≠ dòng WTS", $"{s.Pg} {s.Code}: sổ OK {s.Ok} NG {s.Ng} · cộng dòng WTS OK {o} NG {g}");
                checks++;
                var t = LedgerQtyText.Text(LedgerQtyText.Step(row, s.Pg, s.Code));
                if (t != $"OK {s.Ok:0.##} / vào {(s.In ?? 0):0.##}" + (s.Ng > 0 ? $" · NG {s.Ng:0.##}" : "")) F("Chữ badge ≠ sổ", $"{s.Pg} {s.Code}: {t}");
            }
    }
    // [TARO-NC-MA][TARO-3T-GOP 2026-11-06] HTSP Đã làm tính ĐỘC LẬP từ bảng (snapshot Taro / Bavia / Rửa + khai báo gộp chụp vào PO + dòng WTS):
    //   đơn vị = mã thường (dòng chính, không mã chuẩn bị) hoặc bộ gộp (mã gộp + mã thành phần cùng NC) → OK bộ = OK mã gộp + min OK thành phần;
    //   Đã làm = min các đơn vị. Bộ gộp: chiếc đã vào bộ (OK+NG mã gộp + max OK+NG thành phần) ≤ hàng thật đã nhận vào HTSP (Σ lần nhận).
    {
        var wlH = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided).ToList();
        var tS = db.KhPlanRouteSnapshotTaro.List.Where(t => t.KhPlanDetailId == 1).OrderBy(t => t.StepOrder).ToList();
        var bS = db.KhPlanRouteSnapshotBavia.List.Where(t => t.KhPlanDetailId == 1).ToList();
        var rS = db.KhPlanRouteSnapshotWashing.List.Where(t => t.KhPlanDetailId == 1).ToList();
        if (tS.Any(t => !t.IsBackup) || bS.Any(t => !t.IsBackup) || rS.Any(t => !t.IsBackup))
        {
            string Tc(KhPlanRouteSnapshotTaro t) => (string.IsNullOrWhiteSpace(t.WtsTaskCode) ? t.NC : t.WtsTaskCode)!.Trim();
            static bool Eq(string? a, string? b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            // [TARO-LAMHO-NC] NC máy loại trừ GIỮA chuỗi Gia công (sau nó còn NC thường) — đọc chuỗi NC Gia công (thứ tự + cờ máy loại trừ),
            //   so NC Taro bỏ chữ "NC" / số 0 đầu: mã Taro ở đó là Taro làm hộ → không vào Đã làm của HTSP, OK bộ của nó so riêng với sổ
            static string Nk(string? x) { var y = (x ?? "").Trim(); if (y.StartsWith("NC", StringComparison.OrdinalIgnoreCase)) y = y[2..]; return y.Replace(" ", "").TrimStart('0').ToUpperInvariant(); }
            var gcL = row.G("GC").Steps.Where(x => !HandoverLedgerService.IsVao(x.Code)).ToList();
            var lhNcs = gcL.Select((x, i) => (x, i)).Where(z => z.x.IsExcluded && gcL.Skip(z.i + 1).Any(y => !y.IsExcluded)).Select(z => Nk(z.x.Code)).ToHashSet();
            var mainsAll = tS.Where(t => !t.IsBackup && !HandoverLedgerService.IsPrepCode(Tc(t))).ToList();
            var mainsT = mainsAll.Where(t => !lhNcs.Contains(Nk(t.NC))).ToList();
            var shared = mainsAll.GroupBy(Tc, StringComparer.OrdinalIgnoreCase).Where(g => g.Select(t => (t.NC ?? "").Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                               .ToDictionary(g => g.Key, g => g.OrderBy(t => t.StepOrder).Select(t => (t.NC ?? "").Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
            // dòng WTS Taro thuộc dòng quy trình nào (mã + NC; dự phòng gộp về dòng cha cùng NC)
            (decimal ok, decimal ng) Done(KhPlanRouteSnapshotTaro m)
            {
                var code = Tc(m); var nc = (m.NC ?? "").Trim();
                var codes = new List<string> { code };
                codes.AddRange(tS.Where(b => b.IsBackup && Eq(b.ParentNC, m.NC) && tS.FirstOrDefault(x => !x.IsBackup && Eq(x.NC, b.ParentNC)) == m).Select(Tc));
                var rows = wlH.Where(w => w.ProcessGroup == "TARO" && codes.Contains((w.WtsCode ?? w.NC ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                    && (!shared.TryGetValue((w.WtsCode ?? w.NC ?? "").Trim(), out var ncs) || Eq(ncs.FirstOrDefault(x => Eq(x, w.StepNC)) ?? ncs[0], nc))).ToList();
                return (rows.Sum(LedgerQtyText.LogOk), rows.Sum(LedgerQtyText.LogNg));
            }
            var gopsS = db.KhPlanRouteSnapshotWtsGops.List.Where(g => g.KhPlanDetailId == 1).ToList();
            var used = new HashSet<KhPlanRouteSnapshotTaro>(ReferenceEqualityComparer.Instance);
            var units = new List<decimal>();
            decimal recvH = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && t.ToGroupCode == "HTSP" && !t.IsVoided)
                              .SelectMany(t => t.Receives.Where(r => !r.IsVoided)).Sum(r => r.QtyOk + r.QtyNg)
                            // + chiếc HTSP sửa tại chỗ ĐẠT đã được KCS xác nhận: quay lại HTSP ô Hàng lỗi đã xử lý, làm lại các mã như hàng vào mới ([GC-SUA-TAI-CHO] — không phải lần nhận phiếu)
                            //   (fuzz seed 77 PO16 op112: 18 nhận + 1 chiếc sửa đạt → 8G1 NC T9 làm 19 là đúng; bản đầu bộ kiểm chỉ cộng lần nhận → báo oan)
                            + db.HandoverRepairChecks.List.Where(c => !c.IsVoided && db.HandoverRepairResults.List.Any(r => r.HandoverRepairResultId == c.HandoverRepairResultId
                                  && !r.IsVoided && r.KhPlanDetailId == 1 && r.GroupCode == "HTSP")).Sum(c => c.QtyOk);
            foreach (var g in mainsT)
            {
                var pc = gopsS.Where(x => Eq(x.GopCode, Tc(g))).Select(x => x.PartCode.Trim()).ToList();
                var parts = pc.Count == 0 ? new() : mainsT.Where(p => p != g && Eq(p.NC, g.NC) && pc.Contains(Tc(p), StringComparer.OrdinalIgnoreCase)).ToList();
                if (parts.Count == 0 || used.Contains(g) || parts.Any(used.Contains)) continue;
                used.Add(g); foreach (var p in parts) used.Add(p);
                var dg = Done(g); var dps = parts.Select(Done).ToList();
                units.Add(dg.ok + dps.Min(x => x.ok));
                checks++;
                if (dg.ok + dg.ng + dps.Max(x => x.ok + x.ng) > recvH)
                    F("TARO-3T-GOP bộ gộp vượt hàng thật", $"{Tc(g)} NC {g.NC}: gộp {dg.ok + dg.ng} + thành phần {dps.Max(x => x.ok + x.ng)} > đã nhận vào HTSP {recvH}");
            }
            foreach (var m in mainsT.Where(m => !used.Contains(m))) units.Add(Done(m).ok);
            foreach (var (pgB, list) in new[] { ("BAVIA", bS.Where(x => !x.IsBackup).Select(x => (x.NC, x.IsBackup)).ToList()), ("WASHING", rS.Where(x => !x.IsBackup).Select(x => (x.NC, x.IsBackup)).ToList()) })
                foreach (var m in list.Where(m => !HandoverLedgerService.IsPrepCode(m.NC)))
                {
                    var bk = (pgB == "BAVIA" ? bS.Where(b => b.IsBackup && Eq(b.ParentNC, m.NC)).Select(b => b.NC) : rS.Where(b => b.IsBackup && Eq(b.ParentNC, m.NC)).Select(b => b.NC)).Append(m.NC).ToList();
                    units.Add(wlH.Where(w => w.ProcessGroup == pgB && bk.Contains((w.WtsCode ?? w.NC ?? "").Trim(), StringComparer.OrdinalIgnoreCase)).Sum(LedgerQtyText.LogOk));
                }
            // [TARO-LAMHO-NC] OK bộ Taro làm hộ từng NC loại trừ giữa chuỗi (cùng luật: mã thường / bộ gộp cùng NC) = sổ (LamHoRuns.Done = nhỏ nhất các NC của đoạn)
            foreach (var nk in lhNcs)
            {
                var ms = mainsAll.Where(t => Nk(t.NC) == nk).ToList();
                if (ms.Count == 0) continue;
                var u2 = new List<decimal>(); var used2 = new HashSet<KhPlanRouteSnapshotTaro>(ReferenceEqualityComparer.Instance);
                foreach (var g in ms)
                {
                    var pc = gopsS.Where(x => Eq(x.GopCode, Tc(g))).Select(x => x.PartCode.Trim()).ToList();
                    var parts = pc.Count == 0 ? new() : ms.Where(q => q != g && pc.Contains(Tc(q), StringComparer.OrdinalIgnoreCase)).ToList();
                    if (parts.Count == 0 || used2.Contains(g) || parts.Any(used2.Contains)) continue;
                    used2.Add(g); foreach (var q in parts) used2.Add(q);
                    u2.Add(Done(g).ok + parts.Select(Done).Min(x => x.ok));
                }
                foreach (var m in ms.Where(m => !used2.Contains(m))) u2.Add(Done(m).ok);
                var run = row.LamHoRuns.FirstOrDefault(r => r.Ncs.Any(n => Nk(n) == nk));
                checks++;
                if (run == null || !run.HasTaro) { F("TARO-LAMHO-NC thiếu đoạn làm hộ", $"NC Taro {nk} ở máy loại trừ giữa chuỗi mà sổ không có đoạn"); continue; }
                if (run.Ncs.Count == 1 && run.Done != u2.Min()) F("TARO-LAMHO-NC OK bộ ≠ đáp án độc lập", $"NC {nk}: sổ {run.Done} · tính tay {u2.Min()}");
                // đã trả hàng tốt về NC sau đoạn (đọc thẳng phiếu) = sổ
                var retT = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.FromGroupCode == "HTSP" && t.Purpose == HandoverPurpose.HelpReturn
                                                                && t.FromCell != HandoverCell.Loi && string.Equals(t.ToNC, run.NextNc, StringComparison.OrdinalIgnoreCase)).Sum(t => { var rv = t.Receives.Where(r => !r.IsVoided).Sum(r => r.QtyOk + r.QtyNg); return t.Status == "COMPLETED" ? rv : Math.Max(t.QtyIssued, rv); });   // số giao của phiếu (phiếu đã đủ: số đã nhận)
                checks++;
                if (retT != run.Ret) F("TARO-LAMHO-NC đã trả ≠ phiếu", $"đoạn {run.Key}: sổ {run.Ret} · phiếu {retT}");
                checks++;
                if (row.ApplyWorkflow && run.Ret > run.Done) F("TARO-LAMHO-NC trả về vượt OK bộ (câu 1)", $"đoạn {run.Key}: đã trả {run.Ret} > OK bộ {run.Done}");
            }
            checks++;
            var expDaLam = units.Count == 0 ? row.G("HTSP").DaLam : units.Min() + FormHelp.ExpectXl(db, 1, "HTSP").DaSua;   // [SUA-XL-GIU] + hàng đã sửa về nơi phát hiện (đã làm, không WTS)   // không có mã thường nào (chỉ mã chuẩn bị) → sổ cộng mọi mã, không xét ở đây
            if (row.G("HTSP").DaLam != expDaLam) F("HTSP Đã làm ≠ đáp án độc lập (TARO-NC-MA / 3T gộp)", $"sổ {row.G("HTSP").DaLam} · tính tay {expDaLam}");
        }
    }
    // [KCS-3K12-CHIA 2026-12-02] KCS Đã làm tính ĐỘC LẬP từ bảng (snapshot KCS + dòng WTS): đơn vị = mã chính không chuẩn bị (dự phòng gộp về mã cha);
    //   3K1 + 3K2 cùng có (mỗi mã đúng 1 dòng chính) = 1 đơn vị, OK = OK 3K1 + OK 3K2; Đã làm = min các đơn vị + hàng đã sửa về nơi phát hiện (SUA-XL-GIU).
    //   Workflow ON: OK + NG 3K1 + 3K2 ≤ hàng thật KCS đã nhận vào (Σ lần nhận vào KCS + chiếc KCS sửa đạt). Nguồn: KHÁCH 02/12 qua Hùng; HÙNG 02/12 15:16–15:41.
    {
        var kS = db.KhPlanRouteSnapshotInspection.List.Where(t => t.KhPlanDetailId == 1).ToList();
        var kM = kS.Where(t => !t.IsBackup && !HandoverLedgerService.IsPrepCode(t.NC)).ToList();
        if (kM.Count > 0)
        {
            static bool EqK(string? a, string? b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            var wlK = db.WtsProductionLogs.List.Where(w => w.KhPlanDetailId == 1 && !w.IsVoided && w.ProcessGroup == "KCS").ToList();
            (decimal ok, decimal ng) DoneK(KhPlanRouteSnapshotInspection m)
            {
                var cs = kS.Where(b => b.IsBackup && EqK(b.ParentNC, m.NC)).Select(b => (b.NC ?? "").Trim()).Append((m.NC ?? "").Trim()).ToList();
                var rs = wlK.Where(w => cs.Contains((w.WtsCode ?? w.NC ?? "").Trim(), StringComparer.OrdinalIgnoreCase)).ToList();
                return (rs.Sum(LedgerQtyText.LogOk), rs.Sum(LedgerQtyText.LogNg));
            }
            var pA = kM.Where(t => EqK(t.NC, "3K1")).ToList(); var pB = kM.Where(t => EqK(t.NC, "3K2")).ToList();
            bool pair = pA.Count == 1 && pB.Count == 1;
            var unitsK = kM.Where(t => !pair || (t != pA[0] && t != pB[0])).Select(t => DoneK(t).ok).ToList();
            if (pair)
            {
                var a = DoneK(pA[0]); var b = DoneK(pB[0]);
                unitsK.Add(a.ok + b.ok);
                Inc("k3k.kiem");
                if (row.ApplyWorkflow)
                {
                    var recvK = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && t.ToGroupCode == "KCS" && !t.IsVoided)
                                  .SelectMany(t => t.Receives.Where(r => !r.IsVoided)).Sum(r => r.QtyOk + r.QtyNg)
                                + db.HandoverRepairChecks.List.Where(c => !c.IsVoided && db.HandoverRepairResults.List.Any(r => r.HandoverRepairResultId == c.HandoverRepairResultId
                                      && !r.IsVoided && r.KhPlanDetailId == 1 && r.GroupCode == "KCS")).Sum(c => c.QtyOk);
                    checks++;
                    if (a.ok + a.ng + b.ok + b.ng > recvK) F("KCS-3K12-CHIA cặp vượt hàng thật", $"3K1 {a.ok}+{a.ng} · 3K2 {b.ok}+{b.ng} > đã nhận vào KCS {recvK}");
                }
            }
            checks++;
            var expK = unitsK.Min() + FormHelp.ExpectXl(db, 1, "KCS").DaSua;
            if (row.G("KCS").DaLam != expK) F("KCS Đã làm ≠ đáp án độc lập (KCS-3K12-CHIA)", $"sổ {row.G("KCS").DaLam} · tính tay {expK}" + (pair ? " (có cặp 3K1 + 3K2)" : ""));
        }
    }
    // GC: Σ chờ các NC = Chưa GC
    var gc = row.G("GC");
    var gcLines = gc.Steps.Where(s => !s.IsExcluded && s.Waiting.HasValue).ToList();
    // [N3-FIRST 2026-11-04] siết: chỉ bỏ qua khi có máy loại trừ GIỮA 2 NC thường (hàng OK NC trước chờ gửi làm hộ không thuộc dòng nào).
    //   Máy loại trừ đầu chuỗi (dòng @VAO giữ hàng chờ gửi) / cuối chuỗi: Σ chờ các dòng phải = Chưa GC. Trước: bỏ qua mọi PO có máy loại trừ.
    bool exclMid = false;
    { bool seenNormal = false, seenExclAfterNormal = false;
      foreach (var s in gc.Steps) { if (s.IsExcluded) { if (seenNormal) seenExclAfterNormal = true; } else if (!HandoverLedgerService.IsVao(s.Code)) { if (seenExclAfterNormal) exclMid = true; seenNormal = true; } } }
    if (gcLines.Any() && !exclMid)
    {
        checks++;
        var sum = gcLines.Sum(s => s.Waiting!.Value);
        if (sum != gc.ChuaLam) { F("Σ chờ NC ≠ Chưa GC", $"{sum} ≠ {gc.ChuaLam}"); if (Environment.GetEnvironmentVariable("DUMP") == "1" && !dumped) { dumped = true; Console.WriteLine(desc); Dbg.Dump(row); foreach (var t in db.HandoverTransactions.List) Console.WriteLine($"   tx#{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} {t.Purpose} {t.FromCell}->{t.ToCell} q={t.QtyIssued} st={t.Status} void={t.IsVoided} fnc={t.FromNC} tnc={t.ToNC} rec={string.Join(",", t.Receives.Select(r => $"{r.QtyOk}/{r.QtyNg}{(r.IsVoided?"x":"")}@{r.ToCell}"))}"); foreach (var w in db.WtsProductionLogs.List) Console.WriteLine($"   wts {w.ProcessGroup} {w.NC}{w.WtsCode} {w.QtyOk}/{w.QtyNg} void={w.IsVoided}"); } }
    }
    // [GN-WHERE] "PO đang ở đâu": cộng mọi ô = phôi nhận; không ô nào âm (Workflow ON); không có NC loại trừ thì không có phần chênh NC
    {
        var wh = HandoverLedgerService.WhereIs(row);
        checks++;
        if (!wh.Balanced) F("Đang ở đâu lệch", $"tổng {wh.Total} ≠ phôi {wh.Phoi}: " + string.Join(", ", wh.Items.Select(i => $"{i.Place}/{i.Label}={i.Qty}")));
        checks++;
        if (row.ApplyWorkflow && wh.Items.Any(i => i.Qty < 0)) F("Đang ở đâu âm", string.Join(", ", wh.Items.Where(i => i.Qty < 0).Select(i => $"{i.Place}/{i.Label}={i.Qty}")));
        checks++;
        if (wh.Items.Any(i => i.Label.StartsWith("chưa GC (lệch NC"))) F("Đang ở đâu lệch NC", string.Join(", ", wh.Items.Where(i => i.Place == "GC").Select(i => $"{i.Label}={i.Qty}")));
    }
    // Dòng B cuối cùng (sổ theo từng bước) phải trùng sổ hiện tại — kể cả bước "huỷ phần chưa nhận"
    var steps = await led.GetStepsForDetailAsync(1);
    if (steps.Any())
    {
        var last = steps[^1].Row;
        foreach (var G in row.Groups.Values)
        {
            checks++;
            var L = last.G(G.Code);
            if (L.Ton != G.Ton || L.ChuaLam != G.ChuaLam || L.ConGiao != G.ConGiao || L.LoiGiu != G.LoiGiu || L.SuaGiu != G.SuaGiu
                || L.ChoKcs != G.ChoKcs   // [GC-SUA-TAI-CHO] rà độc lập T7: + Chờ KCS + chờ từng NC / mã CV
                || string.Join(",", L.Steps.Select(x => x.Pg + x.Code + "=" + x.Waiting)) != string.Join(",", G.Steps.Select(x => x.Pg + x.Code + "=" + x.Waiting)))
                F("Dòng B cuối ≠ sổ", $"{G.Code}: Tồn {L.Ton}/{G.Ton} Chưa {L.ChuaLam}/{G.ChuaLam} ĐãChưaGiao {L.ConGiao}/{G.ConGiao} Lỗi {L.LoiGiu}/{G.LoiGiu} Sửa {L.SuaGiu}/{G.SuaGiu}");
        }
        checks++;
        if (!last.Balanced) F("Dòng B cuối lệch cân", "");
    }
    // [GN-NG-TRACE 2026-10-28] Đường đi hàng lỗi: cân hàng lỗi ở MỌI bước + khớp ô sổ hiện tại
    {
        var input = (await led.GetInputForDetailAsync(1))!;
        var tr = HandoverNgTrace.Build(input, null, steps);
        checks++;
        if (tr.Problems.Any()) F("Hàng lỗi lệch", string.Join(" | ", tr.Problems.Take(3)) + (tr.Problems.Count > 3 ? $" (+{tr.Problems.Count - 3})" : ""));
        checks++;
        var held = row.Groups.Values.Sum(g => g.LoiGiu + g.SuaGiu + row.LamHoNgHeld(g.Code) + g.XlGiu);   // [TARO-LAMHO-NC] + chiếc làm hộ bị lỗi (nằm trong Tồn hàng giao theo NC) · [SUA-XL-GIU] + hàng đã sửa chưa về nơi phát hiện
        if (tr.DangGiu != held) F("Hàng lỗi đang giữ ≠ sổ", $"{tr.DangGiu} ≠ {held}");
        checks++;
        foreach (var g in tr.Groups.Where(g => g.Code != "KHACH"))
            if (g.LoiGiu != row.G(g.Code).LoiGiu || g.SuaGiu != row.G(g.Code).SuaGiu) F("Hàng lỗi từng nơi ≠ sổ", $"{g.Code}: {g.LoiGiu}/{g.SuaGiu} ≠ {row.G(g.Code).LoiGiu}/{row.G(g.Code).SuaGiu}");
        checks++;
        var ever = HandoverNgTrace.EverHadNg(row); var any = tr.Events.Any(e => e.PhatSinh > 0)
            // [N21-NGW 2026-11-25] đáp án đổi: dòng WTS luật N21 có NG (chưa báo lỗi) chưa phải hàng lỗi ở khung lỗi (vụ sinh lúc báo lỗi) nhưng PO vẫn "có phát sinh lỗi" (NG ở WTS)
            || db.WtsProductionLogs.List.Any(w => w.KhPlanDetailId == 1 && !w.IsVoided && (w.QtyNg ?? 0) > 0 && w.NgCaseId == null && w.NgReason == null);
        if (ever != any) F("Lọc 'có phát sinh lỗi' ≠ khung lỗi", $"sổ {ever} / khung {any}");
        checks++;
        if (tr.Groups.Where(g => g.Code != "KHACH").Sum(g => g.PhatHien) != tr.PhatSinh || tr.Groups.Sum(g => g.GayRa) != tr.PhatSinh)
            F("Hàng lỗi theo nơi ≠ tổng", $"phát hiện {tr.Groups.Sum(g => g.PhatHien)} · gây ra {tr.Groups.Sum(g => g.GayRa)} · tổng {tr.PhatSinh}");
        if (op % 15 == 0)   // hàm nạp thật (đọc thêm lý do lỗi WTS, người lập / nhận) — đôi lúc, cho nhanh
        {
            checks++;
            var tr2 = (await led.GetNgTraceAsync(1))!;
            if (tr2.Events.Count != tr.Events.Count || tr2.PhatSinh != tr.PhatSinh || !tr2.Problems.SequenceEqual(tr.Problems))
                F("GetNgTraceAsync ≠ Build", $"{tr2.Events.Count}/{tr.Events.Count}");
        }
        Inc("ng.events", tr.Events.Count > 0 ? 1 : 0);
        if (tr.VeSx > 0) Inc("ng.vesx");
        if (tr.DangChuyen > 0) Inc("ng.transit");
    }
    // [VULOI 2026-10-28] Sổ theo từng vụ lỗi: cân từng vụ, khớp ô Tồn hàng lỗi / Tồn hàng sửa, khớp đường đi hàng lỗi, dòng B cuối
    {
        foreach (var cs in row.Cases.Values)
        {
            checks++;
            if (cs.Lech != 0) F("Vụ lỗi lệch cân", $"{cs.No}: sinh {cs.SinhRa} giữ {cs.HeldTotal} chuyển {cs.Transit} xử lý {cs.DaXuLyTotal} huỷ {cs.Huy} khách {cs.TraKhach}");
        }
        foreach (var G in row.Groups.Values)
        {
            checks++;
            var vl = row.Cases.Values.Sum(x => x.HeldAt(G.Code, HandoverCell.Loi));
            var vs = row.Cases.Values.Sum(x => x.HeldAt(G.Code, HandoverCell.Sua));
            if (vl != G.LoiGiu || vs != G.SuaGiu) F("Vụ lỗi ≠ ô sổ", $"{G.Code}: vụ {vl}/{vs} ≠ sổ {G.LoiGiu}/{G.SuaGiu}");
            {   // [SUA-XL-GIU 2026-11-10] Σ vụ giữ ô Hàng lỗi đã xử lý = ô Tồn hàng lỗi đã xử lý; đáp án độc lập đọc chứng từ (FormHelp.ExpectXl)
                checks++;
                var vx = row.Cases.Values.Sum(x => x.HeldAt(G.Code, HandoverCell.Xl));
                var (xg, xd) = FormHelp.ExpectXl(db, 1, G.Code);
                if (vx != G.XlGiu || xg != G.XlGiu) F("[SUA-XL-GIU] Tồn hàng lỗi đã xử lý ≠ vụ / đáp án", $"{G.Code}: sổ {G.XlGiu} · vụ {vx} · đáp án {xg}");
                if (G.XlGiu > 0) Inc("g15.xlgiu");
                if (xd > 0) Inc("g15.dasua." + G.Code);
                if (G.Code is "KCS" or "PKG" or "HTSP")
                {   // phần Đã làm do sửa (không WTS) = đáp án
                    checks++;
                    if (G.Code != "HTSP" && G.Steps.Any(s0 => !s0.IsPrep))
                    {
                        // [KCS-3K12-CHIA 2026-12-02] đổi đáp án theo khách 02/12: cặp 3K1 + 3K2 (ChiaUnit) = 1 đơn vị, OK = tổng 2 mã (trước: min từng mã)
                        var mn = G.Steps.Where(s0 => !s0.IsPrep && s0.LamHoNc == null).GroupBy(s0 => s0.ChiaUnit ?? ("#" + s0.Pg + "|" + s0.Code))
                                  .Select(gg => gg.Sum(s0 => s0.Ok)).DefaultIfEmpty(0).Min();
                        if (G.DaLam != mn + xd) F("[SUA-XL-GIU] Đã làm ≠ OK nhỏ nhất + hàng sửa đã làm", $"{G.Code}: sổ {G.DaLam} · {mn} + {xd}");
                    }
                }
            }
            // [LAMHO-NHO-SUA 2026-11-08] vụ Taro làm hộ bị lỗi không bao giờ nằm ở ô Hàng sửa nhóm khác Gia công (chỉ Gia công sửa) — đáp án độc lập: đọc vụ + nhóm
            if (G.Code != "GC" && row.ApplyWorkflow)   // Workflow OFF: sửa dòng WTS đổi vụ thường đã đi thành vụ làm hộ được (GOI9-OFF-CANHBAO, chỉ cảnh báo)
            {
                checks++;
                var lhSua = row.Cases.Values.Where(x => x.IsLamHo && x.HeldAt(G.Code, HandoverCell.Sua) > 0).Select(x => x.No).ToList();
                if (lhSua.Any()) F("[LAMHO-NHO-SUA] vụ làm hộ ở ô Hàng sửa nhóm khác Gia công", $"{G.Code}: {string.Join(", ", lhSua)}");
                var lhTx = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.ToGroupCode == G.Code && t.ToCell == HandoverCell.Sua
                                                                  && t.NgCaseId is long lc && row.Cases.TryGetValue(lc, out var lcC) && lcC.IsLamHo).Select(t => "#" + t.HandoverTxId).ToList();
                if (lhTx.Any()) F("[LAMHO-NHO-SUA] phiếu vụ làm hộ chỉ định ô Hàng sửa nhóm khác Gia công", $"{G.Code}: {string.Join(", ", lhTx)}");
            }
        }
        {   // [LAMHO-NHAN-NG 2026-11-08] đáp án độc lập: vụ "NG lúc nhận phiếu theo NC" = vụ của lần nhận còn hiệu lực có NG trên phiếu giao làm hộ / trả hàng làm hộ (đọc DB)
            checks++;
            var helpTx2 = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Purpose is HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn && t.FromCell != HandoverCell.Loi
                && !(t.FromGroupCode == "KHO" && t.Purpose == HandoverPurpose.HelpSend)).Select(t => t.HandoverTxId).ToHashSet();   // trừ phiếu trả chiếc làm hộ bị lỗi (mang vụ) · [KHO-TARO-THANG 12/11] trừ Kho giao thẳng Taro (phôi lỗi lúc nhận = vụ thường, trả Kho)
                //   [XXN-KH fuzz 1303 PO2] chỉ trừ phiếu GIAO theo NC của Kho (= Kho giao thẳng Taro, như sổ IsKhoTaro) — Kho TRẢ hàng làm hộ về Gia công, NG lúc nhận
                //   vẫn là vụ làm hộ như mọi nhóm làm hộ (đáp án cũ trừ cả phiếu trả → báo sai oan; sổ không đổi)
            var expNhan = db.HandoverReceives.List.Where(r => !r.IsVoided && r.QtyNg > 0 && r.NgCaseId != null && helpTx2.Contains(r.HandoverTxId)).Select(r => r.NgCaseId!.Value).ToHashSet();
            var lech = row.Cases.Values.Where(x => x.Id > 0 && x.LamHoNhan != expNhan.Contains(x.Id)).Select(x => $"{x.No} sổ {x.LamHoNhan}").ToList();
            if (lech.Any()) F("[LAMHO-NHAN-NG] cờ vụ NG lúc nhận phiếu theo NC ≠ đáp án", string.Join(", ", lech));
        }
        var trv = HandoverNgTrace.Build((await led.GetInputForDetailAsync(1))!, null, steps);
        checks++;
        var sSinh = row.Cases.Values.Sum(x => x.SinhRa); var sChuyen = row.Cases.Values.Sum(x => x.Transit);
        var sXl = row.Cases.Values.Sum(x => x.DaXuLyTotal + x.ChoXxn);   // [XXN-KH 2026-12-13] chiếc chờ XXN đã rời ô giữ hàng lỗi, đi như hàng mới — đường đi hàng lỗi tính là "về sản xuất" 
        {   // [N19-BU-VU 2026-11-26] phôi bù giao theo mã vụ vào cân vụ (Bù vào) nhưng không phải hàng lỗi (đường đi hàng lỗi không có): trừ phần đó — đọc thẳng bảng
            var bvIds = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.ToCell == HandoverCell.BuVu).ToList();
            var bvNhan = bvIds.Sum(t => db.HandoverReceives.List.Where(r => r.HandoverTxId == t.HandoverTxId && !r.IsVoided).Sum(r => r.QtyOk + r.QtyNg));
            sXl -= bvNhan; sChuyen -= bvIds.Sum(t => t.QtyIssued) - bvNhan;
        }
        if (sSinh != trv.PhatSinh || sChuyen != trv.DangChuyen || sXl != trv.VeSx
            || row.Cases.Values.Sum(x => x.Huy) != row.DaHuy || row.Cases.Values.Sum(x => x.TraKhach) != row.TraKhach)
            F("Vụ lỗi ≠ đường đi hàng lỗi", $"sinh {sSinh}/{trv.PhatSinh} chuyển {sChuyen}/{trv.DangChuyen} xử lý {sXl}/{trv.VeSx} huỷ {row.Cases.Values.Sum(x => x.Huy)}/{row.DaHuy} khách {row.Cases.Values.Sum(x => x.TraKhach)}/{row.TraKhach}");
        if (steps.Any())
        {
            checks++;
            var lastC = steps[^1].Row.Cases;
            string Sig(Dictionary<long, LedgerCase> d) => string.Join(";", d.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value.SinhRa}:{k.Value.Transit}:{string.Join(",", k.Value.Held.OrderBy(h => h.Key).Select(h => h.Key + "=" + h.Value))}"));
            if (Sig(lastC) != Sig(row.Cases)) F("Dòng B cuối ≠ sổ vụ lỗi", Sig(lastC) + " ≠ " + Sig(row.Cases));
        }
        if (VuStrict)
        {
            checks++;
            if (row.Cases.ContainsKey(0)) F("Có hàng lỗi chưa gắn vụ", $"sinh {row.Cases[0].SinhRa} giữ {row.Cases[0].HeldTotal}");
            Inc("vu.count", row.Cases.Count);
            if (row.Cases.Values.Any(x => x.DaXuLyTotal > 0 && (x.Huy > 0 || x.HeldTotal > 0))) Inc("vu.tachnhanh");
        }
    }
    // Trạng thái phiếu khớp số nhận; phiếu tự lập khớp lần nhận gốc
    foreach (var t in db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided))   // [CHUOI] chỉ PO 1
    {
        checks++;
        var rec = t.Receives.Where(r => !r.IsVoided).Sum(r => r.QtyOk + r.QtyNg);
        if (rec > t.QtyIssued) F("Nhận vượt phiếu", $"#{t.HandoverTxId} nhận {rec} > {t.QtyIssued}");
        if (!HandoverPurpose.IsOut(t.Purpose))
        {
            var st = rec <= 0 ? "PENDING" : rec >= t.QtyIssued ? "COMPLETED" : "PARTIAL";
            if (st != t.Status) F("Trạng thái phiếu", $"#{t.HandoverTxId} {t.Status} nhưng đã nhận {rec}/{t.QtyIssued}");
        }
        if (t.SourceReceiveId != null)
        {
            var src = db.HandoverReceives.List.FirstOrDefault(r => r.ReceiveId == t.SourceReceiveId);
            if (src == null || src.IsVoided) F("Phiếu tự lập mồ côi", $"#{t.HandoverTxId} lần nhận gốc {t.SourceReceiveId} không còn");
            else if (src.QtyNg != t.QtyIssued) F("Phiếu tự lập lệch NG", $"#{t.HandoverTxId} {t.QtyIssued} ≠ NG {src.QtyNg}");
        }
    }
    foreach (var r in db.HandoverReceives.List.Where(r => r.Transaction.KhPlanDetailId == 1 && !r.IsVoided && !r.Transaction.IsVoided && r.QtyNg > 0))   // [CHUOI] chỉ PO 1
    {
        var cell = r.ToCell;
        if (cell == HandoverCell.Loi || r.Transaction.SourceReceiveId != null) continue;
        checks++;
        var n = db.HandoverTransactions.List.Count(t => !t.IsVoided && t.SourceReceiveId == r.ReceiveId);
        // [TH23-KN 2026-12-11] đáp án đổi 11/12 theo khách: lần nhận kiểu mới không có phiếu trả (chiếc lỗi ở lại bên giao); kiểu cũ đúng 1 phiếu trả
        if (n > 1 || (n == 0 && r.ReceivedAt < HandoverLedgerService.KnFrom)) F("Thiếu / thừa phiếu trả tự lập", $"lần nhận #{r.ReceiveId} NG {r.QtyNg} có {n} phiếu trả");
    }
}

// [LAMHO-NHAN-NG 2026-11-08] Đáp án độc lập "vụ làm hộ" (đọc DB, không đọc cờ sổ): vụ có chặng phát sinh ở ô LAMHO (WTS Taro làm hộ NG — chặng của sổ)
//   HOẶC vụ của lần nhận còn hiệu lực có NG trên phiếu theo NC (giao làm hộ / trả hàng làm hộ), trừ phiếu trả chiếc làm hộ bị lỗi (ô Hàng lỗi, mang vụ).
static bool LamHoVuDoc(MES.Web.Data.AppDbContext db, LedgerCase x)
{
    if (x.Id <= 0) return false;
    if (x.Hops.Any(h => h.Kind == "PS" && h.Cell == HandoverCell.LamHo)) return true;
    var helpTx = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.Purpose is HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn && t.FromCell != HandoverCell.Loi
        && t.FromGroupCode != "KHO").Select(t => t.HandoverTxId).ToHashSet();   // [KHO-TARO-THANG 12/11] Kho giao thẳng Taro: phôi lỗi lúc nhận là vụ thường (trả Kho), không phải chiếc làm hộ
    return db.HandoverReceives.List.Any(r => !r.IsVoided && r.QtyNg > 0 && r.NgCaseId == x.Id && helpTx.Contains(r.HandoverTxId));
}
// [KTT-PHOILOI 2026-11-12] đáp án độc lập (đọc thẳng bảng, không gọi sổ) "Chưa làm xong bộ Taro" của đoạn Taro đầu chuỗi (PO 1) — rà độc lập Gói 18 Thấp 3:
//   = Σ OK lần nhận phiếu giao theo NC từ "Nhận vào" (@VAO → HTSP: Kho giao thẳng + Gia công OFF) − Σ phiếu Taro trả phôi lỗi Kho (@VAO) − OK WTS mã Taro − NG WTS mã Taro.
//   Chỉ ca đơn giản: 1 NC loại trừ đầu chuỗi, đúng 1 mã Taro (không mã chuẩn bị, không bộ gộp) — còn lại null (đáp án dùng sổ, đếm ktt.chua.skip).
static decimal? KttChuaDoc(AppDbContext db)
{
    if (!FormHelp.KhoTaroPo(db, 1)) return null;
    var excl = db.KhPlanRouteSnapshotMachineExclude.List.Where(e => e.KhPlanDetailId == 1 && !string.IsNullOrWhiteSpace(e.SoMay)).Select(e => e.SoMay!.Trim().ToUpperInvariant()).ToHashSet();
    var all = db.KhPlanRouteSnapshotMachining.List.Where(s => s.KhPlanDetailId == 1 && !s.IsBackup && !string.IsNullOrWhiteSpace(s.NC)).OrderBy(s => s.StepOrder).ToList();
    var lead = all.TakeWhile(s => !string.IsNullOrWhiteSpace(s.MachineRegistered) && excl.Contains(s.MachineRegistered!.Trim().ToUpperInvariant())).ToList();
    if (lead.Count != 1) return null;
    static string K(string? nc) { var t = (nc ?? "").Trim(); if (t.StartsWith("NC", StringComparison.OrdinalIgnoreCase)) t = t[2..]; t = t.Replace(" ", ""); var k = t.TrimStart('0'); return (k.Length == 0 && t.Length > 0 ? "0" : k).ToUpperInvariant(); }
    var prep = new[] { "1V", "1T", "1R", "1K", "1D", "1G" };
    var codes = db.KhPlanRouteSnapshotTaro.List.Where(t => t.KhPlanDetailId == 1 && !t.IsBackup && K(t.NC) == K(lead[0].NC))
        .Select(t => (string.IsNullOrWhiteSpace(t.WtsTaskCode) ? t.NC : t.WtsTaskCode)!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    if (codes.Count != 1 || prep.Contains(codes[0], StringComparer.OrdinalIgnoreCase)
        || db.KhPlanRouteSnapshotWtsGops.List.Any(gp => gp.KhPlanDetailId == 1 && (string.Equals(gp.GopCode, codes[0], StringComparison.OrdinalIgnoreCase) || string.Equals(gp.PartCode, codes[0], StringComparison.OrdinalIgnoreCase))))
        return null;
    var code = codes[0];
    // rà độc lập Gói 18 vòng 2 Thấp 2: mã Taro dùng cả ở NC khác (vd đoạn loại trừ giữa chuỗi) → dòng WTS không tách được theo NC ở đây → null
    if (db.KhPlanRouteSnapshotTaro.List.Any(t => t.KhPlanDetailId == 1 && !t.IsBackup && K(t.NC) != K(lead[0].NC)
            && string.Equals((string.IsNullOrWhiteSpace(t.WtsTaskCode) ? t.NC : t.WtsTaskCode)!.Trim(), code, StringComparison.OrdinalIgnoreCase)))
        return null;
    var txs = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided).ToList();
    var inIds = txs.Where(t => t.Purpose == HandoverPurpose.HelpSend && t.ToGroupCode == "HTSP" && string.Equals(t.FromNC?.Trim(), "@VAO", StringComparison.OrdinalIgnoreCase)).Select(t => t.HandoverTxId).ToHashSet();
    var recOk = db.HandoverReceives.List.Where(r => !r.IsVoided && inIds.Contains(r.HandoverTxId)).Sum(r => r.QtyOk);
    var tra = txs.Where(t => t.Purpose == HandoverPurpose.NgReturn && t.FromGroupCode == "HTSP" && t.SourceReceiveId == null && string.Equals(t.FromNC?.Trim(), "@VAO", StringComparison.OrdinalIgnoreCase)).Sum(t => t.QtyIssued);
    var w = db.WtsProductionLogs.List.Where(x => x.KhPlanDetailId == 1 && !x.IsVoided && string.Equals(x.ProcessGroup, "TARO", StringComparison.OrdinalIgnoreCase)
                                             && string.Equals((x.WtsCode ?? x.NC ?? "").Trim(), code, StringComparison.OrdinalIgnoreCase)).ToList();
    var ok = w.Sum(x => x.QtyOk ?? (x.QtyDone - (x.QtyNg ?? 0))); var ng = w.Sum(x => x.QtyNg ?? 0);
    return recOk - tra - ok - ng;
}
// [KHACH-GUI-LAI 2026-11-11] đáp án độc lập (đọc thẳng bảng): Σ phiếu Trả khách / Huỷ chưa huỷ của vụ · Σ phiếu bù chưa huỷ của vụ (PO 1)
static decimal BuOutOf(AppDbContext db, long c) => db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided && t.NgCaseId == c
    && (t.Purpose == HandoverPurpose.Scrap || t.Purpose == HandoverPurpose.CustReturn)).Sum(t => t.QtyIssued);
// [G14-KIEM-THEM 2026-11-12] Kho phôi còn tính thẳng từ bảng — chỉ khi PO chưa có phiếu vào Kho, Kết quả sửa ở Kho, phiếu Kho lấy ô khác Hàng mới
//   (khi đó sổ: ConGiao = Phôi nhận + Khách gửi bù − Giao Hàng mới − Báo phôi lỗi). Phiếu giao: đã nhận đủ / huỷ phần chưa nhận = số đã nhận; còn chờ = max(số giao, đã nhận).
//   null = đường phức tạp (đáp án dùng sổ). Nguồn: CLAUDE (rà độc lập Gói 14 L5); HÙNG 12/11 08:11.
static decimal? KhoConFromTables(AppDbContext db)
{
    var txs = db.HandoverTransactions.List.Where(t => t.KhPlanDetailId == 1 && !t.IsVoided).ToList();
    if (txs.Any(t => t.ToGroupCode == "KHO")) return null;
    if (db.HandoverRepairResults.List.Any(r => r.KhPlanDetailId == 1 && !r.IsVoided && r.GroupCode == "KHO")) return null;
    var kho = txs.Where(t => t.FromGroupCode == "KHO").ToList();
    string? Cell(HandoverTransaction t) => t.Purpose == HandoverPurpose.HelpSend && t.FromGroupCode == "KHO" ? HandoverCell.Moi   // [KHO-TARO-THANG] Kho giao thẳng Taro = Giao Hàng mới của Kho (luật khách 12/11)
        : t.Purpose is HandoverPurpose.HelpSend or HandoverPurpose.HelpReturn ? "NC"
        : t.FromCell ?? HandoverCell.IssueCellOf(t.Purpose ?? (t.IsReturnNg ? HandoverPurpose.NgReturn : HandoverPurpose.New), null);
    if (kho.Any(t => Cell(t) is not (HandoverCell.Moi or HandoverCell.Loi or HandoverCell.Sua))) return null;   // ô Hàng lỗi đã xử lý / theo NC / lạ: đường phức tạp
    decimal Rec(long id) => db.HandoverReceives.List.Where(r => r.HandoverTxId == id && !r.IsVoided).Sum(r => r.QtyOk + r.QtyNg);
    decimal giao = kho.Where(t => Cell(t) == HandoverCell.Moi)
                      .Sum(t => t.Status == "COMPLETED" ? Rec(t.HandoverTxId) : Math.Max(t.QtyIssued, Rec(t.HandoverTxId)));
    var phoi = db.KhoVatLieus.List.Where(k => k.PlanDetailId == 1 && k.IsActive).Sum(k => (decimal)(k.SoLuongThucNhan ?? 0));
    var bu = db.HandoverReplacements.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided).Sum(b => b.Qty);
    var bl = db.HandoverNgReports.List.Where(n => n.KhPlanDetailId == 1 && !n.IsVoided && n.GroupCode == "KHO" && n.SourceCell != HandoverNgSource.Chua).Sum(n => n.Qty);
    return phoi + bu - giao - bl;
}
static decimal BuOf(AppDbContext db, long c) => db.HandoverReplacements.List.Where(b => b.KhPlanDetailId == 1 && !b.IsVoided && b.NgCaseId == c).Sum(b => b.Qty);
/// <summary>[N22-FUZZ 2026-11-25] Đáp án độc lập luật đổi loại lỗi N22: vụ có phiếu mang vụ đã có lần nhận, hoặc phiếu Huỷ / Trả khách, hoặc Kết quả sửa.</summary>
static bool N22Moved(AppDbContext db, long caseId)
    => db.HandoverTransactions.List.Any(t => !t.IsVoided && t.NgCaseId == caseId && (HandoverPurpose.IsOut(t.Purpose) || t.Receives.Any(r => !r.IsVoided)))
    || db.HandoverRepairResults.List.Any(r => !r.IsVoided && r.NgCaseId == caseId);
static int Uid(string g) => g switch { "KHO" => 1, "GC" => 2, "HTSP" => 3, "KCS" => 4, "PKG" => 5, _ => 6 };
static T Pick<T>(Random r, params (T v, int w)[] xs)
{
    var tot = xs.Sum(x => x.w); var k = r.Next(tot);
    foreach (var x in xs) { if (k < x.w) return x.v; k -= x.w; }
    return xs[^1].v;
}


// [H10 2026-10-30] Chứng từ máy chủ bỏ qua khi tìm gợi ý cho "huỷ lần nhận rid" (giống HandoverService.VoidReceiveAsync):
//   lần nhận + phiếu trả tự lập của nó + các lần nhận phiếu trả (huỷ dây chuyền).
HashSet<string> RecvOpDocs(LedgerInput inp, long rid)
{
    var d = new HashSet<string> { "R:" + rid };
    // [N22-SUA 2026-11-25] lần nhận đã sửa: cả nhóm dòng cùng dấu [N22#gốc] huỷ cùng (như máy chủ)
    var tg = inp.Txs.FirstOrDefault(x => x.Receives.Any(r => r.Id == rid));
    var grp = tg?.Receives.First(r => r.Id == rid).N22Grp;
    var ids = tg == null ? new List<long> { rid } : tg.Receives.Where(r => r.Id == rid || (grp != null && r.N22Grp == grp)).Select(r => r.Id).ToList();
    foreach (var id in ids) d.Add("R:" + id);
    foreach (var b in inp.Txs.Where(b => b.SourceReceiveId is long sr && ids.Contains(sr))) { d.Add("T:" + b.Id); foreach (var br in b.Receives) d.Add("R:" + br.Id); }
    return d;
}

// [H10 2026-10-30] Mọi lần nhận còn hiệu lực (kể cả lần nhận gốc có phiếu trả đã được nhận lại — huỷ dây chuyền): nếu huỷ bị K5 chặn thì
//   [GN-WHY] phải lần ra đường gỡ, và làm theo từng bước gợi ý trên bản sao phải gỡ được (bước không trỏ chứng từ đã mất). Chỉ tính, không ghi.
async Task WhyAllCheck(AppDbContext db, HandoverLedgerService led, int po, int opIdx, string desc)
{
    var input = (await led.GetInputForDetailAsync(1))!;
    if (!input.ApplyWorkflow) return;
    var before = HandoverLedgerService.Compute(input);
    foreach (var t in input.Txs)
        foreach (var r in t.Receives)
        {
            if (input.Txs.Any(b => b.SourceReceiveId == r.Id && b.Receives.Any())) Inc("h10.daychuyen");
            var opDocs = RecvOpDocs(input, r.Id);
            var a = HandoverWhyTest.CloneInput(input); HandoverWhy.OpVoidReceive(r.Id)(a);
            if (!HandoverLedgerService.NewNegativeKeys(before, HandoverLedgerService.Compute(a)).Any()) continue;
            checks++;
            var plan = HandoverWhy.Plan(input, HandoverWhy.OpVoidReceive(r.Id), opDocs, loopOp: true);
            if (!plan.Complete)
            {   // hết trần tìm (mặc định Plan: 400 lần tính / 5 s — [WHY-TRAN]; trước 80 / 1,5 s) chưa phải vòng khoá: tìm lại không giới hạn để phân biệt
                var big = HandoverWhy.Plan(input, HandoverWhy.OpVoidReceive(r.Id), opDocs, 5000, 60000, loopOp: true);
                if (big.Complete) { Inc("h10.hettran"); h10MaxSteps = Math.Max(h10MaxSteps, big.Steps.Count); continue; }
                plan = big;
            }
            Inc(plan.Complete ? "h10.ok" : "h10.ket");
            if (plan.Complete)
            {   // làm theo gợi ý trên bản sao: mỗi bước phải còn chứng từ, cuối cùng thao tác gốc không còn ô mới âm
                var sim = HandoverWhyTest.CloneInput(input); string? bad = null;
                foreach (var st in plan.Steps)
                {
                    bool exists = st.Kind switch
                    {
                        "WTS" => sim.Wts.Any(w => w.Id == st.Id),
                        "WTSV" => sim.Wts.Any(w => w.Id == st.Id && HandoverWhy.CanRevertWts(w)),   // [H10-KET-WHY-3]
                        "NHAN" => sim.Txs.Any(x => x.Receives.Any(y => y.Id == st.Id)),
                        "BAOLOI" => sim.NgReps.Any(b2 => b2.Id == st.Id),
                        "KQSUA" => sim.Repairs.Any(x => x.Id == st.Id),   // [K5-VONG-SUA 05/11] trước rơi vào nhánh phiếu
                        "XNSUA" => sim.Repairs.Any(x => x.Checks.Any(c => c.Id == st.Id)),
                        "BU" => sim.Bu.Any(x => x.Id == st.Id),   // [KHACH-GUI-LAI]
                        "XXNKQ" => sim.Xxns.Any(x => x.Id == st.Id),   // [XXN-GHI-NHO 2026-12-14]
                        _ => sim.Txs.Any(x => x.Id == st.Id),
                    };
                    if (!exists) { bad = $"bước {st.Kind}#{st.Id} trỏ chứng từ đã mất"; break; }
                    var bs = HandoverLedgerService.Compute(sim); var s2 = HandoverWhyTest.CloneInput(sim);
                    HandoverWhy.StepOpOf(st)(s2);   // [H10-KET-WHY-3] dùng chung thao tác của Plan (+ WTSV sửa dòng về số trước)
                    if (HandoverLedgerService.NewNegativeKeys(bs, HandoverLedgerService.Compute(s2)).Any()) { bad = $"bước {st.Kind}#{st.Id} tự nó bị K5 chặn"; break; }
                    sim = s2;
                }
                if (bad == null && !sim.Txs.Any(x => x.Receives.Any(y => y.Id == r.Id))) bad = "làm theo gợi ý xong thì lần nhận gốc đã mất (thao tác gốc không còn để làm)";
                if (bad == null)
                {
                    var bs = HandoverLedgerService.Compute(sim); var s3 = HandoverWhyTest.CloneInput(sim); HandoverWhy.OpVoidReceive(r.Id)(s3);
                    if (HandoverLedgerService.NewNegativeKeys(bs, HandoverLedgerService.Compute(s3)).Any()) bad = "làm theo gợi ý xong vẫn bị K5 chặn";
                }
                if (bad != null && h10Seen.Add($"{po}:{r.Id}:sim")) fails.Add($"[H10 gợi ý sai] PO{po} op{opIdx} sau «{desc}»: huỷ lần nhận #{r.Id}: {bad}");
                continue;
            }
            var key = $"{po}:{r.Id}";
            if (!h10Seen.Add(key)) continue;
            var dump = new System.Text.StringBuilder();
            var a2 = HandoverWhyTest.CloneInput(input); HandoverWhy.OpVoidReceive(r.Id)(a2);
            dump.Append("ô âm: " + string.Join(", ", HandoverLedgerService.NewNegativeKeys(before, HandoverLedgerService.Compute(a2))));
            foreach (var x in input.Txs) dump.Append($"\n      tx#{x.Id} {x.From}->{x.To} {x.Purpose} {x.FromCell}->{x.ToCell} q={x.Issued} fnc={x.FromNC} tnc={x.ToNC} vu={x.NgCaseId} src={x.SourceReceiveId} @{x.At:HH:mm:ss.fff} rec={string.Join(",", x.Receives.Select(y => $"#{y.Id}:{y.Ok}/{y.Ng}@{y.Cell}/vu{y.NgCaseId}"))}");
            foreach (var w in input.Wts) dump.Append($"\n      wts#{w.Id} {w.ProcessGroup} {w.NC}{w.WtsCode} {w.Ok}/{w.Ng} vu={w.NgCaseId}");
            foreach (var b in input.NgReps) dump.Append($"\n      baoloi#{b.Id} {b.Group} {b.Source} {b.NC} {b.Qty} vu={b.NgCaseId}");
            foreach (var rp in input.Repairs) dump.Append($"\n      kqsua#{rp.Id} {rp.Group} {rp.Cell} vu={rp.NgCaseId} dat={rp.Pass} khong={rp.Fail} nc={rp.ToNC} @{rp.At:HH:mm:ss.fff} xn={string.Join(",", rp.Checks.Select(c => $"#{c.Id}:{c.Ok}/{c.Ng}@{c.At:HH:mm:ss.fff}"))}");   // [H10-KET-WHY 07/11]
            // [H10-KET-WHY 2026-11-07] ghi sổ chứng từ ra JSON để tái hiện đúng ca (fuzz không tất định theo giờ chạy): dotnet GiaoNhanFuzz.dll whyreplay <file> <lần nhận>
            try
            {
                Directory.CreateDirectory("nang_ketqua");
                var jf = Path.Combine("nang_ketqua", $"h10_s{seed0}_po{po}_r{r.Id}_{DateTime.Now:HHmmssfff}.json");
                File.WriteAllText(jf, System.Text.Json.JsonSerializer.Serialize(input, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }));
                dump.Append("\n      JSON: " + jf);
            }
            catch (Exception ex) { dump.Append("\n      (không ghi được JSON: " + ex.Message + ")"); }
            fails.Add($"[H10 kẹt] PO{po} op{opIdx} sau «{desc}»: huỷ lần nhận #{r.Id} (phiếu #{t.Id} {t.From}->{t.To}{(t.SourceReceiveId != null ? " tự lập" : "")}) bị chặn, gợi ý dừng sau {plan.Steps.Count} bước ({string.Join(" → ", plan.Steps.Select(st => st.Kind + "#" + st.Id))})\n      " + dump);
        }
}

// [GN-WHY] Kiểm gợi ý gỡ: (1) gợi ý có trong lời báo; (2) làm đúng theo gợi ý (qua hàm thật / mô phỏng trang WTS) thì thao tác gốc lưu được
async Task WhyCheck(AppDbContext db, HandoverService svc, HandoverLedgerService led, Action<LedgerInput> opFn, HashSet<string> opDocs,
                    Func<Task<bool>> retry, Func<Task<bool>>? pre, Random rnd, int po, int opIdx, string desc, string? svcMsg, bool loop = false)   // [K5-VONG-SUA] loop: thao tác huỷ chứng từ nguồn (như máy chủ)
{
    var input = (await led.GetInputForDetailAsync(1))!;
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var plan = HandoverWhy.Plan(input, opFn, opDocs, loopOp: loop);
    sw.Stop(); whyMs.Add(sw.Elapsed.TotalMilliseconds); whyComputes.Add(plan.Computes);
    Inc(plan.Complete ? "why.complete" : "why.incomplete");
    if (!plan.Complete)
    {
        if (whyMiss.Count < 8) whyMiss.Add($"PO{po} op{opIdx} {desc} ({plan.Steps.Count} bước, {plan.Computes} lần tính)");
        if (Environment.GetEnvironmentVariable("WHYDBG") == "1")
        {
            var b = HandoverLedgerService.Compute(input); var a2 = (await led.GetInputForDetailAsync(1))!; opFn(a2);
            Console.WriteLine("BAD KEYS: " + string.Join(", ", HandoverLedgerService.NewNegativeKeys(b, HandoverLedgerService.Compute(a2))));
            foreach (var t in db.HandoverTransactions.List) Console.WriteLine($"   tx#{t.HandoverTxId} {t.FromGroupCode}->{t.ToGroupCode} {t.Purpose} {t.FromCell}->{t.ToCell} q={t.QtyIssued} st={t.Status} void={t.IsVoided} fnc={t.FromNC} tnc={t.ToNC} src={t.SourceReceiveId} rec={string.Join(",", t.Receives.Select(r => $"#{r.ReceiveId}:{r.QtyOk}/{r.QtyNg}{(r.IsVoided?"x":"")}@{r.ToCell}"))}");
            foreach (var w in db.WtsProductionLogs.List) Console.WriteLine($"   wts#{w.WtsLogId} {w.ProcessGroup} {w.NC}{w.WtsCode} {w.QtyOk}/{w.QtyNg} void={w.IsVoided} vu={w.NgCaseId}");
            foreach (var r in db.HandoverRepairResults.List) Console.WriteLine($"   kqsua#{r.HandoverRepairResultId} {r.GroupCode} {r.SourceCell} vu={r.NgCaseId} dat={r.QtyPass} khong={r.QtyFail} nc={r.ToNC} void={r.IsVoided} xn={string.Join(",", db.HandoverRepairChecks.List.Where(c => c.HandoverRepairResultId == r.HandoverRepairResultId).Select(c => $"#{c.HandoverRepairCheckId}:{c.QtyOk}/{c.QtyNg}{(c.IsVoided ? "x" : "")}"))}");   // [GC-SUA-TAI-CHO]
        }
        return;
    }
    if (svcMsg != null && plan.Steps.Count > 0 && !svcMsg.Contains("nên kiểm tra theo các bước sau"))
        fails.Add($"[GN-WHY thiếu lời gợi ý] PO{po} op{opIdx} {desc}");
    // Làm theo gợi ý
    var wMap = new Dictionary<long, long>();   // [H10-KET-WHY-3] sửa dòng WTS (bước WTSV) → dòng mới mang số mới; bước sau đụng cùng dòng dùng số mới (lời gợi ý nói rõ "chính dòng đã sửa ở bước trên")
    long WId(long id) { while (wMap.TryGetValue(id, out var n2)) id = n2; return id; }
    foreach (var st in plan.Steps)
    {
        bool okStep;
        if (st.Kind == "WTS") okStep = await WtsVoid(db, led, WId(st.Id));
        else if (st.Kind == "WTSV") { var o2 = WId(st.Id); okStep = await WtsRevertStep(db, led, o2); if (okStep) wMap[o2] = lastRevertNew; }   // [H10-KET-WHY-3] sửa dòng về số trước bằng hàm thật
        else if (st.Kind == "NHAN") { var r = await svc.VoidReceiveAsync(st.Id, "goi y", 1, All); okStep = r.Ok; lastErr = r.Error; }
        else if (st.Kind == "BAOLOI") { var r = await svc.VoidNgReportAsync(st.Id, "goi y", 1, All); okStep = r.Ok; lastErr = r.Error; }   // [GN-NG-AFTER]
        else if (st.Kind == "KQSUA") { var r = await svc.VoidRepairResultAsync(st.Id, "goi y", 1); okStep = r.Ok; lastErr = r.Error; }   // [GC-SUA-TAI-CHO]
        else if (st.Kind == "XNSUA") { var r = await svc.VoidRepairCheckAsync(st.Id, "goi y", 1); okStep = r.Ok; lastErr = r.Error; }   // [GC-SUA-TAI-CHO]
        else if (st.Kind == "BU") { var r = await svc.VoidReplacementAsync(st.Id, "goi y", 1); okStep = r.Ok; lastErr = r.Error; Inc("why.step.bu"); }   // [KHACH-GUI-LAI]
        else if (st.Kind == "XXNKQ") { var r = await svc.VoidXxnResultAsync(st.Id, "goi y", 1); okStep = r.Ok; lastErr = r.Error; Inc("why.step.xxn"); }   // [XXN-GHI-NHO 2026-12-14]
        else { var r = await svc.VoidIssueAsync(st.Id, "goi y", 1, All); okStep = r.Ok; lastErr = r.Error; }
        if (!okStep) { fails.Add($"[GN-WHY bước gợi ý bị chặn] PO{po} op{opIdx} {desc} → {st.Kind} #{st.Id}: {lastErr}"); return; }
        Inc("why.step");
    }
    if (pre != null && !await pre()) { fails.Add($"[GN-WHY huỷ lần nhận của chính phiếu bị chặn] PO{po} op{opIdx} {desc}: {lastErr}"); return; }
    if (!await retry()) { fails.Add($"[GN-WHY làm theo gợi ý vẫn không lưu được] PO{po} op{opIdx} {desc}"); return; }
    Inc("why.retry.ok");
    await CheckAll(db, led, po, opIdx, desc + " (sau khi làm theo gợi ý)");
}

// [FUZZ-PRE-DEEP 30/10] Huỷ 1 lần nhận; bị K5 chặn thì làm theo gợi ý gỡ của [GN-WHY] (lần nhận / phiếu / WTS / báo lỗi mới hơn đang dùng số),
//   mỗi bước NHAN cũng đệ quy như vậy (tối đa 4 tầng), rồi thử lại. Trước: bước pre không đệ quy → báo "huỷ lần nhận của chính phiếu bị chặn"
//   dù phần mềm đã chỉ đúng đường gỡ (loi_loaitru seed 52, chuoi_loaitru seed 129) — giới hạn của bộ kiểm, không phải lỗi phần mềm.
async Task<(bool Ok, string Error)> VoidRecvDeep(AppDbContext db, HandoverService svc, HandoverLedgerService led, long rid, int depth)
{
    var r0 = await svc.VoidReceiveAsync(rid, "goi y", 1, All);
    if (r0.Ok || depth >= 4 || !r0.Error.StartsWith("Không lưu")) return r0;
    var input = (await led.GetInputForDetailAsync(1))!;
    var plan = HandoverWhy.Plan(input, HandoverWhy.OpVoidReceive(rid), RecvOpDocs(input, rid), loopOp: true);   // [H10] tập bỏ qua như máy chủ
    if (!plan.Complete || plan.Steps.Count == 0) return r0;
    if (Environment.GetEnvironmentVariable("DEEPDBG") == "1") Console.WriteLine($"   [DEEP] huỷ lần nhận #{rid} (tầng {depth}) bị chặn: {r0.Error}\n   [DEEP] gợi ý: {string.Join(" → ", plan.Steps.Select(st => st.Kind + "#" + st.Id))}");
    var wMap = new Dictionary<long, long>();   // [H10-KET-WHY-3] như WhyCheck: số dòng mới sau bước WTSV
    long WId(long id) { while (wMap.TryGetValue(id, out var n2)) id = n2; return id; }
    foreach (var st in plan.Steps)
    {
        (bool Ok, string Error) rs;
        if (st.Kind == "WTS") { var okW = await WtsVoid(db, led, WId(st.Id)); rs = (okW, lastErr ?? ""); }
        else if (st.Kind == "WTSV") { var o2 = WId(st.Id); var okV = await WtsRevertStep(db, led, o2); if (okV) wMap[o2] = lastRevertNew; rs = (okV, lastErr ?? ""); }   // [H10-KET-WHY-3]
        else if (st.Kind == "NHAN") rs = await VoidRecvDeep(db, svc, led, st.Id, depth + 1);
        else if (st.Kind == "BAOLOI") rs = await svc.VoidNgReportAsync(st.Id, "goi y", 1, All);
        // [GN-FORM1 2026-11-05] lỗi BỘ KIỂM (có từ [GC-SUA-TAI-CHO]): gợi ý KQSUA / XNSUA bị coi là phiếu → huỷ nhầm phiếu cùng số Id
        //   ("Phiếu giao không tồn tại"). Fuzz CHUOI seed 12 PO17 có thao tác form bắt được. Phần mềm không sai.
        else if (st.Kind == "KQSUA") rs = await svc.VoidRepairResultAsync(st.Id, "goi y", 1);
        else if (st.Kind == "XNSUA") rs = await svc.VoidRepairCheckAsync(st.Id, "goi y", 1);
        else if (st.Kind == "BU") rs = await svc.VoidReplacementAsync(st.Id, "goi y", 1);   // [KHACH-GUI-LAI]
        else if (st.Kind == "XXNKQ") rs = await svc.VoidXxnResultAsync(st.Id, "goi y", 1);   // [XXN-GHI-NHO 2026-12-14]
        else rs = await svc.VoidIssueAsync(st.Id, "goi y", 1, All);
        if (!rs.Ok) return rs;
        Inc("why.pre.deep");
    }
    return await svc.VoidReceiveAsync(rid, "goi y", 1, All);
}

// [K5-VONG-HO-WTS 2026-11-05] Ô mới âm khi xoá dòng WTS: K5 số cuối + K5 theo thời gian hàng sửa trả về (xoá dòng = huỷ chứng từ nguồn)
// [WTS-SUA-PHAN 2026-11-05] chuỗi bản của 1 dòng WTS theo editPrev (bộ kiểm tự ghi lúc sửa): cũ → mới, mỗi bản (CreatedAt, OK, NG)
List<WtsVer> TrackedVers(AppDbContext db, Dictionary<long, long> prev, long id)
{
    var chain = new List<WtsProductionLog>();
    long cur = id;
    for (int g = 0; g < 60; g++)
    {
        chain.Add(db.WtsProductionLogs.List.First(x => x.WtsLogId == cur));
        if (!prev.TryGetValue(cur, out var pId)) break;
        cur = pId;
    }
    chain.Reverse();
    return chain.Select(r => new WtsVer(r.CreatedAt, r.QtyOk ?? (r.QtyDone - (r.QtyNg ?? 0)), r.QtyNg ?? 0)).ToList();
}

// [WTS-SUA-PHAN] đầu vào sổ với giờ / các bản của dòng sửa dựng lại từ editPrev (thay phần EditOrigins của sổ)
LedgerInput Retime(LedgerInput i, AppDbContext db, Dictionary<long, long> prev)
{
    i.Wts = i.Wts.Select(w =>
    {
        if (!prev.ContainsKey(w.Id)) return w with { Saved = db.WtsProductionLogs.List.First(x => x.WtsLogId == w.Id).CreatedAt, Vers = null };
        var v = TrackedVers(db, prev, w.Id);
        return w with { Saved = v[0].At, Vers = v };
    }).ToList();
    return i;
}

async Task<List<string>> WtsVoidBad(HandoverLedgerService led, long wid)
{
    var bi = (await led.GetInputForDetailAsync(1))!;
    var b = HandoverLedgerService.Compute(bi);
    if (!b.ApplyWorkflow) return new List<string>();
    var ai = (await led.GetInputForDetailAsync(1))!;
    ai.Wts = ai.Wts.Where(x => x.Id != wid).ToList();
    var bad = HandoverLedgerService.NewNegatives(b, HandoverLedgerService.Compute(ai));
    bad.AddRange(HandoverLedgerService.NewLoopKeys(bi, b, ai).Select(x => $"{x.Text} = {x.Value:0.##}"));
    return bad;
}

// [H10-KET-WHY-3 2026-11-08] Bước gợi ý "sửa dòng WTS về số trước lần sửa" làm bằng HÀM THẬT (WtsSaveService sửa dòng: huỷ dòng + dòng mới giữ vụ),
//   như người dùng bấm Sửa ở trang WTS. Số đích lấy từ chuỗi bản của sổ (bản ngay trước bản cuối). Ghi chuỗi sửa vào editPrev như thao tác wtsedit.
async Task<bool> WtsRevertStep(AppDbContext db, HandoverLedgerService led, long wid)
{
    var w = db.WtsProductionLogs.List.FirstOrDefault(x => x.WtsLogId == wid && !x.IsVoided);
    if (w == null) { lastErr = "WTS không còn"; return false; }
    var inW = (await led.GetInputForDetailAsync(w.KhPlanDetailId))!.Wts.FirstOrDefault(x => x.Id == wid);
    if (inW == null || !HandoverWhy.CanRevertWts(inW)) { lastErr = "dòng WTS không sửa về được (không còn bản trước)"; return false; }
    var p = inW.Vers![^2];
    var cat = w.NgCaseId != null ? db.NgCases.List.First(x => x.NgCaseId == w.NgCaseId).NgCategoryId : 1;
    var keep = p.Ng > 0 ? w.NgCaseId : null;
    var se = await WtsSvcHelp.SaveAsync(db, w.KhPlanDetailId, w.ProcessGroup, w.NC, w.WtsCode, p.Ok, p.Ng, w.WorkerId, cat, keep, wid, stepNc: w.StepNC);
    if (!se.Ok) { lastErr = se.Err ?? ""; return false; }
    if (editPrevCur != null) editPrevCur[se.LogId!.Value] = wid;
    lastRevertNew = se.LogId!.Value;
    Inc("why.wtsv");
    return true;
}

// Mô phỏng xoá dòng WTS đúng như trang WTS (K5)
async Task<bool> WtsVoid(AppDbContext db, HandoverLedgerService led, long wid)
{
    var w = db.WtsProductionLogs.List.FirstOrDefault(x => x.WtsLogId == wid && !x.IsVoided);
    if (w == null) { lastErr = "WTS không còn"; return false; }
    var bad = await WtsVoidBad(led, wid);   // [K5-VONG-HO-WTS]
    if (bad.Any()) { lastErr = string.Join("; ", bad); return false; }
    var vr = await WtsSvcHelp.VoidAsync(db, wid, 1, w.WorkerId);   // [WTS-SVC] xoá bằng hàm thật
    if (!vr.Ok) { lastErr = vr.Err ?? "?"; return false; }
    return true;
}
