using AF.Mixer.Model;

namespace AF.Mixer.Engine.Automation;

/// <summary>
/// Unveränderliche Kopie einer Automationskurve für den Audio-Thread. Die Oberfläche baut nach jeder Änderung eine neue
/// und tauscht sie als Ganzes aus.
/// </summary>
public sealed class AutomationCurve
{
    private readonly double[] _beats;
    private readonly double[] _values;
    private readonly double[] _tensions;
    private readonly AutomationCurveShape[] _shapes;

    /// <summary>Erzeugt die Kurve aus Punkten (werden nach Position sortiert).</summary>
    public AutomationCurve(IEnumerable<AutomationPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        AutomationPoint[] sortedPoints = [.. points.Where(point => double.IsFinite(point.Beat) && double.IsFinite(point.Value)).OrderBy(point => point.Beat)];
        _beats = [.. sortedPoints.Select(point => point.Beat)];
        _values = [.. sortedPoints.Select(point => point.Value)];
        _tensions = [.. sortedPoints.Select(point => Math.Clamp(point.Tension, -1.0, 1.0))];
        _shapes = [.. sortedPoints.Select(point => point.Shape)];
    }

    /// <summary>Anzahl der Punkte.</summary>
    public int PointCount => _beats.Length;

    /// <summary>
    /// Fortschritt innerhalb eines gebogenen Abschnitts: Spannung 0 = gerade, positiv = langsamer Beginn,
    /// negativ = schneller Beginn.
    /// </summary>
    public static double ShapeProgress(double linearProgress, double tension)
    {
        double clampedProgress = Math.Clamp(linearProgress, 0.0, 1.0);
        return Math.Abs(tension) < 1e-6 ? clampedProgress : Math.Pow(clampedProgress, Math.Pow(4.0, tension));
    }

    /// <summary>Wert an einer Position; vor dem ersten und nach dem letzten Punkt gilt deren Wert. Leer: NaN.</summary>
    public double ValueAt(double beat)
    {
        int pointCount = _beats.Length;
        if (pointCount == 0)
        {
            return double.NaN;
        }

        if (beat <= _beats[0])
        {
            return _values[0];
        }

        if (beat >= _beats[pointCount - 1])
        {
            return _values[pointCount - 1];
        }

        int lowIndex = 0;
        int highIndex = pointCount - 1;
        while (highIndex - lowIndex > 1)
        {
            int middleIndex = (lowIndex + highIndex) >> 1;
            if (_beats[middleIndex] <= beat)
            {
                lowIndex = middleIndex;
            }
            else
            {
                highIndex = middleIndex;
            }
        }

        double segmentLength = _beats[highIndex] - _beats[lowIndex];
        if (segmentLength <= 1e-12 || _shapes[lowIndex] == AutomationCurveShape.Hold)
        {
            return _values[lowIndex];
        }

        double progress = (beat - _beats[lowIndex]) / segmentLength;
        if (_shapes[lowIndex] == AutomationCurveShape.Curve)
        {
            progress = ShapeProgress(progress, _tensions[lowIndex]);
        }

        return _values[lowIndex] + ((_values[highIndex] - _values[lowIndex]) * progress);
    }
}

/// <summary>Unveränderliche Kopie eines LFO für den Audio-Thread.</summary>
public sealed class ModulatorState
{
    /// <summary>Erzeugt den Zustand aus der Definition.</summary>
    public ModulatorState(ModulatorDefinition definition, double depth)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Shape = definition.Shape;
        IsSynced = definition.IsSynced;
        PeriodBeats = Math.Clamp(definition.PeriodBeats, 1.0 / 16.0, 64.0);
        RateHertz = Math.Clamp(definition.RateHertz, 0.01, 40.0);
        Depth = Math.Clamp(depth, 0.0, 1.0);
        Seed = definition.Identifier.GetHashCode();
    }

    /// <summary>Form.</summary>
    public ModulatorShape Shape { get; }

    /// <summary>Tempo-synchron.</summary>
    public bool IsSynced { get; }

    /// <summary>Periode in Schlägen.</summary>
    public double PeriodBeats { get; }

    /// <summary>Frequenz in Hz.</summary>
    public double RateHertz { get; }

    /// <summary>Tiefe 0 … 1.</summary>
    public double Depth { get; }

    /// <summary>Startwert für die Zufallsform (gleiches Ergebnis bei jedem Abspielen und im Export).</summary>
    public int Seed { get; }

    /// <summary>Wert −1 … +1 an einer Stelle.</summary>
    public double ValueAt(double beat, double seconds)
    {
        double phase = IsSynced ? beat / PeriodBeats : seconds * RateHertz;
        double cycleIndex = Math.Floor(phase);
        double fraction = phase - cycleIndex;
        return Shape switch
        {
            ModulatorShape.Triangle => 1.0 - (4.0 * Math.Abs(fraction - 0.5)),
            ModulatorShape.Saw => (2.0 * fraction) - 1.0,
            ModulatorShape.Square => fraction < 0.5 ? 1.0 : -1.0,
            ModulatorShape.Random => RandomValue((long)cycleIndex),
            _ => Math.Sin(2.0 * Math.PI * fraction),
        };
    }

    private double RandomValue(long cycleIndex)
    {
        ulong hash = unchecked(((ulong)cycleIndex * 0x9E3779B97F4A7C15UL) ^ (uint)Seed);
        hash ^= hash >> 33;
        hash = unchecked(hash * 0xFF51AFD7ED558CCDUL);
        hash ^= hash >> 33;
        return ((hash & 0xFFFFFF) / (double)0xFFFFFF * 2.0) - 1.0;
    }
}

