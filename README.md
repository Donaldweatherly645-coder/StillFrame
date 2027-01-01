# StillFrame

A small, free desktop utility that extracts full-resolution
JPG or PNG stills from local videos. No accounts, cloud processing or video
editing. Designed for an offline workflow.

![StillFrame window](docs/screenshots/startup.png)

## Use

Check [GitHub Releases](https://github.com/Donaldweatherly645-coder/StillFrame/releases)
for the Windows x64 preview and its testing status. The Windows preview includes
.NET 10 but requires separately obtained FFmpeg and FFprobe. Extract the
complete ZIP, follow the [Windows instructions](docs/WINDOWS.txt) and open
StillFrame.exe. Native Windows 11 desktop testing is pending.

To build and run from source:

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Obtain FFmpeg and FFprobe for your operating system from the
   [official FFmpeg download page](https://ffmpeg.org/download.html).
   Put both matching executables on PATH; confirm `ffmpeg -version` and
   `ffprobe -version` work in a terminal.
3. Download or clone this repository. Open a terminal inside the project folder:
   ```sh
   dotnet restore src/StillFrame.csproj --locked-mode
   dotnet run --project src --no-restore
   ```
4. Drop one local video into StillFrame, choose an interval and image format,
   and click **Export stills**.

The default is a high-quality JPG from the beginning and every five seconds.
Use **Frames** for exact frame spacing or PNG for lossless encoding. Seconds
mode skips empty time intervals in recordings with timestamp gaps.
Every-frame exports can use significant storage.

For Gameplay.mkv, the default output folder is `Gameplay - Stills 5s JPG`
and the first image is `Still-00000000.jpg`. Repeated exports create separate
numbered folders. **Stop** keeps completed stills. Open the result in StillFrame
Studio or any image editor. Original recordings are opened for reading only.

## Developers

.NET 10, C#, Avalonia UI, FFmpeg and FFprobe. Build requires .NET dependencies
and may require internet access; normal extraction is offline. For optional
app-only desktop packaging, see [build instructions](docs/BUILD.md).
See [testing and limitations](tests/TESTING.md) before claiming platform support.

## About

StillFrame 1.2.0 was created by AnimalsOnceWeWere. Native Windows 11 and macOS
desktop verification remains pending; Linux automated desktop and extraction tests pass.

## License

[MIT](LICENSE) for StillFrame's own source code. See
[third-party notices](THIRD-PARTY-NOTICES.md) for dependencies.
FFmpeg is obtained separately under its own terms.
