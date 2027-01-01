#!/bin/bash
# Startet den Tonserver mit virtuellen Geräten, bedient das installierte Programm und führt die Tests aus.
# Aufruf: check.sh <pulseaudio|pipewire> <Ausgabeordner>
sound=$1 output=$2
mkdir -p "$output"
if [ "$sound" = pipewire ]; then
  # Der JACK von PipeWire statt des eigenständigen.
  export LD_LIBRARY_PATH=/usr/lib/x86_64-linux-gnu/pipewire-0.3/jack
  pipewire > "$output/pipewire.txt" 2>&1 &
  sleep 1
  wireplumber > "$output/wireplumber.txt" 2>&1 &
  pipewire-pulse > "$output/pipewire-pulse.txt" 2>&1 &
  sleep 3
else
  pulseaudio --start --exit-idle-time=-1 -n -L module-native-protocol-unix -L module-stream-restore
  jackd -d dummy -r 48000 -p 512 > "$output/jack.txt" 2>&1 &
  sleep 2
fi
pactl load-module module-null-sink sink_name=karte rate=48000 sink_properties=device.description=Testkarte
pactl load-module module-null-sink sink_name=zweite rate=48000 sink_properties=device.description=Zweitkarte
pactl set-default-sink karte
pactl info | tee "$output/tonserver.txt"
pactl list short sinks
python3 tools/linux/drive.py /opt/af-mixer/AF.Mixer "$output"
dotnet test tests/AF.Mixer.Tests/AF.Mixer.Tests.csproj -c Release --filter "FullyQualifiedName~Tests.Linux" --logger "console;verbosity=normal" 2>&1 | tee "$output/tests-linux.txt" | grep -E "Passed|Failed|SKIP|Skipped|Assert|Actual|line [0-9]"
linux=${PIPESTATUS[0]}
all=0
if [ "$sound" = pulseaudio ]; then
  # Eigener Benutzerordner: Die Projekte aus der Bedienung würden die Tests stören.
  HOME="$(mktemp -d)" && mkdir -p "$HOME/Documents" && export HOME
  export DOTNET_CLI_HOME="$HOME" NUGET_PACKAGES="/home/runner/.nuget/packages"
  timeout 1500 dotnet test tests/AF.Mixer.Tests/AF.Mixer.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~Tests.Linux" > "$output/tests-alle.txt" 2>&1
  all=$?
  grep -E "Passed!|Failed!|  Failed " "$output/tests-alle.txt"
fi
[ "$linux" = 0 ] && [ "$all" = 0 ]
