param([string]$Root=(Join-Path $PSScriptRoot '..\work'))
$ErrorActionPreference='Stop'
$fcRoot=Join-Path $Root 'fc-performance'
$moRoot=Join-Path $Root 'magnum-performance'
$fc=@(Get-Content (Join-Path $fcRoot 'fc-runs.json') -Raw|ConvertFrom-Json)
$moScan=@(Get-Content (Join-Path $moRoot 'diskmap-runs.json') -Raw|ConvertFrom-Json)
$moNavigation=@(Get-Content (Join-Path $moRoot 'navigation-runs.json') -Raw|ConvertFrom-Json)
$probe=Get-Content (Join-Path $fcRoot 'metadata-probe.json') -Raw|ConvertFrom-Json
if($fc.Count-ne132-or@($fc|Where-Object error).Count-ne0-or$probe.rows.Count-ne36){throw 'Measurements are incomplete.'}
foreach($count in @(10000,100000)){
 if(@($probe.rows|Where-Object files -eq $count|Select-Object -ExpandProperty metadata_checksum -Unique).Count-ne1){throw 'Metadata checksums differ between diagnostic methods.'}
}
function Median($values){$sorted=@($values|Sort-Object);return $sorted[[int][Math]::Floor($sorted.Count/2)]}
$fcSummary=@(foreach($group in ($fc|Where-Object run -gt 0|Group-Object case,files)){
 [ordered]@{case=$group.Group[0].case;files=$group.Group[0].files;runs=$group.Count;median_ms=(Median $group.Group.elapsed_ms);min_ms=($group.Group.elapsed_ms|Measure-Object -Minimum).Minimum;max_ms=($group.Group.elapsed_ms|Measure-Object -Maximum).Maximum;median_allocated_bytes=(Median $group.Group.allocated_bytes)}
})
$probeSummary=@(foreach($group in ($probe.rows|Where-Object run -gt 0|Group-Object mode,files)){
 [ordered]@{case=$group.Group[0].mode;files=$group.Group[0].files;runs=$group.Count;median_ms=(Median $group.Group.elapsed_ms);min_ms=($group.Group.elapsed_ms|Measure-Object -Minimum).Minimum;max_ms=($group.Group.elapsed_ms|Measure-Object -Maximum).Maximum}
})
$fcSummary|ConvertTo-Json|Set-Content (Join-Path $fcRoot 'fc-summary.json') -Encoding utf8
$probeSummary|ConvertTo-Json|Set-Content (Join-Path $fcRoot 'metadata-probe-summary.json') -Encoding utf8
function FcMedian($case,$count){($fcSummary|Where-Object{$_.case-eq$case-and$_.files-eq$count}).median_ms}
function MoMedian($case,$count){Median @($moNavigation|Where-Object{$_.case-eq$case-and$_.files-eq$count-and$_.run-gt0}|ForEach-Object wall_ms)}
$comparisons=@(foreach($count in @(10000,100000)){
 [ordered]@{files=$count;case='analyzer';magnum_internal_ms=(Median @($moScan|Where-Object{$_.files-eq$count-and$_.run-gt0}|ForEach-Object reported_ms));fc_internal_with_index_ms=(FcMedian 'analyzer-with-index' $count);fc_internal_without_index_ms=(FcMedian 'analyzer-without-index' $count);scope_note='Magnum diskmap vs FC analyzer: FC also computes category/age/size buckets, top 100 and snapshots; index cleanup included. Not identical output work.'}
 foreach($pair in @(@('navigation','navigate-task-completion','navigate-load-acknowledgement'),@('refresh','refresh-task-completion','refresh-load-acknowledgement'),@('filter','filter-method-completion','filter-load-acknowledgement'),@('clear-filter','clear-filter-method-completion','clear-filter-load-acknowledgement'))){
  [ordered]@{files=$count;case=$pair[0];magnum_cli_ms=(MoMedian $pair[2] $count);fc_inprocess_ms=(FcMedian $pair[1] $count);scope_note='Magnum includes fresh CLI process and IPC; FC times actual in-process methods. No exact UI speed ratio or pixel completion claim.'}
 }
})
[ordered]@{date='2026-12-03';fc_environment=(Get-Content (Join-Path $fcRoot 'environment.json') -Raw|ConvertFrom-Json);fixture_validation='132 FC measurements passed; original counts and byte totals verified; filter yields 100 expected matches';comparisons=$comparisons;fc_summary=$fcSummary;metadata_probe=$probeSummary}|ConvertTo-Json -Depth 9|Set-Content (Join-Path $fcRoot 'comparison.json') -Encoding utf8
$text=@('FILE COMPASS A MAGNUMOPUS – SROVNÁNÍ','3. prosince 2026','', 'Stejné původní složky v C:\TEMP, 10 000 a 100 000 souborů. Zahřátá cache; první běh uložen zvlášť, mediány pěti dalších běhů. Většina souborů je prázdná, každý stý má 64 B. Testují se metadata, nikoli velká data nebo obsahové hledání.','FC: optimalizované vývojové sestavení 0.9.5 beta / 20261203.06, skutečné metody aplikace, vlastní izolovaný profil. MagnumOpus: 0.1.0-beta.8.','132 platných měření FC a 36 doplňkových měření přístupu k metadatům. Kontrolovány počty souborů, součty velikostí, 100 očekávaných shod filtru a návrat všech řádků po jeho zrušení.','', 'ANALYZÁTOR – interní časy v ms (Magnum / FC s indexem / FC bez indexu)')
foreach($c in ($comparisons|Where-Object case -eq 'analyzer')){$text+=('{0} souborů: {1} / {2} / {3}'-f$c.files,$c.magnum_internal_ms,$c.fc_internal_with_index_ms,$c.fc_internal_without_index_ms)}
$text+=@('FC navíc počítá histogramy kategorií, stáří a velikostí, top 100 souborů a průběžné snímky. Vypnutí indexu má jen malý vliv.','', 'PANEL – časy v ms (Magnum celý příkaz / FC přímo v procesu)')
foreach($c in ($comparisons|Where-Object case -ne 'analyzer')){$text+=('{0}, {1} souborů: {2} / {3}'-f$c.case,$c.files,$c.magnum_cli_ms,$c.fc_inprocess_ms)}
$text+=@('Magnum časy zahrnují spuštění mo.exe a IPC; reference samotného příkazu select.none má medián 320,89 ms. FC tyto náklady nemá. Tyto hodnoty proto nelze dělit jako přesný poměr rychlosti UI. Nejde o nezávislé měření dokončeného obrazu na monitoru.','', 'DIAGNOSTIKA METADAT – 100 000 souborů, ms')
foreach($p in ($probeSummary|Where-Object files -eq 100000)){$text+=('{0}: {1}'-f$p.case,$p.median_ms)}
$text+=@('Sonda opakuje stejné čtení atributů, délky a času změny třemi způsoby. Kontroluje shodný počet souborů, velikosti a otisk časů. Nejde o upravený produkční analyzátor.','', 'ALOKACE FC – 100 000 souborů')
foreach($f in ($fcSummary|Where-Object{$_.files-eq100000-and$_.case-in@('navigate-task-completion','refresh-task-completion','clear-filter-method-completion')})){$text+=('{0}: medián {1:N1} MB alokovaných za operaci; není to trvale obsazená paměť.'-f$f.case,($f.median_allocated_bytes/1000000))}
$text+=@('','ZÁVĚRY','1. Nejvyšší priorita: analyzátor má využít metadata vrácená enumerací místo oddělených dotazů File.GetAttributes + FileInfo pro každou cestu. Zachovat ochrany odkazů, nečitelných položek a přesnost statistik.','2. Panel: prověřit opakované File.Exists/GetDriveType před kontrolou cache ikon; také zbytečnou tvorbu názvů a podřetězců v přirozeném řazení. Tyto kandidáty je nutné samostatně profilovat; sonda potvrzuje pouze problém čtení metadat analyzátoru.','3. Filtr: snížit alokace a opakované řazení/obnovování pohledu při zrušení filtru.','4. Dnešní měření neobsahuje rychlost kopírování, komprese, náhledů ani studeného startu. Neprokazuje obecnou rychlost aplikací ani nutnost změny programovacího jazyka.','5. Magnum měl v původním měření jeden běh zrušení filtru 9832,04 ms. Zůstal ve výsledcích a příčina nebyla určena.','', 'Změněn byl pouze měřicí vstup a skripty; produkční algoritmy ani vzhled se touto prací neupravovaly.')
$text|Set-Content (Join-Path $fcRoot 'srovnani.txt') -Encoding utf8
$comparisons|ForEach-Object{[pscustomobject]$_}|Format-Table -AutoSize
