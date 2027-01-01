#!/bin/bash
# Bedient das gebaute Programm an einer virtuellen Soundkarte und führt die Tests für macOS aus.
# Aufruf: check.sh <AF.MIXER.app> <Ausgabeordner>
application=$1 output=$2
mkdir -p "$output"
export AFMIXER_PICTURES="$output"
system_profiler SPAudioDataType > "$output/ton.txt"
SwitchAudioSource -s "BlackHole 2ch" | tee -a "$output/ton.txt"
SwitchAudioSource -t system -s "BlackHole 2ch"
python3 tools/macos/drive.py "$application" "$output"
sh tests/native/build.sh "$(mktemp -d)" 2>&1 | grep -E "error|warning: unk" | head -20
mkdir -p tests/AF.Mixer.Tests/bin/Release/net10.0
cp "$application/Contents/MacOS/libmp3lame.dylib" tests/AF.Mixer.Tests/bin/Release/net10.0/
dotnet test tests/AF.Mixer.Tests/AF.Mixer.Tests.csproj -c Release --filter "FullyQualifiedName~Tests.Mac." --logger "console;verbosity=detailed" > "$output/tests-mac.txt" 2>&1
mac=$?
grep -E "^ +(Passed|Failed|Skipped) |Assert|Actual|error" "$output/tests-mac.txt" | head -60
exit $mac
