using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegel-Abgleich der Werks-Presets (Klang-Optimierung, Etappe 9): Jeder Werksklang spielt die Messphrase
/// (Dreiklang C4–E4–G4 mit Anschlag 0,8 eine Sekunde lang, bei der Drum-Machine Kick, Snare und Hi-Hat) mit derselben
/// höchsten Momentan-Lautheit <see cref="TargetLufs"/>. So klingt ein neu gewähltes Preset weder plötzlich
/// leiser noch lauter; der Lautstärke-Regler des Instruments bleibt unberührt. Eigene DX7-Voices und Sampler-Bibliotheken
/// werden nicht verändert. Die Tabelle entsteht mit <c>AF.Mixer.RenderDemo --calibrate</c>.
/// </summary>
public static class InstrumentLevelCalibration
{
    /// <summary>Ziel-Lautheit der Messphrase (höchster Momentanwert, LUFS).</summary>
    public const double TargetLufs = -20.0;

    private const int MeasurementSampleRate = 48_000;
    private const int MeasurementBlockSize = 512;
    private const double MeasurementSeconds = 2.5;

    // Abgleich in dB je Preset (gemessen mit TrimDecibels = 0, dann TargetLufs − Messwert).
    private static readonly Dictionary<string, double> s_trimDecibels = new(StringComparer.Ordinal)
    {
        ["organ.jazz"] = -3.3, // gemessen -16.7 LUFS
        ["organ.full-gospel"] = -12.9, // gemessen -7.1 LUFS
        ["organ.rock"] = -11.9, // gemessen -8.1 LUFS
        ["organ.soft-ballad"] = -3.8, // gemessen -16.2 LUFS
        ["organ.cathedral"] = -7.3, // gemessen -12.7 LUFS
        ["organ.jazz-trio"] = -3.6, // gemessen -16.4 LUFS
        ["organ.jazz-bebop"] = -3.6, // gemessen -16.4 LUFS
        ["organ.jazz-soul"] = -10.4, // gemessen -9.6 LUFS
        ["organ.jazz-ballad"] = 0.1, // gemessen -20.1 LUFS
        ["organ.jazz-walking"] = -3.8, // gemessen -16.2 LUFS
        ["organ.jazz-late-night"] = -3.2, // gemessen -16.8 LUFS
        ["organ.jazz-funk"] = -8.7, // gemessen -11.3 LUFS
        ["organ.jazz-cool"] = -4.3, // gemessen -15.7 LUFS
        ["organ.jazz-fusion"] = -10.0, // gemessen -10.0 LUFS
        ["organ.gospel-shout"] = -16.0, // gemessen -6.1 LUFS (begrenzt; nachgemessen)
        ["organ.gospel-comping"] = -8.3, // gemessen -11.7 LUFS
        ["organ.gospel-soul-ballad"] = 4.4, // gemessen -24.4 LUFS
        ["organ.gospel-motown"] = -4.2, // gemessen -15.8 LUFS
        ["organ.gospel-fills"] = -5.3, // gemessen -14.7 LUFS
        ["organ.gospel-choir"] = -1.0, // gemessen -19.0 LUFS
        ["organ.gospel-funky-soul"] = -8.4, // gemessen -11.6 LUFS
        ["organ.rock-hard"] = -13.0, // gemessen -7.0 LUFS
        ["organ.rock-blues"] = -9.8, // gemessen -10.2 LUFS
        ["organ.rock-prog"] = -16.5, // gemessen -6.0 LUFS (begrenzt; nachgemessen)
        ["organ.rock-southern"] = -11.4, // gemessen -8.6 LUFS
        ["organ.rock-scream"] = -14.8, // gemessen -7.0 LUFS (begrenzt; nachgemessen)
        ["organ.rock-sixties"] = -5.2, // gemessen -14.8 LUFS
        ["organ.rock-riff"] = -10.5, // gemessen -9.5 LUFS
        ["organ.ballad-pop-pad"] = 0.4, // gemessen -20.4 LUFS
        ["organ.ballad-flute"] = -2.2, // gemessen -17.8 LUFS
        ["organ.ballad-soft-rock"] = -2.8, // gemessen -17.2 LUFS
        ["organ.ballad-reggae"] = -4.5, // gemessen -15.5 LUFS
        ["organ.ballad-indie"] = -2.1, // gemessen -17.9 LUFS
        ["organ.combo-vox-garage"] = -7.5, // gemessen -12.5 LUFS
        ["organ.combo-vox-psych"] = -6.0, // gemessen -14.0 LUFS
        ["organ.combo-vox-surf"] = -8.3, // gemessen -11.7 LUFS
        ["organ.combo-vox-bright"] = -3.7, // gemessen -16.3 LUFS
        ["organ.combo-farfisa-ska"] = -8.0, // gemessen -12.0 LUFS
        ["organ.combo-farfisa-sixties"] = -8.5, // gemessen -11.5 LUFS
        ["organ.combo-farfisa-space"] = -8.8, // gemessen -11.2 LUFS
        ["organ.combo-farfisa-solo"] = -14.7, // gemessen -5.3 LUFS
        ["organ.church-chapel"] = -3.4, // gemessen -16.6 LUFS
        ["organ.church-warm-pad"] = 1.6, // gemessen -21.6 LUFS
        ["organ.church-wide-pad"] = -10.2, // gemessen -9.8 LUFS
        ["organ.fx-morph"] = -6.6, // gemessen -13.4 LUFS
        ["organ.fx-stopped-rotor"] = -8.9, // gemessen -11.1 LUFS
        ["organ.fx-chord-pad"] = -4.6, // gemessen -15.4 LUFS
        ["organ.fx-lofi"] = 0.9, // gemessen -20.9 LUFS
        ["fm.tine-epiano"] = -14.7, // gemessen -5.3 LUFS
        ["fm.punch-bass"] = -8.1, // gemessen -11.9 LUFS
        ["fm.crystal-bells"] = -9.7, // gemessen -10.3 LUFS
        ["fm.brass-section"] = -11.2, // gemessen -8.8 LUFS
        ["fm.marimba"] = -2.4, // gemessen -17.6 LUFS
        ["fm.glass-pad"] = -8.5, // gemessen -11.5 LUFS
        ["fm.drawbar"] = -8.4, // gemessen -11.6 LUFS
        ["fm8.glass-epiano"] = -12.8, // gemessen -7.2 LUFS
        ["fm8.ring-bells"] = -3.5, // gemessen -16.5 LUFS
        ["fm8.filter-lead"] = -2.9, // gemessen -17.1 LUFS
        ["fm8.vintage-tines"] = -13.9, // gemessen -7.4 LUFS
        ["fm8.funk-clav-wah"] = -9.2, // gemessen -10.8 LUFS
        ["fm8.stage-organ"] = -7.6, // gemessen -12.4 LUFS
        ["fm8.acid-fm-bass"] = -1.3, // gemessen -18.7 LUFS
        ["fm8.deep-sub"] = -7.2, // gemessen -12.8 LUFS
        ["fm8.wobble-bass"] = 2.4, // gemessen -22.4 LUFS
        ["fm8.saw-lead"] = 3.1, // gemessen -23.1 LUFS
        ["fm8.breath-lead"] = -3.3, // gemessen -16.7 LUFS
        ["fm8.saw-ensemble-pad"] = 2.7, // gemessen -22.7 LUFS
        ["fm8.motion-pad"] = 0.1, // gemessen -20.1 LUFS
        ["fm8.air-choir"] = 4.4, // gemessen -24.4 LUFS
        ["fm8.music-box"] = -7.5, // gemessen -12.5 LUFS
        ["fm8.tubular-shimmer"] = -8.1, // gemessen -12.1 LUFS
        ["fm8.wide-strings"] = -8.0, // gemessen -12.0 LUFS
        ["fm8.brass-swell"] = -14.5, // gemessen -7.0 LUFS
        ["fm8.mpe-glass"] = -8.5, // gemessen -11.5 LUFS
        ["fm8.noise-sweep"] = -3.8, // gemessen -16.2 LUFS
        ["fm8.arp-pluck"] = -6.5, // gemessen -13.5 LUFS
        ["drums.classic-analog"] = -2.6, // gemessen -17.4 LUFS
        ["drums.punchy-club"] = -3.2, // gemessen -16.8 LUFS
        ["drums.deep-trap"] = -2.9, // gemessen -17.1 LUFS
    };

