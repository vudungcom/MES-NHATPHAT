@echo off
rem ===========================================================================================
rem  [KIEMTRA 2026-11-01] Chay KIEM TRA DAY DU bo kiem GiaoNhanFuzz tren may Hung (nhanh hon may Claude 2 nhan)
rem  - Bo kiem dung DB gia trong bo nho. Rieng buoc [1c] [PH1112C-RANGBUOC] DOC (khong ghi) rang buoc CHECK cua DB trong MES.Web\appsettings.json
rem    (QuetSo --rangbuoc: SELECT tren VALUES, giao dich Rollback); khong noi duoc DB = CANH BAO, khong tinh SAI. Them ~1 phut build QuetSo.
rem  - Chay trong THU MUC CLONE RIENG (vd D:\MES\claude-work\mes-prototype\tools), KHONG chay trong thu muc
rem    app 5000 dang "dotnet watch" (sua / build o do = app that nap code ngay).
rem  - Ket qua: tools\ketqua_kiemtra_<ngay gio>.txt  -> gui file nay cho Claude.
rem  [KIEM-TREO 2026-11-01] Moi kich ban / luot qua TREO_PHUT phut (mac dinh 20) -> tu tat, ghi "TREO ... lenh <PO> <ops> <seed>"
rem    vao tools\claude_trangthai.txt + file ket qua. Doi: set TREO_PHUT=30 truoc khi chay.
rem  Dung:   kiemtra.bat            = 8 kich ban + nang 60 PO x 120 thao tac (mac dinh, du lop)
rem          kiemtra.bat gap        = 8 kich ban + nang 15 PO x 60 (sua gap cho khach, vai phut)
rem          kiemtra.bat 100 150 7  = tu chon so PO, thao tac / PO, seed dau
rem ===========================================================================================
setlocal
chcp 65001 >nul
rem [KIEM-UUTIEN 2026-11-23] Hung 23/11 15:55 (may giat luc tram kiem, chon cach 2): giu 75%% nhan [KIEM-75] nhung chay muc uu tien BELOW NORMAL
rem   -> Windows nhuong CPU cho viec Hung dang lam. Dat cua so lenh nay xuong Below Normal (moi tien trinh con dotnet / powershell ke thua);
rem   bo kiem nang (Nang.cs) cung tu dat Below Normal cho tung luot. Chay muc thuong: set UU_TIEN=thuong truoc khi chay.
rem [KIEM-100 2026-11-24] Hung 24/11 08:25: "nay may nay ban cho test 100%% duoc, dang remote, ko lo giat" -> Claude ghi tools\claude_tai.txt:
rem   100 = chay 100%% so nhan that, muc uu tien THUONG (may khong ai dung) · 75 (hoac khong co file) = nhu cu [KIEM-75] + Below Normal.
set "TAI="
if exist "%~dp0claude_tai.txt" set /p TAI=<"%~dp0claude_tai.txt"
if "%TAI%"=="100" set "UU_TIEN=thuong"
if /i not "%UU_TIEN%"=="thuong" set "DAT_UU_TIEN=1"
cd /d "%~dp0GiaoNhanFuzz"
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyMMdd_HHmm"') do set TS=%%i
set OUT=%~dp0ketqua_kiemtra_%TS%.txt

set "PO=60"
set "OPS=120"
set "SEED=%RANDOM%"
if /i "%~1"=="gap" goto gap
if /i "%~1"=="tong" goto tong
if not "%~1"=="" set "PO=%~1"
if not "%~2"=="" set "OPS=%~2"
if not "%~3"=="" set "SEED=%~3"
goto chay
:gap
set "PO=15"
set "OPS=60"
goto chay
:tong
rem [KIEM-TONG 2026-11-01] Kiem toan he thong (lan chay cuoi / truoc ban giao): danh muc CHAN (thieu tag = SAI) + 2 luot nang lon 2 seed
set "PO=120"
set "OPS=160"
set "TONG=1"
set "DANHMUC_CHAN=1"
:chay

