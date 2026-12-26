using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>Aufgabe eines Rings im Sequenzer AF Rondo.</summary>
public enum RondoRingKind
{
    /// <summary>Wann ein Ton kommt.</summary>
    Rhythm,

    /// <summary>Welcher Ton des Akkords oder der Tonart.</summary>
    Pitch,

    /// <summary>Wie laut.</summary>
    Strength,

    /// <summary>Kurz, lang oder gebunden.</summary>
    Length,

    /// <summary>Bewegt einen Schnellregler des Instruments.</summary>
    Motion,

    /// <summary>Schläge eines Schlagzeug-Klangs; der Wert ist die Anschlagstärke.</summary>
    Drum,
}

/// <summary>Laufrichtung eines Rings.</summary>
public enum RondoDirection
{
    /// <summary>Vorwärts.</summary>
    Forward,

    /// <summary>Rückwärts.</summary>
    Backward,

    /// <summary>Hin und zurück.</summary>
    PingPong,
}

/// <summary>Woher die Töne kommen.</summary>
public enum RondoToneSource
{
    /// <summary>Nur Töne des Akkords.</summary>
    ChordTones,

    /// <summary>Alle Töne der Tonart, gezählt ab dem Grundton des Akkords.</summary>
    ScaleTones,
}

/// <summary>Woher die Akkorde kommen.</summary>
public enum RondoHarmonySource
{
    /// <summary>Aus den anderen Spuren des Songs.</summary>
    Song,

    /// <summary>Aus der eigenen Akkordfolge des Musters (ein Akkord je Takt).</summary>
    Own,
}

/// <summary>Die vier großen Regler.</summary>
public enum RondoMacro
{
    /// <summary>Dichte: weniger oder mehr Töne als gezeichnet.</summary>
    Density,

    /// <summary>Umfang: wie weit die Tonhöhen auseinanderliegen.</summary>
    Range,

    /// <summary>Überraschung: wie oft der Zufall eingreift.</summary>
    Surprise,

    /// <summary>Schwung: gerade Schritte dazwischen kommen später.</summary>
    Swing,
}

/// <summary>Bedingung einer Regel.</summary>
public enum RondoCondition
{
    /// <summary>Am Ende jedes n-ten Durchlaufs.</summary>
    EveryNthPass,

    /// <summary>Nach einer Pause.</summary>
    AfterRest,

    /// <summary>Wenn eine andere Spur spielt.</summary>
    SourcePlays,

    /// <summary>Wenn eine andere Spur schweigt.</summary>
    SourceSilent,

    /// <summary>Beim Akkordwechsel.</summary>
    NewChord,

    /// <summary>Am Taktanfang.</summary>
    BarStart,
}

/// <summary>Wirkung einer Regel.</summary>
public enum RondoAction
{
    /// <summary>Die Spur macht Platz (Ton entfällt).</summary>
    Rest,

    /// <summary>Wirbel.</summary>
    Roll,

    /// <summary>Eine Oktave höher.</summary>
    OctaveUp,

    /// <summary>Eine Oktave tiefer.</summary>
    OctaveDown,

    /// <summary>Betont.</summary>
    Accent,

    /// <summary>Auf den Grundton.</summary>
    RootNote,

    /// <summary>Langer Ton.</summary>
    LongNote,

    /// <summary>Alle Schritte spielen.</summary>
    Fill,
}

/// <summary>Ein Schritt eines Rings.</summary>
/// <param name="Value">0 … 1; beim Rhythmus und beim Schlagzeug bedeutet 0 „Pause“.</param>
/// <param name="Chance">Wahrscheinlichkeit 0 … 1, mit der der Schritt spielt.</param>
/// <param name="Repeats">Schläge eines Wirbels (1 = kein Wirbel).</param>
public readonly record struct RondoStep(double Value, double Chance = 1.0, int Repeats = 1)
{
    /// <summary>Der Schritt spielt (Rhythmus und Schlagzeug).</summary>
    [JsonIgnore]
    public bool IsOn => Value > 0.0;
}

