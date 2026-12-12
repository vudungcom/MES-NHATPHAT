using System.Net;
using System.Net.Sockets;
using MES.Web.Data;
using MES.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace MES.Web.Services;

// =====================================================================
// [INTERNET-USER 2026-12-12] Phân biệt người vào từ MẠNG XƯỞNG hay từ INTERNET (cùng gõ https://mes.nhatphat-ltd.vn/, xét IP người vào).
//   • IP người vào = Connection.RemoteIpAddress sau UseForwardedHeaders (Program.cs [RS-E11]): đi qua Caddy / cloudflared chạy trên chính máy chủ
//     thì là IP thật của người dùng; header X-Forwarded-For chỉ được tin khi đến từ 127.0.0.1 / ::1 (máy khác gửi giả không có tác dụng).
//   • Mạng xưởng = máy chủ (127.x / ::1) + dải IP nội bộ (10.x, 172.16–31.x, 192.168.x, 169.254.x, IPv6 fc00::/7 · fe80::/10)
//     + danh sách "IP / dải tính là mạng xưởng" Admin thêm ở Cài đặt (vd IP tĩnh của xưởng 14.224.175.61 — người trong xưởng đi vòng qua
//     router / tunnel hiện IP đó). 100.64.0.0/10 (mạng nhà mạng / VPN) KHÔNG tính là xưởng.
//   • Công tắc "Chặn đăng nhập từ Internet" TẮT (mặc định) → không chặn ai (như trước). BẬT → người vào từ Internet chỉ đăng nhập / dùng tiếp được
//     nếu tài khoản có tích "Vào từ Internet" (Users.AllowInternet). Admin cũng theo ô tích (vào từ máy chủ / mạng xưởng thì luôn được).
//   • Cài đặt đọc từ bảng SystemSettings, giữ trong bộ nhớ 15 giây (kiểm mỗi request không phải đọc DB); Admin lưu thì xoá bộ nhớ ngay.
//     Đọc lỗi (DB tạm mất) → dùng bản đọc được gần nhất, chưa có thì coi như TẮT (không khoá cả xưởng vì lỗi đọc — cùng tinh thần AuthGuard).
//   Nguồn: HÙNG 12/12 13:13 ("bình thường user chỉ được đăng nhập bằng mạng nội bộ", muốn cột tích cho phép từng user) + 13:18 OK:
//   a) theo từng user, b) admin cũng theo ô tích, c) đang đăng nhập trong xưởng mang ra ngoài thì đăng xuất ngay.
// =====================================================================
public sealed class CaiDatDangNhap
{
    /// <summary>BẬT = người vào từ Internet phải có tích "Vào từ Internet".</summary>
    public bool ChanInternet { get; set; }
    /// <summary>IP / dải (CIDR) tính thêm là mạng xưởng, cách nhau bằng dấu phẩy / chấm phẩy / xuống dòng.</summary>
    public string IpNoiBoThem { get; set; } = "";
    public DateTime? CapNhatLuc { get; set; }
    public string? CapNhatBoi { get; set; }
}

public static class MangNoiBo
{
    public const string KeyChan = "DangNhap.ChanInternet";
    public const string KeyIpThem = "DangNhap.IpNoiBoThem";
    public const int IpThemMaxLen = 2000;   // cột SettingValue
    public static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(15);

    private static readonly object _gate = new();
    private static CaiDatDangNhap? _cache;
    private static DateTime _cacheLuc;
    private static long _theHe;   // tăng mỗi lần XoaCache: lần đọc DB bắt đầu trước đó không được ghi đè bộ nhớ bằng bản cũ

    /// <summary>Xoá bộ nhớ đệm (sau khi Admin lưu; kịch bản kiểm dùng giữa các ca).</summary>
    public static void XoaCache() { lock (_gate) { _cache = null; _cacheLuc = default; _theHe++; } }

    /// <summary>Đọc cài đặt (bộ nhớ 15 giây). boQuaCache = đọc thẳng DB (trang Cài đặt).</summary>
    public static async Task<CaiDatDangNhap> DocAsync(AppDbContext db, bool boQuaCache = false)
    {
        var now = DateTime.UtcNow;
        long theHe;
        lock (_gate)
        {
            theHe = _theHe;
            if (!boQuaCache && _cache != null && now - _cacheLuc < CacheTtl) return _cache;
        }
        try
        {
            var rows = await db.SystemSettings.AsNoTracking()
                .Where(x => x.SettingKey == KeyChan || x.SettingKey == KeyIpThem).ToListAsync();
            var chan = rows.FirstOrDefault(x => x.SettingKey == KeyChan);
            var ip = rows.FirstOrDefault(x => x.SettingKey == KeyIpThem);
            var c = new CaiDatDangNhap
            {
                ChanInternet = string.Equals((chan?.SettingValue ?? "").Trim(), "1", StringComparison.Ordinal),
                IpNoiBoThem = ip?.SettingValue ?? "",
                CapNhatLuc = chan?.UpdatedAt,
                CapNhatBoi = chan?.UpdatedBy,
            };
            lock (_gate) if (theHe == _theHe) { _cache = c; _cacheLuc = now; }
            return c;
        }
        catch
        {
            if (boQuaCache) throw;   // trang Cài đặt: báo lỗi thật cho Admin (không hiện "đang TẮT" sai)
            lock (_gate) return _cache ?? new CaiDatDangNhap();
        }
    }

