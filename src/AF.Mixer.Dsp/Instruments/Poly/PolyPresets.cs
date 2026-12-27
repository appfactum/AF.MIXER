using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Kategorien der Werksklänge von AF Poly.</summary>
public static class PolyPresetCategories
{
    /// <summary>Flächen.</summary>
    public const string Pad = "AF Poly · Pads";

    /// <summary>Brass.</summary>
    public const string Brass = "AF Poly · Brass";

    /// <summary>Keys und Stabs.</summary>
    public const string KeysStabs = "AF Poly · Keys & Stabs";

    /// <summary>Lead.</summary>
    public const string Lead = "AF Poly · Lead";

    /// <summary>Bass.</summary>
    public const string Bass = "AF Poly · Bass";

    /// <summary>Sequenz und Arp.</summary>
    public const string Sequence = "AF Poly · Seq & Arp";

    /// <summary>Ebenen und Splits.</summary>
    public const string Layers = "AF Poly · Layers & Splits";

    /// <summary>Effekte.</summary>
    public const string Effects = "AF Poly · FX";

    /// <summary>Sprechende Klänge.</summary>
    public const string Vocoder = "AF Poly · Vocoder";

    /// <summary>Die Werksklänge des Roland Juno-60 (Bank A nach der Klangtabelle, Bank B nach Aufnahmen).</summary>
    public const string Juno60 = "AF Poly · Juno-60";
}

