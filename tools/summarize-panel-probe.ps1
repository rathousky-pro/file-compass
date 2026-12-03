param([string]$ResultRoot = (Join-Path $PSScriptRoot '../work/fc-panel-probe'))
$ErrorActionPreference='Stop'
$rows=Get-Content (Join-Path $ResultRoot 'probe-runs.json') -Raw | ConvertFrom-Json
function Median($values) {
    $sorted=@($values | Sort-Object)
    if(!$sorted.Count){throw 'Missing samples'}
    $middle=[int][Math]::Floor($sorted.Count/2)
    if($sorted.Count%2){return $sorted[$middle]}
    return ($sorted[$middle-1]+$sorted[$middle])/2
}
$summary=@()
foreach($group in ($rows | Where-Object {$_.kind -eq 'operation' -and $_.run -gt 0} | Group-Object name)) {
    $summary+=[pscustomobject]@{kind='operation';name=$group.Name;samples=$group.Count;median_ms=(Median $group.Group.ms);median_allocated_bytes=(Median $group.Group.allocated_bytes)}
}
foreach($group in ($rows | Where-Object {$_.kind -eq 'phase' -and $_.operation -match '/[1-9][0-9]*$'} | Group-Object {($_.operation -replace '/\d+$','')+' :: '+$_.name})) {
    $summary+=[pscustomobject]@{kind='phase';name=$group.Name;samples=$group.Count;median_ms=(Median $group.Group.ms);median_allocated_bytes=(Median $group.Group.allocated_bytes)}
}
$summary | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $ResultRoot 'probe-summary.json') -Encoding utf8
$summary | Format-Table kind,name,samples,median_ms,median_allocated_bytes -AutoSize
