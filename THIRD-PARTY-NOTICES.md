# Third-party components / Fremdkomponenten

AF.MIXER is licensed under GPL-3.0-or-later. Every dependency must use a GPLv3-compatible license.
Jede Abhängigkeit muss eine GPLv3-kompatible Lizenz haben.

| Component | Version | License | Used in | Purpose |
| --- | --- | --- | --- | --- |
| .NET runtime and libraries | 10.0 | MIT | all | Runtime |
| NAudio | 3.3.0 | MIT | AF.Mixer.Audio | WASAPI audio output |
| System.Speech | 10.0.16 | MIT | AF.Mixer.Audio | Speaks typed phrases with the voices installed in Windows (vocoder) |
| CommunityToolkit.Mvvm | 8.4.0 | MIT | AF.Mixer.ViewModels | MVVM base classes and commands |
| Microsoft.ML.OnnxRuntime.DirectML | 1.24.4 | MIT | AF.Mixer.StemsHost | Stem separation of AF Sampler (DirectML GPU or CPU) |
| Microsoft.ML.OnnxRuntime | 1.24.4 | MIT | AF.Mixer.StemsHost (Linux) | Stem separation on the CPU |
| Tmds.DBus.Protocol | 0.94.1 | MIT | AF.Mixer.Audio.Linux | Real-time priority and keep-awake over D-Bus |
| xunit | 2.9.3 | Apache-2.0 | tests only | Unit tests |
| xunit.runner.visualstudio | 3.0.2 | Apache-2.0 | tests only | Test runner |
| Microsoft.NET.Test.Sdk | 17.13.0 | MIT | tests only | Test host |
| CLAP headers (free-audio/clap) | 1.2.x (a47f6ba) | MIT | third_party/clap, tests only | Reference for the CLAP ABI, test plug-in |
| VST3 pluginterfaces (Steinberg) | 3.8 (4f547e8) | MIT | third_party/vst3, tests only | Reference for the VST3 ABI, test plug-in |

Fonts referenced by the UI (installed separately in this stage, embedded in a later stage):
Inter and JetBrains Mono, both SIL Open Font License 1.1.

The plug-in host (AF.Mixer.PluginHost) implements the VST3 and CLAP interfaces in C# and does not link any SDK code;
the headers are only used to verify the binary layout and to build the test plug-ins.

The built-in phrases for the vocoders (`src/AF.Mixer.Dsp/Vocoder/Voices`) are our own sentences, spoken with eSpeak NG
(GPL-3.0) by `tools/voices/erzeuge-stimmen.py`; eSpeak NG itself is not distributed.

Optional external programs (not distributed, started as separate processes if the user has them):
ffmpeg (LGPL/GPL) for Ogg Vorbis, Opus and – without the Windows encoder – MP3 export.
MP3 export otherwise uses the Media Foundation encoder that ships with Windows. FLAC and AIFF are written by AF.MIXER itself.

Reference data for the Juno-60 model of AF Poly (no code or audio from these projects is distributed):
slider values of the 56 factory patches of bank A from junox (pendragon-andyh/junox, 0b5ed92, GPL-3.0) –
entered as preset settings in `PolyFactoryPresets.Juno60.cs`; measurement recordings of a real Juno-60 from
pendragon-andyh/Juno60 (beab865, MIT) – used only to calibrate `Juno60Calibration`.