/// <summary>
/// Ein automatisierbarer Parameter eines Kanals: Kurve, Trim-Versatz, Modulatoren und der Zustand der Aufnahme.
/// Die Oberfläche setzt die Eigenschaften, der Audio-Thread liest sie (alle Felder werden atomar getauscht).
/// </summary>
public sealed class ParameterAutomation
{
    private AutomationCurve? _curve;
    private ModulatorState[] _modulators = [];
    private double _trimOffset;
    private double _manualValue;
    private double _lastValue;
    private volatile bool _isOverridden;

    /// <summary>Erzeugt den Parameter.</summary>
    public ParameterAutomation(string channelKey, string targetKey, double minimum, double maximum, double manualValue)
    {
        ChannelKey = channelKey;
        TargetKey = targetKey;
        Minimum = minimum;
        Maximum = Math.Max(minimum, maximum);
        _manualValue = manualValue;
        _lastValue = manualValue;
    }

    /// <summary>Kanal („track:{Guid}“, „bus:{Guid}“, „return:{Index}“, „master“).</summary>
    public string ChannelKey { get; }

    /// <summary>Ziel („volume“, „pan“, „send:{i}“, „fx:{Effekt}:{Parameter}“).</summary>
    public string TargetKey { get; }

    /// <summary>Kleinster Wert.</summary>
    public double Minimum { get; }

    /// <summary>Größter Wert.</summary>
    public double Maximum { get; }

    /// <summary>Kurve (null = keine).</summary>
    public AutomationCurve? Curve
    {
        get => Volatile.Read(ref _curve);
        set => Volatile.Write(ref _curve, value);
    }

    /// <summary>Modulatoren (LFO) auf diesem Parameter.</summary>
    public IReadOnlyList<ModulatorState> Modulators
    {
        get => Volatile.Read(ref _modulators);
        set => Volatile.Write(ref _modulators, [.. value]);
    }

    /// <summary>Versatz im Trim-Modus.</summary>
    public double TrimOffset
    {
        get => Volatile.Read(ref _trimOffset);
        set => Volatile.Write(ref _trimOffset, value);
    }

    /// <summary>Reglerwert ohne Automation (Grundwert für Modulatoren und beim Überschreiben).</summary>
    public double ManualValue
    {
        get => Volatile.Read(ref _manualValue);
        set => Volatile.Write(ref _manualValue, value);
    }

    /// <summary>True während der Aufnahme (Touch, Latch, Schreiben): der Regler gilt, nicht die Kurve.</summary>
    public bool IsOverridden
    {
        get => _isOverridden;
        set => _isOverridden = value;
    }

    /// <summary>Kurve mit Punkten oder Modulator vorhanden.</summary>
    public bool IsActive => Curve is { PointCount: > 0 } || Modulators.Count > 0;

    /// <summary>Zuletzt im Audio-Thread berechneter Wert (Anzeige an der Abspielposition).</summary>
    public double LastValue => Volatile.Read(ref _lastValue);

    /// <summary>Wert an einer Stelle (Audio-Thread oder Anzeige).</summary>
    public double Resolve(double manualValue, double beat, double seconds)
    {
        AutomationCurve? curve = Curve;
        double value = !_isOverridden && curve is { PointCount: > 0 } ? curve.ValueAt(beat) + TrimOffset : manualValue;
        ModulatorState[] modulators = Volatile.Read(ref _modulators);
        for (int modulatorIndex = 0; modulatorIndex < modulators.Length; modulatorIndex++)
        {
            ModulatorState modulator = modulators[modulatorIndex];
            value += modulator.ValueAt(beat, seconds) * modulator.Depth * (Maximum - Minimum) * 0.5;
        }

        double clampedValue = Math.Clamp(value, Minimum, Maximum);
        Volatile.Write(ref _lastValue, clampedValue);
        return clampedValue;
    }

    /// <summary>Wert mit dem gespeicherten Reglerwert als Grundlage.</summary>
    public double Resolve(double beat, double seconds) => Resolve(ManualValue, beat, seconds);
}

/// <summary>Bindung eines automatisierten Effektparameters an den laufenden Effekt.</summary>
/// <param name="Effect">Laufender Effekt.</param>
/// <param name="ParameterIndex">Index des Parameters.</param>
/// <param name="Automation">Kurve und Modulatoren.</param>
public sealed record EffectParameterAutomation(AF.Mixer.Dsp.Effects.AudioEffect Effect, int ParameterIndex, ParameterAutomation Automation);
