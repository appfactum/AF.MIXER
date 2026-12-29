using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>Regel, in welchen Durchläufen einer Drum-Spur ein Schlag erklingt.</summary>
public enum DrumPassRule
{
    /// <summary>Jeder n-te Durchlauf (z. B. jeder vierte).</summary>
    EveryNth,

    /// <summary>Nur der erste Durchlauf.</summary>
    OnlyFirst,

    /// <summary>Nur der letzte Durchlauf.</summary>
    OnlyLast,

    /// <summary>Alle außer dem ersten.</summary>
    ExceptFirst,

    /// <summary>Alle außer dem letzten.</summary>
    ExceptLast,
}

/// <summary>Bedingung eines Schlags in einer Drum-Spur mit eigener Länge (unveränderlich, darf geteilt werden).</summary>
/// <param name="Rule">Regel.</param>
/// <param name="Interval">Abstand der Durchläufe bei <see cref="DrumPassRule.EveryNth"/>.</param>
/// <param name="Offset">Erster Durchlauf (ab 0), in dem der Schlag bei <see cref="DrumPassRule.EveryNth"/> erklingt.</param>
public sealed record DrumPassCondition(DrumPassRule Rule, int Interval = 1, int Offset = 0)
{
    /// <summary>True, wenn der Schlag in diesem Durchlauf erklingt. Gibt es nur einen, erklingt er außer bei „jedes n. Mal“ immer.</summary>
    /// <param name="passIndex">Durchlauf ab 0.</param>
    /// <param name="passCount">Zahl der Durchläufe im Clip.</param>
    public bool Plays(int passIndex, int passCount) => Rule switch
    {
        DrumPassRule.OnlyFirst => passIndex == 0,
        DrumPassRule.OnlyLast => passIndex == passCount - 1,
        DrumPassRule.ExceptFirst => passIndex > 0 || passCount <= 1,
        DrumPassRule.ExceptLast => passIndex < passCount - 1 || passCount <= 1,
        _ => PositiveModulo(passIndex - Offset, Math.Max(1, Interval)) == 0,
    };

    /// <summary>Dieselbe Bedingung, wenn vorne so viele Durchläufe wegfallen (Clip geteilt).</summary>
    public DrumPassCondition Shift(int removedPassCount)
        => Rule == DrumPassRule.EveryNth ? this with { Offset = PositiveModulo(Offset - removedPassCount, Math.Max(1, Interval)) } : this;

    private static int PositiveModulo(int value, int divisor) => ((value % divisor) + divisor) % divisor;
}

/// <summary>Ausnahme in einem einzelnen Durchlauf einer Drum-Spur („Nur hier“).</summary>
public sealed class DrumLaneException
{
    /// <summary>Durchlauf ab 0.</summary>
    public int PassIndex { get; set; }

    /// <summary>Beginn des Muster-Schlags, den die Ausnahme ersetzt; null = zusätzlicher Schlag.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ReplacedStartBeat { get; set; }

    /// <summary>Was stattdessen erklingt (Beginn ab Anfang des Durchlaufs); null = nichts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NoteDefinition? Hit { get; set; }

    /// <summary>Tiefe Kopie.</summary>
    public DrumLaneException Clone() => new() { PassIndex = PassIndex, ReplacedStartBeat = ReplacedStartBeat, Hit = Hit?.Clone() };
}

/// <summary>
/// Drum-Spur mit eigener Länge: Das kurze Muster wiederholt sich bis zum Clip-Ende. Die fertigen Schläge stehen zusätzlich
/// in <see cref="MidiClipDefinition.Notes"/>; Wiedergabe, Launcher, Export und Visualizer lesen nur diese.
/// </summary>
public sealed class DrumLanePattern
{
    /// <summary>Kürzeste Länge in Schlägen (schützt vor beschädigten Dateien).</summary>
    public const double MinimumLengthBeats = 1.0 / 16.0;

    /// <summary>Sound (Notennummer).</summary>
    public int NoteNumber { get; set; }

    /// <summary>Länge des Musters in Schlägen.</summary>
    public double LengthBeats
    {
        get;
        set => field = double.IsFinite(value) ? Math.Max(MinimumLengthBeats, value) : MinimumLengthBeats;
    } = 4.0;

    /// <summary>Clip-Länge, für die die Noten zuletzt gerechnet wurden.</summary>
    public double ComposedClipLengthBeats { get; set; }

    /// <summary>Schläge des Musters, Beginn ab Musteranfang (bei „früh“ gespielten auch knapp davor).</summary>
    public List<NoteDefinition> Hits { get; set; } = [];

    /// <summary>Ausnahmen einzelner Durchläufe.</summary>
    public List<DrumLaneException> Exceptions { get; set; } = [];

    /// <summary>Tiefe Kopie.</summary>
    public DrumLanePattern Clone() => new()
    {
        NoteNumber = NoteNumber,
        LengthBeats = LengthBeats,
        ComposedClipLengthBeats = ComposedClipLengthBeats,
        Hits = [.. Hits.Select(hit => hit.Clone())],
        Exceptions = [.. Exceptions.Select(exception => exception.Clone())],
    };

    /// <summary>True, wenn beide Spuren dasselbe Muster haben.</summary>
    public bool IsSameAs(DrumLanePattern other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return NoteNumber == other.NoteNumber && DrumLanes.AreClose(LengthBeats, other.LengthBeats)
            && Hits.Count == other.Hits.Count && Exceptions.Count == other.Exceptions.Count
            && Hits.Zip(other.Hits).All(pair => DrumLanes.AreSameHit(pair.First, pair.Second))
            && Exceptions.Zip(other.Exceptions).All(pair => AreSame(pair.First, pair.Second));
    }

    private static bool AreSame(DrumLaneException first, DrumLaneException second)
        => first.PassIndex == second.PassIndex
            && (first.ReplacedStartBeat is double firstStart
                ? second.ReplacedStartBeat is double secondStart && DrumLanes.AreClose(firstStart, secondStart)
                : second.ReplacedStartBeat is null)
            && (first.Hit is null || second.Hit is null ? first.Hit is null && second.Hit is null : DrumLanes.AreSameHit(first.Hit, second.Hit));
}
