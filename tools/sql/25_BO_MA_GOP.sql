USE [MES];
GO
/* =====================================================================
   25_BO_MA_GOP.sql — [BO-MA-GOP 2026-12-11] Bỏ hẳn mã tổng 3T / 3V / 3R / 3K
   Hùng 11/12 17:37 + 17:48: "3T, 3V, 3R, 3K xoá tất cả mã này đi, sau này không dùng mã tổng kiểu này nữa",
     "WTS tiêu chuẩn 3T, 3V, 3R, 3K cũng xoá, update luôn SQL để xoá nó luôn".
   Mã nằm ở: 3T = Taro (HTSP) · 3V = Bavia (HTSP) · 3R = Rửa (HTSP) · 3K = KCS.

   LÀM GIỐNG NÚT XOÁ CỦA PHẦN MỀM (cùng luật, cùng lịch sử):
     B1 Part Master (PartTaroSteps / PartBaviaSteps / PartWashingSteps / PartInspectionSteps): xoá dòng mã tổng
        như nút Xoá công đoạn (PartTaroService.SoftDeleteAsync…): ghi PartProcessStepChangeLogs 'Deleted' (ảnh chụp cả dòng, lý do) rồi xoá dòng;
        dòng dự phòng của nó (ParentNC = NC dòng đó) xoá theo — Taro: chỉ khi NC đó không còn dòng chính nào khác (3T1 / 3T2 / 3T3 cùng NC giữ dự phòng).
        CHẶN AN TOÀN: Part mà mục đó CHỈ có mã tổng (không còn dòng chính nào khác) → KHÔNG xoá, in ra "GIỮ" để kỹ thuật sửa Part Master tay
        (xoá sẽ làm Part mất cả bước Taro / Bavia / Rửa / KCS).
     B2 WTS tiêu chuẩn: StandardWtsTasks IsActive = 0 (như nút Xoá — giữ dòng để truy, thêm lại cùng mã = khôi phục) + bỏ khai báo mã gộp
        (StandardWtsTaskGops IsActive = 0) + StandardWtsTaskChangeLogs. Mã nào còn dòng ở Part Master (do B1 GIỮ) thì KHÔNG xoá ở WTS tiêu chuẩn
        (như phần mềm chặn "đang dùng trong quy trình Part").
   KHÔNG đụng: PO đã tạo (giữ bản chụp quy trình riêng — sổ giao nhận không đọc khai báo sống, số PO đang chạy không đổi), dòng WTS đã ghi.
     PO tạo mới sau khi chạy sẽ không còn các mã này. PO chưa chạy muốn bỏ mã: Kế hoạch → Sửa phiếu → "Cập nhật từ Part Master".
   Người ghi lịch sử: tài khoản admin. Lỗi ở đâu thì tự quay lại như cũ (1 giao dịch). Chạy lại được (lần 2 không còn gì để xoá).
   Kết quả: bảng A (trước) · bảng B (đã xoá / GIỮ) · bảng C (sau) — gửi Claude cả 3 (chuột phải → Copy with Headers).
   ===================================================================== */
SET NOCOUNT ON; SET XACT_ABORT ON;
DECLARE @gop TABLE (Ma nvarchar(50) PRIMARY KEY);
INSERT INTO @gop VALUES (N'3T'), (N'3V'), (N'3R'), (N'3K');

