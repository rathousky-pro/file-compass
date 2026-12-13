# Návrh dalšího zrychlení File Compass

Stav k 5. 12. 2026, kontrola zdrojů po commitu `7d31ee6` a vydání `20261205.08`. Tento dokument je návrh, nikoli implementace nebo výsledek nového benchmarku. Uvedené velikosti dávek, bufferů a paměťové rozpočty jsou počáteční parametry k měření.

## Zjištěný současný stav

### Panel složky

[FilePanel.cs](../source/src/FilePanel.cs), metoda `NavigateLocal`, používá `DirectoryInfo.EnumerateFileSystemInfos` na pracovním vlákně. Pro každý řádek vytváří jméno, příponu, úplnou cestu, typ, příznaky atributů, délku souboru, čas změny a jeho textovou podobu a přiřazuje ikonu asociace podle přípony. Součet velikosti adresářového stromu není součástí tohoto běžného výpisu. Velký soubor se kvůli zjištění délky nečte celý.

Po dosažení 256 řádků se jednou zveřejní kopie počátečních položek. Potom se další obsah nezveřejňuje až do dokončení enumerace a aplikace anotací. Následuje vytvoření kompletní nové `ObservableCollection` a řazení na UI vlákně. Obnovení téže složky už umí slučovat změny do existující kolekce. Časný seznam není plně použitelný: `Selected()` při `LocalLoading` vrací prázdný výběr a přepnutí tabu je v tomto stavu také omezené.

[PanelLazyIcons.cs](../source/src/PanelLazyIcons.cs) odkládá vlastní ikony EXE/DLL/zástupců na viditelné položky. [MetadataColumns.cs](../source/src/MetadataColumns.cs) požaduje rozšířená metadata pro realizované řádky; řazení podle metadat naopak potřebuje zpracovat všechny relevantní soubory. WPF virtualizace a recyklace řádků, včetně seskupení, už jsou zapnuté. Není nutné je znovu zavádět.

[FileTags.cs](../source/src/FileTags.cs) připojuje anotace po enumeraci. Ověření identity přes handle se provádí pouze u položek, pro které existuje záznam anotace, nikoli automaticky pro každý soubor.

### Metadata

[FileMetadata.cs](../source/src/FileMetadata.cs) spouští pro každý soubor nový izolovaný proces. Brána omezuje souběh na dva procesy. Každý nový proces projde i kontrolou DLL a preview zdrojů v [RuntimeIntegrity.cs](../source/src/RuntimeIntegrity.cs). To je skutečná opakovaná práce, její časový podíl zatím nebyl nově změřen. Cache sloupců je omezena na 512 záznamů a po dosažení limitu se celá vyprázdní.

### Velké soubory

[QuickPreview.cs](../source/src/QuickPreview.cs) už čte text po stránkách nejvýše 128 KiB a hex/binární výpis po 64 KiB; hledání pracuje s bloky 256 KiB. Nečte tedy automaticky celý velký TXT do paměti. Při načtení stránky však současně vytváří textový, hexadecimální i binární výpis. Zobrazen je pouze jeden z nich.

[EditorTextFile.cs](../source/src/EditorTextFile.cs) naproti tomu načítá celý soubor, dekóduje jej a vytváří kontrolní otisk. Má limit 16 MiB. Prosté zvýšení limitu není řešení pro gigabajtové logy.

[DocumentPreview.cs](../source/src/DocumentPreview.cs) načítá dokument do pole bajtů a následně jej předává prohlížeči. Má limit 64 MiB pro běžné vstupy. Textové stránkování není automaticky použitelné pro ZIP/XML dokumenty, přepočet sazby nebo tabulky. [PreparedPreview.cs](../source/src/PreparedPreview.cs) nejprve stahuje síťový soubor do dočasného souboru; limitovaný textový náhled potom nezrychlí čekání na tento úplný download.

### Kopírování

[CopyEngine.cs](../source/src/CopyEngine.cs) nejprve sestaví úplný rekurzivní plán a potom kopíruje. `ScanSafe` volá `Refresh`, sken obsahuje další existence a bezpečnostní kontroly a pro adresář používá `GetFileSystemInfos`, tedy úplné pole jeho dětí.

