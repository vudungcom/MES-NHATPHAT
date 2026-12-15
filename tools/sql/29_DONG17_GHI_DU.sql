-- =====================================================================================================
-- [DONG17-GHI-DU] 2026-12-14 — BẢN GỬI HÙNG DUYỆT (CHƯA CHẠY). Gói dòng 17 "ghi đủ giờ sửa mới giao" + cộng dồn Số lượng theo vụ
--   (khách 12/12 Câu hỏi 6: 6.1–6.4 A; Hùng 14/12 16:43 cho Claude tự quyết).
--   Vì sao:
--     1. WorkerActivityLogs.ProcessGroup — bộ phận của dòng "Việc không ra sản phẩm" (KHO / GC / HTSP / KCS / PKG), chốt lúc lưu
--        (= bộ phận đang giữ vụ, như ô Số lượng đã tính). Cần để cộng dồn theo (bộ phận, vụ): người / mã CV đổi nhóm sau này không làm lệch số.
--        NULL = dòng cũ / việc chung (không PO) → không tính vào luật mới.
--     2. SystemSettings 'Dong17.ApDungTu' = mốc áp luật. Dòng ghi giờ + Kết quả sửa TRƯỚC mốc không tính (vụ đang sửa dở giữ như cũ — 6.4 A).
--        Đặt sẵn 2026-12-15 00:00 (bản code lên tối 14/12, khách test 15/12). Lên bản muộn hơn thì sửa giá trị này = giờ chạy bản mới.
--   Chạy TRƯỚC khi chạy bản code DONG17 (bản code cũ không đọc cột / dòng này nên chạy trước vẫn an toàn; bản code mới thiếu cột thì
--   trang Nhập WTS / Giao nhận lỗi). Chạy lại nhiều lần không sao. SQL Server 2016 (không CREATE OR ALTER). Không đổi dữ liệu cũ.
--   Quay lại (chỉ sau khi trả bản code cũ): ALTER TABLE dbo.WorkerActivityLogs DROP CONSTRAINT CK_WorkerActivityLogs_ProcessGroup;
--     ALTER TABLE dbo.WorkerActivityLogs DROP COLUMN ProcessGroup; DELETE dbo.SystemSettings WHERE SettingKey = N'Dong17.ApDungTu';
-- =====================================================================================================
USE [MES];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.WorkerActivityLogs', N'ProcessGroup') IS NULL
    ALTER TABLE dbo.WorkerActivityLogs ADD ProcessGroup nvarchar(20) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WorkerActivityLogs_ProcessGroup')
    ALTER TABLE dbo.WorkerActivityLogs WITH CHECK ADD CONSTRAINT CK_WorkerActivityLogs_ProcessGroup
        CHECK (ProcessGroup IS NULL OR ProcessGroup IN (N'KHO', N'GC', N'HTSP', N'KCS', N'PKG'));
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = N'Dong17.ApDungTu')
    INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, UpdatedAt, UpdatedBy)
    VALUES (N'Dong17.ApDungTu', N'2026-12-15T00:00:00', GETDATE(), N'SQL 29');
GO

-- Kiểm sau khi chạy (mong đợi: 1 · 1 · 0 · 2026-12-15T00:00:00)
SELECT CASE WHEN COL_LENGTH(N'dbo.WorkerActivityLogs', N'ProcessGroup') IS NULL THEN 0 ELSE 1 END AS CoCot,
       (SELECT COUNT(*) FROM sys.check_constraints WHERE name = N'CK_WorkerActivityLogs_ProcessGroup' AND is_not_trusted = 0) AS CheckTinCay,
       (SELECT COUNT(*) FROM dbo.WorkerActivityLogs WHERE ProcessGroup IS NOT NULL) AS DongCoBoPhan,
       (SELECT SettingValue FROM dbo.SystemSettings WHERE SettingKey = N'Dong17.ApDungTu') AS MocApDung;
GO
