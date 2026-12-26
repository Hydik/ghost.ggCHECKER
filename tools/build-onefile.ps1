param(
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$portable = Join-Path $root "outputs\ghost.ggCHECKER-$Version-win-x64-portable"
if (-not (Test-Path (Join-Path $portable 'ghost.ggCHECKER.exe'))) {
    throw 'Build the portable output first: .\build.ps1'
}

$stage = Join-Path $root 'work\onefile-stage'
$payload = Join-Path $root 'work\onefile-payload.tar.xz'
$output = Join-Path $root "outputs\ghost.ggCHECKER-$Version-onefile.exe"
$compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Copy-Item $portable $stage -Recurse

& (Join-Path $env:SystemRoot 'System32\tar.exe') -cJf $payload -C $stage .
if ($LASTEXITCODE -ne 0) { throw 'Failed to create payload archive.' }

& $compiler /nologo /platform:x64 /target:winexe /optimize+ /r:System.Windows.Forms.dll `
    "/out:$output" "/win32icon:$root\src\app.ico" `
    "/resource:$payload,checker.payload" "$root\tools\OneFileLauncher.cs"
if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed.' }

Remove-Item $stage -Recurse -Force
Remove-Item $payload -Force
'{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $output).Hash.ToLowerInvariant(), (Split-Path $output -Leaf)
