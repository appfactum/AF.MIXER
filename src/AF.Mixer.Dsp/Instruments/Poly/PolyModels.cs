namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Die Modelle von AF Poly. Ein Modell stellt Oszillatoren, Filter, Hochpass und Hüllkurvenform auf seine Schule ein;
/// Hüllkurvenzeiten, Grenzfrequenz, Resonanz, Stimmen und Schnellregler bleiben, wie sie sind.
/// </summary>
public static partial class PolyModels
{
    /// <summary>Alle Modelle in der Reihenfolge der Bedienoberfläche.</summary>
    public static IReadOnlyList<PolyModel> All { get; } = [PolyModel.P5, PolyModel.Jp8, PolyModel.Obx, PolyModel.Ju60];

    /// <summary>Kurvenform der Hüllkurven je Modell (0 linear … 1 analog exponentiell).</summary>
    public static double EnvelopeCurve(PolyModel model) => model switch
    {
        PolyModel.Jp8 => 0.95,
        PolyModel.Obx => 0.55,
        PolyModel.Ju60 => 0.9,
        _ => 0.8,
    };

    /// <summary>Kurzname des Modells (Anzeige).</summary>
    public static string ShortName(PolyModel model) => model switch
    {
        PolyModel.Ju60 => "JU-60",
        PolyModel.Jp8 => "JP-8",
        PolyModel.Obx => "OB-X",
        _ => "P-5",
    };

    /// <summary>Vorbild des Modells (für den Tooltip).</summary>
    public static LocalizedName Inspiration(PolyModel model) => model switch
    {
        PolyModel.Jp8 => new("Inspired by the Roland Jupiter-8: two VCOs with cross-mod and sync, high-pass before the 12 or 24 dB OTA filter, fast envelopes", "Nach dem Roland Jupiter-8: zwei VCOs mit Cross-Mod und Sync, Hochpass vor dem OTA-Filter mit 12 oder 24 dB, schnelle Hüllkurven"),
        PolyModel.Obx => new("Inspired by the Oberheim OB-X: two VCOs with sync, SEM multimode filter (low-pass, band-pass, high-pass, notch), snappy envelopes", "Nach dem Oberheim OB-X: zwei VCOs mit Sync, SEM-Mehrmodenfilter (Tief-, Band-, Hochpass, Kerbe), knackige Hüllkurven"),
        PolyModel.Ju60 => new("Inspired by the Roland Juno-60: one DCO with saw, pulse, sub and noise at once, OTA filter, high-pass", "Nach dem Roland Juno-60: ein DCO mit Säge, Puls, Sub und Rauschen gleichzeitig, OTA-Filter, Hochpass"),
        _ => new("Inspired by the Sequential Prophet-5: two VCOs with mixable waves, Curtis or SSM filter, Poly-Mod", "Nach dem Sequential Prophet-5: zwei VCOs mit mischbaren Wellen, Curtis- oder SSM-Filter, Poly-Mod"),
    };

    /// <summary>Stellt einen Klang auf ein Modell ein (Startwerte der Schule).</summary>
    public static PolyParameters Apply(PolyParameters parameters, PolyModel model)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Model = model;
        PolyOscillatorSettings first = parameters.Oscillators[0];
        PolyOscillatorSettings second = parameters.Oscillators[1];
        switch (model)
        {
            case PolyModel.Ju60:
                // Ein DCO: Säge und Puls gleichzeitig, Sub darunter; Oszillator 2 schweigt.
                parameters.OscillatorModel = PolyOscillatorModel.Dco;
                first.Level = 1.0;
                first.Saw = 1.0;
                first.Triangle = 0.0;
                first.Pulse = first.Pulse > 0.0 ? first.Pulse : 0.0;
                first.Octave = 0;
                first.Semitones = 0;
                first.FineCents = 0.0;
                second.Level = 0.0;
                parameters.IsSynced = false;
                parameters.FilterType = PolyFilterType.Ota24;
                parameters.MixerDrive = 0.0;
                parameters.CrossModAmount = 0.0;
                parameters.PolyModFilterEnvelope = 0.0;
                parameters.PolyModOscillator = 0.0;
                break;
            case PolyModel.Jp8:
                parameters.OscillatorModel = PolyOscillatorModel.Vco;
                EnsureSecondOscillator(second);
                parameters.SubLevel = 0.0;
                if (parameters.FilterType is not (PolyFilterType.Ota24 or PolyFilterType.Ota12))
                {
                    parameters.FilterType = PolyFilterType.Ota24;
                }

                break;
            case PolyModel.Obx:
                parameters.OscillatorModel = PolyOscillatorModel.Vco;
                EnsureSecondOscillator(second);
                parameters.SubLevel = 0.0;
                parameters.HighPassHz = 10.0;
                parameters.FilterType = PolyFilterType.Sem;
                parameters.CrossModAmount = 0.0;
                break;
            default:
                parameters.OscillatorModel = PolyOscillatorModel.Vco;
                EnsureSecondOscillator(second);
                parameters.SubLevel = 0.0;
                parameters.HighPassHz = 10.0;
                parameters.CrossModAmount = 0.0;
                if (parameters.FilterType is not (PolyFilterType.Curtis or PolyFilterType.Ssm))
                {
                    parameters.FilterType = PolyFilterType.Curtis;
                }

                break;
        }

        parameters.FilterEnvelope.Curve = EnvelopeCurve(model);
        parameters.AmplitudeEnvelope.Curve = EnvelopeCurve(model);
        if (model != PolyModel.Ju60)
        {
            // Eigenheiten der Juno-Klangtabellen (PolyFactoryPresets.Juno60) gelten nur im Modell JU-60.
            first.IsPulseInverted = false;
            second.IsPulseInverted = false;
            parameters.IsMixerSumming = false;
            parameters.FilterHeadroomDecibels = 0.0;
            parameters.NoiseCutoffHz = 20_000.0;
            parameters.NoiseLevel = Math.Min(parameters.NoiseLevel, 1.0);
            parameters.IsLfoDelayShared = false;
            parameters.FilterEnvelope.DecayCurve = null;
            parameters.AmplitudeEnvelope.DecayCurve = null;
        }

        ApplyMore(parameters, model);
        return parameters.Normalize();
    }

    private static void EnsureSecondOscillator(PolyOscillatorSettings second)
    {
        if (second.Level <= 0.0)
        {
            second.Level = 0.8;
            second.Saw = 1.0;
            second.FineCents = 6.0;
        }
    }

    /// <summary>Die vier Stufen des Juno-Hochpasses in Hz (0 = aus).</summary>
    public static IReadOnlyList<double> JunoHighPassSteps { get; } = [10.0, 240.0, 480.0, 960.0];

    static partial void ApplyMore(PolyParameters parameters, PolyModel model);
}
