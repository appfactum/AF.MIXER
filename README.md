<picture>
  <source media="(prefers-color-scheme: dark)" srcset="design/brand/af-mixer-logo-dark.png">
  <img src="design/brand/af-mixer-logo-light.png" alt="AF.MIXER" width="330">
</picture>

# AF.MIXER

**a free, open-source digital audio workstation for Windows** · C# 14 · .NET 10 · WPF · GPL-3.0-or-later

Supports ARA, VST3, CLAP and MIDI. ASIO and WASAPI audio devices. 64-bit, 32-bit floating point, sample rates up to 384 kHz, low latency,
multi-core scheduling, automation, tempo and time signature changes, stems export, DX7 import, SoundFonts and SFZ instruments, AI-assisted stem separation and many more.

## Motivation

This entire project is the result of an experiment: How far can I get with current AI models within a month on a project where my technical knowledge is very limited? This is **not** an attempt to replace all those professional, long-established DAWs for professional purposes. This project is aimed at hobbyist musicians and developers who simply want to make a bit of music or delve a little deeper into audio processing with .NET/C#. So, should you use this device for professional music production? — That's up to you, but personally, I wouldn't. 

All of this was done - mostly, but not entirely - within Claude Chat (not Claude code or anything else on my PC, just the website - that was part of the challenge) using a Claude Max description for one month (at the time round about 90 EUR). 

A little more background information: I have been working as a senior software developer for over 30 years now. I have always been interested in adopting new technologies and methods so that I can make the most of them in my daily work. I primarily develop enterprise software in the ERP/CRM sector. This solution was developed to test the best way to create software entirely with AI and to identify some best practices before I start using this type of development in my daily work. 

Feel free to clone this and build on it—I'll be working on it a bit myself, but due to my limited time, those will only be small steps in the long run (mostly bug fixing).

## What's included (so far)?

AF.Mixer is a WPF application for editing MIDI and audio data. It is a multilingual Windows application (requires Windows 11) that currently supports English and German. The user interface supports light and dark modes, a built-in help system (press F1 when the mouse pointer is over any part of the user interface) and three different UI styles offer varying levels of control over all options (beginner, standard, advanced”).

Audio output is supported via WASAPI and ASIO with variable bit rates. You can record from any source, including CDs and any application that outputs audio (such as your browser playing music).

Numerous built-in instruments and effects are available for creating music (various synthesizers and much more - all with a big bunch of presets and loops). ARA and VST3 plugins are also supported as instruments or effects.

## Screenshots

Arrangement
<picture>
  <img src="docs/screenshots/shot1.png" alt="AF.MIXER" width="100%">
</picture>

Mixer
<picture>
  <img src="docs/screenshots/shot2.png" alt="AF.MIXER" width="100%">
</picture>

Automation
<picture>
  <img src="docs/screenshots/shot3.png" alt="AF.MIXER" width="100%">
</picture>

Routing
<picture>
  <img src="docs/screenshots/shot4.png" alt="AF.MIXER" width="100%">
</picture>

### Comes with a wide range of instruments and effects. 

AF.Mono - a monophonic analog synthesizer with four filter types, pad and morph; 64 presets.
<picture>
  <img src="docs/screenshots/af_mono.png" alt="AF.MIXER" width="100%">
</picture>

AF.Poly - a polyphonic analog synthesizer with the models P-5, JP-8, OB-X, JU-60; 130 presets, including 66 factory presets of the Juno-60.
<picture>
  <img src="docs/screenshots/af_poly.png" alt="AF.MIXER" width="100%">
</picture>

AF.Wave - a wavetable synthesizer with warps, two filters, matrix and wave editor; 120 wavetables, 64 presets.
<picture>
  <img src="docs/screenshots/af_wave.png" alt="AF.MIXER" width="100%">
</picture>

AF.Pads - a drum sampler with 64 pads, modulation per pad, slice, record to pad, busses and sound card; 400 one-shots, 48 kits, 24 loops.
<picture>
  <img src="docs/screenshots/af_pads.png" alt="AF.MIXER" width="100%">
</picture>

