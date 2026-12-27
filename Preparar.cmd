@echo off
rem Arrastra tu ISO de MotoGP 3 encima de este archivo.
if "%~1"=="" (echo Arrastra tu ISO de MotoGP 3 encima de este archivo. & pause & exit /b 1)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\preparar.ps1" "%~1"
pause
