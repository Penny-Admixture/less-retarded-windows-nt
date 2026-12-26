@echo off
rem LRWNT dev run. Goto style, no parenthesized blocks, no parens in echo.
rem Builds tests plus shell, then runs taskbar preview alongside Explorer.
rem Preview touches no registry. Flipping is a separate Desktop shortcut.
set CARGO_BUILD_JOBS=1
cd /d %~dp0
dotnet run --project test-shell -p:BuildInParallel=false
if errorlevel 1 goto failed
dotnet build shell\LrwShell.csproj -c Release -p:BuildInParallel=false -m:1
if errorlevel 1 goto failed
echo LRWNT Build 4 tests and build OK, starting taskbar preview
start "" shell\bin\Release\net8.0-windows\LrwShell.exe --preview-desktop
goto done
:failed
echo BUILD OR TEST FAILED - see output above
pause
exit /b 1
:done
echo LRWNT preview launched, Explorer still your shell
