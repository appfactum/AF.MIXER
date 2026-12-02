using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Stil des Begleitmusikers.</summary>
public enum AccompanimentStyle
{
    /// <summary>Pop.</summary>
    Pop,

    /// <summary>Rock.</summary>
    Rock,

    /// <summary>Ballade.</summary>
    Ballad,

    /// <summary>Funk.</summary>
    Funk,

    /// <summary>EDM.</summary>
    Edm,

    /// <summary>Hip-Hop.</summary>
    HipHop,

    /// <summary>Jazz.</summary>
    Jazz,
}

/// <summary>Mitspieler.</summary>
public enum AccompanistPart
{
    /// <summary>Schlagzeug.</summary>
    Drums,

    /// <summary>Bass.</summary>
    Bass,

    /// <summary>Tasten (Klavier, E-Piano, Orgel, Pluck).</summary>
    Keys,

    /// <summary>Fläche.</summary>
    Pad,
}

/// <summary>Ein Abschnitt, den der Begleitmusiker spielt, mit Intensität 0 … 1.</summary>
/// <param name="StartBeat">Beginn.</param>
/// <param name="LengthBeats">Länge.</param>
/// <param name="KindKey">Art („verse“, „chorus“ …).</param>
/// <param name="Intensity">Intensität.</param>
public sealed record AccompanimentSection(double StartBeat, double LengthBeats, string KindKey, double Intensity);

/// <summary>Eine erzeugte Spur.</summary>
/// <param name="Part">Rolle.</param>
/// <param name="Track">Spur mit Clips (ein Clip je Abschnitt).</param>
public sealed record AccompanimentTrack(AccompanistPart Part, TrackDefinition Track);

/// <summary>
/// Der Begleitmusiker: spielt aus Tonart, Taktart, Akkorden je Takt und Song-Abschnitten Schlagzeug, Bass, Tasten und
/// Fläche im gewählten Stil – als normale MIDI-Clips mit den eingebauten Instrumenten. Gleicher Startwert = gleiches
/// Ergebnis; „Neu würfeln“ ändert Kleinigkeiten (Betonung, Füller, Lage, Variationen).
/// </summary>
public static class AccompanimentGenerator
{
    private const int Kick = 36;
    private const int Rim = 37;
    private const int Snare = 38;
    private const int Clap = 39;
    private const int LowTom = 41;
    private const int ClosedHat = 42;
    private const int MidTom = 45;
    private const int OpenHat = 46;
    private const int HighTom = 48;

    private static readonly double[] FunkStabs = [0.5, 1.25, 1.75, 2.5, 3.25];

    /// <summary>Intensität je Abschnittsart (Vorgabe).</summary>
    public static double DefaultIntensity(string kindKey) => kindKey switch
    {
        "intro" => 0.4,
        "verse" => 0.6,
        "prechorus" => 0.75,
        "chorus" => 1.0,
        "drop" => 1.0,
        "bridge" => 0.5,
        "breakdown" => 0.3,
        "outro" => 0.4,
        _ => 0.7,
    };

    /// <summary>Abschnitte des Projekts; ohne Abschnitte ein Abschnitt über den Song (mindestens 8 Takte).</summary>
    public static List<AccompanimentSection> SectionsOf(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (project.Sections.Count > 0)
        {
            return [.. project.Sections.OrderBy(section => section.StartBeat).Select(section => new AccompanimentSection(section.StartBeat, section.LengthBeats, section.KindKey, DefaultIntensity(section.KindKey)))];
        }

        double beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        double length = Math.Max(8 * beatsPerBar, Math.Ceiling(OwnMaterialLength(project) / beatsPerBar) * beatsPerBar);
        return [new AccompanimentSection(0, length, "section", 0.7)];
    }

