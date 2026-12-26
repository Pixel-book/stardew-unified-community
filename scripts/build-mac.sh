#!/bin/bash
# Build on the target Mac. No license files, SMAPI assemblies, game content or saves are collected.
set -euo pipefail
cd "$(dirname "$0")/.."
arch="$(uname -m)"
case "$arch" in
  arm64) runtime=arm64 ;;
  x86_64) runtime=x64 ;;
  *) echo 'Unsupported CPU' >&2; exit 2 ;;
esac
if [[ -n "${RUNNER_ARCH:-}" ]]; then
    [[ "$RUNNER_ARCH:$arch" == ARM64:arm64 || "$RUNNER_ARCH:$arch" == X64:x86_64 ]] || exit 3
fi
mode="$1"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
app="$work/Stardew Unified.app"
bin="$app/Contents/MacOS"
res="$app/Contents/Resources"
mkdir -p "$res" "$bin" artifacts
if [[ "$mode" = "--bridge" ]]; then
    bridge="$2"
elif [[ "$mode" = "--game" ]]; then
    dotnet build src/Unified.LaunchBridge -c Release "-p:GamePath=$2"
    bridge=src/Unified.LaunchBridge/bin/Release/net6.0
elif [[ "$mode" != "--check" ]]; then
    echo 'Use --game <Mac game directory> or --check' >&2; exit 2
fi
if [[ -n "${bridge:-}" ]]; then
    mkdir -p "$res/Bridge/Unified.LaunchBridge"
    for name in Unified.LaunchBridge.dll manifest.json;do
        test -f "$bridge/$name" && test ! -L "$bridge/$name"
        cp "$bridge/$name" "$res/Bridge/Unified.LaunchBridge/"
    done
    cmp "$res/Bridge/Unified.LaunchBridge/manifest.json" src/Unified.LaunchBridge/manifest.json
fi
dotnet publish src/Unified.Desktop -c Release -p:Desktop=Mac -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false --self-contained true -r "osx-$runtime" -o "$bin"
xcrun clang -fobjc-arc -fblocks -arch "$arch" -mmacosx-version-min=12.0 -dynamiclib -O2 \
    -install_name @rpath/libUnifiedView.dylib -framework Cocoa -framework WebKit -framework UniformTypeIdentifiers \
    src/Unified.Desktop/Mac/Orchard.m -o "$bin/libUnifiedView.dylib"
test -s "$bin/libUnifiedView.dylib"
# In .NET single-file builds CoreCLR may be part of the apphost itself.
for file in "$bin/StardewUnified" "$bin"/*.dylib; do
    xcrun lipo "$file" -verify_arch "$arch"
done
cp src/Unified.Desktop/Mac/Info.plist "$app/Contents/Info.plist"
cp LICENSE THIRD_PARTY.md "$res/"
python3 - "$runtime" "$res" <<'PY'
import json,sys,shutil
from pathlib import Path
data=json.loads(Path("src/Unified.Desktop/obj/project.assets.json").read_text())
pkg="microsoft.netcore.app.runtime.osx-"+sys.argv[1]
version=next(p["version"] for p in data["project"]["frameworks"]["net8.0"]["downloadDependencies"] if p["name"].lower()==pkg).strip("[]").split(",")[0]
package={"path":pkg+"/"+version}
for leaf in ("LICENSE.TXT","THIRD-PARTY-NOTICES.TXT"):
    source=next(Path(folder)/package["path"]/leaf for folder in data["packageFolders"] if (Path(folder)/package["path"]/leaf).is_file())
    shutil.copyfile(source,Path(sys.argv[2])/("Runtime-"+leaf))
PY
cp src/Unified.Launcher.Shared/vendor/*.LICENSE.txt "$res/"
python3 scripts/app_icon.py "$work/orchard.iconset"
iconutil -c icns "$work/orchard.iconset" -o "$res/orchard.icns"
plutil -lint "$app/Contents/Info.plist"
if [[ -f "$bin/createdump" ]]; then codesign -s - -f --timestamp=none "$bin/createdump"; fi
for file in "$bin"/*.dylib; do codesign -s - -f --timestamp=none "$file"; done
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --deep --verbose "$app"
"$bin/StardewUnified" --check-ui
if [[ "$mode" != "--check" ]]; then
    version=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$app/Contents/Info.plist")
    dest="$PWD/artifacts/StardewUnified-$version-macos-$runtime.zip"
    test ! -e "$dest"
    ditto -c -k --keepParent --norsrc --noextattr "$app" "$dest"
    ditto -xk "$dest" "$work/unzip"
    codesign --verify --strict --deep "$work/unzip/Stardew Unified.app"
    shasum -a 256 "$dest"
fi
