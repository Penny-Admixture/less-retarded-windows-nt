@echo off
rem Make Desktop flipper shortcuts.
cd /d %~dp0
dotnet build shell\LrwShell.csproj -c Release -p:BuildInParallel=false -m:1
if errorlevel 1 goto failed
shell\bin\Release\net8.0-windows\LrwShell.exe --make-shortcuts
goto done
:failed
echo BUILD FAILED
pause
exit /b 1
:done
