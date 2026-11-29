@echo off
chcp 65001 >nul
title Instalar o Guará Antivírus
echo.
echo  Instalando o Guará Antivírus...
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0instalar.ps1"
echo.
pause
