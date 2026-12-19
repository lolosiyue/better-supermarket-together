param(
    [string]$GameDir = $env:SUPERMARKET_TOGETHER_DIR
)

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') -GameDir $GameDir
[xml]$project = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'BetterSupermarketTogether.csproj')
$version = $project.Project.PropertyGroup.Version
$artifactDir = Join-Path $PSScriptRoot 'artifacts'
# Keep previous staging files out of a new archive, especially when switching checkouts.
$stageDir = Join-Path $artifactDir ("package-" + [Guid]::NewGuid().ToString('N'))
$pluginDir = Join-Path $stageDir 'BepInEx\plugins\BetterSupermarketTogether'
New-Item -ItemType Directory -Path $pluginDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'bin\Release\BetterSupermarketTogether.dll') -Destination $pluginDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'assets\BetterSupermarketTogether_i18n_zhTW.tsv') -Destination $pluginDir
$companionSource = Join-Path $PSScriptRoot 'assets\companion'
if (Test-Path -LiteralPath $companionSource) {
    $model = Join-Path $companionSource 'DeepSeek-chan.vrm'
    if (!(Test-Path -LiteralPath $model)) { throw 'Run ./download-model.ps1 to fetch the licensed companion model before packaging.' }
    if ((Get-FileHash -LiteralPath $model -Algorithm SHA256).Hash.ToLowerInvariant() -ne '9fa455e48ee2271dc7c2b62f2f2edcd47709406ca89067b6f544979589958f42') { throw 'Companion model checksum mismatch.' }
    $companionTarget = Join-Path $pluginDir 'Companion'
    New-Item -ItemType Directory -Path $companionTarget -Force | Out-Null
    foreach ($file in @('DeepSeek-chan.vrm','LICENSE','NOTICE.txt','README.en.md')) {
        Copy-Item -LiteralPath (Join-Path $companionSource $file) -Destination $companionTarget
    }
}
foreach ($name in @('README.md', 'README.en.md', 'CHANGELOG.md', 'LICENSE')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $stageDir
}
$docsDir = Join-Path $stageDir 'docs'
New-Item -ItemType Directory -Path $docsDir -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'docs') -File | Copy-Item -Destination $docsDir
$archivePath = Join-Path $artifactDir "BetterSupermarketTogether-$version.zip"
$archiveItems = @(
    (Join-Path $stageDir 'BepInEx'),
    (Join-Path $stageDir 'README.md'),
    (Join-Path $stageDir 'README.en.md'),
    (Join-Path $stageDir 'CHANGELOG.md'),
    (Join-Path $stageDir 'LICENSE'),
    (Join-Path $stageDir 'docs')
)
$bridgeSource = Join-Path $PSScriptRoot 'harness-bridge'
if (Test-Path -LiteralPath (Join-Path $bridgeSource 'package.json')) {
    $bridgeDir = Join-Path $stageDir 'harness-bridge'
    foreach ($item in @('package.json', 'README.md', 'LICENSE', 'src/index.js', 'src/bridge-core.js',
        'LICENSE-OpenCC.txt', 'src/traditional.js', 'src/handbook.js', 'src/market-guide.js', 'src/shop-memory.js', 'src/migrate-shop.js', 'test/bridge.test.mjs', 'test/memory.test.mjs', 'test/e2e-server.mjs')) {
        $target = Join-Path $bridgeDir $item
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $bridgeSource $item) -Destination $target
    }
    $archiveItems += $bridgeDir
    Write-Output 'Including DeepSeek Harness bridge.'
} else {
    Write-Output 'Packaging standalone MOD. To include the plugin, run git submodule update --init -- harness-bridge.'
}
Compress-Archive -LiteralPath $archiveItems -DestinationPath $archivePath -Force
$staged = (Resolve-Path -LiteralPath $stageDir).Path
if ((Split-Path -Parent $staged) -eq (Resolve-Path -LiteralPath $artifactDir).Path -and
    (Split-Path -Leaf $staged) -match '^package-[a-f0-9]{32}$' -and $staged -eq $stageDir) {
    Remove-Item -LiteralPath $staged -Recurse -Force
}
Write-Output "Package: $archivePath"
