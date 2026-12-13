param(
    [string]$ApplicationDirectory = 'E:\Programování\MagnumOpus',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\work\magnum-performance'),
    [int]$WindowId = 1,
    [int]$Runs = 5
)
$ErrorActionPreference = 'Stop'
$cli = Join-Path $ApplicationDirectory 'mo.exe'
$fixtureRoot = [IO.File]::ReadAllText((Join-Path $OutputDirectory 'fixture-path.txt')).Trim()
$rows = [Collections.Generic.List[object]]::new()
$commands = @(& $cli --list-commands --json) -join [Environment]::NewLine
$commands | Set-Content -LiteralPath (Join-Path $OutputDirectory 'commands.json') -Encoding utf8
function Invoke-CommandSample {
    param([string]$Case, [int]$Count, [int]$Run, [string[]]$Commands)
    $arguments = @('--window', [string]$WindowId, '--wait', '--timeout', '15', '--no-start')
    foreach ($command in $Commands) { $arguments += @('--cmd', $command) }
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $output = & $cli @arguments 2>&1
    $exitCode = $LASTEXITCODE
    $watch.Stop()
    $row = [ordered]@{
        case=$Case; files=$Count; run=$Run
        kind=$(if($Run -eq 0){'first'}else{'repeat'})
        wall_ms=[Math]::Round($watch.Elapsed.TotalMilliseconds,2)
        exit_code=$exitCode; commands=$Commands; output=($output -join [Environment]::NewLine)
    }
    $rows.Add($row)
    $rows | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'navigation-runs.json') -Encoding utf8
    if ($exitCode -ne 0) { throw ('Command did not complete successfully; exclude from performance results: '+($row | ConvertTo-Json -Compress)) }
    Write-Output ($row | ConvertTo-Json -Compress)
}
# All commands target only the dedicated benchmark window. No copy, delete,
# settings changes, clipboard changes, hooks or external programs are invoked.
# Completion means the documented CLI load acknowledgement, not presentation
# of the final frame on the monitor. Do not compare it with a pixel benchmark.
Invoke-CommandSample 'ready-and-small-folder' 1 0 @('nav.go='+(Join-Path $fixtureRoot 'small'))
foreach ($run in 1..$Runs) { Invoke-CommandSample 'ipc-command-baseline' 0 $run @('select.none') }
foreach ($count in @(10000, 100000)) {
    $folder = Join-Path $fixtureRoot ('files-'+$count)
    if (![IO.Directory]::Exists($folder)) { throw "Fixture missing: $folder" }
    for ($run = 0; $run -le $Runs; $run++) {
        Invoke-CommandSample 'reset-small-folder' 1 $run @('filter.clear', ('nav.go='+(Join-Path $fixtureRoot 'small')))
        Invoke-CommandSample 'navigate-load-acknowledgement' $count $run @('nav.go='+$folder)
        Invoke-CommandSample 'refresh-load-acknowledgement' $count $run @('nav.refresh')
        Invoke-CommandSample 'filter-load-acknowledgement' $count $run @('filter.set=item-0001')
        Invoke-CommandSample 'clear-filter-load-acknowledgement' $count $run @('filter.clear')
    }
}
$rows | ForEach-Object { [pscustomobject]$_ } | Export-Csv -LiteralPath (Join-Path $OutputDirectory 'navigation-runs.csv') -NoTypeInformation -Encoding utf8
Write-Output 'Completed. Timings include the console process and IPC overhead; rendering is not independently verified.'
