-- =====================================================================================================
-- [ACT-SL-VU] 2026-12-12 — BẢN GỬI HÙNG DUYỆT (CHƯA CHẠY). Dòng 17 Google Sheet "test giao nhận" (Việc không ra sản phẩm khi sửa hàng có mã PO).
--   Khách chốt 12/12 (Hùng chuyển 14:25): Câu 2 = A (ô Số lượng, tối đa = số bộ phận ĐANG GIỮ) · Câu 3 = A (có PO thì bắt buộc mã vụ;
--   chỉ hiện PO + mã vụ bộ phận đang giữ hàng lỗi). Câu 5 (hàng đã sửa xong chưa giao có tính "đang giữ") chờ khách — không đổi SQL này.
--   Vì sao: bảng WorkerActivityLogs ("Việc không ra sản phẩm") chưa có cột số lượng → thêm cột Qty (cho phép trống).
--     Dòng cũ để trống (NULL) — không đổi dữ liệu cũ. Số lượng chỉ để tra cứu giờ sửa, KHÔNG vào sổ Giao nhận (L6 không đổi).
--     Ràng buộc: trống hoặc > 0. Kiểu decimal(10,2) như số lượng WTS (WtsProductionLogs.QtyDone).
--   Chạy được NGAY, trước khi có bản code mới (bản code cũ không đọc cột này nên chạy trước vẫn an toàn). Khách không cần kiểm SQL này.
--   Chạy lại nhiều lần không sao. SQL Server 2016.
--   Quay lại (chỉ sau khi trả bản code cũ): ALTER TABLE dbo.WorkerActivityLogs DROP CONSTRAINT CK_WorkerActivityLogs_Qty;
--     ALTER TABLE dbo.WorkerActivityLogs DROP COLUMN Qty;
-- =====================================================================================================
USE [MES];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.WorkerActivityLogs', N'Qty') IS NULL
    ALTER TABLE dbo.WorkerActivityLogs ADD Qty decimal(10,2) NULL;
GO

IF OBJECT_ID(N'dbo.CK_WorkerActivityLogs_Qty', N'C') IS NULL
    ALTER TABLE dbo.WorkerActivityLogs WITH CHECK ADD CONSTRAINT CK_WorkerActivityLogs_Qty CHECK ([Qty] IS NULL OR [Qty] > 0);
GO

SELECT c.name AS Cot, t.name AS Kieu, c.precision, c.scale, c.is_nullable AS ChoTrong
FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.WorkerActivityLogs') AND c.name = N'Qty';
SELECT name AS RangBuoc, definition AS DieuKien FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.WorkerActivityLogs');
SELECT COUNT(*) AS SoDongCu, SUM(CASE WHEN Qty IS NULL THEN 1 ELSE 0 END) AS SoDongQtyTrong FROM dbo.WorkerActivityLogs;
GO
