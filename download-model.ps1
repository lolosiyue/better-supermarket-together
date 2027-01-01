# PowerShell 7. Download only the pinned Tide Star release into the source checkout.
param([string]$ArchivePath)
$ErrorActionPreference = 'Stop'
$assetDir = Join-Path $PSScriptRoot 'assets\companion'
$target = Join-Path $assetDir 'DeepSeek-chan.vrm'
$tmp = "$target.$([guid]::NewGuid().ToString('N'))"
$expected = '3706e15dd21d4ddb0f2f226675741466421f2e896d5c9f83443df4030fc5dc35'
$uri = 'https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.4/Tide-Star-1.23.4.zip'
try {
    if (!$ArchivePath -and (Test-Path -LiteralPath $target -PathType Leaf) -and
        (Get-FileHash -LiteralPath $target).Hash -eq $expected) {
        Write-Output 'Verified local Tide Star (same VRM for mod 1.23.3 and 1.23.4).'
        return
    }
    if ($ArchivePath) {
        $zipPath = (Resolve-Path -LiteralPath $ArchivePath -ErrorAction Stop).Path
    } else {
        $zipPath = "$tmp.zip"
        Invoke-WebRequest -Uri $uri -OutFile $zipPath
    }
    $archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entry = $archive.GetEntry('BepInEx/plugins/BetterSupermarketTogether/Companion/DeepSeek-chan.vrm')
        if (!$entry -or $entry.Length -ne 38503676) { throw 'Missing or invalid Tide Star model.' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$tmp)
    } finally { $archive.Dispose() }
    if ((Get-FileHash -LiteralPath $tmp).Hash -ne $expected) { throw 'Model checksum mismatch.' }
    [IO.File]::Move($tmp,$target,$true)
    Write-Output 'Tide Star verified. See assets/companion/NOTICE.txt and LICENSE for credits and terms.'
} finally {
    foreach ($path in $tmp,"$tmp.zip") {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
}
