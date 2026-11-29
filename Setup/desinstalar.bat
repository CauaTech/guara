@echo off
chcp 65001 >nul
title Desinstalar o Guará Antivírus
echo.
echo  Desinstalar o Guará? O Microsoft Defender volta a cuidar do seu PC automaticamente.
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0desinstalar.ps1"
echo.
pause