/// <summary>Ein Ring: eine Reihe von Schritten mit eigener Länge und Geschwindigkeit.</summary>
public sealed class RondoRing
{
    /// <summary>Kleinste Schrittzahl.</summary>
    public const int MinimumStepCount = 1;

    /// <summary>Größte Schrittzahl.</summary>
    public const int MaximumStepCount = 64;

    /// <summary>Aufgabe.</summary>
    public RondoRingKind Kind { get; set; }

    /// <summary>Schritte; nach dem Verkürzen bleiben die abgeschnittenen erhalten und kommen beim Verlängern zurück.</summary>
    public List<RondoStep> Steps { get; set; } = [];

    /// <summary>Schrittzahl des Rings.</summary>
    public int StepCount { get; set; } = 16;

    /// <summary>Dauer eines Schritts in Schlägen (0,25 = Sechzehntel).</summary>
    public double StepBeats { get; set; } = 0.25;

    /// <summary>Laufrichtung.</summary>
    public RondoDirection Direction { get; set; }

    /// <summary>Variationen lassen diesen Ring unverändert.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Stumm (nur Schlagzeug-Ringe).</summary>
    public bool IsMuted { get; set; }

    /// <summary>MIDI-Note eines Schlagzeug-Rings.</summary>
    public int NoteNumber { get; set; } = 36;

    /// <summary>Zahl der Schritte, die gültig und vorhanden sind (mindestens 1).</summary>
    [JsonIgnore]
    public int ActiveStepCount => Math.Clamp(StepCount, MinimumStepCount, MaximumStepCount);

    /// <summary>Gültige Schrittdauer.</summary>
    [JsonIgnore]
    public double SafeStepBeats => double.IsFinite(StepBeats) ? Math.Clamp(StepBeats, 1.0 / 16.0, 4.0) : 0.25;

    /// <summary>Schritt an einer Stelle; fehlende Schritte sind Pausen bzw. Mittelwerte.</summary>
    public RondoStep StepAt(int stepIndex) => (uint)stepIndex < (uint)Steps.Count ? Steps[stepIndex] : DefaultStep;

    /// <summary>Schritt für neue Plätze.</summary>
    [JsonIgnore]
    public RondoStep DefaultStep => Kind is RondoRingKind.Rhythm or RondoRingKind.Drum ? new RondoStep(0.0) : new RondoStep(0.5);

    /// <summary>Setzt einen Schritt und füllt Lücken davor.</summary>
    public void SetStep(int stepIndex, RondoStep step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stepIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(stepIndex, MaximumStepCount);
        while (Steps.Count <= stepIndex)
        {
            Steps.Add(DefaultStep);
        }

        Steps[stepIndex] = step;
    }

    /// <summary>Index des Schritts, der beim <paramref name="stepNumber"/>-ten Schritt seit dem Anfang an der Reihe ist.</summary>
    public int IndexAt(long stepNumber)
    {
        int count = ActiveStepCount;
        if (count == 1)
        {
            return 0;
        }

        if (Direction == RondoDirection.PingPong)
        {
            int period = (2 * count) - 2;
            int turn = (int)(((stepNumber % period) + period) % period);
            return turn < count ? turn : period - turn;
        }

        int index = (int)(((stepNumber % count) + count) % count);
        return Direction == RondoDirection.Backward ? count - 1 - index : index;
    }

    /// <summary>Nummer des Schritts an einer Position (Schläge seit dem Anfang des Musters).</summary>
    public long StepNumberAt(double patternBeat) => (long)Math.Floor((patternBeat / SafeStepBeats) + 1e-6);

    /// <summary>Schritt an einer Position (Schläge seit dem Anfang des Musters).</summary>
    public RondoStep StepAtBeat(double patternBeat) => StepAt(IndexAt(StepNumberAt(patternBeat)));

