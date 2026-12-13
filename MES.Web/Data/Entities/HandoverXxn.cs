using System;

namespace MES.Web.Data.Entities
{
    /// <summary>
    /// [XXN-KH 2026-12-13] Một lần KCS bấm về "Xin xác nhận khách hàng (XXN)" cho mã vụ đang "chờ XXN" (bảng HandoverXxn — SQL 28_XXN, Hùng chạy 13/12 08:38).
    /// Nguồn: HÙNG 12/12 16:06 (tách mục XXN khỏi "Sửa tại bộ phận mình"); KHÁCH 12/12 20:09 Câu hỏi 8: 8.3 A (XXN NG cuối công đoạn → hàng lỗi ở KCS cùng mã vụ
    ///        → KCS trả khách xin phôi), 8.4 A (chỉ KCS bấm "Kết quả XXN").
    /// Kind: CHO = KCS đánh dấu chờ XXN khi gửi bộ phận khác sửa (nhánh a.1 — chờ khách tích lại 8.1, phần mềm chưa ghi loại này)
    ///       · OK = khách nhận: khép mã vụ, không đổi số hàng · NG = khách không nhận: chiếc thành hàng lỗi ở KCS (cùng mã vụ), lấy từ
    ///       Chưa kiểm (SourceCell CHUA) / Đã kiểm xong chưa giao (DA) của KCS.
    /// Không lưu số tồn: sổ chung HandoverLedgerService tính lại. Chỉ ghi thêm: sai thì huỷ (IsVoided + người / giờ / lý do, K5 kiểm trước khi huỷ).
    /// </summary>
    public class HandoverXxn
    {
        public long HandoverXxnId { get; set; }
        public int KhPlanDetailId { get; set; }
        public long NgCaseId { get; set; }
        /// <summary>Bộ phận bấm (8.4 A: phần mềm chỉ cho KCS).</summary>
        public string GroupCode { get; set; } = string.Empty;
        /// <summary>CHO | OK | NG</summary>
        public string Kind { get; set; } = string.Empty;
        public decimal Qty { get; set; }
        /// <summary>Chỉ cho NG: CHUA (Chưa kiểm) | DA (Đã kiểm xong chưa giao).</summary>
        public string? SourceCell { get; set; }
        /// <summary>Kind CHO: phiếu gửi bộ phận khác sửa.</summary>
        public long? RefTxId { get; set; }
        /// <summary>Người KCS đánh giá / ghi chú.</summary>
        public string? Notes { get; set; }
        public int CreatedBy { get; set; }
        /// <summary>Giờ máy chủ lúc lưu.</summary>
        public DateTime CreatedAt { get; set; }
        public bool IsVoided { get; set; }
        public string? VoidReason { get; set; }
        public int? VoidedBy { get; set; }
        public DateTime? VoidedAt { get; set; }

        public User CreatedByUser { get; set; } = null!;
        public User? VoidedByUser { get; set; }
    }
}
