# PowerShell 7. Download only the pinned Tide Star release into the source checkout.
param()
$ErrorActionPreference = 'Stop'
$assetDir = Join-Path $PSScriptRoot 'assets\companion'
$target = Join-Path $assetDir 'DeepSeek-chan.vrm'
$tmp = "$target.$([guid]::NewGuid().ToString('N'))"
$expected = '1ec07b45487a13b0626c807e9b2d49d5ba70685b4985f3a9ef9b04399a512e39'
$uri = 'https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.0/Tide-Star-1.23.0.zip'
try {
    Invoke-WebRequest -Uri $uri -OutFile "$tmp.zip"
    $archive = [IO.Compression.ZipFile]::OpenRead("$tmp.zip")
    try {
        $entry = $archive.GetEntry('BepInEx/plugins/BetterSupermarketTogether/Companion/DeepSeek-chan.vrm')
        if (!$entry -or $entry.Length -ne 40639820) { throw 'Missing or invalid Tide Star model.' }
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
