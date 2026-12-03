param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root 'docs\images' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
Push-Location $root
try {
    & dotnet publish src\WinUpdateGate.App\WinUpdateGate.App.csproj -c Release -o artifacts\screenshots --disable-build-servers
    if ($LASTEXITCODE -ne 0) { throw 'Screenshot build failed.' }
    $executable = Join-Path $root 'artifacts\screenshots\WinUpdateGate.exe'
    foreach ($theme in @('light', 'dark')) {
        $output = Join-Path $OutputDirectory ("updates-$theme.png")
        $process = Start-Process -FilePath $executable -ArgumentList ('--preview --' + $theme + ' --capture "' + $output + '"') -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $output)) { throw "Could not capture $theme preview." }
    }
    $output = Join-Path $OutputDirectory 'settings.png'
    $process = Start-Process -FilePath $executable -ArgumentList ('--preview --light --settings --capture "' + $output + '"') -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $output)) { throw 'Could not capture settings preview.' }
} finally { Pop-Location }
