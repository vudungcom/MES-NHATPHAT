using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MES.Web.Data.Entities;

public class User
{
    [Key]
    public int UserId { get; set; }

    [Required, MaxLength(50)]
    public string Username { get; set; } = "";

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string PasswordHash { get; set; } = "";

    /// <summary>[PIN-HASH] PIN lưu dạng hash PBKDF2 (~95 ký tự, như PasswordHash) — trước: chữ rõ, cột 20. DB có sẵn: chạy tools/sql/16_PIN_HASH.sql (ALTER COLUMN 200).</summary>
    [MaxLength(200)]
    public string? PIN { get; set; }

    public int? GroupId { get; set; }
    
    [ForeignKey("GroupId")]
    public virtual UserGroup? Group { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>[INTERNET-USER 2026-12-12] Được đăng nhập từ Internet (ngoài mạng xưởng). Chỉ có tác dụng khi Admin bật "Chặn đăng nhập từ Internet"
    /// (SystemSettings, MangNoiBo); tắt công tắc thì ai cũng vào từ mọi nơi như trước. Mặc định false. Cột thêm bằng tools/sql/26_INTERNET_USER.sql.
    /// Nguồn: HÙNG 12/12 13:13–13:18 (tích theo từng user; admin cũng theo ô tích).</summary>
    public bool AllowInternet { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }
}

public class UserGroup
{
    [Key]
    public int GroupId { get; set; }

    [Required, MaxLength(50)]
    public string GroupCode { get; set; } = "";  // ADMIN, KY_THUAT, LEADER_KT...

    [Required, MaxLength(100)]
    public string GroupName { get; set; } = "";

    /// <summary>
    /// Chuỗi JSON lưu trữ danh sách GroupPermissionSetting
    /// </summary>
    public string? Permissions { get; set; }

    public bool IsActive { get; set; } = true;
}