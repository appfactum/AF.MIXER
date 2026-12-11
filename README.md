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

Numerous built-in instruments and effects are available for creating music (various synthesizers and much more - all with a big bunch of presets and loops). ARA, VST3 and CLAP plugins are also supported as instruments or effects.

Input via MIDI controller including MIDI learn for mappings.

## Screenshots

#### Arrangement
<picture>
  <img src="docs/screenshots/shot1.png" alt="AF.MIXER" width="100%">
</picture>

#### Mixer
<picture>
  <img src="docs/screenshots/shot2.png" alt="AF.MIXER" width="100%">
</picture>

#### Automation
<picture>
  <img src="docs/screenshots/shot3.png" alt="AF.MIXER" width="100%">
</picture>

#### Routing
<picture>
  <img src="docs/screenshots/shot4.png" alt="AF.MIXER" width="100%">
</picture>

### Comes with a wide range of instruments and effects. 

#### AF.Mono
Monophonic analog synthesizer with four filter types, pad and morph; 64 presets.
<picture>
  <img src="docs/screenshots/af_mono.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Poly 
Polyphonic analog synthesizer with the models P-5, JP-8, OB-X, JU-60; 130 presets, including 66 factory presets of the Juno-60.
<picture>
  <img src="docs/screenshots/af_poly.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Wave
Wavetable synthesizer with warps, two filters, matrix and wave editor; 120 wavetables, 64 presets.
<picture>
  <img src="docs/screenshots/af_wave.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Pads 
Drum sampler with 64 pads, modulation per pad, slice, record to pad, busses and sound card; 400 one-shots, 48 kits, 24 loops.
<picture>
  <img src="docs/screenshots/af_pads.png" alt="AF.MIXER" width="100%">
</picture>

#### FM.Synth 
8-operator FM synthesizer with free matrix, pad with morph, DX7 import, 193 ROM voices.
<picture>
  <img src="docs/screenshots/fm_synth.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Sampler 
Keyboard sampler with zones from WAV, AIFF, FLAC, MP3, SF2 and SFZ; chops from songs with stems; pitch with time-stretching; sound page with filter, morph pad and modulation; 16 sampled factory presets and 2 factory songs.
<picture>
  <img src="docs/screenshots/af_sampler.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Saw 
Supersaw synthesizer.
<picture>
  <img src="docs/screenshots/supersaw.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.Organ 
Tonewheel organ with Leslie, Vox, Farfisa; 48 presets.
<picture>
  <img src="docs/screenshots/af_organ.png" alt="AF.MIXER" width="100%">
</picture>

#### AF.GMSynth 
General midi synthesizer with 128 instruments and 9 drum kits.
<picture>
  <img src="docs/screenshots/af_gmsynth.png" alt="AF.MIXER" width="100%">
</picture>


