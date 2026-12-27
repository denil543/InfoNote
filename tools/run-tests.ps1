# Runs unit tests for the core logic (InfoNote.Core).
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& dotnet test (Join-Path $root 'tests\InfoNote.Tests\InfoNote.Tests.csproj') -v minimal -nologo
if ($LASTEXITCODE -ne 0) { throw "Tests failed ($LASTEXITCODE)" }
