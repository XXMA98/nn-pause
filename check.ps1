$ErrorActionPreference = 'Stop'
$build = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $build | Out-Null
try {
    $exe = Join-Path $build 'Check.exe'
    $src = Join-Path $PSScriptRoot 'Watch.cs'
    & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:exe "/out:$exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $src
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    & $exe --offline
    if ($LASTEXITCODE -ne 0) { throw 'Button test failed' }
    Write-Output 'PASS: template validation, synthetic pause, black and solid red samples'
} finally { Remove-Item -LiteralPath $build -Recurse -Force }
