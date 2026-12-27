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
    # Include spaces and non-ASCII characters without relying on the script code page.
    $folder = Join-Path $build ("NN Pause " + [char]0x9000 + [char]0x6E38)
    New-Item -ItemType Directory -Path $folder | Out-Null
    $builder = Join-Path $folder 'build-reminder.cmd'
    $reminder = Join-Path $folder 'NNPauseReminder.exe'
    $pending = Join-Path $folder 'NNPauseReminder.tmp'
    $lock = Join-Path $folder 'NNPauseReminder.build-lock'
    $source = Join-Path $folder 'Reminder.cs'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'build-reminder.cmd') -Destination $folder

    function Assert-BuildRefused([string]$scenario) {
        & $builder --ci
        if ($LASTEXITCODE -ne 1) { throw "Expected refusal for $scenario" }
    }

    # All failures are confined to the disposable copy. No tray application is started.
    [IO.File]::WriteAllText($source, 'intentionally invalid source')
    Assert-BuildRefused 'compiler failure'
    if ((Test-Path -LiteralPath $reminder) -or (Test-Path -LiteralPath $lock)) {
        throw 'Failed build published an EXE or left a lock'
    }
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Reminder.cs') -Destination $source -Force
    New-Item -ItemType Directory -Path $lock | Out-Null
    Assert-BuildRefused 'concurrent build'
    if ((Test-Path -LiteralPath $reminder) -or !(Test-Path -LiteralPath $lock)) {
        throw 'Second build ignored or removed the first lock'
    }
    Remove-Item -LiteralPath $lock
    foreach ($existing in @($pending, $reminder)) {
        [IO.File]::WriteAllText($existing, 'keep this file')
        Assert-BuildRefused $existing
        if ([IO.File]::ReadAllText($existing) -ne 'keep this file' -or (Test-Path -LiteralPath $lock)) {
            throw 'Builder changed an existing file or left a lock'
        }
        if ($existing -eq $pending -and (Test-Path -LiteralPath $reminder)) {
            throw 'Builder published a stale file'
        }
        Remove-Item -LiteralPath $existing
    }
    & $builder --ci
    if ($LASTEXITCODE -ne 0 -or (Test-Path -LiteralPath $lock) -or (Test-Path -LiteralPath $pending)) {
        throw 'Reminder build or cleanup failed'
    }
    $test = Start-Process -FilePath $reminder -ArgumentList '--offline' -Wait -PassThru
    if ($test.ExitCode -ne 0) { throw 'Reminder tests failed' }
    Write-Output 'PASS: output protection, build recovery and offline reminder tests'
} finally { Remove-Item -LiteralPath $build -Recurse -Force }