Přenos používá opakovaně využívaný 1 MiB buffer. Čtení, zápis a SHA-256 probíhají synchronně za sebou. Na konci souboru se volá `Flush(true)`. Další přečtení cíle a porovnání SHA-256 nastává při zapnutém ověřování a také u lokálního přesunu vyžadujícího úplné ověření. Průběžný hash slouží i historii/Undo, proto není náhodně odstranitelnou režií. Rychlá cesta přes `File.Move`/`Directory.Move` už v enginu existuje.

## 1. Průběžné a použitelné načítání složek

Nejprve opravit tok dat a zobrazení, teprve potom posuzovat náhradu enumerátoru:

- Zveřejnit první neprázdnou dávku po malém počtu položek nebo časovém rozpočtu, například 32–64 položek nebo 30–50 ms. Pevný práh 256 může na pomalé síti oddalovat první obraz.
- Pokračovat dalšími dávkami, například 128–512 položek. Producent a UI budou mít omezenou frontu; rychlý disk nesmí zaplnit RAM milionem čekajících UI událostí.
- Zachovat jednu kolekci a stabilní objekty položek. Nezaměnit načtené řádky na konci za nový celý seznam. Při dávkování respektovat omezení WPF `ICollectionView`; nelze předpokládat, že libovolný hromadný `NotifyCollectionChanged` funguje bez vlastního adaptéru.
- Nepřepočítávat úplné řazení po každé položce. Připravovat řadicí klíče a větší změny pořadí mimo UI; na UI aplikovat omezenou práci se zachováním kurzoru, označení a ukotveného viditelného řádku.
- Zobrazené konkrétní položky zpřístupnit pro akce ještě během enumerace. Hromadné akce vyžadující úplný obsah, například označení všech položek ve složce, musí mít jednoznačnou sémantiku vůči nehotovému výpisu.
- Zrušení navigace a změna tabu musí ihned odpojit staré výsledky. Nezrušitelný systémový dotaz může doběhnout na pozadí, ale nesmí změnit novou složku ani blokovat další navigaci neomezeným množstvím vláken.

První průchod ponechá jméno, příponu, cestu, typ, délku, změnu a atributy. Windows tyto údaje běžně vrací s enumerací; varianta „jen názvy a potom FileInfo pro každý řádek“ může počet dotazů zvýšit. Kandidátem k měření je `FileSystemEnumerable<T>` s `FileSystemEntry`, který umožní vytvořit přímo náš lehký model a omezit alokace `FileInfo`/`DirectoryInfo`. Přínos proti dnešnímu enumerátoru nelze předem slíbit.

Texty datumů, zobrazované velikosti, složitější řadicí klíče a názvy atributů vytvářet podle potřeby nebo je cachovat v rámci řádku. Neprovádět formátování všech neviditelných řádků při každé změně pohledu.

## 2. Metadata a náhledy podle priority

Rozdělit práci na: vybraný soubor; viditelné řádky; malý předběh za okrajem; ostatní. Vyžadovat jen aktivní sloupce a funkce. Například sloupec rozměrů obrázku nemá bez důvodu vyvolat úplné zpracování všech dostupných vlastností.

Zvážit fond dvou izolovaných pomocných procesů s omezeným IPC protokolem, kontrolou velikosti zpráv, časovým a paměťovým rozpočtem. Každý proces ověří a uzamkne své knihovny při startu a obslouží několik požadavků. Při chybě nebo překročení limitu se ukončí a obnoví; po omezeném počtu dokumentů se recykluje. Zachovat izolaci parserů a ověřování integrity, nevynechat je jen kvůli rychlosti.

Nahradit úplné vyprázdnění cache skutečnou LRU s rozpočtem. Sdílet výsledky mezi sloupci, detailem a náhledem a slučovat shodné současné požadavky. Cache má evidovat zdroj, velikost, čas změny a generaci; při vlastní operaci nebo oznámené změně ji invalidovat. Cached metadata nejsou náhradou bezpečnostních kontrol těsně před zápisem, přesunem nebo smazáním.

Na stejném disku dát přednost navigaci a aktivnímu přenosu před nevyžádanými náhledy a EXIF. Pomalá sdílená složka nesmí zablokovat metadata jiného zdroje společnou neomezenou frontou.

