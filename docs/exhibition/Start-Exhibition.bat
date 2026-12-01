@echo off
setlocal
cd /d "%~dp0"
if not exist "%~dp0Homecoming.exe" (
    echo Extract the whole ZIP before starting the exhibition.
    pause
    exit /b 1
)

set "watchdir=%TEMP%\Homecoming-Exhibition-%RANDOM%-%RANDOM%"
mkdir "%watchdir%" || exit /b 1
set "marker=%watchdir%\owner-quit"
set "failure2="
set "failure3="
set "failure4="
set "failure5="

:run
start "" /wait "%~dp0Homecoming.exe" -exhibition-quit-marker "%marker%" %*
if exist "%marker%" goto done
rem Track a rolling two-minute window in hundredths of a second, including midnight.
set "clock=%TIME: =0%"
set /a "now=(1%clock:~0,2%-100)*360000+(1%clock:~3,2%-100)*6000+(1%clock:~6,2%-100)*100+(1%clock:~9,2%-100)"
if not defined failure2 goto record
set /a "span=(now-failure2+8640000) %% 8640000"
if %span% LEQ 12000 goto stop

:record
set "failure2=%failure3%"
set "failure3=%failure4%"
set "failure4=%failure5%"
set "failure5=%now%"
echo Exhibition closed unexpectedly. Restarting in three seconds...
timeout /t 3 /nobreak >nul 2>&1 || ping -n 4 127.0.0.1 >nul
goto run

:done
del "%marker%"
rmdir "%watchdir%"
exit /b 0

:stop
rmdir "%watchdir%"
echo Exhibition closed 5 times within 2 minutes. Automatic restart has stopped. See README.txt.
pause
exit /b 1
