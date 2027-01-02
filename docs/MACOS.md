# AF.MIXER für macOS (Zweig `avalonia-macos`)

Dasselbe Programm wie in `avalonia`, gebaut für macOS 14 und neuer: je ein Abbild für Apple-Chips (`arm64`) und für
Intel (`x64`). Motor, Klang, Projekte und Oberfläche sind gemeinsam; macOS bekommt eine eigene Ton- und MIDI-Schicht,
eigene Plugin-Fenster und eigene Pakete. Der Zweig enthält auch die Linux-Fassung.

## Einrichten

1. `AF.MIXER-<Version>-macos-arm64.dmg` (Apple-Chip) oder `…-x64.dmg` (Intel) öffnen und AF.MIXER nach „Programme“ ziehen.
2. Beim ersten Start meldet macOS, dass der Entwickler nicht überprüft ist, denn die Abbilder sind nicht von Apple beglaubigt.
   Dann: Systemeinstellungen › Datenschutz & Sicherheit › „Dennoch öffnen“. Im Terminal geht es auch mit
   `xattr -dr com.apple.quarantine /Applications/AF.MIXER.app`.
3. macOS fragt beim ersten Gebrauch nach Mikrofon, Dokumente-Ordner und – beim Mitschneiden von Programmen – nach der
   Systemaudioaufnahme.

Die .NET-Laufzeit liegt bei. Nur für Ogg Vorbis und Opus wird `ffmpeg` gebraucht (`brew install ffmpeg`). Einstellungen und
Diagnose liegen in `~/Library/Application Support/AF.MIXER`.

## Was macOS von Windows unterscheidet

| Aufgabe | Windows | macOS |
| --- | --- | --- |
| Ton | WASAPI, ASIO | Core Audio (geteilt oder exklusiv); ASIO gibt es nicht und wird nicht gebraucht |
| MIDI | Windows-MIDI | Core MIDI |
| Programme mitschneiden | WASAPI-Schleife | Core Audio, ab macOS 14.2; ohne Pegel in der Programmliste |
| Audio-CD | Laufwerk direkt | über das Volume, das macOS einbindet |
| Dateien lesen | Media Foundation | Audio Toolbox (MP3, AAC, ALAC, FLAC, AIFF …) |
| MP3 schreiben | Media Foundation | LAME, liegt bei |
| Videos schreiben | Media Foundation | AV Foundation |
| Gesprochener Text | Windows-Stimmen | Stimmen von macOS |
| Plugins | VST3, CLAP, ARA | VST3 und CLAP für macOS, passend zum Prozessor; kein Audio Unit, kein ARA |
| Visualizer | OpenGL (WGL) | OpenGL (CGL), sonst Prozessor |
| Spurentrennung | DirectML oder Prozessor | Prozessor |

- Die gewählte Abtastrate stellt das Gerät selbst um; andere Programme rechnet macOS solange um.
- Kürzel liegen auf ⌘ statt Strg, ⌥ ist Alt, ⌘⌫ löscht, was sonst Strg+Entf löscht. Die Texte im Programm nennen diese Zeichen.
- Die Fensterknöpfe sind die von macOS, links. Das Menü steht wie in den anderen Fassungen im Fenster.
- Startbildschirm und Warteanzeige entfallen: macOS erlaubt Fenster nur im Hauptthread.

Plugin-Ordner: `/Library/Audio/Plug-Ins/VST3`, `/Library/Audio/Plug-Ins/CLAP` und dieselben unter `~/Library`.

## Bauen

```sh
dotnet build src/AF.Mixer.App          # auf dem Mac automatisch die macOS-Fassung (sonst -p:AfMixerSystem=macos)
dotnet test tests/AF.Mixer.Tests
installer/macos/build.sh [arm64] [x64] # Abbilder nach artifacts/installer
```

Mit einem Entwicklerzertifikat von Apple entsteht ein beglaubigtes Abbild, das ohne Nachfrage startet: Name des Zertifikats in
`AFMIXER_SIGN_IDENTITY`, Profil von `notarytool store-credentials` in `AFMIXER_NOTARY_PROFILE`.

| Teil | Aufgabe |
| --- | --- |
| `src/AF.Mixer.Audio.Mac` | Ton, MIDI, Dateien, Aufnahmequellen, CD, Sprache |
| `src/Shared/MacRuntime.cs` | Aufrufe von Objective-C und Core Foundation |
| `src/AF.Mixer.PluginHost/Editor/CocoaEditorWindow.cs` | Plugin-Fenster |
| `src/AF.Mixer.Engine/Export/AvFoundationVideoEncoder.cs` | Videos |
| `tools/macos/drive.py`, `check.sh` | Bedient das Programm mit Maus und Tastatur, prüft den Ton, startet die Tests |
| `.github/workflows/macos.yml` | Baut die Abbilder bei jedem Push (Artefakt `macos-pakete`) und prüft sie auf Rechnern mit Apple-Chip und mit Intel |

## Geprüft und noch nicht geprüft

Geprüft auf macOS 15 mit Apple-Chip und mit Intel (Rechner von GitHub): Start und Bedienung, Ton und Eingang an einer virtuellen
Soundkarte, exklusiver Modus, Wechsel der Abtastrate, MIDI mit virtuellen Geräten, Mitschneiden eines Programms, MP3, AAC, ALAC,
FLAC und AIFF, Videos, Sprache, Plugin-Fenster mit einem Testplugin.

Noch nicht geprüft: echte Interfaces und MIDI-Geräte, gekaufte Plugins, Audio-CDs, Visualizer auf einem echten Grafikchip,
Retina-Bildschirme, mehrere Bildschirme und die Nachfragen von macOS nach Mikrofon und Systemaudio.
