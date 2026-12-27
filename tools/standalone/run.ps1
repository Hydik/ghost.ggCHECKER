$ErrorActionPreference = 'Stop'
$Build = '@@BUILD@@'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$parent = Join-Path $env:LOCALAPPDATA 'ghost.ggCHECKER'
$folder = Join-Path $parent $Build

function Complete($d) {
    return (Test-Path (Join-Path $d 'ghost.ggCHECKER.exe')) -and
           (Test-Path (Join-Path $d 'data\database.json')) -and
           (Test-Path (Join-Path $d 'Apps\EasyCheatDetector.exe')) -and
           (Test-Path (Join-Path $d '.ghost-build'))
}

if (-not (Complete $folder)) {
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $staging = Join-Path $parent ($Build + '-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $staging | Out-Null
    try {
        $key = [Convert]::FromBase64String('@@KEY@@')
        $iv = [Convert]::FromBase64String('@@IV@@')
        $aes = [System.Security.Cryptography.Aes]::Create()
        $aes.Mode = [System.Security.Cryptography.CipherMode]::CBC
        $aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7
        $aes.Key = $key
        $aes.IV = $iv
        $encPath = Join-Path $here 'payload.enc'
        $tarPath = Join-Path $staging 'payload.tar.xz'
        $in = [System.IO.File]::OpenRead($encPath)
        $out = [System.IO.File]::Create($tarPath)
        $dec = $aes.CreateDecryptor()
        $cs = New-Object System.Security.Cryptography.CryptoStream($out, $dec, [System.Security.Cryptography.CryptoStreamMode]::Write)
        try { $in.CopyTo($cs); $cs.FlushFinalBlock() } finally { $cs.Dispose(); $out.Dispose(); $in.Dispose(); $aes.Dispose() }

        & (Join-Path $env:SystemRoot 'System32\tar.exe') -xJf $tarPath -C $staging
        if ($LASTEXITCODE -ne 0) { throw 'tar extraction failed' }
        Remove-Item -LiteralPath $tarPath -Force -ErrorAction SilentlyContinue
        Set-Content -LiteralPath (Join-Path $staging '.ghost-build') -Value $Build -Encoding Ascii
        if (-not (Complete $staging)) { throw 'bundle is incomplete' }
        if (Test-Path $folder) { $folder = Join-Path $parent ($Build + '-' + [Guid]::NewGuid().ToString('N')) }
        Move-Item -LiteralPath $staging -Destination $folder
    } catch {
        if (Test-Path $staging) { Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue }
        throw
    }
}

Start-Process -FilePath (Join-Path $folder 'ghost.ggCHECKER.exe') -WorkingDirectory $folder -Verb RunAs
