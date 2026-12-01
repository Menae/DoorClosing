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

:run
start "" /wait "%~dp0Homecoming.exe" -exhibition-quit-marker "%marker%" %*
if exist "%marker%" goto done
echo Exhibition closed unexpectedly. Restarting in three seconds...
timeout /t 3 /nobreak >nul 2>&1 || ping -n 4 127.0.0.1 >nul
goto run

:done
del "%marker%"
rmdir "%watchdir%"
exit /b 0