FM.Synth - an 8-operator FM synthesizer with free matrix, pad with morph, DX7 import, 193 ROM voices.
<picture>
  <img src="docs/screenshots/fm_synth.png" alt="AF.MIXER" width="100%">
</picture>

AF.Sampler - zones from WAV, AIFF, FLAC, MP3, SF2 and SFZ; chops from songs with stems; pitch with time-stretching; sound page with filter, morph pad and modulation; 16 sampled factory presets and 2 factory songs.
<picture>
  <img src="docs/screenshots/af_sampler.png" alt="AF.MIXER" width="100%">
</picture>

AF.Saw - a supersaw synthesizer.
<picture>
  <img src="docs/screenshots/supersaw.png" alt="AF.MIXER" width="100%">
</picture>

AF.Organ - a tonewheel organ with Leslie, Vox, Farfisa; 48 presets.
<picture>
  <img src="docs/screenshots/af_organ.png" alt="AF.MIXER" width="100%">
</picture>

AF.GMSynth - a general midi synthesizer with 128 instruments and 9 drum kits.
<picture>
  <img src="docs/screenshots/af_gmsynth.png" alt="AF.MIXER" width="100%">
</picture>




| Bereich | Inhalt | Status |
| --- | --- | --- |
| `src/AF.Mixer.Dsp` | **AF Keys** (Flügel, Klavier, E-Pianos, Clavinet, Cembalo; zwei Schichten, 31 Klänge), **AF Organ** (Tonrad mit Leslie, Vox, Farfisa; 48 Klänge), **AF Mono** (Analog-Mono-Synth mit vier Filtercharakteren, Pad und Morph; 64 Klänge), **FM-Synth** (8 Operatoren, freie Matrix, Pad mit Morph, DX7-Import, 193 ROM-Voices), **AF Wave** (Wavetable-Synth mit Warps, zwei Filtern, Matrix und Wellen-Editor; 120 Wavetables, 64 Klänge), **AF Poly** (polyfoner Analog-Synth mit den Modellen P-5, JP-8, OB-X, JU-60; 130 Klänge, darunter 66 Werksklänge des Juno-60), **AF Pads** (Drum-Sampler mit 64 Pads, Modulation je Pad, Zerlegen, Aufnahme aufs Pad, Bussen und Klangkarte; 400 One-Shots, 48 Kits, 24 Loops), **Drum-Machine**, **AF Sampler** (Zonen aus WAV, AIFF, FLAC, MP3, SF2 und SFZ; Chops aus Songs mit Stems; Tonhöhe mit Zeitdehnung; Seite Klang mit Filter, Morph-Pad und Modulation; 16 gesampelte Werksklänge und 2 Werks-Songs), **Supersaw**, **Arpeggiator**; 16 Effekte, jeder mit Bild in der Gerätekette (EQ, Kompressor mit Sidechain, Gate, De-Esser, Multiband, Limiter, Hall, Faltungshall, Delay, Chorus, Phaser, Filter, Sättigung, Build-up, Sidechain-Pumpe, Stimmgerät); Analyse: Lautheit nach EBU R128/ITU-R BS.1770 mit True Peak, Korrelation, Stereobreite, FFT-Spektrum | gebaut und getestet |
| `src/AF.Mixer.Engine` | Tempokarte (Sprünge und Rampen) und Taktartkarte für Wiedergabe, Metronom, Automation und Plugin-Transport; Mehrkern-Scheduler mit Last je Audio-Thread, Insert-Ketten, Sends, verschachtelte Gruppenbusse, Sidechain, Latenzausgleich; Automation (fünf Modi), LFO auch auf Instrument-Reglern; Vorausberechnung, Freeze, Kopfhörer-Mix; WAV-Export schneller als Echtzeit; Umstellung alter Projekte; Aufnahme mit Vorzähler, Vorlauf und Punch; Comping, Überblendungen, Warp mit Tempokarte und Markern; Export in WAV, AIFF, FLAC (eigener Encoder), MP3/Ogg/Opus (Windows bzw. ffmpeg), Bereiche, Stems, Lautheitsziele je Plattform | gebaut und getestet |
| `src/AF.Mixer.Model` | Projektformat `.afmix` (JSON): Spuren, Clips mit Takes, Automation, Routing, Szenen und Launcher-Slots, Song-Abschnitte, Tempo- und Taktartwechsel, Mix-Schnappschüsse; Standard-MIDI-Dateien lesen und schreiben | gebaut und getestet |
| `src/AF.Mixer.ViewModels` | Einstellungen, Bedienstufen je Bereich, Dock, Inspektor, Browser, Befehlssuche, Mix-Check, Coach, Smart Doctor, Begleitmusiker, Editoren aller eigenen Instrumente, Piano-Roll, Drum-Editor, Clip-Launcher, Tempospur, Export-Dialog, MIDI-Import/-Export, Ersteinrichtung; Verlauf und Projekt-Zeitreise, Master-Assistent, Hilfe-Center, Spielplatz, Startseite | gebaut (gegen Toolkit-Nachbau), Logik getestet |
| `src/AF.Mixer.Audio` | NAudio 3: WASAPI (geteilt oder exklusiv) und ASIO (Duplex), Abtastrate und Puffergröße wählbar und gespeichert, Audio-Eingang, MIDI-Eingänge, MP3-Encoder von Windows; Aufnahmequellen: weitere WASAPI-Geräte, Programm- und System-Loopback, Audio-CD (bitgenaues Einlesen über das Laufwerk) | **unter Windows abnehmen** |
| `src/AF.Mixer.App` | WPF-Oberfläche: Arbeitsplatz nach UI-Richtung A, Instrument-Fenster mit Layout-Modus, virtuelles Keyboard, Hell/Dunkel/Hochkontrast | **unter Windows abnehmen** |
| `src/AF.Mixer.PluginHost` | Plugin-Sandbox: eigener Prozess je Plugin-Instanz, VST3 und CLAP ohne SDK-Code, Plugin-Fenster (Win32), Prüfmodus `--scan` | unter Linux mit Testplugins getestet; **Fenster und VST3 unter Windows abnehmen** |
| `src/AF.Mixer.PluginInterop` / `src/AF.Mixer.Plugins` | Gemeinsamer Speicher, Steuer-Pipe, Absturz- und Hänger-Erkennung mit Neustart samt Zustand, Prüfung der Plugin-Ordner | gebaut und getestet |
| `src/AF.Mixer.StemsHost` | Stem-Trennung des AF Sampler als eigener Prozess: HTDemucs (ONNX) über ONNX Runtime mit DirectML (Grafikkarte) oder Prozessor, Fortschritt zeilenweise, abbrechbar, niedrige Priorität | gebaut; unter Windows abzunehmen |
| `tests/AF.Mixer.Tests` | 1055 Tests (Klang, Engine, Plugins gegen Testplugins, Beispielprojekte, ViewModels) | alle grün |
| `tools/AF.Mixer.RenderDemo` | Rendert das Demo-Projekt als WAV (`--stems` je Spur), `--audit` misst alle Werks-Presets, `--calibrate` erzeugt die Pegel-Tabelle | läuft |
| `installer` | Setup als Teil des Release-Builds (`AF.Mixer.Installer.targets`: selbstständig veröffentlichen, portable ZIP, Inno Setup), `AF.MIXER.iss`, Setup-Bilder | **unter Windows abnehmen** |
| `design/brand` | Zeichen (SVG), Logo, `generate_assets.py` für Programm- und Projektdatei-Icon sowie Setup-Bilder | gebaut |