    /// <summary>Dreht den Ring: positive Werte schieben alles nach hinten.</summary>
    public void Rotate(int stepOffset)
    {
        int count = ActiveStepCount;
        RondoStep[] rotated = new RondoStep[count];
        for (int stepIndex = 0; stepIndex < count; stepIndex++)
        {
            rotated[(((stepIndex + stepOffset) % count) + count) % count] = StepAt(stepIndex);
        }

        for (int stepIndex = 0; stepIndex < count; stepIndex++)
        {
            SetStep(stepIndex, rotated[stepIndex]);
        }
    }

    /// <summary>Kopie.</summary>
    public RondoRing Clone()
    {
        RondoRing copy = (RondoRing)MemberwiseClone();
        copy.Steps = [.. Steps];
        return copy;
    }
}

/// <summary>Eine Regel als Satz: „Wenn … , dann …“.</summary>
public sealed class RondoRule
{
    /// <summary>Jede Note der Quelle zählt.</summary>
    public const int AnyNote = -1;

    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Bedingung.</summary>
    public RondoCondition Condition { get; set; }

    /// <summary>Wirkung.</summary>
    public RondoAction Action { get; set; }

    /// <summary>„Jeden n-ten Durchlauf“ (2 … 16).</summary>
    public int PassInterval { get; set; } = 4;

    /// <summary>Spur, auf die die Regel hört (<see cref="Guid.Empty"/> = noch keine).</summary>
    public Guid SourceTrackIdentifier { get; set; }

    /// <summary>Nur diese Note der Quelle (z. B. die Kick) oder <see cref="AnyNote"/>.</summary>
    public int SourceNoteNumber { get; set; } = AnyNote;

    /// <summary>True, wenn die Bedingung eine andere Spur braucht.</summary>
    [JsonIgnore]
    public bool NeedsSource => Condition is RondoCondition.SourcePlays or RondoCondition.SourceSilent;

    /// <summary>Kopie.</summary>
    public RondoRule Clone() => (RondoRule)MemberwiseClone();
}

/// <summary>
/// Ein Muster von AF Rondo: Ringe mit eigener Schrittzahl, vier große Regler und Regeln. Aus dem Muster rechnet
/// <see cref="RondoComposer"/> Noten; dieselben Eingaben ergeben immer dieselben Noten.
/// </summary>
public sealed class RondoPattern
{
    /// <summary>Höchstzahl der Ringe.</summary>
    public const int MaximumRingCount = 8;

    /// <summary>Höchstzahl der Regeln.</summary>
    public const int MaximumRuleCount = 8;

    /// <summary>Startwert aller Zufallswerte.</summary>
    public int Seed { get; set; } = 1;

    /// <summary>Ringe von außen nach innen.</summary>
    public List<RondoRing> Rings { get; set; } = [];

    /// <summary>Dichte 0 … 1 (0,5 = wie gezeichnet).</summary>
    public double Density { get; set; } = 0.5;

    /// <summary>Umfang 0 … 1.</summary>
    public double Range { get; set; } = 0.5;

    /// <summary>Überraschung 0 … 1.</summary>
    public double Surprise { get; set; }

    /// <summary>Schwung 0 … 1.</summary>
    public double Swing { get; set; }

    /// <summary>Woher die Töne kommen.</summary>
    public RondoToneSource ToneSource { get; set; }

    /// <summary>Gleichzeitige Töne 1 … 4.</summary>
    public int VoiceCount { get; set; } = 1;

    /// <summary>Lage: um diese MIDI-Note liegt der Grundton.</summary>
    public int CenterNote { get; set; } = 60;

    /// <summary>Woher die Akkorde kommen.</summary>
    public RondoHarmonySource HarmonySource { get; set; }

    /// <summary>Eigene Akkordfolge: Stufen 1 … 7, ein Akkord je Takt.</summary>
    public List<int> Progression { get; set; } = [];

    /// <summary>Regeln.</summary>
    public List<RondoRule> Rules { get; set; } = [];

    /// <summary>Schnellregler, den der Ring „Bewegung“ führt; leer = keiner.</summary>
    public string MotionTarget { get; set; } = string.Empty;

    /// <summary>Stärke der Bewegung 0 … 1.</summary>
    public double MotionDepth { get; set; } = 0.6;

