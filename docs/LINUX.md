# AF.MIXER für Linux (Zweig `avalonia-linux`)

Dasselbe Programm wie in `avalonia`, gebaut für Linux (x64). Motor, Klang, Projekte und Oberfläche sind gemeinsam; Linux
bekommt eine eigene Ton- und MIDI-Schicht, eigene Plugin-Fenster und eigene Pakete.

## Einrichten

Voraussetzung: 64-Bit-Linux mit glibc 2.35 oder neuer (Ubuntu 22.04, Debian 12, Fedora 36, aktuelles Arch …). Die
.NET-Laufzeit liegt bei.

| Paket | So geht es |
| --- | --- |
| `af-mixer_<Version>_amd64.deb` (Debian, Ubuntu, Mint) | `sudo apt install ./af-mixer_<Version>_amd64.deb` – holt fehlende Bibliotheken mit. Entfernen: `sudo apt remove af-mixer` |
| `AF.MIXER-<Version>-linux-x64.tar.gz` (alle anderen) | entpacken, `./install.sh` aufrufen (ohne Administratorrechte). Entfernen: `./install.sh --remove` |

Beim `tar.gz` müssen diese Bibliotheken vorhanden sein: libpulse, libasound, libsndfile, libX11, libXrandr, libXi, libXcursor,
libICE, libSM, fontconfig, ICU und OpenSSL 3. Nach Wunsch: `ffmpeg` (weitere Dateiformate), `espeak-ng` (Sprechtext der Vocoder),
libEGL (Visualizer über die Grafikkarte), `pipewire-jack` oder `jackd` (JACK).

Einstellungen liegen in `~/.config/AF.MIXER`, die Diagnose in `~/.local/share/AF.MIXER/diagnose.txt`.

## Was Windows von Linux unterscheidet

| Aufgabe | Windows | Linux |
| --- | --- | --- |
| Ton, geteilt | WASAPI | PipeWire oder PulseAudio |
| Ton, exklusiv | WASAPI exklusiv | ALSA direkt auf der Karte |
| Geringste Verzögerung | ASIO | JACK (auch das JACK von PipeWire) |
| MIDI | Windows-MIDI | ALSA-Sequencer |
| Programme mitschneiden | WASAPI-Schleife | Mitschnitt des Programms bei PipeWire/PulseAudio |
| Dateien lesen, MP3 schreiben | Media Foundation | libsndfile, sonst ffmpeg |
| Gesprochener Text | Windows-Stimmen | espeak-ng |
| Plugins | VST3, CLAP, ARA | VST3 und CLAP für Linux |
| Visualizer | OpenGL | OpenGL über EGL, sonst Prozessor |
| Spurentrennung | DirectML oder Prozessor | Prozessor |

Plugin-Ordner: `~/.vst3`, `~/.clap`, `/usr/lib/vst3`, `/usr/lib/clap`, `/usr/local/lib/…`. Windows-Plugins laufen nicht direkt;
Brücken wie yabridge legen sie als Linux-Plugins in `~/.vst3` ab (nicht getestet).

Nicht vorhanden: ARA, die Klangbank `gm.dls` von Windows (die mitgelieferte Bank ist da) und durchscheinende Fenster.
Unter Wayland läuft das Programm über XWayland.

## Wenn es knackt

AF.MIXER holt sich Echtzeit-Vorrang selbst oder über RealtimeKit (`rtkit`, auf üblichen Arbeitsflächen vorhanden). Fehlt beides, hilft
ein größerer Puffer in den Audio-Einstellungen oder die Aufnahme in die Gruppe `audio` bzw. `realtime` der Distribution.

## Bauen

```sh
dotnet build src/AF.Mixer.App      # auf Linux automatisch die Linux-Fassung (sonst -p:AfMixerSystem=linux)
dotnet test tests/AF.Mixer.Tests
installer/linux/build.sh           # beide Pakete nach artifacts/installer
```

| Teil | Aufgabe |
| --- | --- |
| `src/AF.Mixer.Audio.Linux` | Ton, MIDI, Dateien, Aufnahmequellen, CD, Sprache |
| `src/AF.Mixer.App/Services/PlatformServices.Linux.cs` | Verbindet die Oberfläche mit der Linux-Schicht |
| `src/AF.Mixer.PluginHost/Editor` | Plugin-Fenster (X11) und Ereignisschleife |
| `src/AF.Mixer.App/Assets/Fonts` | Schriften, erzeugt von `tools/linux/build_fonts.py` |
| `tools/linux/drive.py`, `check.sh` | Bedient das Programm mit Maus und Tastatur, prüft den Ton, startet die Tests |
| `.github/workflows/linux.yml` | Baut die Pakete bei jedem Push (Artefakt `linux-pakete`) und prüft sie mit PulseAudio und mit PipeWire |

## Noch nicht an echter Hardware geprüft

Soundkarten mit exklusivem ALSA, MIDI-Geräte, Audio-CDs, Visualizer auf einer Grafikkarte sowie die Arbeitsflächen GNOME und KDE
(geprüft unter Openbox), mehrere Bildschirme und Skalierung über 100 %.
