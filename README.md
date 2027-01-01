<p align="center">
  <img src="design/brand/af-mixer-hero.png" alt="AF.MIXER – the free, open-source digital audio workstation for Windows" width="100%">
</p>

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

**17 built-in instruments** (synthesizers, keyboards, organ, drums, samplers) and **22 effects** are available for creating music, all with a big bunch of presets and loops. ARA, VST3 and CLAP plugins are also supported as instruments or effects.

Real recorded instruments can be added with one click: during setup or later under Settings › Sample library, AF.MIXER downloads packages of the free [Versilian Community Sample Library](https://github.com/sgossner/VCSL) (CC0) – pianos and harpsichord, mallets and bells, orchestral and world instruments for the AF Sampler, an acoustic kit and world percussion for AF Pads (about 2.2 GB in total, each package on its own).

Input via MIDI controller including MIDI learn for mappings.

The **visualizer** shows the music as moving pictures in 39 styles and exports songs as Full HD videos. **30 example songs** in many genres show what is possible – open them from the start page, play them and take them apart.

## Screenshots

<a href="docs/screenshots/shot1.png"><img src="docs/screenshots/shot1.png" alt="AF.MIXER – arrangement" width="100%"></a>
<p align="center"><sub><b>Arrangement</b> – tracks, clips, mixer and virtual keyboard in one window. Click any picture for full size.</sub></p>

### Workspace

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/mixer.png"><img src="docs/screenshots/mixer.png" alt="Mixer" width="100%"></a>
      <br><b>Mixer</b><br><sub>Channel strips with inserts, sends and meters, loudness and mix check on the right.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/shot2.png"><img src="docs/screenshots/shot2.png" alt="Light mode" width="100%"></a>
      <br><b>Light mode</b><br><sub>Every view also comes in a light theme – here the mixer with the effect chain.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/shot3.png"><img src="docs/screenshots/shot3.png" alt="Automation" width="100%"></a>
      <br><b>Automation</b><br><sub>Automation lanes for every parameter, five automation modes.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/automation.png"><img src="docs/screenshots/automation.png" alt="Automation in the arrangement" width="100%"></a>
      <br><b>Automation in the arrangement</b><br><sub>Curves drawn directly over the clips, parameter list of the selected instrument.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/shot4.png"><img src="docs/screenshots/shot4.png" alt="Routing" width="100%"></a>
      <br><b>Routing</b><br><sub>Signal flow from tracks through groups and effects to the outputs.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/launchpad.png"><img src="docs/screenshots/launchpad.png" alt="Clip launcher" width="100%"></a>
      <br><b>Clip launcher</b><br><sub>Scenes and slots for live arranging next to the timeline.</sub>
    </td>
  </tr>
  <tr>
    <td colspan="2" valign="top">
      <a href="docs/screenshots/af_rondo.png"><img src="docs/screenshots/af_rondo.png" alt="AF Rondo ring sequencer" width="100%"></a>
      <br><b>AF Rondo</b><br><sub>Ring sequencer as a clip type: rings with their own step counts, chords taken from the song, rules written as sentences, variations with a family tree and a preview of what sounds next; for melodies, basses, chords and drums.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/playground.png"><img src="docs/screenshots/playground.png" alt="Playground" width="100%"></a>
      <br><b>Playground</b><br><sub>A stage for jamming: every sound is a body with its own loops, the energy fader builds up and drops, scenes and recordings go straight into the song.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/beginner.png"><img src="docs/screenshots/beginner.png" alt="Beginner level with coach" width="100%"></a>
      <br><b>Beginner level with coach</b><br><sub>Fewer controls and a coach that guides through the first song.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/startup.png"><img src="docs/screenshots/startup.png" alt="Start page" width="100%"></a>
      <br><b>Start page</b><br><sub>Start from a template, a style or a recent project.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/master_assistent.png"><img src="docs/screenshots/master_assistent.png" alt="Master assistant" width="100%"></a>
      <br><b>Master assistant</b><br><sub>Masters a song for Spotify, YouTube, CD and more – optionally with a reference track.</sub>
    </td>
  </tr>
</table>

### Instruments

A wide range of built-in instruments and effects – all with plenty of presets and loops.

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_keys.png"><img src="docs/screenshots/af_keys.png" alt="AF.Keys" width="100%"></a>
      <br><b>AF.Keys</b><br><sub>Grand and upright piano, electric pianos, Clavinet and harpsichord, two layers; 31 presets.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/drum_machine.png"><img src="docs/screenshots/drum_machine.png" alt="Drum machine" width="100%"></a>
      <br><b>Drum machine</b><br><sub>Synthesized drums that are ready to play, here in the drum editor with groove templates.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_rack.png"><img src="docs/screenshots/af_rack.png" alt="AF.Rack" width="100%"></a>
      <br><b>AF.Rack</b><br><sub>Modular synthesizer: patch modules with cables, sequencers incl. a matrix sequencer, voice and vocoder; 45 patches.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_mono.png"><img src="docs/screenshots/af_mono.png" alt="AF.Mono" width="100%"></a>
      <br><b>AF.Mono</b><br><sub>Monophonic analog synthesizer with four filter types, pad, morph and a vocoder that can follow the sung pitch; 76 presets.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_poly.png"><img src="docs/screenshots/af_poly.png" alt="AF.Poly" width="100%"></a>
      <br><b>AF.Poly</b><br><sub>Polyphonic analog synthesizer with the models P-5, JP-8, OB-X, JU-60 and a vocoder; 144 presets, including 66 factory presets of the Juno-60.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_wave.png"><img src="docs/screenshots/af_wave.png" alt="AF.Wave" width="100%"></a>
      <br><b>AF.Wave</b><br><sub>Wavetable synthesizer with warps, two filters, matrix and wave editor; 120 wavetables, 64 presets.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/fm_synth.png"><img src="docs/screenshots/fm_synth.png" alt="FM.Synth" width="100%"></a>
      <br><b>FM.Synth</b><br><sub>8-operator FM synthesizer with free matrix, pad with morph, DX7 import, 193 ROM voices.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/supersaw.png"><img src="docs/screenshots/supersaw.png" alt="AF.Saw" width="100%"></a>
      <br><b>AF.Saw</b><br><sub>Supersaw synthesizer with two saw stacks, gate and pump.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_pads.png"><img src="docs/screenshots/af_pads.png" alt="AF.Pads" width="100%"></a>
      <br><b>AF.Pads</b><br><sub>Drum sampler with 64 pads, modulation per pad, slice, record to pad, busses and sound card; 400 one-shots, 48 kits, 24 loops.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_sampler.png"><img src="docs/screenshots/af_sampler.png" alt="AF.Sampler" width="100%"></a>
      <br><b>AF.Sampler</b><br><sub>Keyboard sampler with zones from WAV, AIFF, FLAC, MP3, SF2 and SFZ; chops from songs with stems; time-stretching; 16 sampled presets.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_organ.png"><img src="docs/screenshots/af_organ.png" alt="AF.Organ" width="100%"></a>
      <br><b>AF.Organ</b><br><sub>Tonewheel organ with Leslie, Vox, Farfisa; 48 presets.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_gmsynth.png"><img src="docs/screenshots/af_gmsynth.png" alt="AF.GMSynth" width="100%"></a>
      <br><b>AF.GMSynth</b><br><sub>General MIDI synthesizer with 128 instruments and 9 drum kits.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_swarm.png"><img src="docs/screenshots/af_swarm.png" alt="AF.Swarm" width="100%"></a>
      <br><b>AF.Swarm</b><br><sub>up to 64 voices that fly from chord to chord in time with the song, on a stage that shows every voice; six main controls from pure chord to chaos and from 3 voices to 64; 37 presets.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/vocoder.png"><img src="docs/screenshots/vocoder.png" alt="Vocoder" width="100%"></a>
      <br><b>Vocoder</b><br><sub>In AF.Poly, AF.Mono and AF.Rack and as an effect on every track: 8 to 40 bands, driven by a typed phrase, another track, the microphone or an audio file.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_materia.png"><img src="docs/screenshots/af_materia.png" alt="AF.Materia" width="100%"></a>
      <br><b>AF.Materia</b><br><sub>Physical modelling synthesizer: two coupled bodies (strings, bars, plates, bells and more) with materials from rubber to steel, struck or bowed; 64 presets.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_vector.png"><img src="docs/screenshots/af_vector.png" alt="AF.Vector" width="100%"></a>
      <br><b>AF.Vector</b><br><sub>Vector synthesizer with a sound map: up to eight sources, and every note travels between them along drawn or tempo-synced paths; 64 presets.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_nebula.png"><img src="docs/screenshots/af_nebula.png" alt="AF.Nebula" width="100%"></a>
      <br><b>AF.Nebula</b><br><sub>Granular synthesizer: up to four clouds of grains from factory recordings, your own audio, other tracks or live input; 64 presets.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/af_prisma.png"><img src="docs/screenshots/af_prisma.png" alt="AF.Prisma" width="100%"></a>
      <br><b>AF.Prisma</b><br><sub>Spectral synthesizer: splits two sounds into up to 512 partials per voice and morphs one into the other – pitch, colour, motion and noise; 64 presets.</sub>
    </td>
  </tr>
</table>

### Effects

22 effects, each with its own live display and presets: EQ, filter, wah · compressor, multiband compressor, gate, de-esser, limiter · chorus/flanger, phaser, tremolo/auto-pan · saturation, overdrive, distortion, amp with cabinet · reverb, convolution reverb, delay · build-up, sidechain pump · vocoder · tuner. MIDI effects come on top: arpeggiator, chords and scales, humanizer and groove.

### Visualizer

Turns the music into moving pictures while it plays: 39 styles that react to notes, beats and spectrum, with a choice of colour palettes – in the main window, in a window of its own or full screen. Title, artist and album can be faded in with animations. **Export as video** saves the song as an MP4 in Full HD (30 or 60 frames per second), ready for YouTube.

<a href="docs/screenshots/visualizer.jpg"><img src="docs/screenshots/visualizer.jpg" alt="Visualizer in the main window" width="100%"></a>
<p align="center"><sub><b>Visualizer</b> – pick a style, colours and strength; the picture follows the song.</sub></p>

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/visualizer_android.jpg"><img src="docs/screenshots/visualizer_android.jpg" alt="Android" width="100%"></a>
      <br><b>Android</b><br><sub>Sound drifts from her headphones as veils of light, bass hits send out pressure waves.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/visualizer_racer.jpg"><img src="docs/screenshots/visualizer_racer.jpg" alt="Neon racer" width="100%"></a>
      <br><b>Neon racer</b><br><sub>Notes come along the road, every bass hit is a gate, the towers show the spectrum.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/visualizer_blaster.jpg"><img src="docs/screenshots/visualizer_blaster.jpg" alt="Neon blaster" width="100%"></a>
      <br><b>Neon blaster</b><br><sub>A boombox made of bent neon tubes with pumping speakers.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/visualizer_video.jpg"><img src="docs/screenshots/visualizer_video.jpg" alt="Song as video" width="100%"></a>
      <br><b>Song as video</b><br><sub>Export the whole song or a part of it as a video, in the background while you keep working.</sub>
    </td>
  </tr>
  <tr>
    <td colspan="2" valign="top">
      <a href="docs/screenshots/visualizer_styles.jpg"><img src="docs/screenshots/visualizer_styles.jpg" alt="More styles" width="100%"></a>
      <br><b>More styles</b><br><sub>Neon keys, cassette, stick figures, deep sea, pixel hero, record, marble run, fireworks, sound ridges – and many others.</sub>
    </td>
  </tr>
</table>

## Features by component

| Project part | Description and state |
| --- | --- | 
| `src/AF.Mixer.Dsp` | **AF Keys** (grand piano, upright piano, electric pianos, Clavinet, harpsichord; two layers, 31 sounds), **AF Organ** (tonal wheel with Leslie, Vox, Farfisa; 48 sounds), **AF Mono** (analog mono synth with four filter characters, pad, morph and vocoder; 76 sounds), **FM Synth** (8 operators, free matrix, pad with morph, DX7 import, 193 ROM voices), **AF Wave** (wavetable synth with warps, two filters, matrix, and wave editor; 120 wavetables, 64 sounds), **AF Poly** (polyphonic analog synth featuring the P-5, JP-8, OB-X, and JU-60 models and a vocoder; 144 sounds, including 66 factory sounds from the Juno-60), **AF Pads** (drum sampler with 64 pads, modulation per pad, splitting, recording to pads, buses, and sound card; 400 one-shots, 48 kits, 24 loops), **Drum Machine**, **AF Sampler** (zones from WAV, AIFF, FLAC, MP3, SF2, and SFZ; chops from songs with stems; pitch with time stretching; side sound with filter, morph pad, and modulation; 16 sampled factory sounds and 2 factory songs), **Supersaw**, **AF Materia** (physical modelling synth: two coupled bodies with eight shapes, material from rubber to steel, strike and friction, up to 96 partials each; 64 sounds), **AF Vector** (vector synth with a sound map: up to eight wavetable, FM, noise, or recorded sources, notes travel along drawn or tempo-synced paths, three ways to blend including spectral merging; 64 sounds), **AF Nebula** (granular synth: up to four clouds of grains from factory recordings, your own audio, other tracks, or live input; phase-locked tuning, formant preservation, recordings ordered by time or by timbre; 64 sounds), **AF Prisma** (spectral synth: two sounds split into up to 512 partials per voice, true morphing of pitch, colour, motion, and noise, partials that snap to scale or chord, vertical and hand-drawn filters, live input; 64 sounds), **AF Swarm** (up to 64 voices that fly from chord to chord; 37 sounds), **AF.Rack** (modular synth with cables; 45 patches), **AF GMSynth** (General MIDI, 128 instruments and 9 drum kits), **Arpeggiator**; 22 effects, each with a thumbnail in the signal chain (EQ, compressor with sidechain, gate, de-esser, multiband, limiter, reverb, convolution reverb, delay, chorus/flanger, phaser, tremolo/auto-pan, filter, saturation, overdrive, distortion, guitar/bass amp with cabinet, wah, vocoder, build-up, sidechain pump, tuner); Analysis: Loudness according to EBU R128/ITU-R BS.1770 with True Peak, correlation, stereo width, FFT spectrum |
| `src/AF.Mixer.Engine` | Tempo map (jumps and ramps) and time signature map for playback, metronome, automation, and plugin transport; Multi-core scheduler with load per audio thread, insert chains, sends, nested group buses, sidechain, latency compensation; automation (five modes), LFO also on instrument controls; pre-computation, freeze, headphone mix; WAV export faster than real time; conversion of old projects; recording with pre-count, pre-roll, and punch; Comping, crossfades, warp with tempo map and markers, stretching and squeezing audio clips in the arranger (four stretch modes); export to WAV, AIFF, FLAC (proprietary encoder), MP3/Ogg/Opus (Windows or ffmpeg), regions, stems, loudness targets per platform |
| `src/AF.Mixer.Visuals` | Visualizer: 39 styles, colour palettes and text animations, drawn independently of the user interface for the live view, full screen, and video export |
| `src/AF.Mixer.Model` | `.afmix` project format (JSON): tracks, clips with takes, automation, routing, scenes and launcher slots, song sections, tempo and time signature changes, mix snapshots; reads and writes standard MIDI files |
| `src/AF.Mixer.ViewModels` | Settings, Control Levels by Area, Dock, Inspector, Browser, Command Search, Mix Check, Coach, Smart Doctor, Accompaniment, Editors for All Custom Instruments, Piano Roll, Drum Editor, Ring Sequencer AF Rondo, Clip Launcher, Tempo Track, Export Dialog, MIDI Import/Export, Initial Setup; History and Project Timeline, Master Assistant, Help Center, Home Page | Built (based on a Toolkit clone), logic tested |
| `src/AF.Mixer.Audio` | NAudio 3: WASAPI (shared or exclusive) and ASIO (duplex); selectable and savable sample rate and buffer size; audio input; MIDI inputs; Windows MP3 encoder; recording sources: additional WASAPI devices, program and system loopback, audio CD (bit-exact reading from the drive) |
| `src/AF.Mixer.App` | WPF Interface: Workspace in UI Direction A, Instrument Window with Layout Mode, Virtual Keyboard, Light/Dark/High Contrast |
| `src/AF.Mixer.PluginHost` | Plugin Sandbox: separate process for each plugin instance, VST3 and CLAP without SDK code, plugin window (Win32), test mode `--scan` |
| `src/AF.Mixer.PluginInterop` / `src/AF.Mixer.Plugins` | Shared memory, control pipe, crash and freeze detection with restart (including state preservation), and plugin folder check |
| `src/AF.Mixer.StemsHost` | Stem separation in the AF Sampler as a separate process: HTDemucs (ONNX) via ONNX Runtime using DirectML (graphics card) or CPU, line-by-line progress, can be canceled, low priority |
| `tests/AF.Mixer.Tests` | Over 2,000 tests (sound, engine, plugins vs. test plugins, sample projects, ViewModels) |
| `tools/AF.Mixer.RenderDemo` | Renders the demo project as WAV files (`--stems` per track); `--audit` measures all factory presets; `--calibrate` generates the level table |
| `installer` | Setup as part of the release build (`AF.Mixer.Installer.targets`: standalone installer, portable ZIP, Inno Setup), `AF.MIXER.iss`, setup images |
| `design/brand` | Icons (SVG), logo, `generate_assets.py` for program and project file icons, as well as setup images |

## How to install

- **Installer** `AF.MIXER-<Version>-setup-x64.exe`: German or English; installs to `%LOCALAPPDATA%\Programs\AF.MIXER` without administrator privileges (in the first dialog, select “For all users”). Optionally, create a desktop icon and associate `.afmix` files. A .NET installation is not required.
- **Portable** `AF.MIXER-<Version>-win-x64-portable.zip`: Unzip and run `AF.Mixer.exe`.
- **Linux** (branch `avalonia-linux`): `.deb` package or `tar.gz` with `install.sh`, see [docs/LINUX.md](docs/LINUX.md).
- **macOS** (branch `avalonia-macos`): `.dmg` for Apple silicon and Intel, see [docs/MACOS.md](docs/MACOS.md).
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
src/AF.Mixer.Visuals        Visualizer (styles, colours, text)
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

