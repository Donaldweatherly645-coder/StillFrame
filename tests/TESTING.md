# StillFrame 1.2.0 — source sharing verification

## Verified

The source preparation was based on the saved 1.2.0 source and the previous
portable test builds, retained unchanged. The project restored locked NuGet
dependencies from the existing local cache using .NET SDK 10.0.405 on Linux.
Release build succeeded with zero warnings or errors. A fresh-source build
was also checked. No new features were added.

15 automated checks passed against the actual Avalonia desktop window on
the Linux headless platform and local FFmpeg 7.1.6:

- No-argument startup, five-digit intervals, 11-second 60fps MKV probing.
- Default JPG export, completion folder callback and latest-image preview.
- Repeated exports create separate folders; 24-frame intervals create
  28 consecutive PNGs; original source hash unchanged.
- Settings persistence; every-frame warning; live preview and progress;
  export settings locked during extraction.
- Stop retains completed images only; damaged input recovery; preferences
  restored in a new window.
- Regression: a timestamp gap previously yielded five stills for two
  occupied time intervals. Corrected to two, with no catch-up burst.

647 actual output images were decoded and checked for sequential naming and
expected dimensions (320×180 or 1280×720). The startup screenshot is a real
render from the current test window, visually inspected. No gameplay or
private files are included.

The previous 1.2.0 report also verified Studio folder import using 3 JPGs and
28 PNGs. That separate Studio test was not repeated in this source-only pass.

## Limitations

Native Windows 11 and macOS startup, OS dialogs, drag-and-drop, display
scaling, Explorer/Finder integration, long OBS recordings, unusual codecs,
permission failures, real low-disk-space behavior and ETA accuracy remain
unverified for this source preparation. Results are not a native OS guarantee.
The test uses synthetic media and a locally installed FFmpeg; specific
third-party FFmpeg builds may support different codecs.

The original portable test archives are not part of this repository and
must not be used as public releases. The previous Apple Silicon binaries
reported a nonfree configuration, and complete corresponding source for
previous GPL tool builds was not established. Use an independently obtained
FFmpeg and FFprobe. Details in [build instructions](../docs/BUILD.md).

## Reproduce

With .NET 10 SDK and FFmpeg/FFprobe on PATH (including libx264 for generating
test recordings):

```sh
dotnet restore tests/Checks.csproj --locked-mode
dotnet run --project tests -c Release --no-restore
```

Temporary files are saved under the printed test directory. When finished
reviewing results, remove that directory. Native smoke test: open the program,
drop in a trusted local recording, export JPG and PNG, repeat an export and
stop a longer one. Confirm original and existing exports remain intact.