/// <summary>Werksklänge von AF Poly (die Klänge selbst stehen in den übrigen Teilen der Klasse).</summary>
public static partial class PolyPresets
{
    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<PolyParameters> Preset, string Category)>> s_all = new(() =>
    {
        List<(InstrumentPreset<PolyParameters>, string)> presets = [];
        AddPresets(presets);
        return presets;
    });

    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "poly.p5-brass";

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<PolyParameters>> All => [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<PolyParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<PolyParameters>? FindByIdentifier(string? identifier)
        => s_all.Value.Select(entry => entry.Preset).FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    static partial void AddPresets(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets);

    /// <summary>Kurzform für einen Werksklang: geht vom Modell aus, dann folgt die eigene Einstellung.</summary>
    internal static (InstrumentPreset<PolyParameters>, string) Preset(string identifier, string english, string german, string category, PolyModel model, Action<PolyParameters> configure)
        => (new InstrumentPreset<PolyParameters>(identifier, new LocalizedName(english, german), () =>
        {
            PolyParameters parameters = PolyModels.Apply(new PolyParameters(), model);
            configure(parameters);
            if (parameters.IsSynced)
            {
                // Mit Sync gibt Oszillator 2 die Tonhöhe vor: Seine übliche leichte Verstimmung läge sonst auf dem ganzen Klang.
                parameters.Oscillators[1].FineCents = 0.0;
            }

            AddPerformanceControls(parameters);
            return parameters.Normalize();
        }), category);

    /// <summary>Kurzform für einen Werksklang, der aus anderen Klängen entsteht (Ebenen).</summary>
    internal static (InstrumentPreset<PolyParameters>, string) Built(string identifier, string english, string german, string category, Func<PolyParameters> build)
        => (new InstrumentPreset<PolyParameters>(identifier, new LocalizedName(english, german), () => build().Normalize()), category);

    /// <summary>
    /// Pad-Belegung und Makros eines Werksklangs, wenn er keine eigenen hat: Pad X öffnet das Filter, Pad Y gibt Resonanz
    /// (bei Unison mehr Verstimmung, bei Poly-Mod mehr Poly-Mod); Makro 1 Filter, 2 Resonanz, 3 Verstimmung oder Poly-Mod,
    /// 4 Rauschen.
    /// </summary>
    internal static void AddPerformanceControls(PolyParameters sound)
    {
        bool usesPolyMod = sound.PolyModOscillator > 0.0 || sound.PolyModFilterEnvelope != 0.0;
        if (!sound.Matrix.Any(slot => slot.Source == PolyModSource.PadX))
        {
            Mod(sound, PolyModSource.PadX, PolyModDestination.Cutoff, 0.35);
        }

        if (!sound.Matrix.Any(slot => slot.Source == PolyModSource.PadY))
        {
            Mod(sound, PolyModSource.PadY, sound.UnisonVoices > 1 ? PolyModDestination.UnisonDetune : usesPolyMod ? PolyModDestination.PolyModAmount : PolyModDestination.Resonance, 0.3);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= PolyModSource.Macro1 and <= PolyModSource.Macro6))
        {
            Mod(sound, PolyModSource.Macro1, PolyModDestination.Cutoff, 0.4);
            Mod(sound, PolyModSource.Macro2, PolyModDestination.Resonance, 0.4);
            Mod(sound, PolyModSource.Macro3, usesPolyMod ? PolyModDestination.PolyModAmount : PolyModDestination.UnisonDetune, 0.4);
            Mod(sound, PolyModSource.Macro4, PolyModDestination.NoiseLevel, 0.3);
        }
    }

    /// <summary>Legt einen Matrix-Platz an (im ersten freien Platz).</summary>
    internal static void Mod(PolyParameters sound, PolyModSource source, PolyModDestination destination, double amount, PolyModSource via = PolyModSource.None)
    {
        int index = Array.FindIndex(sound.Matrix, slot => slot.Source == PolyModSource.None && slot.Destination == PolyModDestination.None);
        if (index >= 0)
        {
            sound.Matrix[index] = new PolyModulationSlot { Source = source, Destination = destination, Amount = amount, Via = via };
        }
    }

    /// <summary>Stellt einen LFO ein.</summary>
    internal static void Lfo(PolyParameters sound, int index, Wave.WaveLfoShape shape, double rateHz, double delayMilliseconds = 0.0, double fadeMilliseconds = 0.0, bool isPerVoice = true)
    {
        Wave.WaveLfoSettings lfo = sound.Lfos[index];
        lfo.Shape = shape;
        lfo.RateHz = rateHz;
        lfo.DelayMilliseconds = delayMilliseconds;
        lfo.FadeMilliseconds = fadeMilliseconds;
        lfo.IsPerVoice = isPerVoice;
        lfo.IsRetriggered = isPerVoice;
    }

    /// <summary>Chorus des Klangs.</summary>
    internal static void Chorus(PolyParameters sound, PolyChorusMode mode, double mix = 0.5)
    {
        sound.Effects.Chorus.Mode = mode;
        sound.Effects.Chorus.Mix = mix;
    }

    /// <summary>Synchrones Delay.</summary>
    internal static void Echo(PolyParameters sound, double mix, Wave.WaveSyncDivision division = Wave.WaveSyncDivision.DottedEighth, double feedback = 0.35, bool isPingPong = true)
    {
        Wave.WaveDelaySettings delay = sound.Effects.Delay;
        delay.IsEnabled = true;
        delay.IsTempoSynced = true;
        delay.Division = division;
        delay.Mix = mix;
        delay.Feedback = feedback;
        delay.IsPingPong = isPingPong;
    }

    /// <summary>Hall.</summary>
    internal static void Hall(PolyParameters sound, double mix, double decaySeconds = 2.5, double size = 0.7)
    {
        Wave.WaveReverbSettings reverb = sound.Effects.Reverb;
        reverb.IsEnabled = true;
        reverb.Mix = mix;
        reverb.DecaySeconds = decaySeconds;
        reverb.Size = size;
    }

    /// <summary>Stellt eine Hüllkurve ein.</summary>
    internal static void Envelope(EnvelopeSettings envelope, double attack, double decay, double sustain, double release)
    {
        envelope.AttackMilliseconds = attack;
        envelope.DecayMilliseconds = decay;
        envelope.SustainLevel = sustain;
        envelope.ReleaseMilliseconds = release;
    }

    /// <summary>Stellt die Wellen eines Oszillators ein.</summary>
    internal static PolyOscillatorSettings Osc(PolyParameters parameters, int index, double level, double saw, double pulse = 0.0, double triangle = 0.0, double pulseWidth = 0.5)
    {
        PolyOscillatorSettings oscillator = parameters.Oscillators[index];
        oscillator.Level = level;
        oscillator.Saw = saw;
        oscillator.Pulse = pulse;
        oscillator.Triangle = triangle;
        oscillator.PulseWidth = pulseWidth;
        return oscillator;
    }
}
