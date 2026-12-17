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

## Controle virtual (opcional)

A seção **Virtual Controller** precisa do driver **ViGEmBus**, instalado por você a partir de
https://github.com/nefarius/ViGEmBus/releases (o projeto foi descontinuado pelo autor, mas o instalador continua disponível).
Sem ele, todo o resto do ZEUS funciona; a tela mostra "NotInstalled". Desinstalação: *Aplicativos instalados → ViGEm Bus Driver*.
