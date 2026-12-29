using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Kategorien der Werksklänge von AF Vector.</summary>
public static class VectorPresetCategories
{
    /// <summary>Flächen.</summary>
    public const string Pad = "AF Vector · Pads";

    /// <summary>Reisen: lange Bewegungen durch viele Orte.</summary>
    public const string Journey = "AF Vector · Journeys";

    /// <summary>Stimmen und Chöre.</summary>
    public const string Voice = "AF Vector · Voices";

    /// <summary>Glas und Glocken.</summary>
    public const string Glass = "AF Vector · Glass & Bells";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF Vector · Bass";

    /// <summary>Melodie.</summary>
    public const string Lead = "AF Vector · Leads";

    /// <summary>Rhythmus.</summary>
    public const string Rhythm = "AF Vector · Motion";

    /// <summary>Räume und Fremdes.</summary>
    public const string Strange = "AF Vector · Strange";
}

/// <summary>Werksklänge von AF Vector (die Klänge selbst stehen im zweiten Teil der Klasse).</summary>
public static partial class VectorPresets
{
    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "vector.northern-light";

    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<VectorParameters> Preset, string Category)>> s_all = new(createAll);

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<VectorParameters>> All { get; } = [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<VectorParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<VectorParameters>? FindByIdentifier(string? identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Neuer, leerer Klang: vier Quellen in den Ecken, ein Weg als Acht, Pad und Makros belegt.</summary>
    public static VectorParameters CreateNew()
    {
        VectorParameters sound = new() { OutputTrimDecibels = -4.5 };
        addPerformanceControls(sound);
        return sound.Normalize();
    }

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier) => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    // Ein Werksklang: Verbindungsart und Schärfe, dann Quellen, Bewegung und alles Übrige.
    private static (InstrumentPreset<VectorParameters>, string) create(string name, string english, string german, string category, VectorBlend blend, double sharpness, Action<VectorParameters> configure)
    {
        string identifier = "vector." + name;
        return (new InstrumentPreset<VectorParameters>(identifier, new LocalizedName(english, german), () =>
        {
            VectorParameters sound = new() { Blend = blend, Sharpness = sharpness };
            sound.Path.Shape = VectorPathShape.Still;
            foreach (VectorSourceSettings source in sound.Sources)
            {
                source.IsEnabled = false;
            }

            configure(sound);
            addPerformanceControls(sound);
            sound.OutputTrimDecibels = s_trims.TryGetValue(name, out double trim) ? trim : 0.0;
            return sound.Normalize();
        }), category);
    }

    // Pad und Makros, wenn der Klang keine eigenen hat: Das Pad verschiebt den Ort; Makro 1 Tempo, 2 Schärfe, 3 Umlauf,
    // 4 Hall. Das Modulationsrad vergrößert den Umlauf.
    private static void addPerformanceControls(VectorParameters sound)
    {
        if (!sound.Matrix.Any(slot => slot.Source == VectorModSource.PadX))
        {
            sound.Modulate(VectorModSource.PadX, VectorModDestination.PlaceX, 0.45);
        }

        if (!sound.Matrix.Any(slot => slot.Source == VectorModSource.PadY))
        {
            sound.Modulate(VectorModSource.PadY, VectorModDestination.PlaceY, -0.45);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= VectorModSource.Macro1 and <= VectorModSource.Macro8))
        {
            sound.Modulate(VectorModSource.Macro1, VectorModDestination.PathSpeed, 0.5)
                .Modulate(VectorModSource.Macro2, VectorModDestination.Sharpness, 0.6)
                .Modulate(VectorModSource.Macro3, VectorModDestination.OrbitSize, 0.7)
                .Modulate(VectorModSource.Macro4, VectorModDestination.FxReverb, 0.4);
        }
    }

    /// <summary>Legt eine Welle auf den nächsten freien Platz der Karte.</summary>
    private static VectorSourceSettings wave(VectorParameters sound, string table, double position, double x, double y, double pitch = 0.0, double level = 1.0)
    {
        VectorSourceSettings source = sound.Sources.First(candidate => !candidate.IsEnabled);
        (source.IsEnabled, source.Kind, source.TableIdentifier, source.Position) = (true, table.StartsWith("fm.", StringComparison.Ordinal) ? VectorSourceKind.Fm : VectorSourceKind.Wave, table, position);
        (source.X, source.Y, source.PitchSemitones, source.Level) = (x, y, pitch, level);
        return source;
    }

    /// <summary>Legt ein Rauschen auf den nächsten freien Platz der Karte.</summary>
    private static VectorSourceSettings noise(VectorParameters sound, double color, double x, double y, double level = 0.4)
    {
        VectorSourceSettings source = wave(sound, WavetableFactoryTables.DefaultIdentifier, color, x, y, level: level);
        source.Kind = VectorSourceKind.Noise;
        return source;
    }

    /// <summary>Weg mit freier Dauer.</summary>
    private static VectorPathSettings travel(VectorParameters sound, VectorPathShape shape, double seconds, double spread = 0.0, VectorPathEnd end = VectorPathEnd.Loop, double smoothness = 1.0)
    {
        VectorPathSettings path = sound.Path;
        (path.Shape, path.DurationSeconds, path.Spread, path.End, path.Smoothness) = (shape, seconds, spread, end, smoothness);
        return path;
    }

    /// <summary>Weg im Takt.</summary>
    private static VectorPathSettings march(VectorParameters sound, VectorPathShape shape, double bars, VectorTimeGrid grid = VectorTimeGrid.Off, bool snaps = false, VectorPathScope scope = VectorPathScope.Note, VectorPathEnd end = VectorPathEnd.Loop, double smoothness = 1.0)
    {
        VectorPathSettings path = sound.Path;
        (path.Shape, path.IsTempoSynced, path.DurationBars, path.TimeGrid, path.SnapsToSources, path.Scope, path.End, path.Smoothness) = (shape, true, bars, grid, snaps, scope, end, smoothness);
        return path;
    }

    /// <summary>Eigener Weg aus Punkten (X, Y, X, Y …).</summary>
    private static void draw(VectorParameters sound, params double[] places)
        => sound.Path.Points = [.. places.Chunk(2).Select(place => new VectorPoint(place[0], place[1]))];

    /// <summary>Umlauf.</summary>
    private static void orbit(VectorParameters sound, double size, double rate, VectorOrbitShape shape = VectorOrbitShape.Circle, double oval = 0.5)
        => (sound.Orbit.Size, sound.Orbit.RateHz, sound.Orbit.Shape, sound.Orbit.Oval) = (size, rate, shape, oval);

    /// <summary>Lautstärkehüllkurve.</summary>
    private static void envelope(VectorParameters sound, double attack, double decay, double sustain, double release)
        => (sound.AmplitudeEnvelope.AttackMilliseconds, sound.AmplitudeEnvelope.DecayMilliseconds, sound.AmplitudeEnvelope.SustainLevel, sound.AmplitudeEnvelope.ReleaseMilliseconds)
            = (attack, decay, sustain, release);

    /// <summary>Freie Hüllkurve 1 (bewegt auch das Filter).</summary>
    private static void sweep(VectorParameters sound, double attack, double decay, double sustain = 0.0)
        => (sound.ModulationEnvelopes[0].AttackMilliseconds, sound.ModulationEnvelopes[0].DecayMilliseconds, sound.ModulationEnvelopes[0].SustainLevel) = (attack, decay, sustain);

    /// <summary>Filter.</summary>
    private static void filter(VectorParameters sound, double cutoffHz, double resonance = 0.1, double envelopeOctaves = 0.0, WaveFilterType type = WaveFilterType.Multimode, double keyTracking = 0.3)
        => (sound.Filter.IsEnabled, sound.Filter.CutoffHz, sound.Filter.Resonance, sound.Filter.EnvelopeOctaves, sound.Filter.Type, sound.Filter.KeyTracking)
            = (true, cutoffHz, resonance, envelopeOctaves, type, keyTracking);

    /// <summary>Unisono.</summary>
    private static void unison(VectorParameters sound, int voices, double cents, double scatter = 0.4)
        => (sound.Unison, sound.UnisonCents, sound.Scatter) = (voices, cents, scatter);

    /// <summary>Hall.</summary>
    private static void hall(VectorParameters sound, double mix, double decaySeconds = 2.6, double size = 0.65)
    {
        WaveReverbSettings reverb = sound.Effects.Reverb;
        (reverb.IsEnabled, reverb.Mix, reverb.DecaySeconds, reverb.Size) = (mix > 0.0, mix, decaySeconds, size);
    }

    /// <summary>Synchrones Echo.</summary>
    private static void echo(VectorParameters sound, double mix, WaveSyncDivision division = WaveSyncDivision.DottedEighth, double feedback = 0.35)
    {
        WaveDelaySettings delay = sound.Effects.Delay;
        (delay.IsEnabled, delay.IsTempoSynced, delay.Division, delay.Mix, delay.Feedback, delay.IsPingPong) = (true, true, division, mix, feedback, true);
    }

    /// <summary>Chorus.</summary>
    private static void chorus(VectorParameters sound, double mix, double rate = 0.5, double depth = 0.4)
        => (sound.Effects.Chorus.IsEnabled, sound.Effects.Chorus.Mix, sound.Effects.Chorus.RateHz, sound.Effects.Chorus.Depth) = (true, mix, rate, depth);

    /// <summary>Verzerrung.</summary>
    private static void drive(VectorParameters sound, double amount, WaveDriveType type = WaveDriveType.Tape)
        => (sound.Effects.Drive.IsEnabled, sound.Effects.Drive.Amount, sound.Effects.Drive.Type) = (true, amount, type);

    /// <summary>Mono oder legato mit Gleiten.</summary>
    private static void solo(VectorParameters sound, double glide, PolyphonicPlayMode mode = PolyphonicPlayMode.Legato)
        => (sound.PlayMode, sound.GlideMilliseconds, sound.IsGlideLegatoOnly) = (mode, glide, true);

    /// <summary>Wellenfolge einer Quelle.</summary>
    private static VectorSourceSettings sequence(VectorSourceSettings source, WaveSyncDivision division, double crossfade, VectorSequenceContent content, params double[] values)
    {
        VectorSequenceSettings steps = source.Sequence;
        (steps.Mode, steps.Division, steps.Crossfade, steps.Content, steps.Length) = (VectorSequenceMode.Forward, division, crossfade, content, Math.Max(2, values.Length));
        for (int index = 0; index < values.Length; index++)
        {
            steps.Values[index] = values[index];
        }

        return source;
    }

    /// <summary>Eigenheiten eines Ortes: Filter, Hall, Panorama.</summary>
    private static VectorSourceSettings spot(this VectorSourceSettings source, double filterOffset = 0.0, double space = 0.0, double pan = 0.0, double reach = 0.5)
    {
        (source.FilterOffset, source.Space, source.Pan, source.Reach) = (filterOffset, space, pan, reach);
        return source;
    }
}
