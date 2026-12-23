@echo off
title Teste de notebook
if not exist "%~dp0coleta.ps1" goto extrair
if not exist "%~dp0teste.html" goto extrair
fltmc >nul 2>&1
if %errorlevel%==0 goto rodar
echo Pedindo permissao de administrador...
set "ARQ=%~f0"
powershell -NoProfile -Command "try { Start-Process -FilePath $env:ARQ -Verb RunAs -ErrorAction Stop; exit 0 } catch { exit 1 }"
if %errorlevel%==0 exit /b
echo Permissao negada. Continuando com testes limitados.
:rodar
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0coleta.ps1"
echo.
pause
exit /b
:extrair
echo Arquivos nao encontrados.
echo Clique com o botao direito no ZIP, escolha "Extrair Tudo" e abra o INICIAR.bat da pasta extraida.
pause