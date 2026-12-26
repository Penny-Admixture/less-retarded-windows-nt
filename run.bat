@echo off
rem LRWNT dev run Build 5. Goto style, no parenthesized blocks, no parens in echo.
rem Kill every old LrwShell first so build never locks and taskbars never double.
rem Preview touches no registry. Flipping is a separate Desktop shortcut.
set CARGO_BUILD_JOBS=1
cd /d %~dp0
if not exist "%LOCALAPPDATA%\LRWNT" mkdir "%LOCALAPPDATA%\LRWNT"
echo kill> "%LOCALAPPDATA%\LRWNT\KILL-LRWNT.txt"
taskkill /IM LrwShell.exe /F /T >nul 2>&1
timeout /t 2 /nobreak >nul
taskkill /IM LrwShell.exe /F /T >nul 2>&1
del "%LOCALAPPDATA%\LRWNT\KILL-LRWNT.txt" >nul 2>&1
dotnet run --project test-shell -p:BuildInParallel=false
if errorlevel 1 goto failed
dotnet build shell\LrwShell.csproj -c Release -p:BuildInParallel=false -m:1
if errorlevel 1 goto failed
echo LRWNT Build 5 tests and build OK, starting desktop preview
start "" shell\bin\Release\net8.0-windows\LrwShell.exe --preview-desktop
goto done
:failed
echo BUILD OR TEST FAILED - see output above
pause
exit /b 1
:done
echo LRWNT preview launched, Explorer still your shell, single instance only
