using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>
/// Eigene Einstellungen einer Zeile im Drum-Editor. Unveränderlich: Änderungen ersetzen das Objekt und die Liste im Clip,
/// daher darf der Audio-Thread jederzeit lesen.
/// </summary>
/// <param name="NoteNumber">Sound (Notennummer).</param>
public sealed record DrumRowSettings(int NoteNumber)
{
    /// <summary>Eigene Schrittweite in Schlägen; null = wie im Editor gewählt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? StepBeats { get; init; }

    /// <summary>Eigener Swing in Prozent (50 bis 75); null = wie der Clip.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SwingPercent { get; init; }

    /// <summary>Gesperrt: Vorlagen, Vorschläge, Variation und Fill lassen die Zeile stehen.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsLocked { get; init; }

    /// <summary>True, wenn nichts eingestellt ist.</summary>
    [JsonIgnore]
    public bool IsDefault => StepBeats is null && SwingPercent is null && !IsLocked;
}

/// <summary>Liest und ändert die Zeilen-Einstellungen eines Clips. Lesen fordert keinen Speicher an.</summary>
public static class DrumRows
{
    private const double MinimumStepBeats = 1.0 / 64.0;

    /// <summary>Einstellungen eines Sounds oder null.</summary>
    /// <param name="rows">Einstellungen des Clips (null = keine).</param>
    /// <param name="noteNumber">Sound.</param>
    public static DrumRowSettings? Find(DrumRowSettings[]? rows, int noteNumber)
    {
        if (rows is not null)
        {
            foreach (DrumRowSettings row in rows)
            {
                if (row.NoteNumber == noteNumber)
                {
                    return row;
                }
            }
        }

        return null;
    }

    /// <summary>Schrittweite eines Sounds: die eigene, sonst <paramref name="editorStepBeats"/>.</summary>
    public static double StepBeats(MidiClipDefinition clip, int noteNumber, double editorStepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return Find(clip.DrumRows, noteNumber)?.StepBeats is double stepBeats && stepBeats >= MinimumStepBeats ? stepBeats : editorStepBeats;
    }

    /// <summary>Swing eines Sounds in Prozent: der eigene, sonst der des Clips.</summary>
    public static double SwingPercent(MidiClipDefinition clip, int noteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return Find(clip.DrumRows, noteNumber)?.SwingPercent ?? clip.SwingPercent;
    }

    /// <summary>True, wenn die Zeile gesperrt ist.</summary>
    public static bool IsLocked(MidiClipDefinition clip, int noteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return Find(clip.DrumRows, noteNumber)?.IsLocked == true;
    }

    /// <summary>Ändert die Einstellungen eines Sounds; die Liste wird ersetzt, leere Einträge fallen weg.</summary>
    public static void Update(MidiClipDefinition clip, int noteNumber, Func<DrumRowSettings, DrumRowSettings> change)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(change);
        DrumRowSettings changed = change(Find(clip.DrumRows, noteNumber) ?? new DrumRowSettings(noteNumber)) with { NoteNumber = noteNumber };
        store(clip, (clip.DrumRows ?? []).Where(row => row.NoteNumber != noteNumber).Append(changed));
    }

    /// <summary>Tauscht die Einstellungen zweier Sounds.</summary>
    public static void Swap(MidiClipDefinition clip, int firstNoteNumber, int secondNoteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        store(clip, (clip.DrumRows ?? []).Select(row => row.NoteNumber == firstNoteNumber ? row with { NoteNumber = secondNoteNumber }
            : row.NoteNumber == secondNoteNumber ? row with { NoteNumber = firstNoteNumber } : row));
    }

    /// <summary>True, wenn beide Clips dieselben Einstellungen haben.</summary>
    public static bool AreSame(DrumRowSettings[]? first, DrumRowSettings[]? second)
        => ReferenceEquals(first, second) || (first ?? []).AsSpan().SequenceEqual(second ?? []);

    private static void store(MidiClipDefinition clip, IEnumerable<DrumRowSettings> rows)
    {
        DrumRowSettings[] kept = [.. rows.Where(row => !row.IsDefault).OrderBy(row => row.NoteNumber)];
        clip.DrumRows = kept.Length == 0 ? null : kept;
    }
}
