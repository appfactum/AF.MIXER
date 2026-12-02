namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Computer-Tastatur als Klavier – zum Ausprobieren ohne MIDI-Keyboard.
/// Untere Reihe A S D F G H J K L = weiße Tasten, obere Reihe W E T Z/Y U O = schwarze Tasten,
/// Minus/Plus wechseln die Oktave. Y und Z sind beide belegt, damit deutsche und englische Tastaturen gleich funktionieren.
/// </summary>
public sealed class ComputerKeyboardPiano
{
    /// <summary>Tiefste wählbare Oktave.</summary>
    public const int MinimumOctave = 0;

    /// <summary>Höchste wählbare Oktave.</summary>
    public const int MaximumOctave = 8;

    private static readonly Dictionary<string, int> SemitoneOffsetsByKeyName = new(StringComparer.Ordinal)
    {
        ["A"] = 0,
        ["W"] = 1,
        ["S"] = 2,
        ["E"] = 3,
        ["D"] = 4,
        ["F"] = 5,
        ["T"] = 6,
        ["G"] = 7,
        ["Y"] = 8,
        ["Z"] = 8,
        ["H"] = 9,
        ["U"] = 10,
        ["J"] = 11,
        ["K"] = 12,
        ["O"] = 13,
        ["L"] = 14,
    };

    /// <summary>Beschriftung der Klaviertasten auf dem Bildschirm: Abstand zur Taste A in Halbtönen → Tastenname.</summary>
    public static IReadOnlyList<(int SemitoneOffset, string KeyName)> KeyLabels { get; } =
    [
        (0, "A"), (1, "W"), (2, "S"), (3, "E"), (4, "D"), (5, "F"), (6, "T"), (7, "G"), (8, "Z"),
        (9, "H"), (10, "U"), (11, "J"), (12, "K"), (13, "O"), (14, "L"),
    ];

    /// <summary>Note der Taste A in der aktuellen Oktave.</summary>
    public int BaseNoteNumber => (_octave + 1) * 12;

    private readonly Dictionary<string, int> _soundingNotesByKeyName = new(StringComparer.Ordinal);
    private int _octave = 4;

    /// <summary>Oktave der Taste A (4 = C4, mittleres C).</summary>
    public int Octave
    {
        get => _octave;
        set => _octave = Math.Clamp(value, MinimumOctave, MaximumOctave);
    }

    /// <summary>
    /// Verarbeitet einen Tastendruck. Liefert die anzuschlagende Note, oder null, wenn die Taste
    /// keine Note ist, schon gehalten wird (Tastenwiederholung) oder die Oktave gewechselt hat.
    /// </summary>
    /// <param name="keyName">Name der Taste wie in WPF (<c>Key.ToString()</c>): „A“, „OemPlus“ …</param>
    /// <param name="handled">True, wenn die Taste zum Klavier gehört (dann nicht weiterreichen).</param>
    public int? KeyDown(string keyName, out bool handled)
    {
        handled = true;
        switch (keyName)
        {
            case "OemMinus" or "Subtract":
                Octave--;
                return null;
            case "OemPlus" or "Add":
                Octave++;
                return null;
        }

        if (!SemitoneOffsetsByKeyName.TryGetValue(keyName, out int semitoneOffset))
        {
            handled = false;
            return null;
        }

        if (_soundingNotesByKeyName.ContainsKey(keyName))
        {
            return null;
        }

        int noteNumber = Math.Clamp(((_octave + 1) * 12) + semitoneOffset, 0, 127);
        _soundingNotesByKeyName[keyName] = noteNumber;
        return noteNumber;
    }

    /// <summary>Verarbeitet das Loslassen; liefert die loszulassende Note (auch nach einem Oktavwechsel die richtige).</summary>
    public int? KeyUp(string keyName, out bool handled)
    {
        handled = SemitoneOffsetsByKeyName.ContainsKey(keyName) || keyName is "OemMinus" or "Subtract" or "OemPlus" or "Add";
        if (_soundingNotesByKeyName.Remove(keyName, out int noteNumber))
        {
            return noteNumber;
        }

        return null;
    }

    /// <summary>Lässt alle gehaltenen Noten los (z. B. wenn das Fenster den Fokus verliert).</summary>
    public IReadOnlyList<int> ReleaseAll()
    {
        List<int> releasedNotes = [.. _soundingNotesByKeyName.Values];
        _soundingNotesByKeyName.Clear();
        return releasedNotes;
    }
}