echo KIEM TRA %date% %time%  ^|  nang %PO% PO x %OPS% thao tac, seed %SEED%  ^|  %NUMBER_OF_PROCESSORS% nhan > "%OUT%"
git -C "%~dp0.." log --oneline -1 >> "%OUT%" 2>nul
if "%DAT_UU_TIEN%"=="1" powershell -NoProfile -Command "try { $p = Get-Process -Id (Get-CimInstance Win32_Process -Filter ('ProcessId=' + $PID)).ParentProcessId; $p.PriorityClass = 'BelowNormal'; 'Uu tien cua so lenh: ' + $p.PriorityClass + ' [KIEM-UUTIEN]' } catch { 'Uu tien: khong doi duoc (' + $_.Exception.Message + ')' }" >> "%OUT%" 2>&1

rem [KIEM-NHAN 2026-11-01] chup tai may truoc khi chay: CPU dang dung + 6 tien trinh an CPU nhat (de biet cham vi may ban viec khac)
powershell -NoProfile -Command "$c=(Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average; 'May truoc khi chay: CPU dang dung ' + $c + '%%'; Get-CimInstance Win32_PerfFormattedData_PerfProc_Process | Where-Object { $_.Name -notin '_Total','Idle' } | Sort-Object PercentProcessorTime -Descending | Select-Object -First 6 | ForEach-Object { '  ' + $_.Name + ' ' + [math]::Round($_.PercentProcessorTime / $env:NUMBER_OF_PROCESSORS) + '%%' }" >> "%OUT%" 2>&1
rem [KIEM-NHAN] ten CPU + so nhan THAT (vat ly) / luong. Mac dinh chay cung luc = so nhan that (do 01/11 13:30: 19 tien trinh tren 20 luong CHAM hon 10)
for /f %%c in ('powershell -NoProfile -Command "Get-CimInstance Win32_Processor | Measure-Object NumberOfCores -Sum | Select-Object -ExpandProperty Sum"') do set NHAN_THAT=%%c
powershell -NoProfile -Command "Get-CimInstance Win32_Processor | ForEach-Object { 'CPU: ' + $_.Name + ' | nhan that ' + $_.NumberOfCores + ' | luong ' + $_.NumberOfLogicalProcessors + ' | xung toi da ' + $_.MaxClockSpeed + ' MHz' }; $m=Get-CimInstance Win32_OperatingSystem; 'RAM trong: ' + [math]::Round($m.FreePhysicalMemory/1MB,1) + ' / ' + [math]::Round($m.TotalVisibleMemorySize/1MB,1) + ' GB'" >> "%OUT%" 2>&1
rem [KIEM-75 2026-11-11] Hung 11/11 15:34: chay khoang 75%% so nhan that thi may khong giat, chay duoc ca gio lam viec (truoc: 100%% nhan that).
if "%TAI%"=="100" if "%SONG_SONG%"=="" if not "%NHAN_THAT%"=="" set /a SONG_SONG=NHAN_THAT
if "%TAI%"=="100" powershell -NoProfile -Command "try { $p = Get-Process -Id (Get-CimInstance Win32_Process -Filter ('ProcessId=' + $PID)).ParentProcessId; $p.PriorityClass = 'Normal'; 'Uu tien cua so lenh: ' + $p.PriorityClass + ' [KIEM-100] chay 100%% nhan that' } catch { 'Uu tien: khong doi duoc (' + $_.Exception.Message + ')' }" >> "%OUT%" 2>&1
rem [KIEM-TAI-PHANTRAM 2026-11-25] Hung 25/11 10:48: "chay nang giat qua, sua file thanh 70" (truoc: chi hieu 100, so khac = 75%%).
rem   claude_tai.txt = so 1-99 -> chay chung ay %% so nhan that (lam tron xuong, it nhat 1), uu tien Below Normal; 100 = [KIEM-100]; khong co file / chu la = 75%% nhu cu.
set "TAI_SO=0"
if defined TAI set /a TAI_SO=TAI 2>nul
if %TAI_SO% GEQ 1 if %TAI_SO% LEQ 99 if "%SONG_SONG%"=="" if not "%NHAN_THAT%"=="" set /a SONG_SONG=NHAN_THAT*TAI_SO/100
if "%SONG_SONG%"=="" if not "%NHAN_THAT%"=="" set /a SONG_SONG=NHAN_THAT*3/4
if "%SONG_SONG%"=="0" set "SONG_SONG=1"
echo Chay cung luc: %SONG_SONG% tien trinh (SONG_SONG; claude_tai.txt = %TAI% [KIEM-TAI-PHANTRAM]; khong co file = 75%% so nhan that %NHAN_THAT% [KIEM-75])>> "%OUT%"
echo [1/2] Bien dich bo kiem...
dotnet build GiaoNhanFuzz.csproj -c Release -o bin2 -v q -nologo >> "%OUT%" 2>&1
if errorlevel 1 ( echo BIEN DICH LOI - xem %OUT% & echo KET QUA: BIEN DICH LOI>> "%OUT%" & exit /b 2 )

