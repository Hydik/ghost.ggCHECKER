param(
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$release = Join-Path $root "outputs\ghost.ggCHECKER-$Version-win-x64-selfcontained"
if (-not (Test-Path (Join-Path $release 'ghost.ggCHECKER.exe'))) {
    throw 'Build the release first: .\build.ps1'
}

$build = 'E7A4B2C9D3F61058'
$key = [Text.Encoding]::ASCII.GetBytes('ghost.gg-amoled-aes-256-key-2027')
$iv = [Text.Encoding]::ASCII.GetBytes('ghost.gg-iv-2027')

$dir = Join-Path $root 'work\standalone'
if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
$content = Join-Path $dir 'content'
New-Item -ItemType Directory -Force -Path $content | Out-Null

$stage = Join-Path $root 'work\standalone-stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Copy-Item $release $stage -Recurse
foreach ($junk in 'error.log', 'consent.cfg') {
    $p = Join-Path $stage $junk
    if (Test-Path $p) { Remove-Item $p -Force }
}

$tarXz = Join-Path $dir 'payload.tar.xz'
& (Join-Path $env:SystemRoot 'System32\tar.exe') -cJf $tarXz -C $stage .
if ($LASTEXITCODE -ne 0) { throw 'tar failed' }

$aes = [System.Security.Cryptography.Aes]::Create()
$aes.Mode = [System.Security.Cryptography.CipherMode]::CBC
$aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7
$aes.Key = $key
$aes.IV = $iv
$plain = [IO.File]::ReadAllBytes($tarXz)
$enc = $aes.CreateEncryptor().TransformFinalBlock($plain, 0, $plain.Length)
[IO.File]::WriteAllBytes((Join-Path $content 'payload.enc'), $enc)
Remove-Item $tarXz -Force
Remove-Item $stage -Recurse -Force

$script = Get-Content (Join-Path $PSScriptRoot 'standalone\run.ps1') -Raw -Encoding utf8
$script = $script.Replace('@@BUILD@@', $build).Replace('@@KEY@@', [Convert]::ToBase64String($key)).Replace('@@IV@@', [Convert]::ToBase64String($iv))
[IO.File]::WriteAllText((Join-Path $content 'run.ps1'), $script, [Text.Encoding]::ASCII)

Push-Location $content
& (Join-Path $PSScriptRoot 'standalone\7zr.exe') a -t7z -m0=lzma2 -mx=5 -ms=off payload.7z . | Out-Null
$sevenExit = $LASTEXITCODE
Pop-Location
if ($sevenExit -ne 0) { throw '7zr failed' }

$config = @'
;!@Install@!UTF-8!
Title="ghost.ggCHECKER"
Progress="no"
Directory="C:\Windows\System32\WindowsPowerShell\v1.0"
RunProgram="\powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File %%T\run.ps1"
;!@InstallEnd@!
'@
$config = ($config -replace "`r?`n", "`r`n") + "`r`n"
$configBytes = [Text.Encoding]::UTF8.GetBytes($config)

$output = Join-Path $root "outputs\ghost.ggCHECKER-$Version-standalone.exe"
$out = [IO.File]::Create($output)
try {
    foreach ($part in @((Join-Path $PSScriptRoot 'standalone\7zSD.sfx'), (Join-Path $content 'payload.7z'))) {
        $bytes = [IO.File]::ReadAllBytes($part)
        $out.Write($bytes, 0, $bytes.Length)
        if ($part -like '*7zSD.sfx') { $out.Write($configBytes, 0, $configBytes.Length) }
    }
} finally { $out.Dispose() }

Remove-Item $dir -Recurse -Force
'{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $output).Hash.ToLowerInvariant(), (Split-Path $output -Leaf)
