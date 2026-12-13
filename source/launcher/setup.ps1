$ErrorActionPreference='Stop'
$env:PSModulePath=Join-Path $PSHOME 'Modules'
Import-Module (Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1')
$Host.UI.RawUI.WindowTitle='File Compass - Microsoft .NET 10 Desktop Runtime x64'
$dir=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
try {
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    Write-Host 'Microsoft .NET 10 Desktop Runtime x64 ...'
    $feed=Invoke-RestMethod 'https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json'
    $version=$feed.'latest-runtime'
    if($version -notmatch '^10\.0\.\d+$'){throw 'Invalid runtime version'}
    $desktop=$feed.releases | Where-Object {$_.windowsdesktop.version -eq $version} | Select-Object -First 1
    $file=@($desktop.windowsdesktop.files | Where-Object {$_.rid -eq 'win-x64' -and $_.url -match '^https://builds\.dotnet\.microsoft\.com/dotnet/WindowsDesktop/10\.0\.\d+/windowsdesktop-runtime-10\.0\.\d+-win-x64\.exe$'})
    if($file.Count -ne 1){throw 'Installer unavailable'}
    $file=$file[0]
    New-Item -ItemType Directory -Path $dir | Out-Null
    $exe=Join-Path $dir 'windowsdesktop-runtime.exe'
    Write-Host $file.url
    $client=New-Object Net.WebClient
    try {
        for($attempt=1;$attempt -le 3;$attempt++){
            try { $client.DownloadFile($file.url,$exe); break }
            catch { if($attempt -eq 3){
                & "$env:SystemRoot\System32\curl.exe" --fail --proto '=https' --output $exe $file.url
                if($LASTEXITCODE){throw}
            } else { Start-Sleep -Seconds 2 } }
        }
    } finally { $client.Dispose() }
    $lock=[IO.File]::OpenRead($exe)
    try {
        $sha=[Security.Cryptography.SHA512]::Create()
        try { $hash=[BitConverter]::ToString($sha.ComputeHash($lock)).Replace('-','') } finally { $sha.Dispose() }
        if($hash -ne $file.hash){throw 'SHA-512 mismatch'}
        $sig=Get-AuthenticodeSignature -LiteralPath $exe
        if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '^CN=(?:\.NET|Microsoft Corporation), O=Microsoft Corporation,'){throw 'Invalid Microsoft signature'}
        $mode=if(Test-Path "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\$version\PresentationFramework.dll"){'/repair'}else{'/install'}
        $process=Start-Process -FilePath $exe -ArgumentList $mode,'/passive','/norestart' -Wait -PassThru
        if($process.ExitCode -notin 0,3010){throw "Setup failed ($($process.ExitCode))"}
        if($process.ExitCode -eq 3010){Write-Host 'Restart required'; Start-Sleep -Seconds 4}
    } finally { $lock.Dispose() }
} catch {
    $message=$_.Exception.Message
    Add-Type -AssemblyName System.Windows.Forms
    [void][Windows.Forms.MessageBox]::Show($message,'File Compass - .NET 10',0,16)
    exit 2
} finally {
    if($exe -and (Test-Path -LiteralPath $exe)){Remove-Item -LiteralPath $exe -ErrorAction SilentlyContinue}
    if(Test-Path -LiteralPath $dir){[IO.Directory]::Delete($dir)}
}