rem [KIEM-TONG 2026-11-01] So phep kiem: moi tag sua trong MES.Web phai co ca kiem trong tools\DanhMucKiem.txt; ca tro toi khong co = SAI
echo [1b] Doi chieu danh muc kiem (tools\DanhMucKiem.txt)...
dotnet bin2\GiaoNhanFuzz.dll danhmuc >> "%OUT%" 2>&1
set RC_DM=%errorlevel%
rem [PH1112C-RANGBUOC 2026-12-11] Thu rang buoc CHECK cua DB THAT (QuetSo --rangbuoc, CHI DOC: SELECT tren VALUES, giao dich Rollback) voi moi gia tri code ghi
rem   (gia tri lay tu hang trong code) -> goi moi them gia tri (o / loai phieu / nguon / loai vu) ma quen SQL thi SAI o day. Ma 1 = SAI; khong noi duoc DB = CANH BAO (khong tinh SAI).
echo [1c] Thu rang buoc CHECK cua DB that (QuetSo --rangbuoc, chi doc)...
pushd "%~dp0QuetSo"
dotnet run -c Release -- --rangbuoc >> "%OUT%" 2>&1
set RC_RB=%errorlevel%
popd
if not "%RC_RB%"=="0" if not "%RC_RB%"=="1" echo CANH BAO: khong chay duoc thu rang buoc DB (ma %RC_RB%) - xem dong tren; khong tinh SAI>> "%OUT%"
echo [2/2] Chay 8 kich ban + %PO% PO x %OPS% thao tac (song song theo so nhan may)...
if "%TREO_PHUT%"=="" set "TREO_PHUT=20"
dotnet bin2\GiaoNhanFuzz.dll nang %PO% %OPS% %SEED% >> "%OUT%" 2>&1
set RC=%errorlevel%
if not "%TONG%"=="1" goto sau_luot2
if not "%RC%"=="0" goto sau_luot2
set /a SEED2=%SEED%+5000
echo Luot 2: nang %PO% %OPS% seed %SEED2%>> "%OUT%"
dotnet bin2\GiaoNhanFuzz.dll nang %PO% %OPS% %SEED2% >> "%OUT%" 2>&1
set RC=%errorlevel%
:sau_luot2
if not "%RC_DM%"=="0" if "%RC%"=="0" set RC=%RC_DM%
if "%RC_RB%"=="1" if "%RC%"=="0" set RC=1
findstr /c:"  TREO  " "%OUT%" >nul && set RC=TREO

echo.>> "%OUT%"
if "%RC%"=="TREO" ( echo KET QUA CUOI: CO TREO - luot qua %TREO_PHUT% phut da tu tat, xem claude_trangthai.txt>> "%OUT%" & echo CO TREO & goto het )
if "%RC%"=="0" ( echo KET QUA CUOI: DAT HET>> "%OUT%" & echo DAT HET ) else ( echo KET QUA CUOI: CO SAI - gui file cho Claude>> "%OUT%" & echo CO SAI )
:het
echo File ket qua: %OUT%
endlocal