| Project part | Description and state |
| --- | --- | 
| `src/AF.Mixer.Dsp` | **AF Keys** (grand piano, upright piano, electric pianos, Clavinet, harpsichord; two layers, 31 sounds), **AF Organ** (tonal wheel with Leslie, Vox, Farfisa; 48 sounds), **AF Mono** (analog mono synth with four filter characters, pad, and morph; 66 sounds), **FM Synth** (8 operators, free matrix, pad with morph, DX7 import, 193 ROM voices), **AF Wave** (wavetable synth with warps, two filters, matrix, and wave editor; 120 wavetables, 64 sounds), **AF Poly** (polyphonic analog synth featuring the P-5, JP-8, OB-X, and JU-60 models; 130 sounds, including 66 factory sounds from the Juno-60), **AF Pads** (drum sampler with 64 pads, modulation per pad, splitting, recording to pads, buses, and sound card; 400 one-shots, 48 kits, 24 loops), **Drum Machine**, **AF Sampler** (zones from WAV, AIFF, FLAC, MP3, SF2, and SFZ; chops from songs with stems; pitch with time stretching; side sound with filter, morph pad, and modulation; 16 sampled factory sounds and 2 factory songs), **Supersaw**, **Arpeggiator**; 16 effects, each with a thumbnail in the signal chain (EQ, compressor with sidechain, gate, de-esser, multiband, limiter, reverb, convolution reverb, delay, chorus, phaser, filter, saturation, overdrive, distortion, guitar/bass amp with cabinet, wah, build-up, sidechain pump, tuner); Analysis: Loudness according to EBU R128/ITU-R BS.1770 with True Peak, correlation, stereo width, FFT spectrum |
| `src/AF.Mixer.Engine` | Tempo map (jumps and ramps) and time signature map for playback, metronome, automation, and plugin transport; Multi-core scheduler with load per audio thread, insert chains, sends, nested group buses, sidechain, latency compensation; automation (five modes), LFO also on instrument controls; pre-computation, freeze, headphone mix; WAV export faster than real time; conversion of old projects; recording with pre-count, pre-roll, and punch; Comping, crossfades, warp with tempo map and markers, stretching and squeezing audio clips in the arranger (four stretch modes); export to WAV, AIFF, FLAC (proprietary encoder), MP3/Ogg/Opus (Windows or ffmpeg), regions, stems, loudness targets per platform |
| `src/AF.Mixer.Model` | `.afmix` project format (JSON): tracks, clips with takes, automation, routing, scenes and launcher slots, song sections, tempo and time signature changes, mix snapshots; reads and writes standard MIDI files |
| `src/AF.Mixer.ViewModels` | Settings, Control Levels by Area, Dock, Inspector, Browser, Command Search, Mix Check, Coach, Smart Doctor, Accompaniment, Editors for All Custom Instruments, Piano Roll, Drum Editor, Clip Launcher, Tempo Track, Export Dialog, MIDI Import/Export, Initial Setup; History and Project Timeline, Master Assistant, Help Center, Playground, Home Page | Built (based on a Toolkit clone), logic tested |
| `src/AF.Mixer.Audio` | NAudio 3: WASAPI (shared or exclusive) and ASIO (duplex); selectable and savable sample rate and buffer size; audio input; MIDI inputs; Windows MP3 encoder; recording sources: additional WASAPI devices, program and system loopback, audio CD (bit-exact reading from the drive) |
| `src/AF.Mixer.App` | WPF Interface: Workspace in UI Direction A, Instrument Window with Layout Mode, Virtual Keyboard, Light/Dark/High Contrast |
| `src/AF.Mixer.PluginHost` | Plugin Sandbox: separate process for each plugin instance, VST3 and CLAP without SDK code, plugin window (Win32), test mode `--scan` |
| `src/AF.Mixer.PluginInterop` / `src/AF.Mixer.Plugins` | Shared memory, control pipe, crash and freeze detection with restart (including state preservation), and plugin folder check |
| `src/AF.Mixer.StemsHost` | Stem separation in the AF Sampler as a separate process: HTDemucs (ONNX) via ONNX Runtime using DirectML (graphics card) or CPU, line-by-line progress, can be canceled, low priority |
| `tests/AF.Mixer.Tests` | Over 1,000 tests (sound, engine, plugins vs. test plugins, sample projects, ViewModels) |
| `tools/AF.Mixer.RenderDemo` | Renders the demo project as WAV files (`--stems` per track); `--audit` measures all factory presets; `--calibrate` generates the level table |
| `installer` | Setup as part of the release build (`AF.Mixer.Installer.targets`: standalone installer, portable ZIP, Inno Setup), `AF.MIXER.iss`, setup images |
| `design/brand` | Icons (SVG), logo, `generate_assets.py` for program and project file icons, as well as setup images |

## How to install

- **Installer** `AF.MIXER-<Version>-setup-x64.exe`: German or English; installs to `%LOCALAPPDATA%\Programs\AF.MIXER` without administrator privileges (in the first dialog, select “For all users”). Optionally, create a desktop icon and associate `.afmix` files. A .NET installation is not required.
- **Portable** `AF.MIXER-<Version>-win-x64-portable.zip`: Unzip and run `AF.Mixer.exe`.
- Uninstalling (Windows Settings → Apps) only removes the program. Settings (`%APPDATA%\AF.MIXER`), diagnostics (`%LOCALAPPDATA%\AF.MIXER\diagnose.txt`), custom sounds, and projects remain.

