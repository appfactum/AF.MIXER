using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>Einheit eines Effekt-Parameters (für Anzeige und Regler).</summary>
public enum ParameterUnit
{
    /// <summary>Ohne Einheit.</summary>
    None,

    /// <summary>Dezibel.</summary>
    Decibels,

    /// <summary>Hertz.</summary>
    Hertz,

    /// <summary>Millisekunden.</summary>
    Milliseconds,

    /// <summary>Sekunden.</summary>
    Seconds,

    /// <summary>Prozent (Wert 0 bis 100).</summary>
    Percent,

    /// <summary>Verhältnis („4:1“).</summary>
    Ratio,

    /// <summary>Halbtöne.</summary>
    Semitones,

    /// <summary>Cent (1/100 Halbton).</summary>
    Cents,

    /// <summary>Auswahl aus einer Liste (Wert = Index).</summary>
    Choice,
}

/// <summary>Beschreibung eines Effekt-Parameters – daraus baut die Oberfläche die Regler.</summary>
/// <param name="Identifier">Stabiler Bezeichner (für Projektdateien).</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="Minimum">Kleinster Wert.</param>
/// <param name="Maximum">Größter Wert.</param>
/// <param name="DefaultValue">Standardwert (Doppelklick auf den Regler).</param>
/// <param name="Unit">Einheit.</param>
/// <param name="IsLogarithmic">Regler logarithmisch (Frequenzen, Zeiten).</param>
/// <param name="Choices">Auswahlmöglichkeiten bei <see cref="ParameterUnit.Choice"/>.</param>
/// <param name="StepCount">Stufen zwischen Minimum und Maximum (0 = stufenlos, 1 = Schalter ein/aus; z. B. bei Plugins).</param>
public sealed record EffectParameterInfo(
    string Identifier,
    LocalizedName Name,
    double Minimum,
    double Maximum,
    double DefaultValue,
    ParameterUnit Unit,
    bool IsLogarithmic = false,
    IReadOnlyList<LocalizedName>? Choices = null,
    int StepCount = 0)
{
    /// <summary>Schalter (zwei Zustände): als Ein/Aus-Schalter statt als Drehregler zeigen.</summary>
    public bool IsToggle => (StepCount == 1 && Unit != ParameterUnit.Choice) || (Unit == ParameterUnit.Choice && Choices is { Count: 2 });

    /// <summary>Begrenzt einen Wert auf den gültigen Bereich (Auswahl: ganzzahlig).</summary>
    public double Clamp(double value)
    {
        double clampedValue = Math.Clamp(double.IsFinite(value) ? value : DefaultValue, Minimum, Maximum);
        if (Unit == ParameterUnit.Choice)
        {
            return Math.Round(clampedValue);
        }

        // Gestufte Werte (Plugin-Schalter und -Wahlschalter) auf die nächste Stufe setzen.
        if (StepCount > 0 && Maximum > Minimum)
        {
            double step = (Maximum - Minimum) / StepCount;
            return Math.Clamp(Minimum + (Math.Round((clampedValue - Minimum) / step) * step), Minimum, Maximum);
        }

        return clampedValue;
    }

    /// <summary>Wert → Reglerstellung 0 bis 1.</summary>
    public double ToNormalized(double value)
    {
        double clampedValue = Clamp(value);
        if (Maximum <= Minimum)
        {
            return 0.0;
        }

        return IsLogarithmic && Minimum > 0
            ? Math.Log(clampedValue / Minimum) / Math.Log(Maximum / Minimum)
            : (clampedValue - Minimum) / (Maximum - Minimum);
    }

    /// <summary>Reglerstellung 0 bis 1 → Wert.</summary>
    public double FromNormalized(double normalizedPosition)
    {
        double position = Math.Clamp(normalizedPosition, 0.0, 1.0);
        double value = IsLogarithmic && Minimum > 0
            ? Minimum * Math.Pow(Maximum / Minimum, position)
            : Minimum + ((Maximum - Minimum) * position);
        return Clamp(value);
    }

    /// <summary>Lesbarer Wert mit Einheit („−12,0 dB“, „1,2 kHz“, „4:1“).</summary>
    public string Format(double value, CultureInfo culture)
    {
        double clampedValue = Clamp(value);
        return Unit switch
        {
            ParameterUnit.Decibels => clampedValue.ToString("+0.0;−0.0;0.0", culture) + " dB",
            ParameterUnit.Hertz => clampedValue >= 1_000 ? (clampedValue / 1_000).ToString("0.0#", culture) + " kHz"
                : clampedValue < 20 ? clampedValue.ToString("0.0#", culture) + " Hz"
                : clampedValue.ToString("0", culture) + " Hz",
            ParameterUnit.Milliseconds => clampedValue < 10 ? clampedValue.ToString("0.0", culture) + " ms" : clampedValue.ToString("0", culture) + " ms",
            ParameterUnit.Seconds => clampedValue.ToString("0.0#", culture) + " s",
            ParameterUnit.Percent => clampedValue.ToString("0", culture) + " %",
            ParameterUnit.Ratio => clampedValue >= 19.95 ? "∞:1" : clampedValue.ToString("0.#", culture) + ":1",
            ParameterUnit.Semitones => clampedValue.ToString("+0;−0;0", culture) + " st",
            ParameterUnit.Cents => clampedValue.ToString("0.0", culture) + " ct",
            ParameterUnit.Choice when Choices is not null => Choices[(int)clampedValue].ForCulture(culture),
            _ when StepCount > 0 && Maximum - Minimum == StepCount => clampedValue.ToString("0", culture),
            _ => clampedValue.ToString("0.00", culture),
        };
    }
}

