param(
    [string]$Configuration = 'Release',
    [string]$Version = '1.0.0',
    [string]$Dotnet = 'dotnet',
    [switch]$OneFile
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\ghost.ggCHECKER.csproj'
$outputs = Join-Path $root 'outputs'
$base = "ghost.ggCHECKER-$Version-win-x64"
$portable = Join-Path $outputs "$base-portable"
$selfcontained = Join-Path $outputs "$base-selfcontained"

if (Test-Path $outputs) { Remove-Item $outputs -Recurse -Force }
New-Item -ItemType Directory -Path $outputs | Out-Null

# Portable build: framework-dependent, requires .NET 8 Desktop Runtime x64.
& $Dotnet publish $project -c $Configuration -r win-x64 --self-contained false -p:DebugType=none -o $portable --nologo
if ($LASTEXITCODE -ne 0) { throw 'Portable publish failed.' }

# Self-contained build: one EXE with the .NET runtime, no installed runtime required.
& $Dotnet publish $project -c $Configuration -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none -p:SatelliteResourceLanguages=en -o $selfcontained --nologo
if ($LASTEXITCODE -ne 0) { throw 'Self-contained publish failed.' }

$zips = @()
foreach ($dir in @($portable, $selfcontained)) {
    $zip = $dir + '.zip'
    Compress-Archive -Path (Join-Path $dir '*') -DestinationPath $zip -CompressionLevel Optimal
    $zips += $zip
}

if ($OneFile) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'tools\build-onefile.ps1') -Version $Version | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'One-file build failed.' }
}

$sums = Join-Path $outputs 'SHA256SUMS.txt'
$releaseFiles = @(
    @{ Path = (Join-Path $portable 'ghost.ggCHECKER.exe'); Name = 'portable/ghost.ggCHECKER.exe' }
    @{ Path = (Join-Path $selfcontained 'ghost.ggCHECKER.exe'); Name = 'selfcontained/ghost.ggCHECKER.exe' }
    @{ Path = ($portable + '.zip'); Name = (Split-Path ($portable + '.zip') -Leaf) }
    @{ Path = ($selfcontained + '.zip'); Name = (Split-Path ($selfcontained + '.zip') -Leaf) }
)
$onefilePath = Join-Path $outputs "ghost.ggCHECKER-$Version-onefile.exe"
if (Test-Path $onefilePath) { $releaseFiles += @{ Path = $onefilePath; Name = (Split-Path $onefilePath -Leaf) } }
$lines = foreach ($entry in $releaseFiles) {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $entry.Path).Hash.ToLowerInvariant(), $entry.Name
}
$lines | Set-Content -LiteralPath $sums -Encoding ascii

Write-Host 'Release artifacts:'
Get-ChildItem $outputs | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 2) } } | Format-Table -AutoSize
