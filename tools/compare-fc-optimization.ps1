param(
    [string]$Before=(Join-Path $PSScriptRoot '../work/fc-performance'),
    [string]$After=(Join-Path $PSScriptRoot '../work/fc-performance-after')
)
$ErrorActionPreference='Stop'
function Median($values) {
    $sorted=@($values | Sort-Object)
    if(!$sorted.Count){throw 'Missing samples'}
    $mid=[int][Math]::Floor($sorted.Count/2)
    if($sorted.Count%2){return $sorted[$mid]}
    return ($sorted[$mid-1]+$sorted[$mid])/2
}
$old=@(Get-Content (Join-Path $Before 'fc-runs.json') -Raw | ConvertFrom-Json)
$new=@(Get-Content (Join-Path $After 'fc-runs.json') -Raw | ConvertFrom-Json)
foreach($runs in @(@{Name='before';Rows=$old},@{Name='after';Rows=$new})) {
    if($runs.Rows.Count -ne 132 -or @($runs.Rows | Where-Object error).Count){throw "Incomplete/failed measurement: $($runs.Name)"}
}
$result=@(foreach($count in @(10000,100000)) {
    foreach($case in @('analyzer-with-index','analyzer-without-index','navigate-task-completion','refresh-task-completion','filter-method-completion','clear-filter-method-completion')) {
        $a=@($old | Where-Object {$_.files -eq $count -and $_.case -eq $case -and $_.run -gt 0})
        $b=@($new | Where-Object {$_.files -eq $count -and $_.case -eq $case -and $_.run -gt 0})
        if($a.Count -ne 5 -or $b.Count -ne 5){throw "Missing repeats: $count / $case"}
        $aTime=Median $a.elapsed_ms; $bTime=Median $b.elapsed_ms
        [pscustomobject]@{files=$count;case=$case;before_ms=$aTime;after_ms=$bTime;speedup=[Math]::Round($aTime/$bTime,2);before_allocated_bytes=(Median $a.allocated_bytes);after_allocated_bytes=(Median $b.allocated_bytes)}
    }
})
[ordered]@{before=(Get-Content (Join-Path $Before 'environment.json') -Raw | ConvertFrom-Json);after=(Get-Content (Join-Path $After 'environment.json') -Raw | ConvertFrom-Json);comparisons=$result} | ConvertTo-Json -Depth 7 | Set-Content (Join-Path $After 'before-after.json') -Encoding utf8
$lines=@('FILE COMPASS – VÝSLEDKY OPTIMALIZACE','3. prosince 2026','','Stejné původní soubory a měřicí vstup FC před i po úpravách. Zahřátá cache, mediány pěti opakování; první běh uložen zvlášť. Obě sestavení Debug s Optimize=true. Každá sada má 132 platných měření s kontrolou počtu souborů, velikostí a výsledků filtru. Časy končí dokončením skutečné operace FC; nejde o nezávislé měření obrazu na monitoru.','','POČET / OPERACE / PŘED ms / PO ms / ZRYCHLENÍ')
foreach($r in $result){$lines+=('{0} / {1} / {2:N2} / {3:N2} / {4:N2}×' -f $r.files,$r.case,$r.before_ms,$r.after_ms,$r.speedup)}
$lines+=@('','ALOKACE – 100 000 SOUBORŮ (MB vytvořených za operaci, nikoli trvale obsazená paměť)')
foreach($r in ($result | Where-Object files -eq 100000)){$lines+=('{0}: {1:N2} → {2:N2} MB' -f $r.case,($r.before_allocated_bytes/1000000),($r.after_allocated_bytes/1000000))}
$lines+=@('','ZMĚNY','Panely: FileIcon dostává z enumerace známou informaci o lokálním/síťovém souboru; typ disku jednou na výpis, bez File.Exists pro každou ikonu. Stávající cache a individuální klíče ikon programů a zástupců zachovány.','Analyzátor: používá atributy, velikost a čas vrácené EnumerateFileSystemInfos, bez opakovaných dotazů pro každý soubor.','Řazení: plný název se ukládá s kontrolou změny názvu, přípony a typu položky; kulturní porovnávání pracuje s rozsahy původních řetězců bez Substring.','Filtr: používá uložený název; masky a text značky se připravují jednou při změně dotazu. ListCollectionView a jeho pravidla výběru a seskupení zůstávají.','','OMEZENÍ','Test obsahuje převážně prázdné soubory .txt; nelze z něj vyvozovat stejnou rychlost pro síť, studenou cache, kopírování, kompresi a náhledy. Individuální shellové ikony se stále získávají při načítání řádků na pozadí; samostatná fronta s prioritou viditelných položek nebyla potřeba pro tyto výsledky a není součástí této změny. Výsledky regresních testů jsou v sousední složce fc-performance-regression. Kompletní regresní sada nebyla spuštěna.')
$lines | Set-Content (Join-Path $After 'vysledky.txt') -Encoding utf8
$result | Format-Table files,case,before_ms,after_ms,speedup -AutoSize
