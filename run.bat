@echo off
rem LRWNT dev run. Goto style, no parenthesized blocks, no parens in echo.
rem Explicit job cap: never rely on environment alone.
set CMAKE_BUILD_PARALLEL_LEVEL=1
set CARGO_BUILD_JOBS=1
cd /d %~dp0
cargo test -- --test-threads=1
if errorlevel 1 goto failed
cargo run --release
if errorlevel 1 goto failed
goto done
:failed
echo BUILD OR TEST FAILED - see output above
pause
exit /b 1
:done
echo LRWNT scaffold run complete
