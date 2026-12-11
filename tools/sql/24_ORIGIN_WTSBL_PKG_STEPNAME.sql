USE [MES];
GO
/* =====================================================================
   24_ORIGIN_WTSBL_PKG_STEPNAME.sql — [NGCASE-WTSBL][PKG-STEPNAME][RASOAT-DB-THU 2026-12-11]
   Rà soát toàn bộ DB thật (ketqua23.csv: 38 CHECK, 25 UNIQUE, 95 FK, 860 cột) với code master 41312c7.
   Ngoài 2 chỗ đã sửa (SQL 22 FromCell XL, SQL 23 ToCell LOIV / XLBU), còn ĐÚNG 2 chỗ DB chặn thứ code cho phép:
   (1) CK_NgCases_OriginKind thiếu 'WTSBL' — vụ lỗi sinh khi "báo lỗi từ NG ở WTS chưa báo lỗi"
       (Gói G-D [N21-NGW] 25/11, NgCaseService.NgOrigin.WtsBao, HandoverService.cs dòng 1635) → báo lỗi kiểu này sẽ "Chưa lưu được".
   (2) PartPackagingSteps.StepName = nvarchar(200) NOT NULL, trong khi code (PartPackagingStep [MaxLength(500)] string?),
       4 bảng công đoạn khác (Taro / Bavia / Rửa / KCS) và bảng chụp KhPlanRouteSnapshotPackaging đều nvarchar(500) NULL
       → Part Master mục Đóng gói: tên công đoạn trống hoặc dài hơn 200 (TaskName WTS tiêu chuẩn tối đa 250) sẽ lỗi khi lưu.
   Sửa: (1) thêm WTSBL vào CHECK; (2) StepName → nvarchar(500) NULL (cho giống 4 bảng kia). Chỉ NỚI, không sửa dữ liệu,
   không đổi code / luật in/out. Mỗi phần lỗi thì tự quay lại như cũ.
   PHẦN C — THỬ: lấy ĐỊNH NGHĨA THẬT của từng CHECK trên DB, thử với MỌI giá trị code ghi vào cột đó (không ghi vào bảng thật).
     Mong đợi: mọi dòng KetQua = CHO (DB cho). Dòng nào CHAN = còn lệch → gửi Claude.
   Chạy lại được.
   ===================================================================== */
SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
GO

PRINT N'--- A1. Trước: CK_NgCases_OriginKind + số vụ theo loại';
SELECT name, definition, is_not_trusted FROM sys.check_constraints WHERE name = N'CK_NgCases_OriginKind';
SELECT OriginKind, COUNT(*) AS SoVu FROM dbo.NgCases GROUP BY OriginKind ORDER BY OriginKind;
GO
BEGIN TRY
    BEGIN TRAN;
    IF OBJECT_ID(N'dbo.CK_NgCases_OriginKind', N'C') IS NOT NULL
        ALTER TABLE dbo.NgCases DROP CONSTRAINT CK_NgCases_OriginKind;
    ALTER TABLE dbo.NgCases WITH CHECK ADD CONSTRAINT CK_NgCases_OriginKind
        CHECK (OriginKind IN (N'WTS', N'NHAN', N'NHANLOI', N'BAOLOI', N'TRALOI', N'WTSBL'));
    COMMIT;
    PRINT N'--- A2. ĐÃ SỬA CK_NgCases_OriginKind (thêm WTSBL)';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'--- A2. LỖI, đã quay lại như cũ: ' + ERROR_MESSAGE();
END CATCH
GO

PRINT N'--- B1. Trước: PartPackagingSteps.StepName + độ dài dài nhất đang có';
SELECT c.name, TYPE_NAME(c.user_type_id) AS KieuCot, c.max_length / 2 AS DoDai, c.is_nullable
FROM sys.columns c WHERE c.object_id = OBJECT_ID(N'dbo.PartPackagingSteps') AND c.name = N'StepName';
SELECT COUNT(*) AS SoDong, MAX(LEN(StepName)) AS DaiNhat FROM dbo.PartPackagingSteps;
GO
BEGIN TRY
    BEGIN TRAN;
    ALTER TABLE dbo.PartPackagingSteps ALTER COLUMN StepName nvarchar(500) NULL;
    COMMIT;
    PRINT N'--- B2. ĐÃ SỬA PartPackagingSteps.StepName → nvarchar(500) NULL';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'--- B2. LỖI, đã quay lại như cũ: ' + ERROR_MESSAGE();
