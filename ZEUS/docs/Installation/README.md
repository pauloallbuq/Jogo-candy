# Instalação / Build

## Instalador

- GitHub Actions → workflow **ZEUS installer** (manual ou tag `zeus-v*`) → artefato `ZEUS-Setup-<versão>-x64.exe`.
- Local (Windows, .NET 8 SDK, Inno Setup 6): `pwsh installer/build.ps1` (gera `artifacts/ZEUS-Setup-*.exe`).
- O instalador é self-contained (não precisa do .NET instalado), cria atalhos e, na desinstalação, pergunta se apaga
  `%APPDATA%\ZEUS`.

## Build manual

Requisitos: Windows 10/11, .NET 8 SDK (x64).

```powershell
cd ZEUS
dotnet build -c Release
dotnet test
dotnet run --project src/Zeus.Desktop -c Release
```

Dados do usuário: `%APPDATA%\ZEUS`. Desinstalação limpa (até existir instalador): apagar essa pasta e, se ativado,
o valor `ZEUS` em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (desmarcar "Iniciar com o Windows" faz isso).

## Controle virtual (opcional)

A seção **Virtual Controller** precisa do driver **ViGEmBus**, instalado por você a partir de
https://github.com/nefarius/ViGEmBus/releases (o projeto foi descontinuado pelo autor, mas o instalador continua disponível).
Sem ele, todo o resto do ZEUS funciona; a tela mostra "NotInstalled". Desinstalação: *Aplicativos instalados → ViGEm Bus Driver*.
