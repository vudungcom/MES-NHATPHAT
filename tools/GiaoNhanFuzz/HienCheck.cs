// [XL-TU-SUA-HIEN 2026-12-11] Bất biến số HIỂN THỊ bảng giao nhận (LedgerGroup.Hien*) — gọi sau mỗi bước ở kịch bản sua/n17/n23/xltu (SuaScen.Check)
//   và sau mỗi thao tác ngẫu nhiên (Program.CheckAll, "nang").
//   Nguồn: KHÁCH 11/12 (PO 0003795450 "SL ảo" ở HTSP Nhận / Giao · Hàng lỗi đã xử lý); HÙNG 11/12 13:46 "sửa luôn".
//   1. Hiện Nhận − Hiện Giao = Nhận − Giao (Tồn không đổi vì phần hiển thị).
//   2. Workflow ON: 4 ô hiện không âm; phần đã giao ≤ phần vào giữ; phần mình sửa còn giữ ≤ Tồn hàng lỗi đã xử lý.
//   3. Diễn giải 4 ô + Tổng Nhận / Tổng Giao: Kết quả = số hiện trên bảng, và = tổng các dòng (Sign × Value).
using MES.Web.Services;

public static class HienCheck
{
    public static List<string> Bad(LedgerRow row)
    {
        var bad = new List<string>();
        foreach (var g in row.Groups.Values)
        {
            if (g.HienNhanTong - g.HienGiaoTong != g.NhanTong - g.GiaoTong)
                bad.Add($"{g.Code}: Hiện Nhận − Hiện Giao {g.HienNhanTong - g.HienGiaoTong} ≠ Nhận − Giao {g.NhanTong - g.GiaoTong}");
            if (g.XlTuGS > g.XlTuS || g.XlTuGL > g.XlTuL)
                bad.Add($"{g.Code}: phần mình sửa đã giao vượt phần vào giữ (S {g.XlTuGS}/{g.XlTuS} · L {g.XlTuGL}/{g.XlTuL})");
            if (row.ApplyWorkflow)
            {
                if (g.HienNhanLoiXl < 0 || g.HienGiaoLoiXl < 0 || g.HienGiaoSua < 0 || g.HienGiaoLoi < 0)
                    bad.Add($"{g.Code}: ô hiện âm (nx {g.HienNhanLoiXl} · gx {g.HienGiaoLoiXl} · gs {g.HienGiaoSua} · gl {g.HienGiaoLoi})");
                // [TH23-KN 2026-12-11] + các ô hiện mới (lỗi lúc nhận không nhận / tự sửa / sửa giúp → Hàng mới)
                if (g.HienNhanMoi < 0 || g.HienNhanLoi < 0 || g.HienNhanSua < 0 || g.HienGiaoMoi < 0 || g.HienNhanLamHo < 0 || g.HienGiaoLamHo < 0)
                    bad.Add($"{g.Code}: ô hiện âm (nm {g.HienNhanMoi} · nl {g.HienNhanLoi} · ns {g.HienNhanSua} · gm {g.HienGiaoMoi} · nh {g.HienNhanLamHo} · gh {g.HienGiaoLamHo})");
                var tuGiu = g.XlTuS + g.XlTuL - g.XlTuGS - g.XlTuGL;
                if (tuGiu > Math.Max(0, g.XlGiu))
                    bad.Add($"{g.Code}: phần mình sửa còn giữ {tuGiu} > Tồn hàng lỗi đã xử lý {g.XlGiu}");
            }
            if (g.KnNhanTong != g.KnGiaoTong)   // [TH23-KN] mỗi khoản hiển thị cân trong nhóm
                bad.Add($"{g.Code}: phần hiển thị lỗi lúc nhận lệch Nhận {g.KnNhanTong} ≠ Giao {g.KnGiaoTong}");
            foreach (var (k, v) in new (string, decimal)[] { ("NhanMoi", g.HienNhanMoi), ("NhanLoi", g.HienNhanLoi), ("NhanSua", g.HienNhanSua), ("GiaoMoi", g.HienGiaoMoi),   // [TH23-KN] + 4 ô
                                                              ("NhanLoiXl", g.HienNhanLoiXl), ("GiaoSua", g.HienGiaoSua), ("GiaoLoi", g.HienGiaoLoi),
                                                              ("GiaoLoiXl", g.HienGiaoLoiXl), ("NhanTong", g.HienNhanTong), ("GiaoTong", g.HienGiaoTong) })
            {
                if (!g.Explains.TryGetValue(k, out var e)) { bad.Add($"{g.Code}: thiếu diễn giải {k}"); continue; }
                if (e.Result != v) bad.Add($"{g.Code}: diễn giải {k} = {e.Result} ≠ số trên bảng {v}");
                var sum = e.Terms.Sum(t => t.Sign * t.Value);
                if (sum != e.Result) bad.Add($"{g.Code}: diễn giải {k} tổng các dòng {sum} ≠ Kết quả {e.Result}");
            }
        }
        return bad;
    }
}
