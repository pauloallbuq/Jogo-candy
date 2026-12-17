# Instalação / Build

Requisitos: Windows 10/11, .NET 8 SDK (x64).

```powershell
cd ZEUS
dotnet build -c Release
dotnet test
dotnet run --project src/Zeus.Desktop -c Release
```

Dados do usuário: `%APPDATA%\ZEUS`. Desinstalação limpa (até existir instalador): apagar essa pasta e, se ativado,
o valor `ZEUS` em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (desmarcar "Iniciar com o Windows" faz isso).
