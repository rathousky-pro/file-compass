$dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
$sdkVersion = & $dotnet --version
$sdkRoot = Split-Path -Parent $dotnet
$compiler = Join-Path $sdkRoot "sdk\$sdkVersion\Roslyn\bincore\csc.dll"
$core = Get-ChildItem (Join-Path $sdkRoot 'packs\Microsoft.NETCore.App.Ref\10.*\ref\net10.0\System.Runtime.dll') | Select-Object -First 1
if (!$core -or !(Test-Path -LiteralPath $compiler)) { throw 'Missing .NET 10 SDK compiler or reference pack.' }
