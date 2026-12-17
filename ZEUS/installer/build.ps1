# Publishes ZEUS (self-contained, win-x64) and builds the installer with Inno Setup 6.
# Usage (from the ZEUS folder): pwsh installer/build.ps1 [-Version 0.9.0] [-SkipTests]
param([string]$Version = "", [switch]$SkipTests)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if (-not $Version) { $Version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version }
$publish = Join-Path $root "artifacts\publish"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

if (-not $SkipTests) {
  dotnet test -c Release
  if ($LASTEXITCODE -ne 0) { throw "Testes falharam." }
}
dotnet publish src/Zeus.Desktop -c Release -r win-x64 --self-contained true -p:Version=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw "Publish falhou." }
foreach ($f in "ZEUS.exe", "Zeus.ScriptHost.exe", "Nefarius.ViGEm.Client.dll") {
  if (-not (Test-Path (Join-Path $publish $f))) { throw "Faltando no publish: $f" }
}

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) { $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $iscc)) { throw "Inno Setup 6 não encontrado (choco install innosetup)." }
& $iscc "/DAppVersion=$Version" "/DPublishDir=$publish" (Join-Path $PSScriptRoot "zeus.iss")
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou." }
Get-ChildItem (Join-Path $root "artifacts\ZEUS-Setup-*.exe") | ForEach-Object { "Instalador: $($_.FullName) ($([math]::Round($_.Length/1MB,1)) MB)" }