/// <summary>Zeitbezug für tempoabhängige Effekte (Delay, Pump, Filter-LFO).</summary>
/// <param name="SampleRate">Abtastrate.</param>
/// <param name="SamplesPerBeat">Samples pro Schlag beim aktuellen Tempo.</param>
/// <param name="TimelineSample">Position des Blockanfangs auf der Zeitleiste.</param>
/// <param name="IsPlaying">True während der Wiedergabe.</param>
/// <param name="PositionBeats">Position des Blockanfangs in Schlägen (mit Tempowechseln); NaN = aus der Sample-Position.</param>
/// <param name="TimeSignatureNumerator">Zähler der Taktart an dieser Stelle.</param>
/// <param name="TimeSignatureDenominator">Nenner der Taktart an dieser Stelle.</param>
public readonly record struct EffectTiming(
    double SampleRate,
    double SamplesPerBeat,
    long TimelineSample,
    bool IsPlaying,
    double PositionBeats = double.NaN,
    int TimeSignatureNumerator = 4,
    int TimeSignatureDenominator = 4)
{
    /// <summary>Position des Blockanfangs in Schlägen (Viertelnoten).</summary>
    public double BeatPosition => double.IsNaN(PositionBeats) ? TimelineSample / SamplesPerBeat : PositionBeats;
}

/// <summary>
/// Grundlage aller Effekte: Parameter mit Beschreibung, thread-sicheres Setzen aus der Oberfläche
/// (wirksam ab dem nächsten Block), Umgehen (Bypass) und Verarbeitung „an Ort und Stelle“ auf Stereo-Puffern.
/// </summary>
public abstract class AudioEffect
{
    private readonly double[] _parameterValues;
    private int _parameterVersion;
    private int _appliedParameterVersion = -1;
    private volatile bool _isBypassed;
    private volatile bool _isResetRequested;

    /// <summary>Legt die Parameter mit ihren Standardwerten an.</summary>
    protected AudioEffect(IReadOnlyList<EffectParameterInfo> parameters)
    {
        Parameters = parameters;
        _parameterValues = [.. parameters.Select(parameter => parameter.DefaultValue)];
    }

    /// <summary>Kennung der Effektart (z. B. „reverb“).</summary>
    public abstract string KindIdentifier { get; }

    /// <summary>Parameterbeschreibungen.</summary>
    public IReadOnlyList<EffectParameterInfo> Parameters { get; }

    /// <summary>Messwerte für das Bild auf der Gerätekarte (nur aktiv, solange sie abgerufen werden).</summary>
    public EffectMeter Meter { get; } = new();

    /// <summary>Verzögerung des Signals in Samples (Vorausschau), für den Latenzausgleich; umgangen = 0.</summary>
    public int LatencySamples => _isBypassed ? 0 : ProcessingLatencySamples;

    /// <summary>Eigene Verzögerung des Effekts (Standard 0).</summary>
    protected virtual int ProcessingLatencySamples => 0;

    /// <summary>Umgangen: das Signal läuft unverändert durch.</summary>
    public bool IsBypassed
    {
        get => _isBypassed;
        set
        {
            if (_isBypassed != value)
            {
                _isBypassed = value;
                if (value)
                {
                    RequestReset();
                }
            }
        }
    }

    /// <summary>Abtastrate nach <see cref="Prepare"/>.</summary>
    protected double SampleRate { get; private set; } = 48_000.0;

    /// <summary>Index eines Parameters; −1, wenn unbekannt.</summary>
    public int IndexOf(string parameterIdentifier)
    {
        for (int parameterIndex = 0; parameterIndex < Parameters.Count; parameterIndex++)
        {
            if (Parameters[parameterIndex].Identifier == parameterIdentifier)
            {
                return parameterIndex;
            }
        }

        return -1;
    }

    /// <summary>Aktueller Wert.</summary>
    public double GetParameter(int parameterIndex) => Volatile.Read(ref _parameterValues[parameterIndex]);

