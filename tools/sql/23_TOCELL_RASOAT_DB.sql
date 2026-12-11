USE [MES];
GO
/* =====================================================================
   23_TOCELL_RASOAT_DB.sql — [TOCELL-LOIV-XLBU][RASOAT-DB 2026-12-11]
   PHẦN A — Sửa lỗi "Chưa lưu được" (log mes-20261211 10:49:18):
     The INSERT statement conflicted with the CHECK constraint "CK_HandoverTransactions_ToCell".
     Gốc: CHECK ToCell (tạo ngoài repo, 24/10 GN-CELL2) chưa có 2 ô chỉ định mới của code:
       LOIV — phiếu phần mềm tự trả chiếc "Sửa chưa đạt" về nơi làm lỗi (Gói G-E [N18-TRAVE] 25/11)
       XLBU — phiếu Kho → Gia công phôi khách gửi bù theo mã vụ (Gói G-F [N19-BU-VU] 26/11)
     Sửa: CHECK ToCell = NULL / MOI / LOI / SUA / XL / LOIV / XLBU (đúng các giá trị HandoverService ghi, dòng 882).
     Không đổi code, không sửa dữ liệu. Lỗi thì tự quay lại như cũ.
   PHẦN B — Rà soát 1 lượt: in TOÀN BỘ ràng buộc CHECK, chỉ mục UNIQUE, khoá ngoại, trigger và cột của DB thật
     thành 1 bảng (1 cột "Dong") để Claude đối chiếu hết với code — không để khách gặp lắt nhắt từng cái.
     → Chạy xong: chuột phải vào lưới kết quả CUỐI CÙNG (bảng 1 cột "Dong") → Save Results As…
       → lưu vào mes-prototype\tools\sql\ketqua_23.csv
   Chạy lại được.
   ===================================================================== */
SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
GO

PRINT N'--- A1. Trước khi sửa';
SELECT name, definition, is_disabled, is_not_trusted
FROM sys.check_constraints WHERE name = N'CK_HandoverTransactions_ToCell';
SELECT ToCell, COUNT(*) AS SoDong FROM dbo.HandoverTransactions GROUP BY ToCell ORDER BY ToCell;
GO

BEGIN TRY
    BEGIN TRAN;
    IF OBJECT_ID(N'dbo.CK_HandoverTransactions_ToCell', N'C') IS NOT NULL
        ALTER TABLE dbo.HandoverTransactions DROP CONSTRAINT CK_HandoverTransactions_ToCell;
    ALTER TABLE dbo.HandoverTransactions WITH CHECK ADD CONSTRAINT CK_HandoverTransactions_ToCell
        CHECK (ToCell IS NULL OR ToCell IN (N'MOI', N'LOI', N'SUA', N'XL', N'LOIV', N'XLBU'));
    COMMIT;
    PRINT N'--- A2. ĐÃ SỬA ràng buộc ToCell (thêm LOIV, XLBU)';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'--- A2. LỖI, đã quay lại như cũ: ' + ERROR_MESSAGE();
END CATCH
GO

PRINT N'--- A3. Sau khi sửa (definition phải có LOIV, XLBU; is_not_trusted = 0)';
SELECT name, definition, is_disabled, is_not_trusted
FROM sys.check_constraints WHERE name = N'CK_HandoverTransactions_ToCell';
GO

PRINT N'--- B. Rà soát DB — LƯU BẢNG CUỐI: Save Results As → tools\sql\ketqua_23.csv';
/* [RASOAT-DB bản 2] Bản 1 lỗi Msg 451 (cột hệ thống khác collation khi ghép chuỗi). Không dùng COLLATE (luật dự án):
   đổ từng mục vào bảng tạm #r (mọi cột cùng collation của bảng tạm) rồi mới ghép thành 1 dòng. */
