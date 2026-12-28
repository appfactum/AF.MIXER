#!/bin/sh
# Baut die Testplugins für die Plugin-Host-Tests (Linux/macOS mit gcc/g++ oder clang).
# Aufruf: build.sh <Zielordner>
set -e
here=$(cd "$(dirname "$0")" && pwd)
root="$here/../.."
out="$1"
mkdir -p "$out/AFTest.vst3/Contents/x86_64-linux"
cc -shared -fPIC -O1 -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFTest.clap" -lm
cc -shared -fPIC -O1 -DAF_TEST_SHELL -I"$root/third_party/clap/include" "$here/clap_test_plugin.c" -o "$out/AFShell.clap" -lm
c++ -std=c++17 -shared -fPIC -O1 -I"$root/third_party/vst3" "$here/vst3_test_plugin.cpp" -o "$out/AFTest.vst3/Contents/x86_64-linux/AFTest.so"
