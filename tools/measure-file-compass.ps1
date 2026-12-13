param(
    [string]$Application = (Join-Path $PSScriptRoot '..\work\fc-performance-build\File Compass.exe'),
    [string]$MagnumResults = (Join-Path $PSScriptRoot '..\work\magnum-performance'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\work\fc-performance')
)
$ErrorActionPreference = 'Stop'
$fixture = [IO.File]::ReadAllText((Join-Path $MagnumResults 'fixture-path.txt')).Trim()
if (!(Test-Path -LiteralPath $Application -PathType Leaf)) { throw 'Build the optimized development benchmark application first.' }
foreach ($count in @(10000, 100000)) {
    if (!(Test-Path -LiteralPath (Join-Path $fixture ('files-'+$count)) -PathType Container)) { throw 'Original Magnum fixture is missing.' }
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1 Name,NumberOfCores,NumberOfLogicalProcessors
[ordered]@{
    utc=[DateTime]::UtcNow.ToString('O'); fixture=$fixture; application=$Application
    sha256=(Get-FileHash -LiteralPath $Application -Algorithm SHA256).Hash
    version=(Get-Item -LiteralPath $Application).VersionInfo.ProductVersion
    optimized=$true;configuration='Debug with Optimize=true; production methods, isolated test profile'
    cpu=$cpu;os=[Environment]::OSVersion.VersionString
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'environment.json') -Encoding utf8
$process=Start-Process -FilePath $Application -ArgumentList @('--performance-comparison-test',('"'+$fixture+'"'),('"'+$OutputDirectory+'"')) -WindowStyle Hidden -PassThru -Wait
Write-Output ('Benchmark exit: '+$process.ExitCode)
Get-Content -LiteralPath (Join-Path $OutputDirectory 'result.txt') -ErrorAction SilentlyContinue
exit $process.ExitCode
