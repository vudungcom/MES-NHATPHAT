USE [MES];
GO
/* =====================================================================
   22_FROMCELL_XL.sql — [FROMCELL-XL 2026-12-11]
   Lỗi: form "Giao / xử lý hàng" báo "Lỗi máy chủ: Chưa lưu được" (log mes-20261211 10:30:39 → 10:34:45, 6 lần):
     The INSERT statement conflicted with the CHECK constraint "CK_HandoverTransactions_FromCell".
   Gốc: ràng buộc tạo 23/10 (2026-10-23_GN-CELL_FromCell.sql) chỉ cho FromCell = NULL / MOI / LOI / SUA.
     Từ Gói 15 (10/11, [SUA-XL-GIU]) code ghi thêm phiếu lấy từ ô "Hàng lỗi đã xử lý" (FromCell = XL):
     Trả hàng đã sửa, Sửa đạt → giao đến (N23). Bộ kiểm dùng EF giả không có CHECK nên không bắt được.
   Sửa: thêm XL vào ràng buộc (ToCell LOIV / XLBU không ghi vào FromCell — không đổi).
   Chạy lại được. Không sửa dữ liệu.
   ===================================================================== */
SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
GO

PRINT N'--- 1. Trước khi sửa: định nghĩa ràng buộc + số dòng theo FromCell';
SELECT name, definition, is_disabled, is_not_trusted
FROM sys.check_constraints WHERE name = N'CK_HandoverTransactions_FromCell';
SELECT FromCell, COUNT(*) AS SoDong FROM dbo.HandoverTransactions GROUP BY FromCell ORDER BY FromCell;

PRINT N'--- 1b. Lần lưu lỗi sáng nay có để lại Kết quả sửa dở của vụ VL000333 không (mong đợi 0 dòng)';
SELECT r.HandoverRepairResultId, r.GroupCode, r.SourceCell, r.QtyPass, r.QtyFail, r.CreatedAt, r.IsVoided
FROM dbo.HandoverRepairResults r JOIN dbo.NgCases c ON c.NgCaseId = r.NgCaseId
WHERE c.CaseNo = N'VL000333' AND r.CreatedAt >= '2026-12-11';
GO

BEGIN TRY
    BEGIN TRAN;
    IF OBJECT_ID(N'dbo.CK_HandoverTransactions_FromCell', N'C') IS NOT NULL
        ALTER TABLE dbo.HandoverTransactions DROP CONSTRAINT CK_HandoverTransactions_FromCell;
    ALTER TABLE dbo.HandoverTransactions WITH CHECK ADD CONSTRAINT CK_HandoverTransactions_FromCell
        CHECK (FromCell IS NULL OR FromCell IN (N'MOI', N'LOI', N'SUA', N'XL'));
    COMMIT;
    PRINT N'--- 2. ĐÃ SỬA ràng buộc FromCell (thêm XL)';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'--- 2. LỖI, đã quay lại như cũ: ' + ERROR_MESSAGE();
END CATCH
GO

PRINT N'--- 3. Sau khi sửa (definition phải có XL, is_not_trusted = 0)';
SELECT name, definition, is_disabled, is_not_trusted
FROM sys.check_constraints WHERE name = N'CK_HandoverTransactions_FromCell';
GO
