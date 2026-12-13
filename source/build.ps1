param([string]$OutputDirectory = '', [switch]$Release, [switch]$Offline)
$ErrorActionPreference = 'Stop'
if(!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'ui\YamlDotNet.dll'))){throw 'Missing YAML editor dependency. Run source/prepare-editor.ps1 first.'}
$projectRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
if ($Release -and [string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot ('dist\FileCompass-' + [Guid]::NewGuid().ToString('N')) }
$bin = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { Join-Path $projectRoot 'bin' } else { [IO.Path]::GetFullPath($OutputDirectory) }
if ($Release -and (Test-Path -LiteralPath $bin) -and @(Get-ChildItem -LiteralPath $bin -Force).Count -ne 0) { throw 'Release output must be empty. Use a fresh staging directory.' }
New-Item -ItemType Directory -Path $bin -Force | Out-Null
if (!$Release -and [String]::Equals($bin.TrimEnd('\'), (Join-Path $projectRoot 'bin'), [StringComparison]::OrdinalIgnoreCase)) {
    $profileRoot = Join-Path $projectRoot 'local-profile'
    New-Item -ItemType Directory -Path $profileRoot -Force | Out-Null
    foreach ($name in @('config','data')) {
        $from = [IO.Path]::GetFullPath((Join-Path $bin $name))
        $to = [IO.Path]::GetFullPath((Join-Path $profileRoot $name))
        if (![String]::Equals([IO.Path]::GetDirectoryName($from), $bin, [StringComparison]::OrdinalIgnoreCase) -or !$to.StartsWith($projectRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid profile migration path.' }
        if (Test-Path -LiteralPath $from) {
            if (Test-Path -LiteralPath $to) {
                # A still-running older binary can recreate its former profile. Preserve it without overwriting the migrated profile.
                $to = [IO.Path]::GetFullPath((Join-Path $profileRoot ('recovered-' + $name + '-' + [Guid]::NewGuid().ToString('N'))))
                if (![String]::Equals([IO.Path]::GetDirectoryName($to), $profileRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid recovery profile path.' }
            }
            Move-Item -LiteralPath $from -Destination $to
        }
    }
    Set-Content -LiteralPath (Join-Path $bin 'development-profile.txt') -Value 'Local development profile is outside the binary directory.' -Encoding UTF8
    $oldOAuth = Join-Path $PSScriptRoot 'plugins\cloud\google-oauth.json'
    if (Test-Path -LiteralPath $oldOAuth) {
        $oauthTarget = Join-Path $profileRoot 'config\oauth\google.json'
        New-Item -ItemType Directory -Path (Split-Path -Parent $oauthTarget) -Force | Out-Null
        if (!(Test-Path -LiteralPath $oauthTarget)) { Move-Item -LiteralPath $oldOAuth -Destination $oauthTarget }
        else { Move-Item -LiteralPath $oldOAuth -Destination (Join-Path $profileRoot ('google-oauth-preserved-' + [Guid]::NewGuid().ToString('N') + '.json')) }
    }
}
$dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$sdkVersion = & $dotnet --version
if ($LASTEXITCODE -ne 0 -or $sdkVersion -notmatch '^10\.') { throw 'Install the .NET 10 SDK to build File Compass.' }
$configuration = if ($Release) { 'Release' } else { 'Debug' }
$buildInfoDirectory = Join-Path $PSScriptRoot ('obj\build-' + [Guid]::NewGuid().ToString('N'))
$publishDirectory = Join-Path $buildInfoDirectory 'publish'
$assemblyDirectory = Join-Path $buildInfoDirectory 'assembly'
$thin = $Release -and !$Offline
& $dotnet publish "-p:ThinPackage=$thin" (Join-Path $PSScriptRoot 'FileCompass.csproj') -c $configuration -o $publishDirectory "-p:OutputPath=$assemblyDirectory"
if ($LASTEXITCODE -ne 0) { throw 'File Compass .NET 10 publish failed.' }
$appDir = if ($thin) { (New-Item -ItemType Directory -Force -Path (Join-Path $bin 'libraries\app')).FullName } else { $bin }
Copy-Item -LiteralPath (Join-Path $publishDirectory 'File Compass.exe') -Destination $appDir -Force

$runtimeNotices = (New-Item -ItemType Directory -Path (Join-Path $bin 'help\licenses\dotnet') -Force).FullName
foreach ($name in @('LICENSE.txt','THIRD-PARTY-NOTICES.txt','WindowsDesktop-LICENSE.txt','System.Management-THIRD-PARTY-NOTICES.txt')) {
    if ($thin -and $name -ne 'System.Management-THIRD-PARTY-NOTICES.txt') { continue }
    Copy-Item -LiteralPath (Join-Path $publishDirectory "runtime-notices\$name") -Destination $runtimeNotices -Force
}
$dependencies = Get-Content -LiteralPath (Join-Path $assemblyDirectory 'File Compass.deps.json') -Raw | ConvertFrom-Json
$runtimePackages = foreach ($library in $dependencies.libraries.PSObject.Properties) {
    if ($library.Value.type -notin @('runtimepack','package')) { continue }
    $name, $version = $library.Name -split '/', 2
    [ordered]@{ name = ($name -replace '^runtimepack\.', ''); version = $version }
}
ConvertTo-Json -InputObject @($runtimePackages) | Set-Content -LiteralPath (Join-Path $runtimeNotices 'packages.json') -Encoding UTF8
New-Item -ItemType Directory -Path (Join-Path $bin 'icons') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $bin 'libraries') -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'ui') | Where-Object { $_.Name -ne 'icons' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $bin 'libraries') -Recurse -Force }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\LICENSE.txt') -Destination (Join-Path $bin 'libraries\licenses\FLUENT-ICONS-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\SOURCE.json') -Destination (Join-Path $bin 'libraries\licenses\FLUENT-ICONS-SOURCE.json') -Force
if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\TOOLBAR-SOURCE.json')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\TOOLBAR-SOURCE.json') -Destination (Join-Path $bin 'libraries\licenses\FLUENT-TOOLBAR-SOURCE.json') -Force }
if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\COLOR-SOURCE.json')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ui\icons\COLOR-SOURCE.json') -Destination (Join-Path $bin 'libraries\licenses\FLUENT-COLOR-SOURCE.json') -Force }
$exportDirectory = Join-Path $buildInfoDirectory 'icons-tool'
$appAssembly = Join-Path $assemblyDirectory 'File Compass.dll'
& $dotnet build (Join-Path $PSScriptRoot 'icon-builder\BuildIconLibraries.csproj') -c Release -o $exportDirectory "-p:FileCompassAssembly=$appAssembly"
if ($LASTEXITCODE -ne 0) { throw 'Icon exporter build failed.' }
& $dotnet (Join-Path $exportDirectory 'BuildIconLibraries.dll') (Join-Path $PSScriptRoot 'ui\icons') (Join-Path $bin 'icons') (Join-Path $PSScriptRoot 'assets\filecompass')
if ($LASTEXITCODE -ne 0) { throw 'Icon export failed.' }
. (Join-Path $PSScriptRoot 'sdk-compiler.ps1')
& $dotnet $compiler '/nostdlib' ('/reference:' + $core.FullName) '/nologo' '/target:library' '/platform:x64' ('/out:' + (Join-Path $bin 'icons\FileCompass.Icons.dll')) ('/win32res:' + (Join-Path $bin 'icons\ApplicationIcons.res')) (Join-Path $PSScriptRoot 'ApplicationIconLibrary.cs')
if ($LASTEXITCODE -ne 0) { throw 'Sestavení knihovny ikon aplikace selhalo.' }
Remove-Item -LiteralPath (Join-Path $bin 'icons\ApplicationIcons.res') -Force
# Remove only the former asset directory inside this verified output directory.
$oldIcons = [IO.Path]::GetFullPath((Join-Path $bin 'ui\icons'))
if (!$oldIcons.StartsWith($bin.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Neplatná cesta ikon.' }
if (Test-Path -LiteralPath $oldIcons) { Remove-Item -LiteralPath $oldIcons -Recurse -Force }
foreach ($name in 'Compass','Panels','Route','Night') { $oldIcon = Join-Path $bin ('icons\FileVoyager-' + $name + '.ico'); if (Test-Path -LiteralPath $oldIcon) { Remove-Item -LiteralPath $oldIcon -Force } }
$oldPreview = Join-Path $bin 'icons\FileVoyager-Preview.png'; if (Test-Path -LiteralPath $oldPreview) { Remove-Item -LiteralPath $oldPreview -Force }
New-Item -ItemType Directory -Path (Join-Path $bin 'plugins') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'plugins\7zip') -Destination (Join-Path $bin 'plugins') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'plugins\network') -Destination (Join-Path $bin 'plugins') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'plugins\everything') -Destination (Join-Path $bin 'plugins') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'plugins\sshfs') -Destination (Join-Path $bin 'plugins') -Recurse -Force
Write-Output ('Hotovo: ' + (Join-Path $bin 'File Compass.exe'))
New-Item -ItemType Directory -Path (Join-Path $bin 'languages') -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'languages\*.lng') -Destination (Join-Path $bin 'languages') -Force
$oldCzechCatalog = Join-Path $bin 'languages\cs-CZ.lng'
if (Test-Path -LiteralPath $oldCzechCatalog) { Remove-Item -LiteralPath $oldCzechCatalog -Force }



