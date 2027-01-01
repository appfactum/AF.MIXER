#!/bin/sh
# Baut AF.MIXER für macOS nach artifacts/installer: AF.MIXER-<Version>-macos-<arm64|x64>.dmg
# Aufruf: build.sh [arm64] [x64]      ohne Angabe beide
# Braucht: macOS mit Xcode-Befehlszeilenwerkzeugen und .NET-SDK 10.
#
# Signatur: Ohne Angabe wird nur „ad hoc“ signiert; macOS fragt dann beim ersten Start nach. Mit einem Zertifikat
# „Developer ID Application“ in AFMIXER_SIGN_IDENTITY und einem Profil von „notarytool store-credentials“ in
# AFMIXER_NOTARY_PROFILE entsteht ein beglaubigtes Abbild.
set -e
root=$(cd "$(dirname "$0")/../.." && pwd)
here="$root/installer/macos"
version=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$root/Directory.Build.props")
output="$root/artifacts/installer"
identity=${AFMIXER_SIGN_IDENTITY:--}
mkdir -p "$output"
"$here/build-lame.sh" "$root/artifacts/lame/libmp3lame.dylib"
[ $# -gt 0 ] || set -- arm64 x64

for architecture in "$@"; do
  work="$root/artifacts/publish/macos-$architecture"
  application="$work/AF.MIXER.app"
  programs="$application/Contents/MacOS"
  rm -rf "$work"
  mkdir -p "$programs" "$application/Contents/Resources"
  for project in AF.Mixer.App AF.Mixer.PluginHost AF.Mixer.StemsHost; do
    dotnet publish "$root/src/$project/$project.csproj" -c Release -r "osx-$architecture" --self-contained true -o "$programs" -nologo -v q \
      -p:AfMixerSystem=macos -p:PublishReadyToRun=true -p:GenerateDocumentationFile=false -p:PublishReferencesDocumentationFiles=false -p:DebugType=none \
      -p:ValidateExecutableReferencesMatchSelfContained=false
  done
  [ -f "$programs/libonnxruntime.dylib" ] || { echo "ONNX Runtime fehlt für $architecture"; exit 1; }
  find "$programs" \( -name '*.pdb' -o -name '*.xml' -o -name '*.dSYM' \) -prune -exec rm -rf {} +
  cp "$root/artifacts/lame/libmp3lame.dylib" "$programs/"
  cp "$root/LICENSE" "$programs/LICENSE.txt"
  cp "$root/THIRD-PARTY-NOTICES.md" "$programs/"
  cp "$here/AF.Mixer.icns" "$application/Contents/Resources/"
  cp -R "$here/de.lproj" "$application/Contents/Resources/"
  sed "s/@VERSION@/$version/g" "$here/Info.plist" > "$application/Contents/Info.plist"

  # Von innen nach außen: erst die Bibliotheken, dann die Hilfsprogramme, zuletzt das Programm.
  hardened=$([ "$identity" = - ] && echo "--timestamp=none" || echo "--options runtime --timestamp")
  # Die Signaturen von Microsoft vorher ganz entfernen: codesign stört sich sonst an deren Zeitstempel.
  find "$programs" -name '*.dylib' | while read -r library; do
    codesign --remove-signature "$library"
    codesign --force $hardened -s "$identity" "$library"
  done
  for helper in AF.Mixer.PluginHost AF.Mixer.StemsHost; do
    codesign --force $hardened --entitlements "$here/entitlements.plist" -s "$identity" "$programs/$helper"
  done
  codesign --force --deep $hardened --entitlements "$here/entitlements.plist" -s "$identity" "$application"
  codesign --verify --deep --strict "$application"

  ln -s /Applications "$work/Applications"
  image="$output/AF.MIXER-$version-macos-$architecture.dmg"
  rm -f "$image"
  # hdiutil meldet auf vollen Rechnern gelegentlich „Resource busy“; ein zweiter Anlauf genügt.
  hdiutil create -quiet -volname AF.MIXER -srcfolder "$work" -format ULFO "$image" || { sleep 10; hdiutil create -quiet -volname AF.MIXER -srcfolder "$work" -format ULFO "$image"; }
  if [ -n "$AFMIXER_NOTARY_PROFILE" ]; then
    xcrun notarytool submit "$image" --keychain-profile "$AFMIXER_NOTARY_PROFILE" --wait
    xcrun stapler staple "$image"
  fi
done
ls -lh "$output"