    /// <summary>Notennummern der Messphrase.</summary>
    public static IReadOnlyList<int> MeasurementNotes(InstrumentKind kind) => kind is InstrumentKind.DrumMachine or InstrumentKind.Pads ? [36, 38, 42] : [60, 64, 67];

    /// <summary>Abgleich einer Spur in dB (0 für eigene Klänge, Sampler und Audio).</summary>
    public static double TrimDecibels(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        if (trackDefinition.InstrumentKind is InstrumentKind.Sampler or InstrumentKind.Audio or InstrumentKind.GmSynth or InstrumentKind.Swarm or InstrumentKind.Materia or InstrumentKind.Vector or InstrumentKind.Nebula or InstrumentKind.Prisma
            || ((trackDefinition.InstrumentKind is InstrumentKind.FmSynth or InstrumentKind.Supersaw or InstrumentKind.MonoSynth or InstrumentKind.Organ or InstrumentKind.Keys or InstrumentKind.Wavetable or InstrumentKind.Poly or InstrumentKind.Pads or InstrumentKind.Rack) && !string.IsNullOrEmpty(trackDefinition.InstrumentData)))
        {
            return 0.0;
        }

        string presetIdentifier = InstrumentCatalog.PresetsFor(trackDefinition.InstrumentKind).Any(preset => preset.Identifier == trackDefinition.PresetIdentifier)
            ? trackDefinition.PresetIdentifier
            : InstrumentCatalog.Info(trackDefinition.InstrumentKind).DefaultPresetIdentifier;
        if (trackDefinition.InstrumentKind == InstrumentKind.Keys)
        {
            return KeysLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double keysTrim) ? keysTrim : 0.0;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Poly)
        {
            return PolyLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double polyTrim) ? polyTrim : 0.0;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Rack)
        {
            return RackLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double rackTrim) ? rackTrim : 0.0;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Supersaw)
        {
            return SawLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double sawTrim) ? sawTrim : 0.0;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Pads)
        {
            return PadsLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double padsTrim) ? padsTrim : 0.0;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Wavetable)
        {
            return WaveLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double waveTrim) ? waveTrim : 0.0;
        }

        return s_trimDecibels.TryGetValue(presetIdentifier, out double trim) ? trim
            : MonoLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double monoTrim) ? monoTrim
            : Dx7RomLevelTrims.TrimDecibels.TryGetValue(presetIdentifier, out double romTrim) ? romTrim : 0.0;
    }

    /// <summary>Abgleich als Faktor.</summary>
    public static float LinearTrim(TrackDefinition trackDefinition) => (float)Math.Pow(10.0, TrimDecibels(trackDefinition) / 20.0);

    /// <summary>
    /// Misst die höchste Momentan-Lautheit der Messphrase (mit Abgleich). Für Werkzeug und Tests;
    /// ohne Abgleich: Ergebnis − <see cref="TrimDecibels"/>.
    /// </summary>
    public static double MeasurePhraseLoudness(InstrumentKind kind, string presetIdentifier)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        MidiClipDefinition clip = new() { LengthBeats = 8 };
        foreach (int noteNumber in MeasurementNotes(kind))
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = noteNumber, Velocity = 0.8 });
        }

        project.Tracks.Add(new TrackDefinition { Name = "Measure", InstrumentKind = kind, PresetIdentifier = presetIdentifier, Clips = [clip] });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.StopsAtSongEnd = false;
        engine.Prepare(MeasurementSampleRate, MeasurementBlockSize);
        engine.Play();
        LoudnessMeter meter = new();
        meter.Prepare(MeasurementSampleRate);
        float[] interleaved = new float[MeasurementBlockSize * 2];
        float[] left = new float[MeasurementBlockSize];
        float[] right = new float[MeasurementBlockSize];
        double maximum = LoudnessMeter.SilenceLufs;
        int blockCount = (int)(MeasurementSeconds * MeasurementSampleRate / MeasurementBlockSize);
        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            engine.RenderInterleaved(interleaved);
            for (int frameIndex = 0; frameIndex < MeasurementBlockSize; frameIndex++)
            {
                left[frameIndex] = interleaved[frameIndex * 2];
                right[frameIndex] = interleaved[(frameIndex * 2) + 1];
            }

            meter.Process(left, right);
            maximum = Math.Max(maximum, meter.MomentaryLufs);
        }

        return maximum;
    }
}
