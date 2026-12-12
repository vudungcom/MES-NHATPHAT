-- =====================================================================================================
-- [INTERNET-USER] 2026-12-12 — BẢN GỬI HÙNG DUYỆT (CHƯA CHẠY). Gói INTERNET-USER (Hùng 12/12 13:13–13:18 "theo từng user / admin theo ô tích /
--   ra ngoài thì đăng xuất — làm luôn đi").
--   Vì sao: bình thường người dùng chỉ đăng nhập MES từ mạng nội bộ xưởng; Admin cho phép TỪNG người đăng nhập từ Internet.
--     1. Users.AllowInternet (bit, mặc định 0 = chỉ mạng xưởng) — ô tích "Vào từ Internet" ở Cài đặt › Danh sách User.
--     2. Bảng SystemSettings (Khoá → Giá trị): công tắc "Chặn đăng nhập từ Internet" + danh sách IP / dải tính thêm là mạng xưởng.
--        Mặc định công tắc TẮT (= như trước, không ai bị chặn) — Admin bật ở Cài đặt khi đã sẵn sàng (máy khách + Caddy + DNS nội bộ).
--        IP thêm sẵn 14.224.175.61 = IP tĩnh của xưởng Nhật Phát (người trong xưởng đi vòng qua router / tunnel hiện IP này → vẫn là mạng xưởng).
--   Chạy TRƯỚC khi chạy bản code INTERNET-USER (bản code cũ không đọc cột / bảng này nên chạy trước vẫn an toàn; bản code mới thiếu cột thì
--   KHÔNG đăng nhập được). Chạy lại nhiều lần không sao. SQL Server 2016 (không CREATE OR ALTER).
--   Quay lại (chỉ sau khi trả bản code cũ): ALTER TABLE dbo.Users DROP CONSTRAINT DF_Users_AllowInternet;
--     ALTER TABLE dbo.Users DROP COLUMN AllowInternet; DROP TABLE dbo.SystemSettings;
-- =====================================================================================================
USE [MES];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.Users', N'AllowInternet') IS NULL
    ALTER TABLE dbo.Users ADD AllowInternet bit NOT NULL
        CONSTRAINT DF_Users_AllowInternet DEFAULT (0);
GO

IF OBJECT_ID(N'dbo.SystemSettings', N'U') IS NULL
    CREATE TABLE dbo.SystemSettings (
        SettingKey   nvarchar(100)  NOT NULL CONSTRAINT PK_SystemSettings PRIMARY KEY,
        SettingValue nvarchar(2000) NULL,
        UpdatedAt    datetime2      NULL,
        UpdatedBy    nvarchar(100)  NULL
    );
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = N'DangNhap.ChanInternet')
    INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, UpdatedAt, UpdatedBy) VALUES (N'DangNhap.ChanInternet', N'0', GETDATE(), N'SQL 26');
IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = N'DangNhap.IpNoiBoThem')
    INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, UpdatedAt, UpdatedBy) VALUES (N'DangNhap.IpNoiBoThem', N'14.224.175.61', GETDATE(), N'SQL 26');
GO

-- Kiểm: cột có (1 byte), bảng có, công tắc = 0 (TẮT), số người đang được tích (mới chạy = 0)
SELECT COL_LENGTH(N'dbo.Users', N'AllowInternet') AS CotAllowInternet_Byte,
       (SELECT SettingValue FROM dbo.SystemSettings WHERE SettingKey = N'DangNhap.ChanInternet') AS CongTacChan,
       (SELECT SettingValue FROM dbo.SystemSettings WHERE SettingKey = N'DangNhap.IpNoiBoThem') AS IpThem,
       (SELECT COUNT(1) FROM dbo.Users WHERE AllowInternet = 1) AS SoNguoiDuocPhep;
GO
