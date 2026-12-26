@echo off
title Publicando EJ Academy AVA no IIS...
echo ========================================================
echo Publicando atualizacoes do EJ Academy AVA no IIS
echo ========================================================
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0setup-iis.ps1"

echo.
pause