    /// <summary>Stelle im Muster, an der der Clip beginnt (nach Teilen oder Kürzen am Anfang), in Schlägen.</summary>
    public double PhaseBeats { get; set; }

    /// <summary>True für Schlagzeug-Muster (jeder Ring ist ein Klang).</summary>
    [JsonIgnore]
    public bool IsDrums => Rings.Exists(ring => ring.Kind == RondoRingKind.Drum);

    /// <summary>Ring einer Aufgabe oder null.</summary>
    public RondoRing? Ring(RondoRingKind kind) => Rings.Find(ring => ring.Kind == kind);

    /// <summary>Wert eines großen Reglers.</summary>
    public double MacroValue(RondoMacro macro) => macro switch
    {
        RondoMacro.Density => Density,
        RondoMacro.Range => Range,
        RondoMacro.Surprise => Surprise,
        _ => Swing,
    };

    /// <summary>Setzt einen großen Regler (0 … 1).</summary>
    public void SetMacroValue(RondoMacro macro, double value)
    {
        double clamped = double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
        switch (macro)
        {
            case RondoMacro.Density:
                Density = clamped;
                break;
            case RondoMacro.Range:
                Range = clamped;
                break;
            case RondoMacro.Surprise:
                Surprise = clamped;
                break;
            default:
                Swing = clamped;
                break;
        }
    }

    /// <summary>
    /// Länge eines Durchlaufs in Schlägen: der Rhythmus-Ring, beim Schlagzeug der längste Ring. Danach zählt
    /// „jeden n-ten Durchlauf“.
    /// </summary>
    public double PassBeats()
    {
        double longest = 0.0;
        foreach (RondoRing ring in Rings)
        {
            if (ring.Kind is RondoRingKind.Rhythm or RondoRingKind.Drum)
            {
                longest = Math.Max(longest, ring.ActiveStepCount * ring.SafeStepBeats);
            }
        }

        return longest > 0.0 ? longest : 4.0;
    }

    /// <summary>Tiefe Kopie.</summary>
    public RondoPattern Clone()
    {
        RondoPattern copy = (RondoPattern)MemberwiseClone();
        copy.Rings = [.. Rings.Select(ring => ring.Clone())];
        copy.Rules = [.. Rules.Select(rule => rule.Clone())];
        copy.Progression = [.. Progression];
        return copy;
    }

    /// <summary>True, wenn beide Muster gleich sind.</summary>
    public bool IsSameAs(RondoPattern other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Seed == other.Seed && Density == other.Density && Range == other.Range && Surprise == other.Surprise && Swing == other.Swing
            && ToneSource == other.ToneSource && VoiceCount == other.VoiceCount && CenterNote == other.CenterNote && HarmonySource == other.HarmonySource
            && MotionTarget == other.MotionTarget && MotionDepth == other.MotionDepth && PhaseBeats == other.PhaseBeats
            && Progression.SequenceEqual(other.Progression)
            && Rings.Count == other.Rings.Count && Rules.Count == other.Rules.Count
            && Rings.Zip(other.Rings).All(pair => isSameRing(pair.First, pair.Second))
            && Rules.Zip(other.Rules).All(pair => isSameRule(pair.First, pair.Second));
    }

    private static bool isSameRing(RondoRing first, RondoRing second)
        => first.Kind == second.Kind && first.StepCount == second.StepCount && first.StepBeats == second.StepBeats && first.Direction == second.Direction
            && first.IsHeld == second.IsHeld && first.IsMuted == second.IsMuted && first.NoteNumber == second.NoteNumber && first.Steps.SequenceEqual(second.Steps);

    private static bool isSameRule(RondoRule first, RondoRule second)
        => first.IsEnabled == second.IsEnabled && first.Condition == second.Condition && first.Action == second.Action && first.PassInterval == second.PassInterval
            && first.SourceTrackIdentifier == second.SourceTrackIdentifier && first.SourceNoteNumber == second.SourceNoteNumber;
}
