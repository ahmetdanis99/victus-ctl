# Builds installer\Output\victus-ctl-setup-<version>.exe
# Needs: .NET 8 SDK, Inno Setup 6 (winget install JRSoftware.InnoSetup)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

[xml]$proj = Get-Content "$root\src\VictusCtl\VictusCtl.csproj"
$version = ($proj.Project.PropertyGroup | Where-Object Version | Select-Object -First 1).Version

dotnet publish "$root\src\VictusCtl" -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$root\publish"
if ($LASTEXITCODE) { throw "publish failed" }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
  Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found: winget install JRSoftware.InnoSetup" }

& $iscc "/DAppVersion=$version" "$PSScriptRoot\victus-ctl.iss"
if ($LASTEXITCODE) { throw "ISCC failed" }
Get-Item "$PSScriptRoot\Output\victus-ctl-setup-$version.exe"
