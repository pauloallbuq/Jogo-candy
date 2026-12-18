@echo off
rem Executa o ZEUS direto do codigo-fonte (modo dev). Requer o .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo .NET 8 SDK nao encontrado. Instale em https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b 1)
dotnet run --project src\Zeus.Desktop -c Debug
if errorlevel 1 pause
