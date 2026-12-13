param([string]$OutputFile = '', [string]$ThinPackage = 'X')
$ErrorActionPreference = 'Stop'
if (!$OutputFile) { $OutputFile = Join-Path $PSScriptRoot 'obj\updater\FileCompass.Updater.exe' }
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputFile) -Force | Out-Null
$publish = Join-Path $PSScriptRoot 'obj\updater\publish'
$thin = $ThinPackage -eq 'TrueX'
& dotnet publish "-p:ThinPackage=$thin" (Join-Path $PSScriptRoot 'update\FileCompass.Updater.csproj') -c Release -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Update worker build failed.' }
Copy-Item -LiteralPath (Join-Path $publish 'FileCompass.Updater.exe') -Destination $OutputFile -Force
