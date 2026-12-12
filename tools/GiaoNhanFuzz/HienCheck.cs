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
            {   // [THEONC-NC 2026-12-12] số theo NC tách theo đoạn (chỉ hiển thị): tổng từng NC = ô tổng (Nhận / Giao theo NC, Tồn hàng giao theo NC) — không lệch, không rơi vào nhánh dự phòng
                decimal R(params string[] ks) => g.TheoNcRaw.Values.Sum(d => ks.Sum(k => d.TryGetValue(k, out var v) ? v : 0m));
                var rn = R("nhSend", "nhRet", "knN:NhanLamHo", "knT:NhanLamHo", "knS:NhanLamHo");
                var rg = R("ghSend", "ghRet", "knN:GiaoLamHo", "knT:GiaoLamHo", "knS:GiaoLamHo");
                var rh = R("nhSend") - R("ghRet", "glLamHo", "glLhKho");
                if (rn != g.HienNhanLamHo) bad.Add($"{g.Code}: Nhận theo NC tách theo NC tổng {rn} ≠ ô {g.HienNhanLamHo}");
                if (rg != g.HienGiaoLamHo) bad.Add($"{g.Code}: Giao theo NC tách theo NC tổng {rg} ≠ ô {g.HienGiaoLamHo}");
                if (rh != g.LamHoGiu) bad.Add($"{g.Code}: hàng theo NC đang giữ tách theo NC tổng {rh} ≠ {g.LamHoGiu}");
                if (g.TheoNcRaw.Keys.Any(k => k != "" && !row.LamHoRuns.Any(r => HandoverLedgerService.TncLabel(r) == k))) bad.Add($"{g.Code}: nhãn NC không thuộc đoạn nào ({string.Join(",", g.TheoNcRaw.Keys)})");
                if (row.LamHoRuns.Count == 1 && g.TheoNcRaw.ContainsKey("")) bad.Add($"{g.Code}: PO 1 đoạn máy loại trừ mà có số theo NC không gán được NC");
                // [THEONC-NC rà độc lập Trung 1] Workflow ON + mọi đoạn có Taro (giao chỉ từ NC nguồn của đoạn, trả chỉ vào NC sau đoạn): số theo NC phải gán ĐÚNG đoạn —
                //   không có phần "không rõ NC", không NC nào đang giữ âm (trước: trả lỗi hàng làm hộ ở PO 2 đoạn rơi vào "" → "đang ở NC: -7")
                if (row.ApplyWorkflow && row.LamHoRuns.Count > 0 && row.LamHoRuns.All(r => r.HasTaro))
                {
                    if (g.TheoNcRaw.ContainsKey("")) bad.Add($"{g.Code}: Workflow ON, đoạn có Taro mà có số theo NC không gán được NC ({string.Join(" ", g.TheoNcRaw[""].Select(x => x.Key + "=" + x.Value))})");
                    foreach (var (nk, d) in g.TheoNcRaw)
                    {
                        decimal V(string k) => d.TryGetValue(k, out var v) ? v : 0m;
                        if (V("nhSend") - V("ghRet") - V("glLamHo") - V("glLhKho") < 0) bad.Add($"{g.Code}: hàng theo NC đang giữ ở {nk} âm");
                    }
                }
                foreach (var (ten, l) in new[] { ("Nhận", g.NhanTheoNc()), ("Giao", g.GiaoTheoNc()), ("đang giữ", g.GiuTheoNc()) })
                {   // [THEONC-NC rà độc lập] danh sách hiển thị: không mục âm, không lẫn "không rõ NC" với mục có NC (mọi lúc, cả OFF / dữ liệu lệch đoạn)
                    if (l.Any(x => x.Qty < 0) || l.Count > 1 && l.Any(x => x.Nc == "")) bad.Add($"{g.Code}: {ten} theo NC hiện mục âm / lẫn không rõ NC ({string.Join(" ", l.Select(x => x.Nc + "=" + x.Qty))})");
                    // Workflow ON + mọi đoạn có Taro: số đều gán đúng đoạn → không được rơi vào nhánh dự phòng (1 mục không rõ NC)
                    if (row.ApplyWorkflow && row.LamHoRuns.Count > 0 && row.LamHoRuns.All(r => r.HasTaro) && !g.TheoNcRaw.ContainsKey("") && l.Any(x => x.Nc == ""))
                        bad.Add($"{g.Code}: {ten} theo NC hiện không số NC dù số đều có NC ({string.Join(" ", l.Select(x => x.Nc + "=" + x.Qty))})");
                }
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
