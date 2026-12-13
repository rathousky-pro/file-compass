param(
    [string]$ApplicationDirectory = 'E:\Programování\MagnumOpus',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\work\magnum-performance'),
    [int]$Runs = 5
)
$ErrorActionPreference = 'Stop'
$cli = Join-Path $ApplicationDirectory 'mo.exe'
$fixtureRoot = [IO.File]::ReadAllText((Join-Path $OutputDirectory 'fixture-path.txt')).Trim()
if (!(Test-Path -LiteralPath $fixtureRoot -PathType Container)) { throw 'Fixture root is missing.' }
$rows = [Collections.Generic.List[object]]::new()
$manifest = [Collections.Generic.List[object]]::new()
$machine = [ordered]@{
    utc = [DateTime]::UtcNow.ToString('O')
    application = $cli
    version = [IO.File]::ReadAllText((Join-Path $ApplicationDirectory 'VERSION.txt')).Trim()
    logical_processors = [Environment]::ProcessorCount
    fixture_root = $fixtureRoot
    method = 'Fresh console invocation per run; forced directory scan, no MFT service. Stopwatch includes process/CLI/output overhead. reported_ms is the application JSON value. First run kept separately; OS disk cache is not cleared.'
}
$machine | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'environment.json') -Encoding utf8
foreach ($count in @(10000, 100000)) {
    $folder = Join-Path $fixtureRoot ('files-' + $count)
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    $creation = [Diagnostics.Stopwatch]::StartNew()
    for ($index = 0; $index -lt $count; $index++) {
        $path = Join-Path $folder ('item-{0:D6}.txt' -f $index)
        if (![IO.File]::Exists($path)) {
            $stream = [IO.File]::Open($path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
            try { if ($index % 100 -eq 0) { $stream.Write([byte[]]::new(64), 0, 64) } } finally { $stream.Dispose() }
        }
        if ($index -gt 0 -and $index % 25000 -eq 0) { Write-Output ('Preparing {0}: {1} files' -f $count, $index) }
    }
    $creation.Stop()
    $actual = [IO.Directory]::GetFiles($folder).Length
    if ($actual -ne $count) { throw "Unexpected fixture count: $actual instead of $count" }
    $manifest.Add([ordered]@{ path=$folder; files=$count; logical_bytes=64*($count/100); preparation_ms=$creation.Elapsed.TotalMilliseconds })
    Write-Output ('Prepared {0} files; measuring forced scans.' -f $count)
    for ($run = 0; $run -le $Runs; $run++) {
        $errorPath = Join-Path $OutputDirectory ('diskmap-{0}-{1}.stderr.txt' -f $count, $run)
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $output = & $cli diskmap $folder --scan --depth 1 --top 5 --json 2> $errorPath
        $exitCode = $LASTEXITCODE
        $watch.Stop()
        $json = $output -join [Environment]::NewLine
        [IO.File]::WriteAllText((Join-Path $OutputDirectory ('diskmap-{0}-{1}.json' -f $count, $run)), $json)
        if ($exitCode -ne 0) { throw "diskmap failed with exit code $exitCode; see $errorPath" }
        $data = $json | ConvertFrom-Json
        if ($data.files -ne $count -or $data.errors -ne 0) { throw 'Incomplete scan; not a valid performance sample.' }
        $row = [ordered]@{ case='diskmap-forced-scan'; files=$count; run=$run; kind=$(if($run -eq 0){'first'}else{'repeat'}); wall_ms=[Math]::Round($watch.Elapsed.TotalMilliseconds,2); reported_ms=$data.ms; bytes=$data.size; source=$data.source; errors=$data.errors; exit_code=$exitCode }
        $rows.Add($row)
        Write-Output ($row | ConvertTo-Json -Compress)
        $rows | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'diskmap-runs.json') -Encoding utf8
    }
}
$manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'fixtures.json') -Encoding utf8
$rows | ForEach-Object { [pscustomobject]$_ } | Export-Csv -LiteralPath (Join-Path $OutputDirectory 'diskmap-runs.csv') -NoTypeInformation -Encoding utf8
Write-Output 'Completed. Raw JSON and run measurements are saved beside this report.'
