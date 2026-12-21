$ErrorActionPreference = "Stop"
$compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw "Install the 64-bit .NET Framework 4.x compiler." }
Push-Location -LiteralPath $PSScriptRoot
try {
    & $compiler /nologo /target:winexe /platform:x64 /win32icon:G6.ico /out:G6Speed.exe G6Speed.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }
    $test = Start-Process -FilePath (Join-Path $PSScriptRoot 'G6Speed.exe') -ArgumentList '--selftest' -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode -ne 0) { throw "Self-test failed with code $($test.ExitCode)." }
    Write-Output "Built G6Speed.exe and passed the offline self-test."
} finally { Pop-Location }
