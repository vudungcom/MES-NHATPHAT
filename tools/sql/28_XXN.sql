-- =====================================================================================================
-- [XXN-KH] 2026-12-13 — ĐÃ CHẠY (Hùng 13/12 08:38: Kind 36 dòng đều NULL · HandoverXxn 0 dòng · 2 CHECK bật, tin cậy). Gói XXN: tách mục "Xin xác nhận khách hàng (XXN)" khỏi nút "Sửa tại bộ phận mình".
--   Khách chốt Câu hỏi 8 (12/12 20:09): 8.2 A (KCS báo lỗi chỉ cần XXN → KCS giữ chiếc, không bàn giao) · 8.3 A (XXN NG cuối công đoạn →
--   hàng lỗi ở KCS cùng mã vụ → KCS trả khách xin phôi) · 8.4 A (chỉ KCS bấm "Kết quả XXN"). 8.1 (nhánh a: sửa xong chiếc vẫn là hàng lỗi,
--   chờ XXN — không ghi "sửa đạt") đang chờ khách tích lại bản sửa 13/12 — SQL này không đổi theo 8.1 (đã có chỗ cho "Sửa xong — chờ XXN").
--   Đề xuất mục XXN: HÙNG 12/12 16:06.
--
--   Vì sao cần SQL: phần mềm phải lưu (1) lần bấm thuộc mục XXN khác với lần "Sửa đạt" (lịch sử ghi "XXN KH", dòng 17 không đòi ghi giờ),
--   (2) mã vụ đang "chờ XXN" (chiếc đi tiếp như hàng mới hoặc gửi sửa, KCS XXN sau) và (3) Kết quả XXN của KCS cuối công đoạn.
--
--   A. HandoverRepairResults.Kind (cho phép trống) — loại của 1 lần "Kết quả sửa":
--        NULL     = sửa thường (như cũ — mọi dòng cũ giữ nguyên NULL)
--        'XXN'    = mục XXN chọn 1 "OK": khách nhận → chiếc đi như sửa đạt (cùng đích), không cần ghi giờ sửa;
--                   cũng dùng khi KCS bấm Kết quả XXN = OK cho chiếc đang ở ô Hàng lỗi của KCS (nhánh a.1)
--        'XXNCHO' = mục XXN chọn 3b "không sửa, chỉ XXN": chiếc đi tiếp như hàng mới (Gia công: xong NC đang làm), mã vụ chờ XXN
--        'SUACHO' = mục XXN chọn 3a "sửa xong rồi XXN" — bộ phận sửa bấm "Sửa xong — chờ XXN": chiếc vẫn là hàng lỗi của vụ
--                   (a.1: trả về KCS ô Hàng lỗi; a.2: Gia công làm tiếp như hàng mới, mã vụ đi theo)
--   B. Bảng mới HandoverXxn — các lần KCS đánh dấu / kết thúc XXN không qua "Kết quả sửa":
--        Kind 'CHO' = KCS chọn mục XXN 3a lúc gửi bộ phận khác sửa (nhánh a.1) — chỉ ghi dấu chờ XXN, hàng đi bằng phiếu gửi sửa (RefTxId)
--        Kind 'OK'  = Kết quả XXN = OK cho chiếc chờ XXN đang đi cùng hàng mới (a.2 / b.2) — khép mã vụ, không đổi số hàng
--        Kind 'NG'  = Kết quả XXN = NG cho chiếc đó — chiếc thành hàng lỗi ở KCS (cùng mã vụ), lấy từ Chưa kiểm / Đã kiểm xong (SourceCell),
--                     rồi KCS Trả khách xin phôi bằng phiếu Trả khách đã có
--      Không sửa / xoá dòng: huỷ = IsVoided + người / giờ / lý do (như các chứng từ khác, qua K5).
--   Mục XXN lựa chọn 2 "NG — trả khách xin phôi" dùng phiếu Trả khách đã có → không cần cột mới.
--
--   Chạy được TRƯỚC bản code mới (bản code hiện tại không đọc cột / bảng mới — cột Kind trống, bảng mới chưa ai ghi). Không đổi dữ liệu cũ.
--   Chạy lại nhiều lần không sao (có kiểm tồn tại). SQL Server 2016 (không CREATE OR ALTER).
--   Quay lại (chỉ khi bản code mới chưa chạy / chưa có dòng mới):
--     DROP TABLE dbo.HandoverXxn;
--     ALTER TABLE dbo.HandoverRepairResults DROP CONSTRAINT CK_HandoverRepairResults_Kind;
--     ALTER TABLE dbo.HandoverRepairResults DROP COLUMN Kind;
-- =====================================================================================================
USE [MES];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- A. HandoverRepairResults.Kind
IF COL_LENGTH(N'dbo.HandoverRepairResults', N'Kind') IS NULL
    ALTER TABLE dbo.HandoverRepairResults ADD Kind nvarchar(10) NULL;
