@echo off
rem Doble clic para compilar, probar y publicar.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0compilar.ps1" %*
set RESULT=%ERRORLEVEL%
pause
exit /b %RESULT%
