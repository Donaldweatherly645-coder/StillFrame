$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'dist/win-x64'
if (Test-Path -LiteralPath $out) { throw "Output exists. Move it away before publishing: $out" }
dotnet publish (Join-Path $root 'src/StillFrame.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:RestoreLockedMode=true -o $out
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
foreach ($name in 'README.md','LICENSE','THIRD-PARTY-NOTICES.md','tests/TESTING.md') {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $out
}
Copy-Item (Join-Path $root 'docs/WINDOWS.txt') (Join-Path $out 'START-HERE.txt')
# Preserve redistribution notices from the actual runtime and native NuGet packages.
$assets = Get-Content (Join-Path $root 'src/obj/project.assets.json') -Raw | ConvertFrom-Json
$roots = @($assets.packageFolders.PSObject.Properties.Name)
# SDK-installed host packs may not be restored into the NuGet cache.
$dotnetRoot = Split-Path -Parent (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
$packRoots = @($dotnetRoot, $env:DOTNET_ROOT) | Where-Object { $_ } | Select-Object -Unique | ForEach-Object { Join-Path $_ 'packs' }
$roots += @($packRoots)
$dependencies = Get-Content (Join-Path $out 'StillFrame.deps.json') -Raw | ConvertFrom-Json
$runtime = Get-Content (Join-Path $out 'StillFrame.runtimeconfig.json') -Raw | ConvertFrom-Json
$version = ($runtime.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' }).version
$packages = @("microsoft.netcore.app.runtime.win-x64/$version", "microsoft.netcore.app.host.win-x64/$version")
$packages += @($dependencies.libraries.PSObject.Properties.Name | Where-Object { $_ -match '^(Avalonia.Angle.Windows.Natives|SkiaSharp|HarfBuzzSharp)(/|\.)' })
foreach ($package in $packages) {
    $relative = $package.ToLowerInvariant()
    $packageDir = $roots | ForEach-Object { Join-Path $_ $relative } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    $pattern = '^(LICENSE|THIRD[-_. ]?PARTY[-_. ]?NOTICES)(\.(TXT|MD))?$'
    $notices = @()
    if ($packageDir) {
        $notices = @(Get-ChildItem -LiteralPath $packageDir -File | Where-Object { $_.Name -match $pattern })
    }
    $temp = $null
    try {
        # The Windows SDK host pack can omit the original package's notice files.
        # Recover them from the matching, official NuGet package, never a different version.
        if (-not $notices) {
            $id, $v = $relative.Split('/')
            $temp = Join-Path ([IO.Path]::GetTempPath()) ('StillFrame-notices-' + [Guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Path $temp | Out-Null
            $archive = Join-Path $temp 'package.zip'
            Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/$id/$v/$id.$v.nupkg" -OutFile $archive
            Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $temp 'package')
            $notices = @(Get-ChildItem -LiteralPath (Join-Path $temp 'package') -File | Where-Object { $_.Name -match $pattern })
        }
        if (-not $notices) { throw "Missing package notices: $package" }
        $noticeDir = Join-Path $out ('licenses/' + $relative.Replace('/', '-'))
        New-Item -ItemType Directory -Path $noticeDir -Force | Out-Null
        $notices | Copy-Item -Destination $noticeDir
    } finally {
        if ($temp -and (Test-Path -LiteralPath $temp)) { Remove-Item -LiteralPath $temp -Recurse -Force }
    }
}
New-Item -ItemType Directory -Path (Join-Path $out 'tools') -Force | Out-Null
Set-Content (Join-Path $out 'tools/PUT-FFMPEG-AND-FFPROBE-HERE.txt') 'Obtain matching FFmpeg and FFprobe for Windows x64 from https://ffmpeg.org/download.html. Copy ffmpeg.exe and ffprobe.exe here. See START-HERE.txt.'
Write-Host "App only. Obtain FFmpeg and FFprobe separately. Keep all files together."