END CATCH
GO
SELECT c.name, TYPE_NAME(c.user_type_id) AS KieuCot, c.max_length / 2 AS DoDai, c.is_nullable
FROM sys.columns c WHERE c.object_id = OBJECT_ID(N'dbo.PartPackagingSteps') AND c.name = N'StepName';
GO

PRINT N'--- C. THỬ định nghĩa thật của từng CHECK với mọi giá trị code ghi (không ghi vào bảng thật). Mong đợi: KetQua = CHO hết';
DECLARE @t TABLE (Id int IDENTITY, RangBuoc sysname, Cot nvarchar(200), GiaTri nvarchar(400), NguonCode nvarchar(200));
-- HandoverTransactions — HandoverCell.IssueCellsXl (FromCell), ô chỉ định ToCell (HandoverService.cs dòng 882), HandoverPurpose.All, GroupCodes + OutTarget
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode) VALUES
 (N'CK_HandoverTransactions_FromCell', N'[FromCell]', N'CAST(NULL AS nvarchar(20))', N'phiếu cũ / suy theo loại'),
 (N'CK_HandoverTransactions_FromCell', N'[FromCell]', N'N''MOI''', N'HandoverCell.Moi'),
 (N'CK_HandoverTransactions_FromCell', N'[FromCell]', N'N''LOI''', N'HandoverCell.Loi'),
 (N'CK_HandoverTransactions_FromCell', N'[FromCell]', N'N''SUA''', N'HandoverCell.Sua'),
 (N'CK_HandoverTransactions_FromCell', N'[FromCell]', N'N''XL''',  N'HandoverCell.Xl [SUA-XL-GIU]'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'CAST(NULL AS nvarchar(20))', N'theo loại phiếu'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''MOI''', N'HandoverCell.Moi'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''LOI''', N'HandoverCell.Loi'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''SUA''', N'HandoverCell.Sua'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''XL''',  N'HandoverCell.Xl'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''LOIV''', N'HandoverCell.LoiVe [N18-TRAVE]'),
 (N'CK_HandoverTransactions_ToCell', N'[ToCell]', N'N''XLBU''', N'HandoverCell.BuVu [N19-BU-VU]'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''NEW''', N'HandoverPurpose.New'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''NG_RETURN''', N'HandoverPurpose.NgReturn'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''REPAIR_SEND''', N'HandoverPurpose.RepairSend'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''REPAIR_RETURN''', N'HandoverPurpose.RepairReturn'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''HELP_SEND''', N'HandoverPurpose.HelpSend'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''HELP_RETURN''', N'HandoverPurpose.HelpReturn'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''SCRAP''', N'HandoverPurpose.Scrap'),
 (N'CK_HandoverTransactions_Purpose', N'[Purpose]', N'N''CUST_RETURN''', N'HandoverPurpose.CustReturn'),
 (N'CHK_HandoverTx_Status', N'[Status]', N'N''PENDING''', N'phiếu mới'),
 (N'CHK_HandoverTx_Status', N'[Status]', N'N''PARTIAL''', N'nhận dở'),
 (N'CHK_HandoverTx_Status', N'[Status]', N'N''COMPLETED''', N'nhận đủ / huỷ phần còn lại'),
 (N'CK_HandoverReceives_ToCell', N'[ToCell]', N'CAST(NULL AS nvarchar(20))', N'theo ô chỉ định'),
 (N'CK_HandoverReceives_ToCell', N'[ToCell]', N'N''MOI''', N'HandoverCell.ReceiveCells'),
 (N'CK_HandoverReceives_ToCell', N'[ToCell]', N'N''LOI''', N'HandoverCell.ReceiveCells (LOIV nhận vào LOI)'),
 (N'CK_HandoverReceives_ToCell', N'[ToCell]', N'N''SUA''', N'HandoverCell.ReceiveCells'),
 (N'CK_HandoverReceives_ToCell', N'[ToCell]', N'N''XL''', N'HandoverCell.ReceiveCells (XLBU nhận vào XL)');