    /// <summary>
    /// Akkorde je Takt aus den eigenen Spuren (ohne Schlagzeug und ohne frühere Begleitung). Takte ohne erkannten Akkord
    /// bekommen den Akkord der bekannten Folge (Dur I–V–vi–IV, Moll i–VI–III–VII) – bzw. halten den vorigen Akkord.
    /// </summary>
    /// <returns>Akkorde je Takt und Anzahl der erkannten Takte.</returns>
    public static (Chord[] Chords, int DetectedBars) ChordsPerBar(ProjectDocument project, int barCount)
    {
        ArgumentNullException.ThrowIfNull(project);
        double beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        Chord?[] detected = new Chord?[barCount];
        int detectedCount = 0;
        for (int bar = 0; bar < barCount; bar++)
        {
            double start = bar * beatsPerBar;
            double end = start + beatsPerBar;
            List<int> sounding = [];
            foreach (TrackDefinition track in project.Tracks.Where(track => !track.IsDrumTrack() && track.InstrumentKind != InstrumentKind.Audio && track.AccompanistPart.Length == 0))
            {
                foreach (MidiClipDefinition clip in track.Clips)
                {
                    foreach (NoteDefinition note in clip.Notes)
                    {
                        double noteStart = clip.StartBeat + note.StartBeat;
                        if (note.StartBeat < clip.LengthBeats && noteStart < end && noteStart + note.LengthBeats > start)
                        {
                            sounding.Add(note.NoteNumber);
                        }
                    }
                }
            }

            detected[bar] = ChordTheory.Detect(sounding, project.KeyRootPitchClass, project.KeyIsMinor);
            if (detected[bar] is not null)
            {
                detectedCount++;
            }
        }

        IReadOnlyList<Chord> progression = ChordTheory.SuggestProgression(project.KeyRootPitchClass, project.KeyIsMinor);
        Chord[] chords = new Chord[barCount];
        for (int bar = 0; bar < barCount; bar++)
        {
            chords[bar] = detected[bar] ?? (detectedCount > 0 && bar > 0 ? chords[bar - 1] : progression[bar % progression.Count]);
        }

        return (chords, detectedCount);
    }

    /// <summary>
    /// Instrument, Preset, Farbe und Fader je Rolle und Stil. Die Werksklänge sind pegelabgeglichen
    /// (<see cref="Engine.Playback.InstrumentLevelCalibration"/>), daher hängt der Fader nur von der Rolle ab:
    /// Schlagzeug und Bass vorn, Tasten etwas dahinter, Fläche im Hintergrund.
    /// </summary>
    public static (InstrumentKind Kind, string Preset, string Color, double VolumeDecibels) SoundFor(AccompanistPart part, AccompanimentStyle style) => part switch
    {
        AccompanistPart.Drums => (InstrumentKind.DrumMachine, style switch
        {
            AccompanimentStyle.HipHop => DrumKitPresets.DeepTrap.Identifier,
            AccompanimentStyle.Edm or AccompanimentStyle.Funk => DrumKitPresets.PunchyClub.Identifier,
            _ => DrumKitPresets.ClassicAnalog.Identifier,
        }, "track-red", -6.0),
        AccompanistPart.Bass => (InstrumentKind.MonoSynth, style switch
        {
            AccompanimentStyle.HipHop => MonoSynthPresets.SineSub.Identifier,
            AccompanimentStyle.Edm or AccompanimentStyle.Funk => MonoSynthPresets.AcidBass.Identifier,
            _ => MonoSynthPresets.WarmBass.Identifier,
        }, "track-green", -6.0),
        AccompanistPart.Keys => style switch
        {
            AccompanimentStyle.Rock => (InstrumentKind.Organ, OrganPresets.FullGospel.Identifier, "track-amber", -10.0),
            AccompanimentStyle.Funk or AccompanimentStyle.HipHop => (InstrumentKind.Keys, AfKeysPresets.ClassicTine.Identifier, "track-teal", -9.0),
            AccompanimentStyle.Edm => (InstrumentKind.Supersaw, SawPresets.PluckIdentifier, "track-violet", -10.0),
            AccompanimentStyle.Ballad => (InstrumentKind.Keys, AfKeysPresets.ConcertGrand.Identifier, "track-blue", -8.0),
            _ => (InstrumentKind.Keys, AfKeysPresets.BrightPop.Identifier, "track-blue", -9.0),
        },
        _ => style is AccompanimentStyle.Edm or AccompanimentStyle.Pop
            ? (InstrumentKind.Supersaw, SawPresets.HugePadIdentifier, "track-violet", -13.0)
            : (InstrumentKind.FmSynth, FmPresets.GlassPad.Identifier, "track-violet", -13.0),
    };

