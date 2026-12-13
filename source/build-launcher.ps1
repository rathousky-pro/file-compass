param([Parameter(Mandatory=$true)][string]$Directory,[switch]$TestSetup)
$ErrorActionPreference='Stop'
$Directory=(Resolve-Path $Directory).Path
$zig=Join-Path $PSScriptRoot '..\work\fc-native-tools\ziglang\zig.exe'
if(!(Test-Path $zig)){$zig=(Get-Command zig -ErrorAction Stop).Source}
$kits=Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10'
$ver=(Get-ChildItem "$kits\Lib" -Directory | Sort-Object Name -Descending | Select-Object -First 1).Name
$lib="$kits\Lib\$ver\um\x64"
$dir=(New-Item -ItemType Directory -Force -Path "$PSScriptRoot\obj\launcher").FullName
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo("$Directory\libraries\app\File Compass.exe")
$version=$info.ProductVersion
$numbers=$info.FileVersion.Replace('.',',')
$setup=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes([IO.File]::ReadAllText("$PSScriptRoot\launcher\setup.ps1")))
Set-Content "$dir\setup.h" ('#define SETUP L"'+$setup+'"') -Encoding Ascii
$name=if($TestSetup){'Test NET10.exe'}else{'File Compass.exe'}
@"
1 ICON "assets/filecompass/FileCompass-FloppyOrbit.ico"
1 24 "FileCompass.manifest"
1 VERSIONINFO
FILEVERSION $numbers
PRODUCTVERSION $numbers
BEGIN
 BLOCK "StringFileInfo"
 BEGIN
  BLOCK "040904b0"
  BEGIN
   VALUE "ProductName", "File Compass\0"
   VALUE "FileDescription", "File Compass\0"
   VALUE "FileVersion", "$($info.FileVersion)\0"
   VALUE "ProductVersion", "$version\0"
  END
 END
 BLOCK "VarFileInfo"
 BEGIN
  VALUE "Translation", 0x409, 1200
 END
END
"@ | Set-Content "$dir\app.rc" -Encoding Ascii
Push-Location $PSScriptRoot
try {
    & "$kits\bin\$ver\x64\rc.exe" /nologo /fo "$dir\app.res" "$dir\app.rc"
    if($LASTEXITCODE){throw 'Launcher resources failed'}
    $env:ZIG_GLOBAL_CACHE_DIR="$dir\cache"
    $headers=Join-Path (Split-Path $zig) 'lib'
    & $zig clang -target x86_64-w64-windows-gnu -isystem "$headers/include" -isystem "$headers/libc/include/any-windows-any" -c launcher/launcher.c -I $dir -Os -fno-stack-protector -fno-sanitize=all -fno-builtin -finput-charset=UTF-8 "-DFORCE_SETUP=$([int]$TestSetup.IsPresent)" -o "$dir\app.obj"
    if($LASTEXITCODE){throw 'Launcher compilation failed'}
    & $zig lld-link /entry:WinMainCRTStartup /subsystem:windows /nodefaultlib /machine:x64 "/out:$Directory\$name" "$dir\app.obj" "$dir\app.res" "$lib\kernel32.lib" "$lib\user32.lib" "$lib\advapi32.lib"
    if($LASTEXITCODE){throw 'Launcher linking failed'}
} finally {Pop-Location}
