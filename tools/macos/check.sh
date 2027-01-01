#!/bin/bash
# Richtet eine virtuelle Soundkarte ein, bedient das gebaute Programm und führt die Tests aus.
# Aufruf: check.sh <AF.MIXER.app> <Ausgabeordner> [alle]
application=$1 output=$2
mkdir -p "$output"
export AFMIXER_PICTURES="$output"
system_profiler SPAudioDataType > "$output/ton.txt"
SwitchAudioSource -s "BlackHole 2ch" | tee -a "$output/ton.txt"
SwitchAudioSource -t system -s "BlackHole 2ch"
python3 tools/macos/drive.py "$application" "$output"
mkdir -p tests/AF.Mixer.Tests/bin/Release/net10.0
cp "$application/Contents/MacOS/libmp3lame.dylib" tests/AF.Mixer.Tests/bin/Release/net10.0/
dotnet test tests/AF.Mixer.Tests/AF.Mixer.Tests.csproj -c Release --filter "FullyQualifiedName~Tests.Mac" --logger "console;verbosity=detailed" > "$output/tests-mac.txt" 2>&1
mac=$?
grep -E "^ +(Passed|Failed|Skipped) |Assert|Actual|error" "$output/tests-mac.txt" | head -60
all=0
if [ "$3" = alle ]; then
  HOME="$(mktemp -d)" && mkdir -p "$HOME/Documents" && export HOME
  export DOTNET_CLI_HOME="$HOME" NUGET_PACKAGES=/Users/runner/.nuget/packages
  perl -e 'alarm 2400; exec @ARGV' dotnet test tests/AF.Mixer.Tests/AF.Mixer.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~Tests.Mac" > "$output/tests-alle.txt" 2>&1
  all=$?
  grep -E "Passed!|Failed!|  Failed " "$output/tests-alle.txt"
fi
[ "$mac" = 0 ] && [ "$all" = 0 ]
