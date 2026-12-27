param([switch]$Debug)
# Builds InfoNote for Windows. Release output: dist\InfoNote-win-x64\InfoNote.exe (self-contained).
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$proj = Join-Path $root 'src\InfoNote\InfoNote.csproj'
$dist = Join-Path $root 'dist'

if ($Debug) {
    & dotnet build $proj -f net11.0-windows10.0.19041.0 -c Debug -v minimal -nologo
} else {
    $out = Join-Path $dist 'InfoNote-win-x64'
    & dotnet publish $proj -f net11.0-windows10.0.19041.0 -c Release -p:SelfContained=true -p:WindowsPackageType=None -o $out -v minimal -nologo
    if ($LASTEXITCODE -eq 0) { "Windows build: $(Join-Path $out 'InfoNote.exe')" }
}
if ($LASTEXITCODE -ne 0) { throw "Windows build failed ($LASTEXITCODE)" }
