@echo off
setlocal
title GTA K Mode setup
echo.
echo   GTA K MODE   /   SETUP
echo.
echo   Install for this Windows account and add a desktop shortcut.
echo   Your profiles and launcher settings will stay in place.
echo.
echo   Optional: watch for gameplay even if you open a launcher directly.
echo   You can also start the watcher by opening GTA K Mode.
echo   An existing sign-in shortcut is kept either way.
echo.
set "host=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "host=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
set "option="
"%SystemRoot%\System32\choice.exe" /C YN /M "  Add the gameplay watcher at sign-in"
if errorlevel 3 exit /b 1
if not errorlevel 1 exit /b 1
if errorlevel 2 goto install
set "option=-WatchAtSignIn"
:install
echo.
"%host%" -NoLogo -NoProfile -File "%~dp0Install.ps1" %option%
set "result=%errorlevel%"
echo.
if not "%result%"=="0" echo   Setup failed. See the message above and Read me.txt.
pause
exit /b %result%
