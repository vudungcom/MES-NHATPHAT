USE [MES];
GO
/* =====================================================================
   25_MA_GOP_O_DAU.sql — [BO-MA-GOP 2026-12-11] CHỈ ĐỌC (không ghi gì vào DB)
   Hùng 11/12 17:37: "3T, 3V, 3R, 3K xoá tất cả mã này đi, sau này không dùng mã tổng kiểu này nữa".
   Trước khi xoá phải biết mã đang nằm ở đâu trên DB thật:
     - WTS tiêu chuẩn: danh mục mã + khai báo mã gộp (3T thay 3T1 + 3T2 + 3T3 …)
     - Part Master: Taro (cột Mã CV, trống thì NC) · Bavia / Rửa / KCS / Đóng gói (cột NC = mã CV)
     - PO đã chụp quy trình (snapshot) + PO đó đã có WTS chưa
     - Dòng WTS đã ghi mã đó
   Kết quả: 1 bảng duy nhất (Muc · Ma · Noi · ChiTiet) — Hùng bấm chuột phải ô góc trái kết quả → Copy with Headers → gửi Claude.
   Chạy lại được.
   ===================================================================== */
SET NOCOUNT ON;
DECLARE @ma TABLE (Ma nvarchar(50) PRIMARY KEY);
INSERT INTO @ma VALUES (N'3T'), (N'3V'), (N'3R'), (N'3K'), (N'2D');
-- + mọi mã đang khai là mã gộp trong WTS tiêu chuẩn (bắt mã tổng khác nếu có)
INSERT INTO @ma SELECT DISTINCT LTRIM(RTRIM(g.GopTaskCode)) FROM dbo.StandardWtsTaskGops g
 WHERE g.IsActive = 1 AND LTRIM(RTRIM(g.GopTaskCode)) NOT IN (SELECT Ma FROM @ma);

SELECT * FROM (
  SELECT 1 AS STT, N'1 WTS tieu chuan' AS Muc, t.TaskCode AS Ma, t.CategoryCode AS Noi,
         N'TaskId ' + CAST(t.TaskId AS nvarchar(20)) + N' · ' + t.TaskName + N' · IsActive ' + CAST(t.IsActive AS nvarchar(1)) AS ChiTiet
    FROM dbo.StandardWtsTasks t WHERE t.TaskCode IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 2, N'2 Khai bao ma gop', g.GopTaskCode, g.PartTaskCode, N'IsActive ' + CAST(g.IsActive AS nvarchar(1)) + N' · Id ' + CAST(g.Id AS nvarchar(20))
    FROM dbo.StandardWtsTaskGops g WHERE g.GopTaskCode IN (SELECT Ma FROM @ma) OR g.PartTaskCode IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 3, N'3 Part Master Taro', COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC), p.PartNo,
         N'NC ' + s.NC + N' · Ma CV ' + ISNULL(s.WtsTaskCode, N'') + N' · thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1))
         + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1)) + N' · Part IsActive ' + CAST(p.IsActive AS nvarchar(1)) + N' Obsolete ' + CAST(p.IsObsolete AS nvarchar(1))
    FROM dbo.PartTaroSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId
   WHERE COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) IN (SELECT Ma FROM @ma)
  UNION ALL
  -- các dòng Taro KHÁC của cùng Part (để biết Part có đủ mã lẻ 3T1/3T2/3T3 không — xoá 3T có làm mất bước Taro không)
  SELECT 4, N'4 Taro cung Part (ma le)', COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC), p.PartNo,
         N'NC ' + s.NC + N' · thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1))
    FROM dbo.PartTaroSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId
   WHERE s.IsActive = 1 AND COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) NOT IN (SELECT Ma FROM @ma)
     AND s.PartId IN (SELECT s2.PartId FROM dbo.PartTaroSteps s2 WHERE COALESCE(NULLIF(s2.WtsTaskCode, N''), s2.NC) IN (SELECT Ma FROM @ma))
  UNION ALL
  SELECT 5, N'5 Part Master Bavia', s.NC, p.PartNo, N'thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1)) + N' · Part IsActive ' + CAST(p.IsActive AS nvarchar(1))
    FROM dbo.PartBaviaSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 6, N'6 Part Master Rua', s.NC, p.PartNo, N'thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1)) + N' · Part IsActive ' + CAST(p.IsActive AS nvarchar(1))
    FROM dbo.PartWashingSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 7, N'7 Part Master KCS', s.NC, p.PartNo, N'thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1)) + N' · Part IsActive ' + CAST(p.IsActive AS nvarchar(1))
    FROM dbo.PartInspectionSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 8, N'8 Part Master Dong goi', s.NC, p.PartNo, N'thu tu ' + CAST(s.StepOrder AS nvarchar(10)) + N' · dong IsActive ' + CAST(s.IsActive AS nvarchar(1)) + N' · Part IsActive ' + CAST(p.IsActive AS nvarchar(1))
    FROM dbo.PartPackagingSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 9, N'9 PO da chup (Taro)', COALESCE(NULLIF(x.WtsTaskCode, N''), x.NC), d.PurchaseOrder,
         N'KhPlanDetailId ' + CAST(d.KhPlanDetailId AS nvarchar(20)) + N' · co WTS ' + CASE WHEN EXISTS (SELECT 1 FROM dbo.WtsProductionLogs w WHERE w.KhPlanDetailId = d.KhPlanDetailId AND w.IsVoided = 0) THEN N'CO' ELSE N'chua' END
    FROM dbo.KhPlanRouteSnapshotTaro x JOIN dbo.KhPlanDetails d ON d.KhPlanDetailId = x.KhPlanDetailId WHERE COALESCE(NULLIF(x.WtsTaskCode, N''), x.NC) IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 10, N'10 PO da chup (Bavia/Rua/KCS)', x.NC, d.PurchaseOrder, N'Bavia · KhPlanDetailId ' + CAST(d.KhPlanDetailId AS nvarchar(20))
    FROM dbo.KhPlanRouteSnapshotBavia x JOIN dbo.KhPlanDetails d ON d.KhPlanDetailId = x.KhPlanDetailId WHERE x.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 10, N'10 PO da chup (Bavia/Rua/KCS)', x.NC, d.PurchaseOrder, N'Rua · KhPlanDetailId ' + CAST(d.KhPlanDetailId AS nvarchar(20))
    FROM dbo.KhPlanRouteSnapshotWashing x JOIN dbo.KhPlanDetails d ON d.KhPlanDetailId = x.KhPlanDetailId WHERE x.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 10, N'10 PO da chup (Bavia/Rua/KCS)', x.NC, d.PurchaseOrder, N'KCS · KhPlanDetailId ' + CAST(d.KhPlanDetailId AS nvarchar(20))
    FROM dbo.KhPlanRouteSnapshotInspection x JOIN dbo.KhPlanDetails d ON d.KhPlanDetailId = x.KhPlanDetailId WHERE x.NC IN (SELECT Ma FROM @ma)
  UNION ALL
  SELECT 11, N'11 Dong WTS da ghi', w.WtsCode, N'', N'so dong chua huy ' + CAST(COUNT(*) AS nvarchar(20)) + N' · so PO ' + CAST(COUNT(DISTINCT w.KhPlanDetailId) AS nvarchar(20))
    FROM dbo.WtsProductionLogs w WHERE w.IsVoided = 0 AND w.WtsCode IN (SELECT Ma FROM @ma) GROUP BY w.WtsCode
) k ORDER BY STT, Ma, Noi;
GO