## 3. Prohlížeč opravdu velkých textů a binárních souborů

Pro první verzi doporučuji samostatný režim pouze pro čtení, sdílený panelem i samostatným oknem. Zachová rychlost a umožní pozdější přidání editace bez přestavby běžného editoru.

- Jednotné rozhraní zdroje: délka, identita/verze a asynchronní čtení bloku na offsetu. Implementace pro místní soubor a později pro protokoly s podporou náhodného přístupu.
- Vykreslovat pouze viditelné řádky a okolí. Objem spravovaných bufferů má záviset na pohledu, nikoli délce souboru. Počáteční rozpočet cache například 32–64 MiB, laděný měřením.
- `RandomAccess.ReadAsync` je vhodný výchozí backend. U pevných lokálních disků porovnat read-only `MemoryMappedFile`; u síťových, odpojitelných a cloudových zdrojů preferovat explicitní čtení s ošetřitelnou chybou a zrušením.
- Indexovat začátky řádků postupně a řídce. Hex offset lze počítat okamžitě; přesný počet řádků celého neindexovaného textu vyžaduje průchod souborem. Do té doby zobrazovat offset a rozsah, nikoli vymyšlené číslo posledního řádku.
- Zachovat stav dekodéru nebo překryv na hranicích bloků, BOM a zarovnání UTF-16/32. Zvládnout i jediný řádek dlouhý gigabajty bez vytvoření obrovského řetězce.
- Hledání zpracovává soubor po blocích, s překryvem hledaného vzoru, průběhem a zrušením. Regulární výrazy potřebují samostatnou politiku pro dlouhé řádky a shody přes hranice; libovolný regex nelze vyřešit pevným krátkým překryvem.
- U rostoucích logů sledovat konec a zvládnout rotaci/zkrácení. Náhled vyrábí pouze právě vybranou reprezentaci; textový režim nebude současně formátovat hex a binární výpis.

Lokální changelog MagnumOpusu výslovně popisuje paměťové mapování pro lokální velké texty a oddělené chování pro síť. To podporuje tuto architektonickou inspiraci, není to náš nezávislý benchmark ani potvrzení všech detailů jeho implementace.

Editace velkých souborů je navazující samostatná etapa: piece table nebo rope, řídký index a změnový buffer, uložení streamem do dočasného souboru a atomická výměna po ověření zdroje. Celé gigabajty nepatří do jediného WPF textového dokumentu. Doporučený první krok nezvyšuje limit běžného editoru.

PDF řešit samostatným blokovým/range přístupem podporovaným parserem/prohlížečem a rozpočtem renderovaných stránek. Office a e-knihy vyžadují práci s částmi balíčku, kapitolami a DOM; samotné mapování souboru neodstraní náklady jejich parsování a sazby. Nezvyšovat současné bezpečnostní limity bez přestavby této cesty.

U vzdáleného TXT/hex náhledu využít čtení rozsahu, pokud to konkrétní protokol a implementace dovolí. Nejprve stahovat celý soubor a potom číst malý výřez nepřináší rychlý první náhled. Pro zdroje bez takové podpory přiznat přípravnou fázi a použít omezený dočasný download.

## 4. Přenosy

### Dřívější začátek

Oddělit průběžné objevování od kopírování. Objevenou dávku nejprve trvale zapsat do plánu obnovy a teprve potom povolit její změny na cíli. Zachovat filtry, zpracování konfliktů, ochranu proti odkazům a změně zdroje. Úplný počet a objem zatím neznáme, proto UI ukazuje objevené položky a přenesené bajty; celkový procentní průběh se aktivuje po dokončení skenu. Obnova po pádu musí rozumět i neuzavřenému plánu.

Optimalizovat opakované existence/atributové dotazy při plánování a využít data enumerace. Bezpečnostní revalidace při skutečné operaci zůstává; případné sdílení ověřených rodičovských handle musí zachovat ochranu proti výměně cesty za junction.

### Vyšší propustnost