    /// <summary>Setzt einen Wert (beliebiger Thread); wirkt ab dem nächsten Block.</summary>
    public void SetParameter(int parameterIndex, double value)
    {
        if ((uint)parameterIndex >= (uint)_parameterValues.Length)
        {
            return;
        }

        Volatile.Write(ref _parameterValues[parameterIndex], Parameters[parameterIndex].Clamp(value));
        Interlocked.Increment(ref _parameterVersion);
    }

    /// <summary>Setzt einen Wert über den Bezeichner (unbekannte werden ignoriert).</summary>
    public void SetParameter(string parameterIdentifier, double value) => SetParameter(IndexOf(parameterIdentifier), value);

    /// <summary>Bereitet den Effekt vor (nicht im Echtzeit-Thread).</summary>
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        SampleRate = sampleRate;
        OnPrepare(sampleRate, maximumBlockSize);
        _appliedParameterVersion = -1;
        OnReset();
    }

    /// <summary>Verarbeitet einen Block „an Ort und Stelle“ (Audio-Thread).</summary>
    public void Process(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int currentVersion = Volatile.Read(ref _parameterVersion);
        if (currentVersion != _appliedParameterVersion)
        {
            _appliedParameterVersion = currentVersion;
            OnParametersChanged();
        }

        if (_isResetRequested)
        {
            _isResetRequested = false;
            OnReset();
        }

        if (_isBypassed)
        {
            return;
        }

        bool isMetering = Meter.IsActive;
        if (isMetering)
        {
            Meter.MeasureInput(leftChannel, rightChannel);
        }

        ProcessCore(leftChannel, rightChannel, timing);
        if (isMetering)
        {
            Meter.MeasureOutput(leftChannel, rightChannel, this is IGainReductionSource source ? source.GainReductionDecibels : 0.0);
        }
    }

    /// <summary>Löscht Hallfahnen, Verzögerungen usw. beim nächsten Block.</summary>
    public void RequestReset() => _isResetRequested = true;

    /// <summary>Wert eines Parameters als Ganzzahl (Auswahl-Parameter).</summary>
    protected int ChoiceParameter(int parameterIndex) => (int)Math.Round(GetParameter(parameterIndex));

    /// <summary>Speicher anlegen.</summary>
    protected abstract void OnPrepare(double sampleRate, int maximumBlockSize);

    /// <summary>Koeffizienten aus den Parametern berechnen (Audio-Thread, ohne Allokation).</summary>
    protected abstract void OnParametersChanged();

    /// <summary>Zustand löschen.</summary>
    protected abstract void OnReset();

    /// <summary>Die eigentliche Verarbeitung.</summary>
    protected abstract void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing);
}

/// <summary>Notenwerte für tempo-synchrone Parameter (Delay, Pump, LFO).</summary>
public static class NoteDivisions
{
    /// <summary>Notenwerte mit ihrer Länge in Schlägen.</summary>
    public static IReadOnlyList<(LocalizedName Name, double Beats)> All { get; } =
    [
        (new("1/32", "1/32"), 0.125),
        (new("1/16T", "1/16T"), 1.0 / 6.0),
        (new("1/16", "1/16"), 0.25),
        (new("1/16.", "1/16."), 0.375),
        (new("1/8T", "1/8T"), 1.0 / 3.0),
        (new("1/8", "1/8"), 0.5),
        (new("1/8.", "1/8."), 0.75),
        (new("1/4T", "1/4T"), 2.0 / 3.0),
        (new("1/4", "1/4"), 1.0),
        (new("1/4.", "1/4."), 1.5),
        (new("1/2", "1/2"), 2.0),
        (new("1/1", "1/1"), 4.0),
    ];

    /// <summary>Namen für Auswahl-Parameter.</summary>
    public static IReadOnlyList<LocalizedName> Names { get; } = [.. All.Select(division => division.Name)];

    /// <summary>Index eines Notenwerts nach Länge.</summary>
    public static int IndexOf(double beats)
    {
        for (int divisionIndex = 0; divisionIndex < All.Count; divisionIndex++)
        {
            if (Math.Abs(All[divisionIndex].Beats - beats) < 1e-6)
            {
                return divisionIndex;
            }
        }

        return 5;
    }

    /// <summary>Länge in Schlägen für einen Index.</summary>
    public static double BeatsAt(int divisionIndex) => All[Math.Clamp(divisionIndex, 0, All.Count - 1)].Beats;
}

/// <summary>Externes Steuersignal (Sidechain) für einen Effekt, gültig für den laufenden Block.</summary>
public interface ISidechainSignal
{
    /// <summary>
    /// Liefert das Steuersignal für einen Abschnitt ab <paramref name="timelineSample"/>; false, wenn die Quelle
    /// diesen Abschnitt (noch) nicht berechnet hat – dann regelt der Effekt auf sein eigenes Signal.
    /// </summary>
    bool TryGetBlock(long timelineSample, int frameCount, out ReadOnlySpan<float> leftChannel, out ReadOnlySpan<float> rightChannel);
}