## Build

Requirements: Windows 11, .NET 10 SDK (Visual Studio 2026 oder `dotnet` CLI). I recommend using Visual Studio 2026 (for example the community edition).

```powershell
dotnet build AF.Mixer.slnx -c Release
dotnet test tests/AF.Mixer.Tests -c Release
dotnet run --project src/AF.Mixer.App -c Release
dotnet run --project tools/AF.Mixer.RenderDemo -c Release -- .\out
```

**Setup:** is created with every **release build** of `AF.Mixer.App` (Visual Studio or `dotnet build -c Release`) in `artifacts\installer`, along with the portable ZIP file. To do this, [Inno Setup](https://jrsoftware.org/isinfo.php) version 6.6 or later must be installed (`winget install --id JRSoftware.InnoSetup -e`), and the environment variable `INNOSETUP_ISCC` must point to `ISCC.exe`; restart Visual Studio after setting it. If it is missing, the build will report the AFMIXER001 warning and will not create a setup file. Debug builds remain unchanged.

```powershell
setx INNOSETUP_ISCC "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"   # einmalig, Pfad anpassen
dotnet build AF.Mixer.slnx -c Release                                   # Programm, ZIP und Setup
dotnet build AF.Mixer.slnx -c Release -p:AfMixerBuildInstaller=false    # ohne Setup
```

The build runs with every release build; the ZIP and setup files are only regenerated if program files, scripts, or images have changed. `-p:AfMixerReadyToRun=false` saves build time, but the program will start up slightly slower.

**Icons und Setup-Bilder** neu erzeugen (nur nach Änderungen am Zeichen; braucht rsvg-convert, ImageMagick und die Schrift Inter, z. B. unter WSL): `python3 design/brand/generate_assets.py`.

In der Anwendung: **F1** zeigt alle Tastenkürzel. Die wichtigsten: **Leertaste** = Wiedergabe/Stopp, **Pos1** = zum Anfang, **Strg+1 … Strg+4** = Arrangement, Mixer, Piano-Roll, Geräte, **Strg+N/O/S** = Neu/Öffnen/Speichern, **Strg+Umschalt+S** = Speichern unter, **Strg+E** = Export, **C** = Metronom, **M** = Spur stumm, **Strg+↑/↓** = Spur wählen, **R** = Aufnahme, **Strg+Z/Strg+Y** = Rückgängig/Wiederholen, **Strg+Mausrad** = Zoom, **Umschalt+Mausrad** = waagerecht blättern. Rechts in der Titelzeile schalten Farbschema und Sprache ohne Neustart um; daneben liegen Audio-Einstellungen und Hilfe.

## Project structure

All comments in source code are german (so far) - because i'm german ;-)

```
design/tokens.json          Design-Tokens (source for Themes/*.xaml)
src/AF.Mixer.Dsp            Sound Generation and Effects (with no dependencies)
src/AF.Mixer.Model          Project Data and File Format
src/AF.Mixer.Engine         Graph, Scheduler, Playback, Export
src/AF.Mixer.ViewModels     ViewModels (without WPF)
src/AF.Mixer.Audio          Audio devices (NAudio, Windows only)
src/AF.Mixer.App            WPF-UI
src/AF.Mixer.PluginHost     Plugin-Sandbox (separate process for each plugin)
src/AF.Mixer.PluginInterop  Shared memory and pipe between AF.MIXER and Sandbox
src/AF.Mixer.Plugins        Plugin Integration, Testing, Browser Data
tests/AF.Mixer.Tests        xUnit-Tests
tools/AF.Mixer.RenderDemo   Offline-Rendering of the demo project
installer                   Setup in Release-Build (Targets, Inno-Setup-Script, Images)
design/brand                Graphics, logo, icon design, and setup images
docs                        Checklist
```

## License

AF.MIXER is free software released under the **GNU General Public License v3.0 or later** (see `LICENSE`). The software is free of charge and may be used for both personal and professional purposes. Music created with AF.MIXER belongs exclusively to its creators.