    /// <summary>Erzeugt die Spuren der gewählten Mitspieler.</summary>
    public static List<AccompanimentTrack> Generate(
        ProjectDocument project,
        AccompanimentStyle style,
        IReadOnlyCollection<AccompanistPart> parts,
        IReadOnlyList<AccompanimentSection> sections,
        int seed,
        Func<AccompanistPart, string> trackName)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(trackName);
        int beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        double songEnd = sections.Count == 0 ? 0 : sections.Max(section => section.StartBeat + section.LengthBeats);
        int barCount = Math.Max(1, (int)Math.Ceiling(songEnd / beatsPerBar));
        (Chord[] chords, _) = ChordsPerBar(project, barCount);
        List<AccompanimentTrack> result = [];
        foreach (AccompanistPart part in Enum.GetValues<AccompanistPart>().Where(parts.Contains))
        {
            (InstrumentKind kind, string preset, string color, double volume) = SoundFor(part, style);
            TrackDefinition track = new()
            {
                Name = trackName(part),
                InstrumentKind = kind,
                PresetIdentifier = preset,
                ColorToken = color,
                VolumeDecibels = volume,
                AccompanistPart = part.ToString().ToLowerInvariant(),
            };
            Random random = new(seed * 31 + (int)part);
            foreach (AccompanimentSection section in sections)
            {
                if (section.LengthBeats <= 0 || IsSilent(part, style, section.Intensity))
                {
                    continue;
                }

                MidiClipDefinition clip = new() { Name = track.Name, StartBeat = section.StartBeat, LengthBeats = section.LengthBeats };
                int firstBar = (int)Math.Floor(section.StartBeat / beatsPerBar);
                int sectionBars = Math.Max(1, (int)Math.Round(section.LengthBeats / beatsPerBar));
                for (int barIndex = 0; barIndex < sectionBars; barIndex++)
                {
                    int bar = Math.Min(firstBar + barIndex, chords.Length - 1);
                    Chord chord = chords[bar];
                    Chord next = chords[Math.Min(bar + 1, chords.Length - 1)];
                    bool isLastBar = barIndex == sectionBars - 1;
                    double offset = barIndex * beatsPerBar;
                    List<NoteDefinition> notes = part switch
                    {
                        AccompanistPart.Drums => DrumBar(style, section.Intensity, beatsPerBar, isLastBar, barIndex == 0, random),
                        AccompanistPart.Bass => BassBar(style, section.Intensity, beatsPerBar, chord, next, project.KeyRootPitchClass, project.KeyIsMinor, random),
                        AccompanistPart.Keys => KeysBar(style, section.Intensity, beatsPerBar, chord, random),
                        _ => PadBar(beatsPerBar, chord, section.Intensity),
                    };
                    foreach (NoteDefinition note in notes.Where(note => note.StartBeat < beatsPerBar && offset + note.StartBeat < section.LengthBeats))
                    {
                        note.StartBeat += offset;
                        note.LengthBeats = Math.Min(note.LengthBeats, section.LengthBeats - note.StartBeat);
                        note.Velocity = Math.Clamp(note.Velocity * (0.75 + (0.25 * section.Intensity)) + ((random.NextDouble() - 0.5) * 0.06), 0.1, 1.0);
                        clip.Notes.Add(note);
                    }
                }

                if (clip.Notes.Count > 0)
                {
                    track.Clips.Add(clip);
                }
            }

            result.Add(new AccompanimentTrack(part, track));
        }

