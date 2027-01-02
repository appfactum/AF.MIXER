#!/bin/sh
# Baut die Testplugins für die Plugin-Host-Tests (Linux/macOS mit gcc/g++ oder clang).
# Aufruf: build.sh <Zielordner>
set -e
here=$(cd "$(dirname "$0")" && pwd)
root="$here/../.."
out="$1"
if [ "$(uname)" = Darwin ]; then
  mkdir -p "$out"
  # Bundles wie im echten Leben: Info.plist nennt die Programmdatei. Die CLAP-Testplugins bleiben einzelne Dateien.
  bundle() {
    mkdir -p "$out/$1.vst3/Contents/MacOS"
    cat > "$out/$1.vst3/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict><key>CFBundleExecutable</key><string>$1</string><key>CFBundleIdentifier</key><string>de.appfactum.test.$1</string><key>CFBundlePackageType</key><string>BNDL</string></dict></plist>
PLIST
  }
  cc -shared -fPIC -O1 -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFTest.clap"
  cc -shared -fPIC -O1 -DAF_TEST_SHELL -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFShell.clap"
  bundle AFTest
  c++ -std=c++17 -shared -fPIC -O1 -I"$root/third_party/vst3" "$here/vst3_test_plugin.cpp" -o "$out/AFTest.vst3/Contents/MacOS/AFTest"
  bundle AFWindow
  c++ -std=c++17 -shared -fPIC -O1 -x objective-c++ -DAF_TEST_COCOA -I"$root/third_party/vst3" "$here/vst3_test_plugin.cpp" -framework Cocoa -o "$out/AFWindow.vst3/Contents/MacOS/AFWindow"
  exit 0
fi
mkdir -p "$out/AFTest.vst3/Contents/x86_64-linux"
cc -shared -fPIC -O1 -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFTest.clap" -lm
cc -shared -fPIC -O1 -DAF_TEST_SHELL -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFShell.clap" -lm
c++ -std=c++17 -shared -fPIC -O1 -I"$root/third_party/vst3" "$here/vst3_test_plugin.cpp" -o "$out/AFTest.vst3/Contents/x86_64-linux/AFTest.so"
# Oberfläche unter Linux: nur, wenn die Entwicklungsdateien von X11 da sind.
if [ -f /usr/include/X11/Xlib.h ]; then
  mkdir -p "$out/AFWindow.vst3/Contents/x86_64-linux"
  c++ -std=c++17 -shared -fPIC -O1 -DAF_TEST_X11 -I"$root/third_party/vst3" "$here/vst3_test_plugin.cpp" -o "$out/AFWindow.vst3/Contents/x86_64-linux/AFWindow.so" -lX11
fi