IF OBJECT_ID(N'tempdb..#r') IS NOT NULL DROP TABLE #r;
CREATE TABLE #r (Nhom int NOT NULL, Loai nvarchar(20) NOT NULL, Bang nvarchar(256) NULL, Ten nvarchar(256) NULL,
    C1 nvarchar(max) NULL, C2 nvarchar(max) NULL, C3 nvarchar(max) NULL, C4 nvarchar(max) NULL,
    C5 nvarchar(max) NULL, C6 nvarchar(max) NULL, C7 nvarchar(max) NULL);

INSERT INTO #r (Nhom, Loai, Bang, Ten, C1, C2, C3)
SELECT 1, N'CHECK', OBJECT_NAME(c.parent_object_id), c.name, c.definition,
       CAST(c.is_disabled AS nvarchar(1)), CAST(c.is_not_trusted AS nvarchar(1))
FROM sys.check_constraints c;

INSERT INTO #r (Nhom, Loai, Bang, Ten, C1, C2)
SELECT 2, N'UNIQUE', OBJECT_NAME(i.object_id), i.name,
       STUFF((SELECT N' + ' + col.name FROM sys.index_columns ic JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0 ORDER BY ic.key_ordinal FOR XML PATH('')), 1, 3, N''),
       i.filter_definition
FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
WHERE i.is_unique = 1 AND i.is_primary_key = 0;

INSERT INTO #r (Nhom, Loai, Bang, Ten, C1, C2, C3, C4, C5)
SELECT 3, N'FK', OBJECT_NAME(f.parent_object_id), f.name,
       STUFF((SELECT N' + ' + COL_NAME(fc.parent_object_id, fc.parent_column_id) FROM sys.foreign_key_columns fc WHERE fc.constraint_object_id = f.object_id FOR XML PATH('')), 1, 3, N''),
       OBJECT_NAME(f.referenced_object_id), f.delete_referential_action_desc,
       CAST(f.is_disabled AS nvarchar(1)), CAST(f.is_not_trusted AS nvarchar(1))
FROM sys.foreign_keys f;

INSERT INTO #r (Nhom, Loai, Bang, Ten, C1)
SELECT 4, N'TRIGGER', OBJECT_NAME(tr.parent_id), tr.name, CAST(tr.is_disabled AS nvarchar(1))
FROM sys.triggers tr;

INSERT INTO #r (Nhom, Loai, Bang, Ten, C1, C2, C3, C4, C5, C6, C7)
SELECT 5, N'COL', t.name, RIGHT(N'0000' + CAST(col.column_id AS nvarchar(4)), 4), col.name, ty.name,
       CASE WHEN col.max_length = -1 THEN N'max'
            WHEN ty.name IN (N'nvarchar', N'nchar') THEN CAST(col.max_length / 2 AS nvarchar(10))
            ELSE CAST(col.max_length AS nvarchar(10)) END,
       CAST(col.precision AS nvarchar(3)) + N'.' + CAST(col.scale AS nvarchar(3)),
       CAST(col.is_nullable AS nvarchar(1)), CAST(col.is_computed AS nvarchar(1)), dc.definition
FROM sys.tables t JOIN sys.columns col ON col.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = col.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id = col.default_object_id;

SELECT Loai + N'|' + ISNULL(Bang, N'(DB)') + N'|' + ISNULL(Ten, N'')
       + N'|' + REPLACE(REPLACE(REPLACE(ISNULL(C1, N''), N',', N';'), CHAR(13), N' '), CHAR(10), N' ')
       + N'|' + REPLACE(ISNULL(C2, N''), N',', N';') + N'|' + REPLACE(ISNULL(C3, N''), N',', N';')
       + N'|' + ISNULL(C4, N'') + N'|' + ISNULL(C5, N'') + N'|' + ISNULL(C6, N'')
       + N'|' + REPLACE(ISNULL(C7, N''), N',', N';') AS Dong
FROM #r
ORDER BY Nhom, Bang, Ten;

DROP TABLE #r;
GO
