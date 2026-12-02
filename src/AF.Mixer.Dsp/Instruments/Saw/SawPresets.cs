using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>Kategorien der Werksklänge von AF Saw.</summary>
public static class SawPresetCategories
{
    /// <summary>Leads.</summary>
    public const string Lead = "AF Saw · Leads";

    /// <summary>Plucks.</summary>
    public const string Pluck = "AF Saw · Plucks";

    /// <summary>Flächen.</summary>
    public const string Pad = "AF Saw · Pads";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF Saw · Bass";

    /// <summary>Akkorde und Stabs.</summary>
    public const string Chords = "AF Saw · Chords & Stabs";

    /// <summary>Rhythmus (Gate und Pumpen).</summary>
    public const string Rhythm = "AF Saw · Gate & Pump";

    /// <summary>Effekte.</summary>
    public const string Effects = "AF Saw · FX";
}

/// <summary>Werksklänge von AF Saw (die Klänge selbst stehen in den übrigen Teilen der Klasse).</summary>
public static partial class SawPresets
{
    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<SawParameters> Preset, string Category)>> s_all = new(() =>
    {
        List<(InstrumentPreset<SawParameters>, string)> presets = [];
        AddPresets(presets);
        return presets;
    });

    /// <summary>Kennung des Trance-Leads.</summary>
    public const string TranceLeadIdentifier = "supersaw.trance-lead";

    /// <summary>Kennung der riesigen Fläche.</summary>
    public const string HugePadIdentifier = "supersaw.huge-pad";

    /// <summary>Kennung des Plucks.</summary>
    public const string PluckIdentifier = "supersaw.pluck";

    /// <summary>Kennung des Big-Room-Stabs.</summary>
    public const string BigRoomStabIdentifier = "supersaw.big-room-stab";

    /// <summary>Standardklang neuer Spuren (derselbe wie beim bisherigen Supersaw).</summary>
    public const string DefaultIdentifier = TranceLeadIdentifier;

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<SawParameters>> All => [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<SawParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<SawParameters>? FindByIdentifier(string? identifier)
        => s_all.Value.Select(entry => entry.Preset).FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    static partial void AddPresets(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets);

    /// <summary>Kurzform für einen Werksklang.</summary>
    internal static (InstrumentPreset<SawParameters>, string) Preset(string identifier, string english, string german, string category, Action<SawParameters> configure)
        => (new InstrumentPreset<SawParameters>(identifier, new LocalizedName(english, german), () =>
        {
            SawParameters parameters = new();
            configure(parameters);
            AddPerformanceControls(parameters);
            return parameters.Normalize();
        }), category);

    /// <summary>
    /// Pad-Belegung und Makros eines Werksklangs, wenn er keine eigenen hat: Pad X verstimmt Stapel A, Pad Y öffnet das
    /// Filter; Makro 1 Filter, 2 Resonanz, 3 Verstimmung, 4 Weite, 5 Gate, 6 Pumpen.
    /// </summary>
    internal static void AddPerformanceControls(SawParameters sound)
    {
        if (!sound.Matrix.Any(slot => slot.Source == SawModSource.PadX))
        {
            Mod(sound, SawModSource.PadX, SawModDestination.StackADetune, 0.3);
        }

        if (!sound.Matrix.Any(slot => slot.Source == SawModSource.PadY))
        {
            Mod(sound, SawModSource.PadY, SawModDestination.Cutoff, 0.35);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= SawModSource.Macro1 and <= SawModSource.Macro6))
        {
            Mod(sound, SawModSource.Macro1, SawModDestination.Cutoff, 0.4);
            Mod(sound, SawModSource.Macro2, SawModDestination.Resonance, 0.4);
            Mod(sound, SawModSource.Macro3, SawModDestination.StackADetune, 0.4);
            Mod(sound, SawModSource.Macro4, SawModDestination.Width, 0.5);
            Mod(sound, SawModSource.Macro5, SawModDestination.GateDepth, 1.0);
            Mod(sound, SawModSource.Macro6, SawModDestination.PumpDepth, 1.0);
        }
    }

    /// <summary>Legt einen Matrix-Platz an (im ersten freien Platz).</summary>
    internal static void Mod(SawParameters sound, SawModSource source, SawModDestination destination, double amount, SawModSource via = SawModSource.None)
    {
        int index = Array.FindIndex(sound.Matrix, slot => slot.Source == SawModSource.None && slot.Destination == SawModDestination.None);
        if (index >= 0)
        {
            sound.Matrix[index] = new SawModulationSlot { Source = source, Destination = destination, Amount = amount, Via = via };
        }
    }

    /// <summary>Stellt einen Stapel ein.</summary>
    internal static SawStackSettings Stack(SawParameters sound, int index, double level, int voices, double detune, double blend = 0.75, double width = 0.8)
    {
        SawStackSettings stack = sound.Stacks[index];
        stack.Level = level;
        stack.Voices = voices;
        stack.Detune = detune;
        stack.Blend = blend;
        stack.Width = width;
        return stack;
    }

    /// <summary>Stellt eine Hüllkurve ein (ms, Pegel, ms).</summary>
    internal static void Envelope(EnvelopeSettings envelope, double attack, double decay, double sustain, double release)
    {
        envelope.AttackMilliseconds = attack;
        envelope.DecayMilliseconds = decay;
        envelope.SustainLevel = sustain;
        envelope.ReleaseMilliseconds = release;
    }

    /// <summary>Stellt das Filter ein.</summary>
    internal static void Filter(SawParameters sound, double cutoffHz, double resonance, double envelopeOctaves, SawFilterType type = SawFilterType.LowPass24)
    {
        sound.FilterType = type;
        sound.FilterCutoffHz = cutoffHz;
        sound.FilterResonance = resonance;
        sound.FilterEnvelopeOctaves = envelopeOctaves;
    }

    /// <summary>Stellt einen LFO ein.</summary>
    internal static WaveLfoSettings Lfo(SawParameters sound, int index, WaveLfoShape shape, double rateHz, bool isPerVoice = false)
    {
        WaveLfoSettings lfo = sound.Lfos[index];
        lfo.Shape = shape;
        lfo.RateHz = rateHz;
        lfo.IsPerVoice = isPerVoice;
        lfo.IsRetriggered = isPerVoice;
        return lfo;
    }

    /// <summary>Schaltet das Gate mit einem Muster ein (Zeichen: „x“ voll, „o“ halb, „-“ Pause).</summary>
    internal static SawGateSettings Gate(SawParameters sound, string pattern, WaveSyncDivision division = WaveSyncDivision.Sixteenth, double length = 0.75, double smoothing = 0.15)
    {
        SawGateSettings gate = sound.Gate;
        gate.IsEnabled = true;
        gate.StepCount = Math.Clamp(pattern.Length, 1, SawGateSettings.MaximumSteps);
        gate.Steps = [.. Enumerable.Range(0, SawGateSettings.MaximumSteps).Select(index =>
            index < pattern.Length ? pattern[index] switch { 'x' => 1.0, 'o' => 0.55, _ => 0.0 } : 0.0)];
        gate.Division = division;
        gate.Length = length;
        gate.Smoothing = smoothing;
        return gate;
    }

    /// <summary>Schaltet das Pumpen ein.</summary>
    internal static void Pump(SawParameters sound, double depth, double shape = 0.45, WaveSyncDivision division = WaveSyncDivision.Quarter)
    {
        sound.Pump.IsEnabled = true;
        sound.Pump.Depth = depth;
        sound.Pump.Shape = shape;
        sound.Pump.Division = division;
    }

    /// <summary>Chorus des Klangs.</summary>
    internal static void Chorus(SawParameters sound, PolyChorusMode mode, double mix = 0.5)
    {
        sound.Effects.Chorus.Mode = mode;
        sound.Effects.Chorus.Mix = mix;
    }

    /// <summary>Synchrones Delay.</summary>
    internal static void Echo(SawParameters sound, double mix, WaveSyncDivision division = WaveSyncDivision.DottedEighth, double feedback = 0.35, bool isPingPong = true)
    {
        WaveDelaySettings delay = sound.Effects.Delay;
        delay.IsEnabled = true;
        delay.IsTempoSynced = true;
        delay.Division = division;
        delay.Feedback = feedback;
        delay.IsPingPong = isPingPong;
        delay.Mix = mix;
    }

    /// <summary>Hall.</summary>
    internal static void Hall(SawParameters sound, double mix, double decaySeconds = 2.4, double size = 0.6)
    {
        WaveReverbSettings reverb = sound.Effects.Reverb;
        reverb.IsEnabled = true;
        reverb.Mix = mix;
        reverb.DecaySeconds = decaySeconds;
        reverb.Size = size;
    }
}
