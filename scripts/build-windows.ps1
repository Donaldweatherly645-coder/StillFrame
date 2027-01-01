$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'dist/win-x64'
if (Test-Path -LiteralPath $out) { throw "Output exists. Move it away before publishing: $out" }
dotnet publish (Join-Path $root 'src/StillFrame.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:RestoreLockedMode=true -o $out
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
foreach ($name in 'README.md','LICENSE','THIRD-PARTY-NOTICES.md','tests/TESTING.md') {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $out
}
Write-Host "App only. Obtain FFmpeg and FFprobe separately."
