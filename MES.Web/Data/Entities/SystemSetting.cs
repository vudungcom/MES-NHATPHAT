using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MES.Web.Data.Entities;

// =====================================================================
// [INTERNET-USER 2026-12-12] Cài đặt hệ thống dạng Khoá → Giá trị (bảng SystemSettings, SQL tools/sql/26_INTERNET_USER.sql).
//   Hiện dùng 2 khoá của "Đăng nhập từ Internet" (MangNoiBo.KeyChan / KeyIpThem); cài đặt khác sau này thêm khoá mới, không cần bảng mới.
//   Nguồn: HÙNG 12/12 13:13 (cho phép từng user đăng nhập từ Internet, bình thường chỉ mạng nội bộ xưởng) + 13:18 OK cách làm.
// =====================================================================
[Table("SystemSettings")]
public class SystemSetting
{
    [Key, MaxLength(100)]
    public string SettingKey { get; set; } = "";

    [MaxLength(2000)]
    public string? SettingValue { get; set; }

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(100)]
    public string? UpdatedBy { get; set; }
}
