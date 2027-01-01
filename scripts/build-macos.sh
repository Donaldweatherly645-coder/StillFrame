#!/bin/sh
set -eu
root=$(CDPATH='' cd "$(dirname "$0")/.." && pwd)
case "${1:-$(uname -m)}" in
  arm64|osx-arm64) rid=osx-arm64 ;;
  x86_64|osx-x64) rid=osx-x64 ;;
  *) echo 'Unsupported architecture' >&2; exit 1 ;;
esac
out="$root/dist/$rid"
if [ -e "$out" ]; then echo "Output exists; move it away before publishing: $out" >&2; exit 1; fi
contents="$out/StillFrame.app/Contents"
bin="$contents/MacOS"
mkdir -p "$bin" "$contents/Resources"
dotnet publish "$root/src/StillFrame.csproj" -c Release -r "$rid" --self-contained true -p:RestoreLockedMode=true -o "$bin"
cp "$root/assets/Info.plist" "$contents/"
cp "$root/assets/StillFrame.icns" "$contents/Resources/"
chmod 755 "$bin/StillFrame" "$bin/"*.dylib
cp "$root/README.md" "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$root/tests/TESTING.md" "$out/"
echo "App only. Obtain FFmpeg and FFprobe separately."