$configRoot = if (Test-Path -LiteralPath (Join-Path $bin 'development-profile.txt')) { Join-Path $projectRoot 'local-profile\config' } else { Join-Path $bin 'config' }
foreach ($obsolete in Get-ChildItem -LiteralPath $bin -File | Where-Object { $_.Name -match '^(FileVoyager(?:\.previous-[^\\]+)?|FileCompass)\.exe(?:\.config)?$' }) {
    $targetPath = [IO.Path]::GetFullPath($obsolete.FullName)
    if (![String]::Equals([IO.Path]::GetDirectoryName($targetPath), [IO.Path]::GetFullPath($bin).TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid obsolete executable path' }
    Remove-Item -LiteralPath $targetPath -Force
}





New-Item -ItemType Directory -Path (Join-Path $bin "plugins/cloud") -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "plugins/cloud/rclone.exe"),(Join-Path $PSScriptRoot "plugins/cloud/README.txt"),(Join-Path $PSScriptRoot "plugins/cloud/LICENSE.txt") -Destination (Join-Path $bin "plugins/cloud") -Force
# Publisher credentials are local configuration and never copied into builds.


New-Item -ItemType Directory -Path (Join-Path $bin 'preview') -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'preview') -File | Where-Object { $_.Extension -in '.dll','.txt' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $bin 'preview') -Force }