PRINT N'--- A. TRƯỚC KHI XOÁ: mã tổng đang ở đâu';
SELECT * FROM (
  SELECT 1 AS STT, N'WTS tieu chuan' AS Muc, t.TaskCode AS Ma, t.CategoryCode AS Noi, N'IsActive ' + CAST(t.IsActive AS nvarchar(1)) + N' · ' + t.TaskName AS ChiTiet
    FROM dbo.StandardWtsTasks t WHERE t.TaskCode IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 2, N'Khai bao ma gop', g.GopTaskCode, g.PartTaskCode, N'IsActive ' + CAST(g.IsActive AS nvarchar(1))
    FROM dbo.StandardWtsTaskGops g WHERE g.IsActive = 1 AND (g.GopTaskCode IN (SELECT Ma FROM @gop) OR g.PartTaskCode IN (SELECT Ma FROM @gop))
  UNION ALL SELECT 3, N'Part Taro', COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC), p.PartNo, N'NC ' + s.NC + N' · du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · IsActive ' + CAST(s.IsActive AS nvarchar(1))
    FROM dbo.PartTaroSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 4, N'Part Bavia', s.NC, p.PartNo, N'du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · IsActive ' + CAST(s.IsActive AS nvarchar(1))
    FROM dbo.PartBaviaSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 5, N'Part Rua', s.NC, p.PartNo, N'du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · IsActive ' + CAST(s.IsActive AS nvarchar(1))
    FROM dbo.PartWashingSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 6, N'Part KCS', s.NC, p.PartNo, N'du phong ' + CAST(s.IsBackup AS nvarchar(1)) + N' · IsActive ' + CAST(s.IsActive AS nvarchar(1))
    FROM dbo.PartInspectionSteps s JOIN dbo.PartMasters p ON p.PartId = s.PartId WHERE s.NC IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 7, N'PO da chup (khong doi)', COALESCE(NULLIF(x.WtsTaskCode, N''), x.NC), d.PurchaseOrder, N'Taro · KhPlanDetailId ' + CAST(d.KhPlanDetailId AS nvarchar(20))
    FROM dbo.KhPlanRouteSnapshotTaro x JOIN dbo.KhPlanDetails d ON d.KhPlanDetailId = x.KhPlanDetailId WHERE COALESCE(NULLIF(x.WtsTaskCode, N''), x.NC) IN (SELECT Ma FROM @gop)
  UNION ALL SELECT 8, N'Dong WTS da ghi (khong doi)', w.WtsCode, N'', N'so dong ' + CAST(COUNT(*) AS nvarchar(20)) + N' · so PO ' + CAST(COUNT(DISTINCT w.KhPlanDetailId) AS nvarchar(20))
    FROM dbo.WtsProductionLogs w WHERE w.IsVoided = 0 AND w.WtsCode IN (SELECT Ma FROM @gop) GROUP BY w.WtsCode
) a ORDER BY STT, Ma, Noi;

DECLARE @uid int = (SELECT TOP 1 UserId FROM dbo.Users WHERE Username = N'admin' ORDER BY UserId);
IF @uid IS NULL BEGIN RAISERROR(N'Không thấy tài khoản admin để ghi lịch sử — dừng, không xoá gì.', 16, 1); RETURN; END
DECLARE @now datetime2 = SYSDATETIME();
DECLARE @ok bit = 0;
DECLARE @ly nvarchar(450) = N'[BO-MA-GOP 11/12/2026] Bỏ mã tổng 3T / 3V / 3R / 3K — sau này không dùng mã tổng (Hùng 11/12)';

-- Danh sách dòng sẽ xoá: (Bang, StepId, PartId, NC, IsBackup) — Bang: Taro / Bavia / Washing / Inspection (đúng chữ PartProcessStepChangeLogs.StepTable)
CREATE TABLE #xoa (Bang nvarchar(20), StepId bigint, PartId int, NC nvarchar(50), Ma nvarchar(50), IsBackup bit, LyDo nvarchar(100));
CREATE TABLE #giu (Bang nvarchar(20), PartId int, Ma nvarchar(50));

-- Taro: dòng chính mã tổng. Còn dòng chính khác (không phải mã tổng, đang dùng) → xoá; không → GIỮ (dòng đã ngưng IsActive 0 thì xoá luôn)
INSERT INTO #xoa SELECT N'Taro', s.StepId, s.PartId, s.NC, COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC), s.IsBackup, N'ma tong'
  FROM dbo.PartTaroSteps s
 WHERE s.IsBackup = 0 AND COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) IN (SELECT Ma FROM @gop)
   AND (s.IsActive = 0 OR EXISTS (SELECT 1 FROM dbo.PartTaroSteps o WHERE o.PartId = s.PartId AND o.IsActive = 1 AND o.IsBackup = 0
                                   AND COALESCE(NULLIF(o.WtsTaskCode, N''), o.NC) NOT IN (SELECT Ma FROM @gop)));
