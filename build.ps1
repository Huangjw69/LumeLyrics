# Windows PowerShell 5.1 / .NET Framework 4.x (no package restore).
param([switch]$Test, [switch]$Package)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found: $csc" }
$fx = Split-Path $csc
$out = Join-Path $root 'build\mb_LumeLyrics.dll'
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
$srcs = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Data.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xml.dll') |
    ForEach-Object { '/r:' + (Join-Path $fx $_) }
& $csc /nologo /codepage:65001 /target:library /platform:x86 /optimize+ ('/out:' + $out) $refs $srcs
if ($LASTEXITCODE -ne 0) { throw "build failed: csc exit $LASTEXITCODE" }
Write-Host ("built " + $out)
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
    if ($version -notmatch '^1\.5\.0-beta\.1$') { throw "unexpected version: $version" }
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    $zip = Join-Path $dist ("LumeLyrics-v" + $version + '.zip')
    Compress-Archive -LiteralPath $out,(Join-Path $root 'README.md'),(Join-Path $root 'LICENSE'),(Join-Path $root 'CHANGELOG.md') -DestinationPath $zip -Force
    Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List Hash,Path
}