New-Item -ItemType Directory -Path (Join-Path $bin 'plugins/smart') -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'plugins/smart/*') -Destination (Join-Path $bin 'plugins/smart') -Force

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'obj\preview\preview.dll') -Destination (Join-Path $bin 'preview\preview.dll') -Force
foreach ($name in @('index.html','viewer.js','docx-preview.min.js','jszip.min.js','xlsx.full.min.js','manifest.json')) { $obsolete = Join-Path (Join-Path $bin 'preview') $name; if (Test-Path -LiteralPath $obsolete) { Remove-Item -LiteralPath $obsolete -Force } }

# Only curated user help is distributed. AI/development material stays at repository root.
$documentationRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'docs'
$helpRoot = Join-Path $bin 'help'
New-Item -ItemType Directory -Path $helpRoot -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'help/site/*') -Destination $helpRoot -Recurse -Force -ErrorAction Stop
New-Item -ItemType Directory -Path (Join-Path $helpRoot 'images') -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'help/images/*.png') -Destination (Join-Path $helpRoot 'images') -Force -ErrorAction Stop
# Retire only known former package files after their cs replacements are present.
$oldCzechPage = Join-Path $helpRoot 'cs-CZ\index.html'
if (Test-Path -LiteralPath $oldCzechPage) { Remove-Item -LiteralPath $oldCzechPage -Force }
$oldCzechFolder = [IO.Path]::GetFullPath((Join-Path $helpRoot 'cs-CZ'))
if (!$oldCzechFolder.StartsWith([IO.Path]::GetFullPath($helpRoot).TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid former help path.' }
if ((Test-Path -LiteralPath $oldCzechFolder) -and @(Get-ChildItem -LiteralPath $oldCzechFolder -Force).Count -eq 0) { [IO.Directory]::Delete($oldCzechFolder) }
foreach ($oldImage in Get-ChildItem -LiteralPath (Join-Path $helpRoot 'images') -File -Filter 'cs-CZ.*.png') {
    if (Test-Path -LiteralPath (Join-Path $helpRoot ('images\'+$oldImage.Name.Replace('cs-CZ.','cs.')))) { Remove-Item -LiteralPath $oldImage.FullName -Force }
}
Copy-Item -Path (Join-Path $documentationRoot '*.md') -Destination $helpRoot -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination (Join-Path $helpRoot 'LICENSE.txt') -Force -ErrorAction Stop
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'dependencies.json') -Destination (Join-Path $helpRoot 'dependencies.json') -Force -ErrorAction Stop
$oldDocumentation = @('README.md','FILE-COMPASS.md','ARCHIVES.md','ADVANCED-TOOLS.md','ARCHIVE-PLUGINS.md','CLOUD-STORAGE.md','DOCUMENT-PREVIEW.md','DUPLICATES-COMPARE.md','FILE-DETAILS.md','FILE-TOOLS.md','FOLDER-VIEWS.md','GOOGLE-OAUTH-PUBLISHER.md','LIBCURL-AUDIT.md','METADATA-SEARCH.md','NETWORK-PLUGINS.md','NETWORK-VALIDATION.md','THIRD-PARTY-NOTICES.md','UI-VALIDATION.md','WORKFLOW-FEATURES.md')
foreach ($folder in @($bin,$configRoot)) {
    foreach ($name in $oldDocumentation) { $old = Join-Path $folder $name; if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force } }
}
foreach ($relative in @('icons/README.md','languages/README.md')) { $old = Join-Path $configRoot $relative; if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force } }
if ($Release) {
    foreach ($private in @('config','data','development-profile.txt')) { if (Test-Path -LiteralPath (Join-Path $bin $private)) { throw ('Private state in release output: ' + $private) } }
    if (@(Get-ChildItem -LiteralPath $bin -Recurse -File | Where-Object { $_.Name -match '^(google-oauth\.json|google\.json|rclone\.conf|host-key\.pem|encryption-key\.dat|key\.dat|integrity\.key)$' }).Count -gt 0) { throw 'Credentials found in release output.' }
}

New-Item -ItemType Directory -Path (Join-Path $bin 'plugins/media') -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'plugins/media/*') -Destination (Join-Path $bin 'plugins/media') -Recurse -Force
& (Join-Path $PSScriptRoot 'copy-license-index.ps1') -OutputDirectory $bin

if ($thin) { & (Join-Path $PSScriptRoot 'build-launcher.ps1') -Directory $bin }