GO
IF OBJECT_ID(N'dbo.CK_HandoverRepairResults_Kind', N'C') IS NULL
    ALTER TABLE dbo.HandoverRepairResults WITH CHECK ADD CONSTRAINT CK_HandoverRepairResults_Kind
        CHECK ([Kind] IS NULL OR [Kind] = N'XXN' OR [Kind] = N'XXNCHO' OR [Kind] = N'SUACHO');
GO

-- B. Bảng HandoverXxn
IF OBJECT_ID(N'dbo.HandoverXxn', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HandoverXxn
    (
        HandoverXxnId   bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_HandoverXxn PRIMARY KEY CLUSTERED,
        KhPlanDetailId  int    NOT NULL CONSTRAINT FK_HandoverXxn_KhPlanDetails
                            FOREIGN KEY REFERENCES dbo.KhPlanDetails (KhPlanDetailId),     -- NO ACTION (như các bảng con khác của PO)
        NgCaseId        bigint NOT NULL CONSTRAINT FK_HandoverXxn_NgCases
                            FOREIGN KEY REFERENCES dbo.NgCases (NgCaseId),                 -- mã vụ được XXN
        GroupCode       nvarchar(20) NOT NULL CONSTRAINT CK_HandoverXxn_Group
                            CHECK ([GroupCode] = N'KHO' OR [GroupCode] = N'GC' OR [GroupCode] = N'HTSP' OR [GroupCode] = N'KCS' OR [GroupCode] = N'PKG'),
                                                                                           -- bộ phận bấm (8.4 A: phần mềm chỉ cho KCS)
        Kind            nvarchar(10) NOT NULL CONSTRAINT CK_HandoverXxn_Kind
                            CHECK ([Kind] = N'CHO' OR [Kind] = N'OK' OR [Kind] = N'NG'),
        Qty             decimal(10,2) NOT NULL CONSTRAINT CK_HandoverXxn_Qty CHECK ([Qty] > 0),
        SourceCell      nvarchar(10) NULL CONSTRAINT CK_HandoverXxn_Source
                            CHECK ([SourceCell] IS NULL OR [SourceCell] = N'CHUA' OR [SourceCell] = N'DA'),   -- chỉ cho Kind NG
        RefTxId         bigint NULL CONSTRAINT FK_HandoverXxn_Tx
                            FOREIGN KEY REFERENCES dbo.HandoverTransactions (HandoverTxId), -- Kind CHO: phiếu gửi bộ phận khác sửa
        Notes           nvarchar(500) NULL,                -- người KCS đánh giá / ghi chú
        CreatedBy       int NOT NULL CONSTRAINT FK_HandoverXxn_CreatedBy FOREIGN KEY REFERENCES dbo.Users (UserId),
        CreatedAt       datetime2 NOT NULL,                -- giờ máy chủ lúc lưu
        IsVoided        bit NOT NULL CONSTRAINT DF_HandoverXxn_IsVoided DEFAULT (0),
        VoidReason      nvarchar(200) NULL,
        VoidedBy        int NULL CONSTRAINT FK_HandoverXxn_VoidedBy FOREIGN KEY REFERENCES dbo.Users (UserId),
        VoidedAt        datetime2 NULL,
        CONSTRAINT CK_HandoverXxn_SourceNg CHECK ([Kind] = N'NG' OR [SourceCell] IS NULL)
    );
    CREATE INDEX IX_HandoverXxn_Detail ON dbo.HandoverXxn (KhPlanDetailId, CreatedAt);
    CREATE INDEX IX_HandoverXxn_Case   ON dbo.HandoverXxn (NgCaseId);
END
GO

-- Kiểm: cột Kind có (mọi dòng cũ trống), bảng mới có, 0 dòng
SELECT N'HandoverRepairResults.Kind' AS Muc, COUNT(*) AS SoDong, SUM(CASE WHEN Kind IS NULL THEN 1 ELSE 0 END) AS SoDongTrong FROM dbo.HandoverRepairResults;
SELECT N'HandoverXxn' AS Muc, COUNT(*) AS SoDong FROM dbo.HandoverXxn;
SELECT name AS RangBuoc, is_disabled, is_not_trusted FROM sys.check_constraints
WHERE parent_object_id IN (OBJECT_ID(N'dbo.HandoverRepairResults'), OBJECT_ID(N'dbo.HandoverXxn')) ORDER BY name;
GO
