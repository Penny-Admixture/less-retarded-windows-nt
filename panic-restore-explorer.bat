@echo off
rem PANIC: registry back to explorer.exe and launch Explorer now.
rem No confirm, no logout. The rescue path never asks permission.
cd /d %~dp0
shell\bin\Release\net8.0-windows\LrwShell.exe --panic-restore
