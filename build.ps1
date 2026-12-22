# Windows PowerShell 5.1 / .NET Framework 4.5+ (no package restore).
param([switch]$Test, [switch]$Package, [switch]$Full)
if ($Full) { $Package = $true }
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found: $csc" }
$fx = Split-Path $csc
$out = Join-Path $root 'build\mb_LumeLyrics.dll'
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
$srcs = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Data.dll', 'System.IO.Compression.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xml.dll') |
    ForEach-Object { '/r:' + (Join-Path $fx $_) }
& $csc /nologo /codepage:65001 /target:library /platform:x86 /optimize+ ('/out:' + $out) $refs $srcs
if ($LASTEXITCODE -ne 0) { throw "build failed: csc exit $LASTEXITCODE" }
Write-Host ("built " + $out)
$plain = @('01-deepseek.lumeskin','02-kimi.lumeskin')
$photos = @('08-mygo-ave-mujica','HD-03-sansai','HD-04-sea','HD-05-phantom','Mygo_AveMujica') | ForEach-Object { $_ + '.lumeskin' }
$skinFiles = $plain + $photos
$skins = Join-Path $root 'LumeLyrics\Skins'
$skinOut = Join-Path $root 'build\LumeLyrics\Skins'
New-Item -ItemType Directory -Force -Path $skinOut | Out-Null
foreach ($name in $skinFiles) {
    $file = Join-Path $skins $name
    if (Test-Path -LiteralPath $file -PathType Leaf) { Copy-Item -LiteralPath $file -Destination $skinOut -Force }
    elseif ($Full -or ($Package -and $plain -contains $name)) { throw "Missing distribution skin: $name" }
}
if ($Test -or $Package) {
    $exe = Join-Path $root 'build\LumeTests.exe'
    $tests = Get-ChildItem (Join-Path $root 'tests\*.cs') | ForEach-Object { $_.FullName }
    & $csc /nologo /codepage:65001 /target:exe /platform:x86 /optimize+ ('/out:' + $exe) $refs $srcs $tests
    if ($LASTEXITCODE -ne 0) { throw "test build failed: csc exit $LASTEXITCODE" }
    Push-Location $root
    try {
        & $exe
        if ($LASTEXITCODE -ne 0) { throw "tests failed: exit $LASTEXITCODE" }
    } finally { Pop-Location }
}
if ($Package) {
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($out).ProductVersion
    if ($version -ne '1.3.6') { throw "unexpected version: $version" }
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    foreach ($name in $plain) {
        $check = [IO.Compression.ZipFile]::OpenRead((Join-Path $skins $name))
        try {
            if ($check.Entries.Count -ne 1 -or $check.Entries[0].FullName -ne 'skin.ini') { throw "Not a plain skin: $name" }
        } finally { $check.Dispose() }
    }
}
# Only the named files may be distributed. Never scan a user's MusicBee folder.
function New-LumePackage([string]$suffix, [string[]]$included) {
    $zip = Join-Path $dist ("LumeLyrics-v" + $version + $suffix + '.zip')
    $tempZip = Join-Path $root ('build\' + [guid]::NewGuid().ToString('N') + '.zip')
    $archive = [IO.Compression.ZipFile]::Open($tempZip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in @($out,(Join-Path $root 'README.md'),(Join-Path $root 'LICENSE'),(Join-Path $root 'CHANGELOG.md'))) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file,[IO.Path]::GetFileName($file))
        }
        foreach ($name in $included) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $skins $name),('LumeLyrics/Skins/' + $name))
        }
    } finally { $archive.Dispose() }
    Move-Item -LiteralPath $tempZip -Destination $zip -Force
    Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List Hash,Path
}
if ($Package) { New-LumePackage '-basic' $plain }
if ($Full) { New-LumePackage '' $skinFiles }
