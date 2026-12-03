param([string]$Compiler, [switch]$SkipTests)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    if(-not $SkipTests){& dotnet test WinUpdateGate.sln -c Release --disable-build-servers;if($LASTEXITCODE -ne 0){throw 'Tests failed.'}}
    & dotnet publish src\WinUpdateGate.App\WinUpdateGate.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o artifacts\installer-payload --disable-build-servers
    if($LASTEXITCODE -ne 0){throw 'Self-contained publish failed.'}
    if(-not $Compiler){
        $candidates=@((Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),(Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'))
        $Compiler=$candidates | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
    }
    if(-not $Compiler){throw 'Install Inno Setup 6 (winget install --id JRSoftware.InnoSetup --exact), or pass -Compiler.'}
    & $Compiler installer\WinUpdateGate.iss
    if($LASTEXITCODE -ne 0){throw 'Installer compilation failed.'}
    $setup=Join-Path $root 'artifacts\installer\WinUpdateGate-Setup.exe'
    $hash=(Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath ($setup+'.sha256') -Value ($hash+'  WinUpdateGate-Setup.exe') -Encoding ascii
    Write-Output (Join-Path $root 'artifacts\installer\WinUpdateGate-Setup.exe')
} finally {Pop-Location}
