param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Path build,release -Force | Out-Null
$env:DOTNET_CLI_HOME = "$PSScriptRoot\build"
$env:NUGET_PACKAGES = "$PSScriptRoot\build\packages"
$env:NUGET_HTTP_CACHE_PATH = "$PSScriptRoot\build\http"
$env:TEMP = "$PSScriptRoot\build"
$env:TMP = $env:TEMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore src --locked-mode
if ($LASTEXITCODE) { throw 'NuGet restore failed' }
dotnet publish src -c Release --no-restore -o release
if ($LASTEXITCODE) { throw 'Publish failed' }
$exe = Join-Path $PSScriptRoot 'release\FloatTranslate.exe'
Get-FileHash -LiteralPath $exe -Algorithm SHA256
if ($Test) {
    foreach ($run in 1..2) {
        $process = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru -Wait -WindowStyle Hidden
        Get-Content -LiteralPath "$PSScriptRoot\build\qa\report.txt" -Encoding utf8
        if ($process.ExitCode) { throw "Test run $run failed" }
    }
}
