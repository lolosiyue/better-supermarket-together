# Run in PowerShell 7. This is the complete release allowlist, even for a populated developer checkout.
param(
    [string]$GameDir = $env:SUPERMARKET_TOGETHER_DIR,
    [switch]$WithSeparateBridge,
    [switch]$WithTideStar
)
$ErrorActionPreference = 'Stop'
$env:NuGetAudit='false'
& (Join-Path $PSScriptRoot 'build.ps1') -GameDir $GameDir
$version = ([xml](Get-Content (Join-Path $PSScriptRoot 'BetterSupermarketTogether.csproj') -Raw)).Project.PropertyGroup.Version
if ($WithTideStar) {
    $vrm = Join-Path $PSScriptRoot 'assets/companion/DeepSeek-chan.vrm'
    if (!(Test-Path -LiteralPath $vrm -PathType Leaf) -or
        (Get-FileHash -LiteralPath $vrm).Hash -ne '3706e15dd21d4ddb0f2f226675741466421f2e896d5c9f83443df4030fc5dc35') {
        throw "Expected the Tide Star model compatible with mod $version. Run ./download-model.ps1 to obtain the matching model."
    }
}
$artifactDir = Join-Path $PSScriptRoot 'artifacts'
[void][IO.Directory]::CreateDirectory($artifactDir)
function Write-BstArchive([string]$name, [System.Collections.IDictionary]$files) {
    $zip = Join-Path $artifactDir "$name.zip"
    $tmp = "$zip.$([guid]::NewGuid().ToString('N')).partial"
    try {
        $out = [IO.Compression.ZipFile]::Open($tmp, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($entry in $files.GetEnumerator()) {
                $from = Join-Path $PSScriptRoot $entry.Value
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($out,$from,$entry.Key,[IO.Compression.CompressionLevel]::Optimal)
            }
        } finally { $out.Dispose() }
        $read = [IO.Compression.ZipFile]::OpenRead($tmp)
        try {
            if ($read.Entries.Count -ne $files.Count) {throw 'Unexpected file count'}
            foreach($item in $read.Entries) {
                if (!$files.Contains($item.FullName) -or $item.Length -le 0) {throw "Unexpected entry $item"}
                $stream = $item.Open()
                try { $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
                finally { $stream.Dispose() }
                $expected = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $files[$item.FullName])).Hash
                if ($actual -ne $expected) {throw "Archive mismatch $item"}
            }
        } finally { $read.Dispose() }
        [IO.File]::Move($tmp,$zip,$true)
        $hash=(Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()
        "$hash  $name.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
        Write-Output "$name.zip  $hash"
    } finally { if (Test-Path -LiteralPath $tmp) {Remove-Item -LiteralPath $tmp} }
}
$dll='bin/Release/BetterSupermarketTogether.dll'
if ([Reflection.AssemblyName]::GetAssemblyName((Join-Path $PSScriptRoot $dll)).Version.ToString() -ne "$version.0"){throw 'Version mismatch'}
$image = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot $dll))
foreach ($encoding in [Text.Encoding]::ASCII, [Text.Encoding]::Unicode) {
    if ($encoding.GetString($image) -match '(?i)[a-z]:[\\/](?:Users[\\/]|[^\x00]{1,256}\.pdb)') {throw 'Release DLL contains an absolute user or debug path'}
}
$prefix='BepInEx/plugins/BetterSupermarketTogether'
$main=[ordered]@{
    "$prefix/BetterSupermarketTogether.dll" = $dll
    "$prefix/BetterSupermarketTogether_i18n_zhTW.tsv" = 'assets/BetterSupermarketTogether_i18n_zhTW.tsv'
    "$prefix/LICENSE.txt" = 'LICENSE'
    'INSTALL.en.md' = 'docs/INSTALL.en.md'
    'INSTALL.zh-TW.md' = 'docs/INSTALL.zh-TW.md'
}
Write-BstArchive "BetterSupermarketTogether-$version-Mod-Only" $main
if ($WithTideStar) {
    $model=[ordered]@{}
    foreach ($file in 'DeepSeek-chan.vrm','LICENSE','NOTICE.txt','README.en.md') {
        $model["$prefix/Companion/$file"]="assets/companion/$file"
    }
    Write-BstArchive "Tide-Star-$version" $model
    # Build from the two allowlists, without nested archives or a second loose VRM.
    Write-BstArchive "BetterSupermarketTogether-$version-Nexus-With-Tide-Star" ($main + $model)
}
if ($WithSeparateBridge) {
    $pkg=Get-Content (Join-Path $PSScriptRoot 'harness-bridge/package.json') -Raw | ConvertFrom-Json
    if ($pkg.name -ne 'dsh-supermarket-bridge' -or $pkg.version -notmatch '^\d+\.\d+\.\d+$'){throw 'Unexpected bridge metadata'}
    $bridge=[ordered]@{}
    foreach($item in @('package.json','README.md','LICENSE','LICENSE-OpenCC.txt','src/index.js','src/bridge-core.js',
        'src/initiative.js','src/traditional.js','src/handbook.js','src/market-guide.js','src/shop-memory.js',
        'src/migrate-shop.js','test/bridge.test.mjs','test/e2e-server.mjs','test/initiative.test.mjs','test/memory.test.mjs')){
        $bridge["dsh-supermarket-bridge/$item"]="harness-bridge/$item"
    }
    Write-BstArchive "dsh-supermarket-bridge-$($pkg.version)" $bridge
}
