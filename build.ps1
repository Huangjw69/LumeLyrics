# Lume Lyrics build script.
# Uses the C# compiler that ships with .NET Framework 4 (no Visual Studio, no Roslyn needed).
# ASCII only on purpose: Windows PowerShell 5.1 reads BOM-less .ps1 as ANSI.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }
$fx = Split-Path $csc

$out = Join-Path $root 'build\mb_LumeLyrics.dll'
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null

$srcs = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Data.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xml.dll') |
    ForEach-Object { '/r:' + (Join-Path $fx $_) }
$res = @(
    ('/resource:' + (Join-Path $root 'assets\bg_sansai.jpg') + ',bg_sansai.jpg'),
    ('/resource:' + (Join-Path $root 'assets\bg_mygo_mujica.jpg') + ',bg_mygo_mujica.jpg'),
    ('/resource:' + (Join-Path $root 'assets\bg_pbz.jpg') + ',bg_pbz.jpg'),
    ('/resource:' + (Join-Path $root 'assets\bg_silksong.jpg') + ',bg_silksong.jpg'),
    ('/resource:' + (Join-Path $root 'assets\bg_seaofsorrow.jpg') + ',bg_seaofsorrow.jpg')
)

& $csc /nologo /target:library /platform:x86 /optimize+ ('/out:' + $out) $refs $res $srcs
if ($LASTEXITCODE -ne 0) { throw "build failed: csc exit $LASTEXITCODE" }
Write-Host ("built " + $out)