-- From / To nhóm: mọi cặp khác nhau (CheckRoute chặn trùng), To gồm KHACH / HUY (OutTarget)
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_HandoverTransactions_FromGroupCode', N'[FromGroupCode], [ToGroupCode]', N'N''' + f.g + N''', N''' + t.g + N'''', N'GroupCodes + OutTarget'
FROM (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG')) f(g)
CROSS JOIN (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG'), (N'KHACH'), (N'HUY')) t(g) WHERE f.g <> t.g;
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_HandoverTransactions_ToGroupCode', N'[ToGroupCode]', N'N''' + t.g + N'''', N'GroupCodes + OutTarget'
FROM (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG'), (N'KHACH'), (N'HUY')) t(g);
-- NgCases — NgOrigin (NgCaseService.cs), nhóm phát hiện = 5 nhóm, nơi gây lỗi = HandoverNgSource.Causes hoặc NULL
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_NgCases_OriginKind', N'[OriginKind]', N'N''' + o.v + N'''', N'NgOrigin'
FROM (VALUES (N'WTS'), (N'NHAN'), (N'NHANLOI'), (N'BAOLOI'), (N'TRALOI'), (N'WTSBL')) o(v);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_NgCases_DetectGroup', N'[DetectGroupCode]', N'N''' + g.v + N'''', N'GroupCodes'
FROM (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG')) g(v);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_NgCases_CauseGroup', N'[CauseGroupCode]', g.v, N'Causes / NULL'
FROM (VALUES (N'CAST(NULL AS nvarchar(20))'), (N'N''KHACH'''), (N'N''KHO'''), (N'N''GC'''), (N'N''HTSP'''), (N'N''KCS'''), (N'N''PKG''')) g(v);
-- HandoverNgReports — nhóm × nguồn (Kho: PHOI; nhóm khác: DA / CHUA / NGW), Đầu vào × nơi gây lỗi, Đầu ra × NULL
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT r.n, N'[GroupCode], [SourceCell]', N'N''' + x.g + N''', N''' + x.s + N'''', N'ReportNgAfterReceive dòng 30'
FROM (VALUES (N'KHO', N'PHOI'), (N'GC', N'DA'), (N'GC', N'CHUA'), (N'GC', N'NGW'), (N'HTSP', N'DA'), (N'HTSP', N'CHUA'), (N'HTSP', N'NGW'),
             (N'KCS', N'DA'), (N'KCS', N'CHUA'), (N'KCS', N'NGW'), (N'PKG', N'DA'), (N'PKG', N'CHUA'), (N'PKG', N'NGW')) x(g, s)
CROSS JOIN (VALUES (N'CK_HandoverNgReports_KhoPhoi'), (N'CK_HandoverNgReports_Source')) r(n);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_HandoverNgReports_Group', N'[GroupCode]', N'N''' + g.v + N'''', N'GroupCodes'
FROM (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG')) g(v);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT r.n, N'[Origin], [CauseGroupCode]', x.v, N'ReportNgAfterReceive dòng 32–36, 87'
FROM (VALUES (N'N''DAU_VAO'', N''KHACH'''), (N'N''DAU_VAO'', N''KHO'''), (N'N''DAU_VAO'', N''GC'''), (N'N''DAU_VAO'', N''HTSP'''),
             (N'N''DAU_VAO'', N''KCS'''), (N'N''DAU_VAO'', N''PKG'''), (N'N''DAU_RA'', CAST(NULL AS nvarchar(20))')) x(v)
CROSS JOIN (VALUES (N'CK_HandoverNgReports_Cause'), (N'CK_HandoverNgReports_Origin')) r(n);
-- HandoverRepairResults — ô sửa (Hàng lỗi / Hàng sửa), chưa đạt chỉ ở ô Hàng sửa, 5 nhóm
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode) VALUES
 (N'CK_HandoverRepairResults_Cell', N'[SourceCell]', N'N''LOI''', N'CreateRepairResult dòng 19'),
 (N'CK_HandoverRepairResults_Cell', N'[SourceCell]', N'N''SUA''', N'CreateRepairResult dòng 19'),
 (N'CK_HandoverRepairResults_Fail', N'[SourceCell], [QtyFail]', N'N''LOI'', 0', N'ô Hàng lỗi: không có chưa đạt'),
 (N'CK_HandoverRepairResults_Fail', N'[SourceCell], [QtyFail]', N'N''SUA'', 1', N'ô Hàng sửa: chưa đạt [N23-SUA-CHUADAT]');
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_HandoverRepairResults_Group', N'[GroupCode]', N'N''' + g.v + N'''', N'GroupCodes'
FROM (VALUES (N'KHO'), (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG')) g(v);
-- WTS — ProcessGroup (WtsSaveService dòng 1368–1392), nhóm phân loại (WtsCategoryGroupMappingService.ProcessGroups), lịch sử DS Lỗi (NgCaseService)
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_WtsProductionLogs_ProcessGroup', N'[ProcessGroup]', N'N''' + g.v + N'''', N'WtsSaveService'
FROM (VALUES (N'GC'), (N'TARO'), (N'BAVIA'), (N'WASHING'), (N'KCS'), (N'PKG')) g(v);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_WtsCategoryGroupMappings_ProcessGroup', N'[ProcessGroup]', N'N''' + g.v + N'''', N'ProcessGroups'
FROM (VALUES (N'GC'), (N'HTSP'), (N'KCS'), (N'PKG')) g(v);
INSERT INTO @t (RangBuoc, Cot, GiaTri, NguonCode)
SELECT N'CK_NgCategoryChangeLogs_Action', N'[Action]', N'N''' + g.v + N'''', N'NgCaseService'
FROM (VALUES (N'ADD'), (N'EDIT'), (N'ON'), (N'OFF')) g(v);

DECLARE @kq TABLE (RangBuoc sysname, Cot nvarchar(200), GiaTri nvarchar(400), NguonCode nvarchar(200), KetQua nvarchar(30));
DECLARE @i int = 1, @n int = (SELECT MAX(Id) FROM @t), @rb sysname, @cot nvarchar(200), @gt nvarchar(400), @ng nvarchar(200),
        @def nvarchar(max), @sql nvarchar(max), @chan int;
WHILE @i <= @n
BEGIN
    SELECT @rb = RangBuoc, @cot = Cot, @gt = GiaTri, @ng = NguonCode FROM @t WHERE Id = @i;
    SET @def = (SELECT definition FROM sys.check_constraints WHERE name = @rb);
    IF @def IS NULL
        INSERT INTO @kq VALUES (@rb, @cot, @gt, @ng, N'KHONG CO RANG BUOC');
    ELSE
    BEGIN
        -- CHECK chặn khi biểu thức = FALSE (NULL vẫn cho qua) → đếm dòng có NOT (định nghĩa) đúng. Giá trị NULL ghi CAST(NULL AS nvarchar) để không ép kiểu số
        SET @sql = N'SELECT @c = COUNT(*) FROM (VALUES (' + @gt + N')) x(' + @cot + N') WHERE NOT (' + @def + N')';
        EXEC sp_executesql @sql, N'@c int OUTPUT', @c = @chan OUTPUT;
        INSERT INTO @kq VALUES (@rb, @cot, @gt, @ng, CASE WHEN @chan = 0 THEN N'CHO' ELSE N'CHAN' END);
    END
    SET @i += 1;
END
SELECT KetQua, COUNT(*) AS SoPhepThu FROM @kq GROUP BY KetQua;
SELECT * FROM @kq WHERE KetQua <> N'CHO' ORDER BY RangBuoc, GiaTri;
GO
