# Building StillFrame

Install the .NET 10 SDK and local FFmpeg/FFprobe (see README).
From the repository root:

```sh
dotnet restore src/StillFrame.csproj --locked-mode
dotnet build src/StillFrame.csproj -c Release --no-restore
dotnet run --project src -c Release --no-restore
dotnet restore tests/Checks.csproj --locked-mode
dotnet run --project tests -c Release --no-restore
```

Tests use local FFmpeg with the lavfi testsrc2 source and the libx264 encoder to
generate temporary recordings. These are developer-test requirements, not
extra StillFrame runtime dependencies. Temporary output location is printed
when the test starts.

## Optional local app packaging

The scripts produce self-contained .NET applications (keep the entire output folder) but deliberately do not
fetch or include FFmpeg and FFprobe. Run with the appropriate SDK and OS:

- Windows x64: `powershell -File scripts/build-windows.ps1`
- Apple Silicon: `sh scripts/build-macos.sh osx-arm64`
- Intel Mac: `sh scripts/build-macos.sh osx-x64`

The app-only products go in ignored `dist/`. Obtain matching tools yourself.
At runtime, StillFrame searches for both executables in `tools/` beside the
program, the program directory, then absolute PATH entries. For a Mac app
bundle, use `StillFrame.app/Contents/MacOS/tools/` if the Finder's PATH cannot
find the separately installed tools. On Windows use `tools/ffmpeg.exe` and
`tools/ffprobe.exe` next to StillFrame.exe.

These are developer convenience scripts; platform-specific launch and packaging
of this source preparation have not been tested natively. Windows/macOS
builds are not signed or notarized. Check [Releases](https://github.com/Donaldweatherly645-coder/StillFrame/releases) for the Windows preview and [Windows setup instructions](WINDOWS.txt). The Windows x64 folder publish command has been verified on Linux. The GitHub Actions workflow prepares draft previews only.
Only use trusted local recordings/tools.

## Redistribution

The previous test packages are not cleared for public redistribution.
In particular, the old Apple Silicon FFmpeg/FFprobe binaries identify
themselves as nonfree/unredistributable, and corresponding source for the
previous GPL builds has not been verified. Do not upload those bundles.
If a future release includes third-party binaries, review the actual
builds, applicable licenses, source requirements and notices first.