Die Abnahme unter Windows folgt der Checkliste [`docs/ABNAHME-WINDOWS.md`](docs/ABNAHME-WINDOWS.md).

## Installieren

- **Installer** `AF.MIXER-<Version>-setup-x64.exe`: Deutsch oder Englisch, ohne Administratorrechte nach `%LOCALAPPDATA%\Programs\AF.MIXER` (im ersten Dialog auch für alle Benutzer). Optional Desktop-Symbol und Zuordnung der `.afmix`-Dateien. Eine .NET-Installation ist nicht nötig.
- **Portabel** `AF.MIXER-<Version>-win-x64-portable.zip`: entpacken und `AF.Mixer.exe` starten.
- Deinstallieren (Windows-Einstellungen → Apps) entfernt nur das Programm. Einstellungen (`%APPDATA%\AF.MIXER`), Diagnose (`%LOCALAPPDATA%\AF.MIXER\diagnose.txt`), eigene Klänge und Projekte bleiben.

## Bauen und starten

Voraussetzungen: Windows 10/11, .NET 10 SDK (Visual Studio 2026 oder `dotnet` CLI).

```powershell
dotnet build AF.Mixer.slnx -c Release
dotnet test tests/AF.Mixer.Tests -c Release
dotnet run --project src/AF.Mixer.App -c Release
dotnet run --project tools/AF.Mixer.RenderDemo -c Release -- .\out
```

