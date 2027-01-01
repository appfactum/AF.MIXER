#!/bin/sh
# Baut die Linux-Pakete von AF.MIXER nach artifacts/installer:
#   af-mixer_<Version>_amd64.deb              Debian, Ubuntu, Mint
#   AF.MIXER-<Version>-linux-x64.tar.gz       alle anderen: entpacken, install.sh aufrufen (oder af-mixer/AF.Mixer starten)
# Beide bringen die .NET-Laufzeit mit. Braucht: .NET-SDK 10, dpkg-deb (nur für das .deb).
set -e
root=$(cd "$(dirname "$0")/../.." && pwd)
here="$root/installer/linux"
version=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$root/Directory.Build.props")
publish="$root/artifacts/publish/AF.MIXER-$version-linux-x64"
output="$root/artifacts/installer"
rm -rf "$publish"
mkdir -p "$output"
for project in AF.Mixer.App AF.Mixer.PluginHost AF.Mixer.StemsHost; do
  dotnet publish "$root/src/$project/$project.csproj" -c Release -r linux-x64 --self-contained true -o "$publish" -nologo -v q \
    -p:AfMixerSystem=linux -p:PublishReadyToRun=true -p:GenerateDocumentationFile=false -p:PublishReferencesDocumentationFiles=false -p:DebugType=none \
    -p:ValidateExecutableReferencesMatchSelfContained=false
done
find "$publish" \( -name '*.pdb' -o -name '*.xml' \) -delete
cp "$root/LICENSE" "$publish/LICENSE.txt"
cp "$root/THIRD-PARTY-NOTICES.md" "$root/README.md" "$root/CHANGELOG.md" "$publish/"
chmod 755 "$publish/AF.Mixer" "$publish/AF.Mixer.PluginHost" "$publish/AF.Mixer.StemsHost"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

folder="$work/AF.MIXER-$version"
mkdir -p "$folder/share"
cp -rl "$publish" "$folder/af-mixer" 2>/dev/null || cp -r "$publish" "$folder/af-mixer"
cp "$here/af-mixer.desktop" "$here/af-mixer.xml" "$folder/share/"
cp "$root/design/brand/af-mixer-icon-256.png" "$folder/share/af-mixer.png"
install -m 755 "$here/install.sh" "$folder/install.sh"
tar -C "$work" --owner=0 --group=0 -czf "$output/AF.MIXER-$version-linux-x64.tar.gz" "AF.MIXER-$version"

if command -v dpkg-deb >/dev/null 2>&1; then
  package="$work/deb"
  mkdir -p "$package/DEBIAN" "$package/opt" "$package/usr/bin" "$package/usr/share/applications" "$package/usr/share/mime/packages" "$package/usr/share/icons/hicolor/256x256/apps"
  mv "$folder/af-mixer" "$package/opt/af-mixer"
  ln -s /opt/af-mixer/AF.Mixer "$package/usr/bin/af-mixer"
  cp "$here/af-mixer.desktop" "$package/usr/share/applications/"
  cp "$here/af-mixer.xml" "$package/usr/share/mime/packages/"
  cp "$root/design/brand/af-mixer-icon-256.png" "$package/usr/share/icons/hicolor/256x256/apps/af-mixer.png"
  cat > "$package/DEBIAN/control" <<CONTROL
Package: af-mixer
Version: $version
Architecture: amd64
Maintainer: Heiko Mueller, Softwareentwicklung <noreply@github.com>
Section: sound
Priority: optional
Homepage: https://github.com/appfactum/AF.MIXER
Installed-Size: $(du -sk "$package/opt" | cut -f1)
Depends: libc6 (>= 2.35), libstdc++6, libx11-6, libxrandr2, libxi6, libxcursor1, libice6, libsm6, libfontconfig1, libpulse0, libasound2t64 | libasound2, libsndfile1, libicu78 | libicu76 | libicu74 | libicu72 | libicu70, libssl3t64 | libssl3
Recommends: ffmpeg, espeak-ng, libegl1
Suggests: pipewire-jack, qpwgraph
Description: Digital audio workstation
 AF.MIXER records, arranges and mixes music. It brings its own synthesizers,
 samplers, drum machines and effects and hosts VST3 and CLAP plug-ins.
CONTROL
  dpkg-deb --root-owner-group -Zxz -b "$package" "$output/af-mixer_${version}_amd64.deb" >/dev/null
fi
ls -lh "$output" | tail -n +2
