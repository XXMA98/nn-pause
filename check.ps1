$ErrorActionPreference = 'Stop'
$build = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $build | Out-Null
try {
    $exe = Join-Path $build 'Check.exe'
    $src = Join-Path $PSScriptRoot 'Watch.cs'
    & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:exe "/out:$exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $src
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    & $exe --offline
    if ($LASTEXITCODE -ne 0) { throw 'Offline tests failed' }
    # Exercise the exact standalone build the user downloads, without touching a local EXE.
    foreach ($name in @('Reminder.cs', 'build-reminder.cmd')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $build
    }
    $builder = Join-Path $build 'build-reminder.cmd'
    & $builder --ci
    if ($LASTEXITCODE -ne 0) { throw 'Reminder compilation failed' }
    $reminder = Join-Path $build 'NNPauseReminder.exe'
    $test = Start-Process -FilePath $reminder -ArgumentList '--offline' -Wait -PassThru
    if ($test.ExitCode -ne 0) { throw 'Reminder tests failed' }
    Write-Output 'PASS: reminder build and offline tests'
} finally { Remove-Item -LiteralPath $build -Recurse -Force }
