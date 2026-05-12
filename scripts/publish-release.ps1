$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$publishRoot = Join-Path $root 'artifacts\publish'
$publishDir = Join-Path $publishRoot ("win-x64-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$releaseDir = Join-Path $root 'artifacts\release'
$zipPath = Join-Path $releaseDir 'fbhashkey-win-x64.zip'

New-Item -ItemType Directory -Force -Path $publishDir, $releaseDir | Out-Null

dotnet publish (Join-Path $root 'src\FacebookHashkeyTools\FacebookHashkeyTools.csproj') `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o $publishDir

if ($LASTEXITCODE -ne 0) {
  throw "dotnet publish failed for CLI with exit code $LASTEXITCODE"
}

dotnet publish (Join-Path $root 'src\FacebookHashkeyTools.Gui\FacebookHashkeyTools.Gui.csproj') `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o $publishDir

if ($LASTEXITCODE -ne 0) {
  throw "dotnet publish failed for GUI with exit code $LASTEXITCODE"
}

if (Test-Path -LiteralPath $zipPath) {
  Remove-Item -LiteralPath $zipPath -Force
}

Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zipPath

Write-Host "Release package created: $zipPath"
