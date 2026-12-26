@echo off
rem Flip Windows shell back to explorer.exe. Confirm, then logout.
cd /d %~dp0
shell\bin\Release\net8.0-windows\LrwShell.exe --flip-to-explorer