Vyzkoušet omezenou pipeline se dvěma až třemi buffery: čtení následujícího bloku se může překrývat se zápisem předchozího. Samotné přejmenování synchronních metod na asynchronní při sériovém `await Read; await Write` překrytí nevytvoří. Buffery půjčovat z `ArrayPool`, velikosti například 256 KiB, 1 MiB a 4 MiB porovnat na reálných úlohách. SHA-256 musí nadále zpracovat původní bajty ve správném pořadí; samostatné hashe bloků nelze spojit a vydávat za dosavadní SHA-256 souboru.

Pro velké soubory testovat předalokaci cíle, pokud ji daný filesystem podporuje, a omezenou hloubku rozpracovaných I/O. Pro malé soubory testovat souběh několika různých souborů: na jednom fyzickém HDD začít jedním přenosem, na SSD/NVMe a SMB opatrně zkoušet dva až čtyři. Nerozšiřovat bez měření souběh podle počtu CPU jader. Současné nezávislé úlohy mají sdílet rozpočet příslušného disku nebo spojení.

`CopyFile2` je kandidát na porovnávací backend pro vhodné případy, ne automatická náhrada. Je nutné započítat cenu získání otisku potřebného pro Undo a zachovat dočasný cíl, metadata, příznaky původu, ověření, konflikty, zrušení a obnovu. Jinak by šlo o jiný produktový kontrakt a nesrovnatelný benchmark.

Rozlišit v UI čas přípravy, čtení/zápisu, ověřování a dokončování. Dnešní rychlost přenosu nezahrnuje všechny tyto fáze. Porovnávat i čas od spuštění do plného dokončení. Zachovat vyžadované `Flush(true)` a ověření; jejich vypnutí není neutrální optimalizace.

## Pořadí práce a důkaz přínosu

1. Změřit dnešní stav: první skutečně ovladatelný obraz, úplný výpis, poslední změnu pořadí, UI záseky, alokace a I/O. Zvlášť počítat metadata workery a jejich start/kontrolu knihoven.
2. Průběžný panel, stabilní model/řazení a priorita metadat. To pomůže každému běžnému procházení.
3. Velký read-only TXT/hex prohlížeč, nejprve lokálně a potom přes podporované vzdálené rozsahy.
4. Kopírovací pipeline a souběh podle zdroje/cíle; poté případný průběžný plán s plnou obnovou po pádu.
5. Editace obřích souborů a specializované postupné dokumentové náhledy až jako samostatné projekty.

Porovnat složky s 1 000, 10 000 a 100 000 položkami; známé/neznámé přípony; EXIF zapnuto/vypnuto; anotace; řazení jménem a rozšířenou vlastností; HDD/SSD a SMB s latencí. Měřit studenou i zahřátou cache odděleně. Pro kopírování použít velký reálně alokovaný soubor a mnoho malých souborů, stejné médium versus dvě fyzická média, srovnatelnou verifikaci a dokončení zápisu. Sparse nebo prázdné soubory nejsou platným důkazem propustnosti skutečných dat.

Starší skript `tools/compare-manager-performance.ps1` správně rozlišuje celou CLI/IPC cestu MagnumOpusu od metod měřených přímo v procesu File Compass. Tyto časy nelze jednoduše dělit a uvádět jako poměr rychlosti uživatelského rozhraní. Nový test nesmí skončit u zařazení úkolu do Dispatcher fronty; má potvrdit aplikaci a vykreslení položek i jejich skutečnou ovladatelnost.

Žádný číselný násobek zrychlení zde zatím není změřený ani slíbený.

## Technické zdroje

- https://learn.microsoft.com/en-us/dotnet/api/system.io.enumeration.filesystementry?view=net-10.0
- https://learn.microsoft.com/en-us/dotnet/api/system.io.directoryinfo.enumeratefiles?view=net-10.0
- https://learn.microsoft.com/en-us/dotnet/api/system.io.randomaccess.readasync?view=net-10.0
- https://learn.microsoft.com/en-us/dotnet/standard/io/memory-mapped-files
- https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-copyfile2
- https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/slow-smb-file-transfer
- Místní `E:\Programování\MagnumOpus\CHANGELOG.md`, zejména popis lokálního mapování a odlišného síťového načítání; dokumentace autora, nikoli naše měření.
