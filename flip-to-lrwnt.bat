@echo off
rem Flip Windows shell to LRWNT. Confirm dialog first, then logout.
rem Rollback: PANIC restore Explorer shortcut or Ctrl+Alt+E in shell.
cd /d %~dp0
dotnet build shell\LrwShell.csproj -c Release -p:BuildInParallel=false -m:1
if errorlevel 1 goto failed
shell\bin\Release\net8.0-windows\LrwShell.exe --flip-to-lrwnt
goto done
:failed
echo BUILD FAILED - shell not flipped
pause
exit /b 1
:done