    /// <summary>Người dùng u (đang ở IP ip) có được đăng nhập / dùng tiếp không. ip rỗng / không đọc được = Internet.</summary>
    public static bool DuocVao(CaiDatDangNhap c, User u, string? ip)
        => !c.ChanInternet || u.AllowInternet || LaNoiBo(ip, c.IpNoiBoThem);

    /// <summary>IP (chuỗi) thuộc mạng xưởng không. Chuỗi rỗng / sai dạng → false (coi là Internet).</summary>
    public static bool LaNoiBo(string? ip, string? ipThem)
        => IPAddress.TryParse((ip ?? "").Trim(), out var a) && LaNoiBo(a, ipThem);

    public static bool LaNoiBo(IPAddress? a, string? ipThem)
    {
        if (a == null) return false;
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (IPAddress.IsLoopback(a)) return true;
        if (a.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = a.GetAddressBytes();
            if (b[0] == 10) return true;                                  // 10.0.0.0/8
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;     // 172.16.0.0/12
            if (b[0] == 192 && b[1] == 168) return true;                  // 192.168.0.0/16
            if (b[0] == 169 && b[1] == 254) return true;                  // 169.254.0.0/16 (link-local, máy không nhận được IP từ router)
        }
        else if (a.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = a.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return true;                       // fc00::/7 (ULA)
            if (b[0] == 0xFE && (b[1] & 0xC0) == 0x80) return true;       // fe80::/10 (link-local)
        }
        foreach (var (net, len) in DocDanhSach(ipThem, out _))
            if (TrongDai(a, net, len)) return true;
        return false;
    }

    /// <summary>Kiểm danh sách Admin nhập: trả lời lỗi (rỗng = hợp lệ).</summary>
    public static List<string> KiemDanhSach(string? ipThem)
    {
        var loi = new List<string>();
        if ((ipThem ?? "").Length > IpThemMaxLen) loi.Add($"Danh sách IP dài quá {IpThemMaxLen} ký tự.");
        DocDanhSach(ipThem, out var sai);
        foreach (var x in sai) loi.Add($"\"{x}\" không phải IP (vd 14.224.175.61) hoặc dải IP (vd 10.8.0.0/24; dải rộng nhất /8).");
        return loi;
    }

    /// <summary>Hiện IP cho người đọc (bỏ tiền tố ::ffff: của IPv4 qua IPv6).</summary>
    public static string HienIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return "(không xác định)";
        return IPAddress.TryParse(ip.Trim(), out var a) && a.IsIPv4MappedToIPv6 ? a.MapToIPv4().ToString() : ip.Trim();
    }

    private static readonly char[] Sep = { ',', ';', '\n', '\r', ' ', '\t' };

    private static List<(IPAddress Net, int Len)> DocDanhSach(string? ipThem, out List<string> sai)
    {
        var res = new List<(IPAddress, int)>();
        sai = new List<string>();
        foreach (var raw in (ipThem ?? "").Split(Sep, StringSplitOptions.RemoveEmptyEntries))
        {
            var t = raw.Trim();
            var slash = t.IndexOf('/');
            var ipPart = slash >= 0 ? t[..slash] : t;
            var laV6 = ipPart.Contains(':');
            if (!IPAddress.TryParse(ipPart, out var net) || (!laV6 && ipPart.Count(ch => ch == '.') != 3)) { sai.Add(t); continue; }   // IPv4 phải đủ 4 số: "14.224" / "14" không nhận (TryParse hiểu thành 14.0.0.224 / 0.0.0.14)
            if (!laV6 && net.ToString() != ipPart) { sai.Add(t); continue; }   // IPv4 viết lạ (số 0 đầu = bát phân, vd "010.1.2.3" → 8.1.2.3): không nhận, tránh hiểu sai — rà độc lập 12/12
            if (net.IsIPv4MappedToIPv6) net = net.MapToIPv4();
            var max = net.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
            var len = max;
            if (slash >= 0 && (!int.TryParse(t[(slash + 1)..], out len) || len < 0 || len > max)) { sai.Add(t); continue; }
            if (len < (max == 32 ? 8 : 16)) { sai.Add(t); continue; }   // dải quá rộng (vd 0.0.0.0/0 = cả Internet thành "mạng xưởng") — gõ nhầm là mất tác dụng chặn
            res.Add((net, len));
        }
        return res;
    }

    private static bool TrongDai(IPAddress a, IPAddress net, int len)
    {
        if (a.AddressFamily != net.AddressFamily) return false;
        var x = a.GetAddressBytes(); var y = net.GetAddressBytes();
        int full = len / 8, rest = len % 8;
        for (int i = 0; i < full; i++) if (x[i] != y[i]) return false;
        if (rest == 0) return true;
        int mask = 0xFF << (8 - rest) & 0xFF;
        return (x[full] & mask) == (y[full] & mask);
    }
}
