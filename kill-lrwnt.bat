@echo off
rem KILL LRWNT Build 5. Kill switch file first so watchdog stands
rem down, then taskkill every LrwShell, verify, clear switch.
rem Works on old builds too, taskkill does not need their help.
if not exist "%LOCALAPPDATA%\LRWNT" mkdir "%LOCALAPPDATA%\LRWNT"
echo kill> "%LOCALAPPDATA%\LRWNT\KILL-LRWNT.txt"
taskkill /IM LrwShell.exe /F /T
timeout /t 2 /nobreak >nul
taskkill /IM LrwShell.exe /F /T >nul 2>&1
del "%LOCALAPPDATA%\LRWNT\KILL-LRWNT.txt" >nul 2>&1
tasklist /FI "IMAGENAME eq LrwShell.exe"
echo If no LrwShell listed above, all instances are dead.
pause