Stem separation models (not distributed): AF Sampler downloads an ONNX model only when the user asks for it, shows its
origin and license note first, and verifies size and SHA-256 against the Hugging Face file list. Offered:
HTDemucs v4 and HTDemucs FT (Meta, Demucs v4; ONNX export by StemSplit, StemSplitio/htdemucs-onnx and
StemSplitio/htdemucs-ft-onnx). The Demucs code is MIT; the weights are labelled MIT on Hugging Face, while the author
earlier described them as provided for research purposes (see https://huggingface.co/adefossez/HTDemucs/discussions/1).
Users can instead choose any compatible ONNX file of their own.

Sample library (not distributed): AF.MIXER downloads packages of the Versilian Community Sample Library (VCSL,
Versilian Studios LLC, https://github.com/sgossner/VCSL, CC0 1.0 / public domain) only when the user asks for it
(first-run setup or Settings › Sample library), from a fixed commit of the repository, and verifies every file against
its Git blob checksum. The sounds of the AF Sampler (VCSL Keys, VCSL Mallets, VCSL Orchestral & World) and the AF Pads
kits „Acoustic Kit (VCSL)“ and „World Percussion (VCSL)“ use these files.

ARA (Audio Random Access): AF.Mixer.PluginHost talks to ARA plug-ins through its own C# declarations of the interface
structures and constants defined in ARA_API (Celemony Software GmbH, https://github.com/Celemony/ARA_API, Apache-2.0).
No source or binary of the ARA SDK is distributed. ARA is a trademark of Celemony Software GmbH.

AF GMSynth:
NVorbis (Andrew Ward, https://github.com/NVorbis/NVorbis, MIT) decodes the Ogg Vorbis samples of compressed sound banks
(.sf3). The bundled sound bank `Sounds/GM/FluidR3Mono_GM.sf3` is the General MIDI SoundFont that shipped with
MuseScore 3.2 (MIT): Fluid (R3) by Frank Wen, Copyright (c) 2000-2002, 2008; mono conversion (FluidR3Mono) by Michael
Cowgill, Copyright (c) 2014-17; adaptation by S. Christian Collins, Copyright (c) 2018; Temple Blocks by Ethan Winer,
Copyright (c) 2002; Drumline Percussion by Michael Schorsch, Copyright (c) 2016. The full text is next to the file
(`FluidR3Mono_License.md`). The sound set that ships with Windows (`gm.dls`, sounds licensed by Microsoft from Roland)
is not distributed: AF.MIXER only reads it from the Windows folder of the user's own installation.
AF Nebula also renders its factory recordings of real instruments from this bundled bank.
SoundFont is a registered trademark of Creative Technology Ltd.

User interface:
Avalonia (AvaloniaUI OÜ and contributors, https://github.com/AvaloniaUI/Avalonia, MIT) draws the windows and controls. It
brings SkiaSharp and HarfBuzzSharp (https://github.com/mono/SkiaSharp, MIT), HarfBuzz (https://github.com/harfbuzz/harfbuzz,
MIT-style "Old MIT") and ANGLE (The ANGLE Project Authors, https://chromium.googlesource.com/angle/angle, BSD-3-Clause).

Visualizer:
SkiaSharp (.NET Foundation and contributors, https://github.com/mono/SkiaSharp, MIT) draws the pictures; it contains Skia
(Google LLC, https://skia.org, BSD-3-Clause). The style "Type poster" uses the typeface Anton (Copyright 2020 The Anton
Project Authors, https://github.com/googlefonts/AntonFont, SIL Open Font License 1.1; full text in
src/AF.Mixer.Visuals/Fonts/Anton-OFL.txt).

The visualizer's text overlays use these typefaces, all under the SIL Open Font License 1.1 (full texts next to the fonts
in src/AF.Mixer.Visuals/Fonts): Inter (Copyright 2020 The Inter Project Authors, https://github.com/rsms/inter; bold
instance, subset), Caveat (Copyright 2014 The Caveat Project Authors, https://github.com/googlefonts/caveat; bold
instance, subset), Monoton (Copyright 2011 Vernon Adams), Press Start 2P (Copyright 2012 The Press Start 2P Project
Authors) and "AF Elegant", a renamed bold subset of Playfair Display (Copyright 2017 The Playfair Display Project
Authors, https://github.com/clauseggers/Playfair-Display).

The graffiti in the visualizer style "Breakdance" is built from the typeface Sedgwick Ave Display (Copyright 2017 The Sedgwick
Ave Project Authors, https://github.com/googlefonts/sedgwickave, SIL Open Font License 1.1, subset; full text in
src/AF.Mixer.Visuals/Fonts/Graffiti-OFL.txt).

The visualizer style "Android" shows a head rendered for AF.MIXER (scene in tools/android-portrait). Its face is shaped from
the MakeHuman base mesh and targets (http://www.makehumancommunity.org, CC0 1.0 / public domain).

Planned (later stages): Signalsmith Stretch (MIT).

Linux version:
The fonts in `src/AF.Mixer.App/Assets/Fonts` are built by `tools/linux/build_fonts.py`; the license texts are next to them.
AF Sans is Selawik (Microsoft, SIL Open Font License 1.1) with additional characters from DejaVu Sans (Bitstream Vera /
DejaVu license). AF Mono is Cascadia Mono (Microsoft, SIL Open Font License 1.1). AF Symbols contains symbols from Fluent UI
System Icons (Microsoft, MIT).
libpulse, libasound, libjack, libsndfile, libX11, libEGL, ffmpeg and espeak-ng are not distributed; the versions installed on
the system are loaded at run time.

macOS version:
LAME 3.100 (https://lame.sourceforge.io, LGPL-2.0-or-later) writes MP3 files. It ships as the separate library
`libmp3lame.dylib`, built from the unchanged source (without the decoder) by `installer/macos/build-lame.sh`, and can be replaced.
On Macs with Intel processors ONNX Runtime 1.23.2 (MIT) is used, the last version for them. The fonts are those of the Linux version.