        return result;
    }

    private static double OwnMaterialLength(ProjectDocument project)
        => project.Tracks.Where(track => track.AccompanistPart.Length == 0).SelectMany(track => track.Clips).Select(clip => clip.StartBeat + clip.LengthBeats).DefaultIfEmpty(0).Max();

    // Sehr leise Abschnitte: kein Schlagzeug (Breakdown), Pad bleibt.
    private static bool IsSilent(AccompanistPart part, AccompanimentStyle style, double intensity)
        => (part == AccompanistPart.Drums && intensity < 0.35) || (part == AccompanistPart.Bass && intensity < 0.25 && style != AccompanimentStyle.Ballad);

    private static NoteDefinition Note(double start, double length, int number, double velocity) => new() { StartBeat = start, LengthBeats = length, NoteNumber = number, Velocity = velocity };

    private static List<NoteDefinition> DrumBar(AccompanimentStyle style, double intensity, int beatsPerBar, bool isLastBar, bool isFirstBar, Random random)
    {
        List<NoteDefinition> notes = [];
        bool isBusy = intensity >= 0.75;
        double swing = style is AccompanimentStyle.HipHop or AccompanimentStyle.Jazz ? 0.08 : 0.0;
        void Hats(double step, double velocity)
        {
            for (double beat = 0; beat < beatsPerBar - 1e-9; beat += step)
            {
                bool isOff = Math.Abs((beat % 1.0) - 0.5) < 1e-6;
                notes.Add(Note(beat + (isOff ? swing : 0), 0.1, ClosedHat, (beat % 1.0) < 1e-6 ? velocity : velocity * 0.7));
            }
        }

        switch (style)
        {
            case AccompanimentStyle.Pop:
                notes.Add(Note(0, 0.25, Kick, 0.95));
                notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 0.25, Kick, 0.75));
                AddBackbeat(notes, beatsPerBar, intensity < 0.5 ? Rim : Snare);
                Hats(isBusy ? 0.25 : 0.5, 0.6);
                break;
            case AccompanimentStyle.Rock:
                notes.Add(Note(0, 0.25, Kick, 1.0));
                notes.Add(Note(Math.Min(2, beatsPerBar - 1), 0.25, Kick, 0.85));
                notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 0.25, Kick, 0.7));
                AddBackbeat(notes, beatsPerBar, Snare);
                Hats(0.5, isBusy ? 0.8 : 0.65);
                if (isBusy)
                {
                    // Refrain: offene Hi-Hat auf den Zählzeiten 2 und 4 zusätzlich.
                    for (int beat = 1; beat < beatsPerBar; beat += 2)
                    {
                        notes.Add(Note(beat + 0.5, 0.2, OpenHat, 0.5));
                    }
                }

                break;
            case AccompanimentStyle.Ballad:
                notes.Add(Note(0, 0.25, Kick, 0.8));
                if (intensity >= 0.6)
                {
                    notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 0.25, Kick, 0.55));
                }

                AddBackbeat(notes, beatsPerBar, intensity >= 0.75 ? Snare : Rim);
                Hats(intensity >= 0.75 ? 0.5 : 1.0, 0.45);
                break;
            case AccompanimentStyle.Funk:
                notes.Add(Note(0, 0.2, Kick, 1.0));
                notes.Add(Note(0.75, 0.2, Kick, 0.7));
                notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 0.2, Kick, 0.8));
                AddBackbeat(notes, beatsPerBar, Snare);
                notes.Add(Note(Math.Min(2.75, beatsPerBar - 0.25), 0.1, Snare, 0.3));
                Hats(0.25, 0.55);
                break;
            case AccompanimentStyle.Edm:
                for (int beat = 0; beat < beatsPerBar; beat++)
                {
                    notes.Add(Note(beat, 0.25, Kick, 1.0));
                    notes.Add(Note(beat + 0.5, 0.2, OpenHat, isBusy ? 0.65 : 0.45));
                }

                AddBackbeat(notes, beatsPerBar, Clap);
                if (isBusy)
                {
                    Hats(0.25, 0.4);
                }

                break;
            case AccompanimentStyle.HipHop:
                notes.Add(Note(0, 0.4, Kick, 1.0));
                notes.Add(Note(Math.Min(1.75, beatsPerBar - 0.25), 0.3, Kick, 0.75));
                notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 0.3, Kick, 0.85));
                AddBackbeat(notes, beatsPerBar, intensity >= 0.75 ? Clap : Snare);
                Hats(isBusy ? 0.25 : 0.5, 0.55);
                break;
            default: // Jazz: Ride-Muster (auf der Hi-Hat), Cross-Stick, leiser Bass-Drum-„Feather“.
                for (int beat = 0; beat < beatsPerBar; beat++)
                {
                    notes.Add(Note(beat, 0.2, ClosedHat, beat % 2 == 0 ? 0.55 : 0.65));
                    if (beat % 2 == 1)
                    {
                        notes.Add(Note(beat + 0.66, 0.1, ClosedHat, 0.45));
                    }

                    notes.Add(Note(beat, 0.2, Kick, 0.25));
                }

                AddBackbeat(notes, beatsPerBar, Rim);
                break;
        }

        if (isFirstBar && intensity >= 0.75 && style is not AccompanimentStyle.Jazz)
        {
            notes.Add(Note(0, 0.5, OpenHat, 0.8));
        }

        if (isLastBar && intensity >= 0.55 && beatsPerBar >= 2)
        {
            // Füller über den letzten Schlag: die Noten auf dem letzten Schlag ersetzen.
            double fillStart = beatsPerBar - 1;
            notes.RemoveAll(note => note.StartBeat >= fillStart - 1e-9 && note.NoteNumber != Kick);
            int[] toms = random.Next(2) == 0 ? [HighTom, MidTom, LowTom, Snare] : [Snare, Snare, MidTom, LowTom];
            for (int step = 0; step < 4; step++)
            {
                notes.Add(Note(fillStart + (step * 0.25), 0.2, toms[step], 0.6 + (step * 0.08)));
            }
        }
        else if (random.NextDouble() < 0.15 * intensity && style is AccompanimentStyle.Pop or AccompanimentStyle.Rock or AccompanimentStyle.HipHop)
        {
            notes.Add(Note(Math.Min(3.75, beatsPerBar - 0.25), 0.2, Kick, 0.6));
        }

        return notes;
    }

    private static void AddBackbeat(List<NoteDefinition> notes, int beatsPerBar, int sound)
    {
        for (int beat = 1; beat < beatsPerBar; beat += 2)
        {
            notes.Add(Note(beat, 0.25, sound, 0.9));
        }
    }

    // Grundton im Bassbereich G♯1 … G2 (MIDI 32 … 43).
    private static int BassRoot(Chord chord) => 36 + chord.RootPitchClass > 43 ? 24 + chord.RootPitchClass : 36 + chord.RootPitchClass;

    private static List<NoteDefinition> BassBar(AccompanimentStyle style, double intensity, int beatsPerBar, Chord chord, Chord next, int keyRoot, bool isMinor, Random random)
    {
        int root = BassRoot(chord);
        int fifth = root + 7;
        int octave = root + 12;
        List<NoteDefinition> notes = [];
        switch (style)
        {
            case AccompanimentStyle.Rock:
            case AccompanimentStyle.Pop when intensity >= 0.75:
                for (double beat = 0; beat < beatsPerBar - 1e-9; beat += 0.5)
                {
                    notes.Add(Note(beat, 0.42, root, beat % 1.0 < 1e-6 ? 0.9 : 0.75));
                }

                break;
            case AccompanimentStyle.Pop:
                notes.Add(Note(0, 1.4, root, 0.9));
                notes.Add(Note(Math.Min(1.5, beatsPerBar - 0.5), 0.5, root, 0.7));
                if (beatsPerBar >= 4)
                {
                    notes.Add(Note(2.5, 0.9, random.Next(2) == 0 ? root : fifth, 0.8));
                    notes.Add(Note(3.5, 0.45, root, 0.65));
                }

                break;
            case AccompanimentStyle.Ballad:
                notes.Add(Note(0, Math.Min(2, beatsPerBar) - 0.1, root, 0.8));
                if (beatsPerBar >= 4)
                {
                    notes.Add(Note(2, 1.9, intensity >= 0.6 ? fifth : root, 0.7));
                }

                break;
            case AccompanimentStyle.Funk:
                double[] rhythm = [0, 0.75, 1.5, 2, 2.75, 3.5];
                int[] tones = [root, root, octave, root, fifth, octave - 2];
                for (int index = 0; index < rhythm.Length; index++)
                {
                    if (rhythm[index] < beatsPerBar)
                    {
                        notes.Add(Note(rhythm[index], 0.3, tones[index], index == 0 ? 0.95 : 0.75));
                    }
                }

                break;
            case AccompanimentStyle.Edm:
                for (int beat = 0; beat < beatsPerBar; beat++)
                {
                    notes.Add(Note(beat + 0.5, 0.4, intensity >= 0.75 && beat % 2 == 1 ? octave : root, 0.85));
                }

                break;
            case AccompanimentStyle.HipHop:
                notes.Add(Note(0, 1.6, root - 12 >= 24 ? root - 12 : root, 0.95));
                notes.Add(Note(Math.Min(1.75, beatsPerBar - 0.25), 0.6, root, 0.8));
                notes.Add(Note(Math.Min(2.5, beatsPerBar - 0.5), 1.3, root, 0.85));
                break;
            default:
            {
                // Walking Bass: Grundton, Skalenschritt, Quinte, chromatische Annäherung an den nächsten Grundton.
                IReadOnlyList<int> scale = ChordTheory.ScalePitchClasses(keyRoot, isMinor);
                int second = root + 2;
                foreach (int pitchClass in scale)
                {
                    int candidate = root + (((pitchClass - (root % 12)) + 12) % 12);
                    if (candidate > root && candidate <= root + 4)
                    {
                        second = candidate;
                        break;
                    }
                }

                int target = BassRoot(next);
                int approach = target + (target > root ? -1 : 1);
                int[] walk = [root, second, fifth, approach];
                for (int beat = 0; beat < beatsPerBar; beat++)
                {
                    notes.Add(Note(beat, 0.9, walk[Math.Min(beat, walk.Length - 1)], beat == 0 ? 0.85 : 0.7));
                }

                break;
            }
        }

        return notes;
    }

    private static List<NoteDefinition> KeysBar(AccompanimentStyle style, double intensity, int beatsPerBar, Chord chord, Random random)
    {
        IReadOnlyList<int> voicing = chord.Voicing(random.Next(3) switch { 0 => 62, 1 => 64, _ => 66 });
        List<NoteDefinition> notes = [];
        void Block(double start, double length, double velocity)
        {
            foreach (int pitch in voicing)
            {
                notes.Add(Note(start, length, pitch, velocity));
            }
        }

        switch (style)
        {
            case AccompanimentStyle.Pop:
                if (intensity >= 0.75)
                {
                    for (double beat = 0; beat < beatsPerBar - 1e-9; beat += 0.5)
                    {
                        Block(beat, 0.4, beat % 1.0 < 1e-6 ? 0.7 : 0.55);
                    }
                }
                else
                {
                    for (double beat = 0; beat < beatsPerBar - 1e-9; beat += 2)
                    {
                        Block(beat, Math.Min(2, beatsPerBar - beat) - 0.1, 0.65);
                    }
                }

                break;
            case AccompanimentStyle.Rock:
                Block(0, beatsPerBar - 0.05, 0.7);
                break;
            case AccompanimentStyle.Ballad:
            {
                int[] arp = [voicing[0] - 12, voicing[0], voicing[1], voicing[^1], voicing[1], voicing[0], voicing[1], voicing[^1]];
                for (int step = 0; step < beatsPerBar * 2; step++)
                {
                    notes.Add(Note(step * 0.5, 0.9, arp[step % arp.Length], step % 2 == 0 ? 0.65 : 0.5));
                }

                break;
            }

            case AccompanimentStyle.Funk:
                foreach (double beat in FunkStabs.Where(beat => beat < beatsPerBar))
                {
                    Block(beat, 0.2, 0.7);
                }

                break;
            case AccompanimentStyle.Edm:
                for (int beat = 0; beat < beatsPerBar; beat++)
                {
                    Block(beat + 0.5, 0.25, 0.7);
                }

                break;
            case AccompanimentStyle.HipHop:
                Block(0, beatsPerBar - 0.1, 0.6);
                break;
            default:
            {
                // Jazz: Charleston-Begleitung mit Septimen.
                Chord seventh = chord with { Quality = chord.Quality switch { ChordQuality.Major => chord.Degree is 5 ? ChordQuality.Dominant7 : ChordQuality.Major7, ChordQuality.Minor => ChordQuality.Minor7, ChordQuality.Diminished => ChordQuality.HalfDiminished7, _ => chord.Quality } };
                voicing = seventh.Voicing(62);
                Block(0, 0.9, 0.6);
                if (beatsPerBar >= 3)
                {
                    Block(1.5, 0.4, 0.55);
                }

                break;
            }
        }

        return notes;
    }

    private static List<NoteDefinition> PadBar(int beatsPerBar, Chord chord, double intensity)
    {
        IReadOnlyList<int> voicing = chord.Voicing(57);
        List<NoteDefinition> notes = [.. voicing.Select(pitch => Note(0, beatsPerBar - 0.02, pitch, 0.45 + (0.2 * intensity)))];
        if (intensity >= 0.75)
        {
            notes.Add(Note(0, beatsPerBar - 0.02, voicing[0] + 12, 0.4));
        }

        return notes;
    }
}
