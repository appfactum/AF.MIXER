#!/bin/sh
# Richtet AF.MIXER für den angemeldeten Benutzer ein (ohne Administratorrechte): Programm nach ~/.local/share/af-mixer,
# Eintrag im Startmenü, Zuordnung der Projektdateien (.afmix). „install.sh --remove“ macht alles rückgängig.
set -e
here=$(cd "$(dirname "$0")" && pwd)
data="${XDG_DATA_HOME:-$HOME/.local/share}"
program="$data/af-mixer"
refresh() {
  command -v update-mime-database >/dev/null 2>&1 && update-mime-database "$data/mime" >/dev/null 2>&1 || true
  command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$data/applications" >/dev/null 2>&1 || true
}
if [ "$1" = "--remove" ]; then
  rm -rf "$program"
  rm -f "$HOME/.local/bin/af-mixer" "$data/applications/af-mixer.desktop" "$data/mime/packages/af-mixer.xml" "$data/icons/hicolor/256x256/apps/af-mixer.png"
  refresh
  echo "AF.MIXER entfernt. Projekte und Einstellungen bleiben erhalten."
  exit 0
fi
mkdir -p "$data/applications" "$data/mime/packages" "$data/icons/hicolor/256x256/apps" "$HOME/.local/bin"
rm -rf "$program"
cp -r "$here/af-mixer" "$program"
ln -sf "$program/AF.Mixer" "$HOME/.local/bin/af-mixer"
sed "s|^Exec=af-mixer|Exec=\"$program/AF.Mixer\"|" "$here/share/af-mixer.desktop" > "$data/applications/af-mixer.desktop"
cp "$here/share/af-mixer.xml" "$data/mime/packages/"
cp "$here/share/af-mixer.png" "$data/icons/hicolor/256x256/apps/"
refresh
echo "AF.MIXER ist eingerichtet: im Startmenü unter „AF.MIXER“ oder mit dem Befehl af-mixer."