INSERT INTO #giu SELECT N'Taro', s.PartId, COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC)
  FROM dbo.PartTaroSteps s
 WHERE s.IsBackup = 0 AND s.IsActive = 1 AND COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) IN (SELECT Ma FROM @gop)
   AND s.StepId NOT IN (SELECT StepId FROM #xoa WHERE Bang = N'Taro');
-- Taro dự phòng của NC dòng mã tổng: chỉ khi NC đó không còn dòng chính nào khác (ngoài các dòng sắp xoá)
INSERT INTO #xoa SELECT DISTINCT N'Taro', b.StepId, b.PartId, b.NC, b.NC, b.IsBackup, N'du phong theo ' + x.NC
  FROM dbo.PartTaroSteps b JOIN #xoa x ON x.Bang = N'Taro' AND x.PartId = b.PartId AND x.IsBackup = 0 AND b.ParentNC = x.NC
 WHERE b.IsBackup = 1
   AND NOT EXISTS (SELECT 1 FROM dbo.PartTaroSteps o WHERE o.PartId = b.PartId AND o.IsBackup = 0 AND o.NC = x.NC
                    AND o.StepId NOT IN (SELECT StepId FROM #xoa WHERE Bang = N'Taro'));

-- Bavia / Rửa / KCS: NC = mã CV. Cùng luật (còn dòng chính khác thì xoá, không thì GIỮ); dự phòng ParentNC = mã đó xoá theo
INSERT INTO #xoa SELECT N'Bavia', s.StepId, s.PartId, s.NC, s.NC, 0, N'ma tong' FROM dbo.PartBaviaSteps s
 WHERE s.IsBackup = 0 AND s.NC IN (SELECT Ma FROM @gop)
   AND (s.IsActive = 0 OR EXISTS (SELECT 1 FROM dbo.PartBaviaSteps o WHERE o.PartId = s.PartId AND o.IsActive = 1 AND o.IsBackup = 0 AND o.NC NOT IN (SELECT Ma FROM @gop)));
INSERT INTO #xoa SELECT N'Washing', s.StepId, s.PartId, s.NC, s.NC, 0, N'ma tong' FROM dbo.PartWashingSteps s
 WHERE s.IsBackup = 0 AND s.NC IN (SELECT Ma FROM @gop)
   AND (s.IsActive = 0 OR EXISTS (SELECT 1 FROM dbo.PartWashingSteps o WHERE o.PartId = s.PartId AND o.IsActive = 1 AND o.IsBackup = 0 AND o.NC NOT IN (SELECT Ma FROM @gop)));
INSERT INTO #xoa SELECT N'Inspection', s.StepId, s.PartId, s.NC, s.NC, 0, N'ma tong' FROM dbo.PartInspectionSteps s
 WHERE s.IsBackup = 0 AND s.NC IN (SELECT Ma FROM @gop)
   AND (s.IsActive = 0 OR EXISTS (SELECT 1 FROM dbo.PartInspectionSteps o WHERE o.PartId = s.PartId AND o.IsActive = 1 AND o.IsBackup = 0 AND o.NC NOT IN (SELECT Ma FROM @gop)));
INSERT INTO #giu SELECT N'Bavia', s.PartId, s.NC FROM dbo.PartBaviaSteps s WHERE s.IsBackup = 0 AND s.IsActive = 1 AND s.NC IN (SELECT Ma FROM @gop) AND s.StepId NOT IN (SELECT StepId FROM #xoa WHERE Bang = N'Bavia');
INSERT INTO #giu SELECT N'Washing', s.PartId, s.NC FROM dbo.PartWashingSteps s WHERE s.IsBackup = 0 AND s.IsActive = 1 AND s.NC IN (SELECT Ma FROM @gop) AND s.StepId NOT IN (SELECT StepId FROM #xoa WHERE Bang = N'Washing');
INSERT INTO #giu SELECT N'Inspection', s.PartId, s.NC FROM dbo.PartInspectionSteps s WHERE s.IsBackup = 0 AND s.IsActive = 1 AND s.NC IN (SELECT Ma FROM @gop) AND s.StepId NOT IN (SELECT StepId FROM #xoa WHERE Bang = N'Inspection');
INSERT INTO #xoa SELECT N'Bavia', b.StepId, b.PartId, b.NC, b.NC, 1, N'du phong theo ' + b.ParentNC FROM dbo.PartBaviaSteps b
 WHERE b.IsBackup = 1 AND EXISTS (SELECT 1 FROM #xoa x WHERE x.Bang = N'Bavia' AND x.PartId = b.PartId AND x.NC = b.ParentNC);
INSERT INTO #xoa SELECT N'Washing', b.StepId, b.PartId, b.NC, b.NC, 1, N'du phong theo ' + b.ParentNC FROM dbo.PartWashingSteps b
 WHERE b.IsBackup = 1 AND EXISTS (SELECT 1 FROM #xoa x WHERE x.Bang = N'Washing' AND x.PartId = b.PartId AND x.NC = b.ParentNC);
INSERT INTO #xoa SELECT N'Inspection', b.StepId, b.PartId, b.NC, b.NC, 1, N'du phong theo ' + b.ParentNC FROM dbo.PartInspectionSteps b
 WHERE b.IsBackup = 1 AND EXISTS (SELECT 1 FROM #xoa x WHERE x.Bang = N'Inspection' AND x.PartId = b.PartId AND x.NC = b.ParentNC);

BEGIN TRY
    BEGIN TRAN;
    -- B1 Part Master: lịch sử 'Deleted' (ảnh chụp dòng) rồi xoá — như nút Xoá công đoạn
    INSERT INTO dbo.PartProcessStepChangeLogs (StepTable, StepId, TimingId, PartId, FieldName, OldValue, NewValue, ChangedBy, ChangedAt, Reason)
    SELECT x.Bang, x.StepId, NULL, x.PartId, N'Deleted',
           (SELECT s.StepOrder, s.NC, s.WtsTaskCode, s.StepName, s.StandardTime, s.IsBackup, s.ParentNC, s.IsActive FROM dbo.PartTaroSteps s WHERE s.StepId = x.StepId FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
           NULL, @uid, @now, @ly + CASE WHEN x.IsBackup = 1 THEN N' (' + x.LyDo + N')' ELSE N'' END
      FROM #xoa x WHERE x.Bang = N'Taro';
    INSERT INTO dbo.PartProcessStepChangeLogs (StepTable, StepId, TimingId, PartId, FieldName, OldValue, NewValue, ChangedBy, ChangedAt, Reason)
    SELECT x.Bang, x.StepId, NULL, x.PartId, N'Deleted',
           (SELECT s.StepOrder, s.NC, s.StepName, s.StandardTime, s.IsBackup, s.ParentNC, s.IsActive FROM dbo.PartBaviaSteps s WHERE s.StepId = x.StepId FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
           NULL, @uid, @now, @ly + CASE WHEN x.IsBackup = 1 THEN N' (' + x.LyDo + N')' ELSE N'' END
      FROM #xoa x WHERE x.Bang = N'Bavia';
    INSERT INTO dbo.PartProcessStepChangeLogs (StepTable, StepId, TimingId, PartId, FieldName, OldValue, NewValue, ChangedBy, ChangedAt, Reason)
    SELECT x.Bang, x.StepId, NULL, x.PartId, N'Deleted',
           (SELECT s.StepOrder, s.NC, s.StepName, s.StandardTime, s.IsBackup, s.ParentNC, s.IsActive FROM dbo.PartWashingSteps s WHERE s.StepId = x.StepId FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
           NULL, @uid, @now, @ly + CASE WHEN x.IsBackup = 1 THEN N' (' + x.LyDo + N')' ELSE N'' END
      FROM #xoa x WHERE x.Bang = N'Washing';
    INSERT INTO dbo.PartProcessStepChangeLogs (StepTable, StepId, TimingId, PartId, FieldName, OldValue, NewValue, ChangedBy, ChangedAt, Reason)
    SELECT x.Bang, x.StepId, NULL, x.PartId, N'Deleted',
           (SELECT s.StepOrder, s.NC, s.StepName, s.StandardTime, s.IsBackup, s.ParentNC, s.IsActive FROM dbo.PartInspectionSteps s WHERE s.StepId = x.StepId FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
           NULL, @uid, @now, @ly + CASE WHEN x.IsBackup = 1 THEN N' (' + x.LyDo + N')' ELSE N'' END
      FROM #xoa x WHERE x.Bang = N'Inspection';
    DELETE s FROM dbo.PartTaroSteps s       JOIN #xoa x ON x.Bang = N'Taro'       AND x.StepId = s.StepId;
    DELETE s FROM dbo.PartBaviaSteps s      JOIN #xoa x ON x.Bang = N'Bavia'      AND x.StepId = s.StepId;
    DELETE s FROM dbo.PartWashingSteps s    JOIN #xoa x ON x.Bang = N'Washing'    AND x.StepId = s.StepId;
    DELETE s FROM dbo.PartInspectionSteps s JOIN #xoa x ON x.Bang = N'Inspection' AND x.StepId = s.StepId;

    -- B2 WTS tiêu chuẩn: chỉ mã không còn ở Part Master (như phần mềm chặn "đang dùng trong quy trình Part")
    DECLARE @xt TABLE (TaskId int, TaskCode nvarchar(50));
    INSERT INTO @xt SELECT t.TaskId, t.TaskCode FROM dbo.StandardWtsTasks t
     WHERE t.IsActive = 1 AND t.IsGcTask = 0 AND t.TaskCode IN (SELECT Ma FROM @gop)
       AND NOT EXISTS (SELECT 1 FROM #giu g WHERE g.Ma = t.TaskCode);
    INSERT INTO dbo.StandardWtsTaskChangeLogs (TaskId, FieldName, OldValue, NewValue, Reason, ChangedAt, ChangedBy)
    SELECT x.TaskId, N'Mã gộp (làm thay)',
           STUFF((SELECT N'; ' + g.GopTaskCode + N' thay ' + g.PartTaskCode FROM dbo.StandardWtsTaskGops g
                   WHERE g.IsActive = 1 AND (g.GopTaskCode = x.TaskCode OR g.PartTaskCode = x.TaskCode) ORDER BY g.GopTaskCode, g.PartTaskCode FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 2, N''),
           N'', @ly + N' — bỏ khai báo gộp', @now, @uid
      FROM @xt x WHERE EXISTS (SELECT 1 FROM dbo.StandardWtsTaskGops g WHERE g.IsActive = 1 AND (g.GopTaskCode = x.TaskCode OR g.PartTaskCode = x.TaskCode));
    UPDATE g SET g.IsActive = 0, g.RemovedBy = @uid, g.RemovedAt = @now
      FROM dbo.StandardWtsTaskGops g WHERE g.IsActive = 1 AND (g.GopTaskCode IN (SELECT TaskCode FROM @xt) OR g.PartTaskCode IN (SELECT TaskCode FROM @xt));
    INSERT INTO dbo.StandardWtsTaskChangeLogs (TaskId, FieldName, OldValue, NewValue, Reason, ChangedAt, ChangedBy)
    SELECT x.TaskId, N'Trạng thái', N'Đang áp dụng', N'Đã xóa khỏi danh mục tiêu chuẩn', @ly, @now, @uid FROM @xt x;
    UPDATE t SET t.IsActive = 0, t.UpdatedAt = @now, t.UpdatedBy = @uid FROM dbo.StandardWtsTasks t JOIN @xt x ON x.TaskId = t.TaskId;
    COMMIT;
    SET @ok = 1;
    PRINT N'XONG — đã ghi.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'LỖI — đã quay lại như cũ, không xoá gì: ' + ERROR_MESSAGE();
END CATCH;

PRINT N'--- B. Đã xoá / GIỮ (Part mà mục đó chỉ có mã tổng — cần kỹ thuật sửa Part Master tay)';
SELECT CASE WHEN @ok = 1 THEN N'DA XOA' ELSE N'KHONG XOA (loi — da quay lai)' END AS KetQua, x.Bang, p.PartNo, x.Ma, x.NC, x.LyDo FROM #xoa x JOIN dbo.PartMasters p ON p.PartId = x.PartId
UNION ALL
SELECT N'GIU (Part chi co ma tong)', g.Bang, p.PartNo, g.Ma, N'', N'' FROM #giu g JOIN dbo.PartMasters p ON p.PartId = g.PartId
ORDER BY 1, 2, 3, 4;

PRINT N'--- C. SAU: còn gì (chỉ còn PO đã chụp + WTS đã ghi + dòng GIU ở trên)';
SELECT N'WTS tieu chuan' AS Muc, t.TaskCode AS Ma, N'IsActive ' + CAST(t.IsActive AS nvarchar(1)) AS ChiTiet FROM dbo.StandardWtsTasks t WHERE t.TaskCode IN (SELECT Ma FROM @gop)
UNION ALL SELECT N'Khai bao ma gop con hieu luc', g.GopTaskCode, g.PartTaskCode FROM dbo.StandardWtsTaskGops g WHERE g.IsActive = 1 AND (g.GopTaskCode IN (SELECT Ma FROM @gop) OR g.PartTaskCode IN (SELECT Ma FROM @gop))
UNION ALL SELECT N'Part Taro con', COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC), N'PartId ' + CAST(s.PartId AS nvarchar(20)) FROM dbo.PartTaroSteps s WHERE COALESCE(NULLIF(s.WtsTaskCode, N''), s.NC) IN (SELECT Ma FROM @gop)
UNION ALL SELECT N'Part Bavia con', s.NC, N'PartId ' + CAST(s.PartId AS nvarchar(20)) FROM dbo.PartBaviaSteps s WHERE s.NC IN (SELECT Ma FROM @gop)
UNION ALL SELECT N'Part Rua con', s.NC, N'PartId ' + CAST(s.PartId AS nvarchar(20)) FROM dbo.PartWashingSteps s WHERE s.NC IN (SELECT Ma FROM @gop)
UNION ALL SELECT N'Part KCS con', s.NC, N'PartId ' + CAST(s.PartId AS nvarchar(20)) FROM dbo.PartInspectionSteps s WHERE s.NC IN (SELECT Ma FROM @gop);
DROP TABLE #xoa; DROP TABLE #giu;
GO