**Setup:** entsteht bei jedem **Release-Build** von `AF.Mixer.App` (Visual Studio oder `dotnet build -c Release`) in `artifacts\installer`, zusammen mit der portablen ZIP-Datei. Dafür muss [Inno Setup](https://jrsoftware.org/isinfo.php) 6.6 oder neuer installiert sein (`winget install --id JRSoftware.InnoSetup -e`) und die Umgebungsvariable `INNOSETUP_ISCC` auf `ISCC.exe` zeigen; Visual Studio nach dem Setzen neu starten. Fehlt sie, meldet der Build die Warnung AFMIXER001 und erstellt kein Setup. Debug-Builds bleiben unverändert.

```powershell
setx INNOSETUP_ISCC "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"   # einmalig, Pfad anpassen
dotnet build AF.Mixer.slnx -c Release                                   # Programm, ZIP und Setup
dotnet build AF.Mixer.slnx -c Release -p:AfMixerBuildInstaller=false    # ohne Setup
```

Die Veröffentlichung läuft bei jedem Release-Build; ZIP und Setup werden nur neu erstellt, wenn sich Programmdateien, Skript oder Bilder geändert haben. `-p:AfMixerReadyToRun=false` spart Bauzeit, das Programm startet dann etwas langsamer.

**Icons und Setup-Bilder** neu erzeugen (nur nach Änderungen am Zeichen; braucht rsvg-convert, ImageMagick und die Schrift Inter, z. B. unter WSL): `python3 design/brand/generate_assets.py`.

In der Anwendung: **F1** zeigt alle Tastenkürzel. Die wichtigsten: **Leertaste** = Wiedergabe/Stopp, **Pos1** = zum Anfang, **Strg+1 … Strg+4** = Arrangement, Mixer, Piano-Roll, Geräte, **Strg+N/O/S** = Neu/Öffnen/Speichern, **Strg+Umschalt+S** = Speichern unter, **Strg+E** = Export, **C** = Metronom, **M** = Spur stumm, **Strg+↑/↓** = Spur wählen, **R** = Aufnahme, **Strg+Z/Strg+Y** = Rückgängig/Wiederholen, **Strg+Mausrad** = Zoom, **Umschalt+Mausrad** = waagerecht blättern. Rechts in der Titelzeile schalten Farbschema und Sprache ohne Neustart um; daneben liegen Audio-Einstellungen und Hilfe.

## Verbindliche Regeln für den Code

- **C# 14 auf .NET 10**, zentral in `Directory.Build.props`. Dort sind auch die globalen Usings definiert – **`System.IO` ist immer eingebunden**. WPF entfernt es in seinen Projekten normalerweise; `Directory.Build.targets` fügt es dort wieder ein.
- **Sprechende Namen** – keine Ein-Buchstaben-Variablen (`sampleIndex` statt `i`). Benennungsregeln in `.editorconfig`.
- **Keine festen Farben oder Maße in der Oberfläche.** Alles kommt aus `src/AF.Mixer.App/Themes` (erzeugt aus `design/tokens.json`, dem AF.MIXER Design System). Farben immer als `DynamicResource`.
- **Dezentes 3D (Stil E · Feine Kappe) nur über die Relief-Pinsel** (`Brush.Relief.*`, Gruppe `relief` in `design/tokens.json`): Verlauf und Lichtkante liegen in der Kontur, nie als Schatten nach außen, die Maße bleiben. Knöpfe mit eigener Fläche setzen `controls:Relief.Kind` (`Raised`, `RaisedFilled`, eingeschaltet `Sunken`/`SunkenFilled`), Text- und Symbolknöpfe bleiben flach.
- **Tastenkürzel nur in `MainViewModel.Commands.cs`.** Daraus entstehen Tastaturbelegung, Menü-Anzeige, Tooltips und die Kürzel-Übersicht.
- **Hilfe als Super-Tooltip:** `loc:ContextHelp.Key="Help_…"` (optional `loc:ContextHelp.Title`, `loc:ContextHelp.CommandId`). Fenster leiten von `ChromeWindow` ab.
- **Alle Texte in `Resources/Strings.resx` (Englisch) und `Strings.de.resx` (Deutsch).** In XAML: `{loc:Loc Schluessel}`.
- **Echtzeit-Code allokiert nicht** (Audio-Thread, Worker, `Process`, `Render`).
- **Nur GPLv3-kompatible Abhängigkeiten.** Siehe `THIRD-PARTY-NOTICES.md`.

## Projektstruktur

```
design/tokens.json          Design-Tokens (Quelle für Themes/*.xaml)
src/AF.Mixer.Dsp            Klangerzeugung und Effekte (ohne Abhängigkeiten)
src/AF.Mixer.Model          Projektdaten und Dateiformat
src/AF.Mixer.Engine         Graph, Scheduler, Wiedergabe, Export
src/AF.Mixer.ViewModels     ViewModels (ohne WPF)
src/AF.Mixer.Audio          Audiogeräte (NAudio, nur Windows)
src/AF.Mixer.App            WPF-Oberfläche
src/AF.Mixer.PluginHost     Plugin-Sandbox (eigener Prozess je Plugin)
src/AF.Mixer.PluginInterop  Gemeinsamer Speicher und Pipe zwischen AF.MIXER und Sandbox
src/AF.Mixer.Plugins        Plugin-Anbindung, Prüfung, Browser-Daten
tests/AF.Mixer.Tests        xUnit-Tests
tools/AF.Mixer.RenderDemo   Offline-Rendering des Demo-Projekts
installer                   Setup im Release-Build (Targets, Inno-Setup-Skript, Bilder)
design/brand                Zeichen, Logo, Erzeugung der Icons und Setup-Bilder
docs                        Abnahme-Checkliste
```

## Lizenz

AF.MIXER ist freie Software unter der **GNU General Public License v3.0 oder später** (siehe `LICENSE`). Die Software ist kostenlos und darf privat wie beruflich eingesetzt werden. Mit AF.MIXER erstellte Musik gehört ausschließlich ihren Urheberinnen und Urhebern.

## Freie Klänge laden

- **DX7-Klänge (.syx)** im FM-Synth: Klang-Menü der Spur → „DX7-Klang laden“. Bänke mit 32 Voices und Einzel-Voices werden erkannt.
- **SoundFonts (.sf2), SFZ-Instrumente (.sfz) und Audiodateien (WAV, AIFF, FLAC, MP3)** im AF Sampler: auf die Seite Sample ziehen (auf eine Taste, verteilt, chromatisch oder nach Dateinamen) oder über das Klang-Menü der Spur laden. Songs zerlegt die Art Chops; Stems trennt ein KI-Modell, das AF.MIXER erst auf Wunsch lädt (Einstellungen › KI-Modelle, Lizenz wird angezeigt).
- **Audiodateien (WAV, AIFF, FLAC, MP3, Ogg), Ordner, SFZ-Kits und SoundFonts (.sf2)** in AF Pads: auf ein Pad ziehen; Loops auf der Seite „Zerlegen“ in Stücke schneiden, SF2/SFZ dort Sample für Sample auf Pads legen.
- **WAV-Wavetables** (2048 Samples je Welle, auch Serum-Tabellen) in AF Wave: im Wellen-Editor laden.
  SFZ-Samples dürfen WAV, FLAC, AIFF oder MP3 sein.
- Bitte die Lizenz der jeweiligen Klangbibliothek beachten; AF.MIXER liefert keine fremden Werksklänge mit.
