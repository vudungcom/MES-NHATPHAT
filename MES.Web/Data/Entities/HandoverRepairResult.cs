using System;
using System.Collections.Generic;

namespace MES.Web.Data.Entities
{
    /// <summary>
    /// [GC-SUA-TAI-CHO 2026-11-04] "Kết quả sửa" — chứng từ NỘI BỘ của nhóm đang giữ hàng lỗi (Kho / GC / HTSP / KCS / Đóng gói).
    /// Khách chốt 04/11 14:53: nhóm nào cũng có thể sửa tại chỗ; hàng sửa ĐẠT phải có KCS xác nhận rồi mới làm tiếp;
    /// hàng KHÔNG ĐẠT theo quy trình lỗi bình thường (ở lại ô Hàng lỗi của nhóm, cùng vụ).
    /// Lấy từ ô Hàng sửa (SUA: nhóm khác gửi nhờ sửa) hoặc ô Hàng lỗi (LOI: hàng lỗi của mình), 1 chứng từ = 1 vụ lỗi.
    /// QtyPass = đạt (chứng từ cũ: chờ KCS xác nhận — bảng HandoverRepairChecks · [N17-KCS-BO 23/11] chứng từ mới: kèm 1 dòng tự xác nhận, vào thẳng ô đạt); QtyFail = không đạt (chỉ khi lấy từ SUA → ô Hàng lỗi cùng vụ ngay).
    /// Không lưu số tồn: sổ chung HandoverLedgerService tính lại (L6). Chỉ ghi thêm: sai thì huỷ, không sửa / xoá.
    /// </summary>
    /// <summary>[XXN-KH 2026-12-13] Giá trị cột HandoverRepairResults.Kind (SQL 28 — CHECK NULL / XXN / XXNCHO / SUACHO) + HandoverXxn.Kind.</summary>
    public static class HandoverRepairKind
    {
        /// <summary>Mục XXN chọn 1 "OK — khách nhận": chiếc đi như sửa đạt, không cần ghi giờ sửa.</summary>
        public const string Xxn    = "XXN";
        /// <summary>Mục XXN chọn 3b "không sửa, chỉ XXN sau gia công": chiếc đi tiếp như hàng mới, mã vụ chờ XXN.</summary>
        public const string XxnCho = "XXNCHO";
        /// <summary>[XXN-3A 2026-12-13] Mục XXN chọn 3a "Sửa xong — chờ XXN": bộ phận sửa xong, chiếc VẪN là hàng lỗi tới khi KCS XXN (không ghi "sửa đạt").
        ///   (a.1) ô Hàng sửa (bộ phận khác gửi sửa): ghi như số "chưa đạt" (QtyFail) + phiếu tự trả nơi BÁO LỖI ô chỉ định LOIV ("Hàng sửa trả về chưa đạt");
        ///   (a.2) ô Hàng lỗi của mình (Gia công / HTSP, vụ mình phát hiện): như 3b (QtyPass, chiếc đi tiếp như hàng mới, vụ chờ XXN).
        ///   Nguồn: KHÁCH 12/12 20:11 (8.1) + 13/12 14:36 ("hàng sửa xog r quay về kcs để xxn khách hàng nên vào ô hàng đã sửa chưa đạt"); HÙNG 13/12 14:41 "cứ làm đi".</summary>
        public const string SuaCho = "SUACHO";
        /// <summary>HandoverXxn.Kind: KCS kết thúc XXN — khách nhận / khách không nhận / (a.1) đánh dấu chờ.</summary>
        public const string KqOk = "OK", KqNg = "NG", KqCho = "CHO";
        /// <summary>HandoverXxn.SourceCell khi NG: chiếc đang ở Chưa kiểm / Đã kiểm xong chưa giao của KCS.</summary>
        public const string SrcChua = "CHUA", SrcDa = "DA";
        public static bool IsXxn(string? kind) => kind is Xxn or XxnCho or SuaCho;
        /// <summary>[XXN-3A] Loại để vụ "chờ XXN" khi chiếc đi tiếp như hàng mới (3b, hoặc 3a ở ô Hàng lỗi của mình — a.2).</summary>
        public static bool IsCho(string? kind) => kind is XxnCho or SuaCho;
    }

    public class HandoverRepairResult
    {
        public long HandoverRepairResultId { get; set; }
        public int KhPlanDetailId { get; set; }

        /// <summary>Nhóm sửa = nhóm đang giữ hàng: KHO | GC | HTSP | KCS | PKG</summary>
        public string GroupCode { get; set; } = string.Empty;

        /// <summary>Lấy từ ô: SUA (Hàng sửa) | LOI (Hàng lỗi)</summary>
        public string SourceCell { get; set; } = string.Empty;

        /// <summary>Vụ lỗi lấy hàng. NULL = hàng lỗi cũ chưa có mã vụ.</summary>
        public long? NgCaseId { get; set; }

        /// <summary>Số sửa đạt — chờ KCS xác nhận.</summary>
        public decimal QtyPass { get; set; }

        /// <summary>Số sửa không đạt — chỉ khi lấy từ ô Hàng sửa: vào ô Hàng lỗi của nhóm, cùng vụ.</summary>
        public decimal QtyFail { get; set; }

        /// <summary>Gia công: NC làm tiếp cho hàng đạt (sau khi KCS xác nhận). NULL = như hàng mới (NC đầu / Nhận vào).</summary>
        public string? ToNC { get; set; }

        public string? Notes { get; set; }

        /// <summary>[XXN-KH 2026-12-13] Loại lần bấm (SQL 28): NULL = sửa thường (mọi dòng cũ) · XXN = mục XXN chọn 1 "OK — khách nhận" (đi như sửa đạt,
        ///   không cần ghi giờ sửa) · XXNCHO = mục XXN chọn 3b "không sửa, chỉ XXN sau gia công" (chiếc đi tiếp như hàng mới, mã vụ chờ XXN)
        ///   · SUACHO = "Sửa xong — chờ XXN" (nhánh 3a — chờ khách tích lại 8.1, phần mềm chưa ghi loại này). Xem HandoverRepairKind.</summary>
        public string? Kind { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }

        public bool IsVoided { get; set; }
        public string? VoidReason { get; set; }
        public int? VoidedBy { get; set; }
        public DateTime? VoidedAt { get; set; }

        public KhPlanDetail KhPlanDetail { get; set; } = null!;
        public User CreatedByUser { get; set; } = null!;
        public User? VoidedByUser { get; set; }
        public ICollection<HandoverRepairCheck> Checks { get; set; } = new List<HandoverRepairCheck>();
    }
}
