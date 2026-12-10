#!/usr/bin/env bash
set -euo pipefail

src="$(cd -- "$(dirname -- "$0")" && pwd)"
root="$(cd -- "$src/../.." && pwd)"
case "${1:-$(uname -m)}" in
    arm64|osx-arm64) rid=osx-arm64 ;;
    x86_64|x64|osx-x64) rid=osx-x64 ;;
    *) echo 'Usage: bash src/Mac/build.sh [osx-arm64|osx-x64] [output directory]' >&2; exit 2 ;;
esac
if [[ "$(uname -s)" != Darwin ]]; then
    echo 'Run this script on macOS to package the .app.' >&2
    exit 2
fi

mkdir -p "${2:-$root/artifacts}"
output="$(cd -- "${2:-$root/artifacts}" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT
app="$work/ITS-STM32.app"
contents="$app/Contents"
mkdir -p "$contents/MacOS" "$contents/Resources" "$work/ITS-STM32.iconset"

dotnet publish "$src/ItsStm32.Mac.csproj" -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:DebugType=None -o "$contents/MacOS"
chmod +x "$contents/MacOS/ITS-STM32"
cp "$src/Info.plist" "$contents/Info.plist"
version="$(sed -nE 's/.*AssemblyFileVersion\("([0-9]+\.[0-9]+\.[0-9]+)\.0"\).*/\1/p' "$src/../AssemblyInfo.cs")"
[[ -n "$version" ]]
/usr/libexec/PlistBuddy -c "Add :CFBundleShortVersionString string $version" "$contents/Info.plist"
/usr/libexec/PlistBuddy -c "Add :CFBundleVersion string $version" "$contents/Info.plist"
plutil -lint "$contents/Info.plist"

for size in 16 32 128 256 512; do
    sips -z "$size" "$size" "$src/../assets/its-stm32.png" \
        --out "$work/ITS-STM32.iconset/icon_${size}x${size}.png" >/dev/null
    double=$((size * 2))
    sips -z "$double" "$double" "$src/../assets/its-stm32.png" \
        --out "$work/ITS-STM32.iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$work/ITS-STM32.iconset" -o "$contents/Resources/ITS-STM32.icns"

notices="$contents/Resources/Licenses"
mkdir -p "$notices"
cp "$src/THIRD-PARTY-LICENSES.txt" "$notices/"
packages="$(dotnet nuget locals global-packages --list --force-english-output | sed 's/^global-packages: //')"
packages="${packages%/}"
for package in "microsoft.netcore.app.runtime.$rid" skiasharp.nativeassets.macos harfbuzzsharp.nativeassets.macos; do
    while IFS= read -r -d '' notice; do
        relative="${notice#"$packages"/}"
        mkdir -p "$notices/$(dirname "$relative")"
        cp "$notice" "$notices/$relative"
    done < <(find "$packages/$package" -type f \( -iname 'license.txt' -o -iname 'third-party-notices.txt' \) -print0)
    test -d "$notices/$package"
done

while IFS= read -r -d '' library; do
    codesign --force --sign - "$library"
done < <(find "$contents/MacOS" -type f -name '*.dylib' -print0)
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"

ditto -c -k --sequesterRsrc --keepParent "$app" "$work/ITS-STM32-$rid.zip"
mv -f "$work/ITS-STM32-$rid.zip" "$output/ITS-STM32-$rid.zip"
echo "$output/ITS-STM32-$rid.zip"
