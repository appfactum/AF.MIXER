namespace AF.Mixer.Dsp;

/// <summary>
/// Gedrückte Tasten eines monofonen Instruments mit „Zuletzt gespielt“-Priorität.
/// Feste Kapazität, keine Allokationen im Echtzeit-Thread.
/// </summary>
public sealed class HeldNoteList
{
    private const int Capacity = 32;

    private readonly int[] _heldNoteNumbers = new int[Capacity];
    private int _heldNoteCount;

    /// <summary>Anzahl gedrückter Tasten.</summary>
    public int Count => _heldNoteCount;

    /// <summary>Zuletzt gedrückte, noch gehaltene Taste; −1, wenn keine.</summary>
    public int TopNoteNumber => _heldNoteCount > 0 ? _heldNoteNumbers[_heldNoteCount - 1] : -1;

    /// <summary>Tiefste gehaltene Taste; −1, wenn keine.</summary>
    public int LowestNoteNumber
    {
        get
        {
            int lowest = -1;
            for (int noteIndex = 0; noteIndex < _heldNoteCount; noteIndex++)
            {
                if (lowest < 0 || _heldNoteNumbers[noteIndex] < lowest)
                {
                    lowest = _heldNoteNumbers[noteIndex];
                }
            }

            return lowest;
        }
    }

    /// <summary>Höchste gehaltene Taste; −1, wenn keine.</summary>
    public int HighestNoteNumber
    {
        get
        {
            int highest = -1;
            for (int noteIndex = 0; noteIndex < _heldNoteCount; noteIndex++)
            {
                highest = Math.Max(highest, _heldNoteNumbers[noteIndex]);
            }

            return highest;
        }
    }

    /// <summary>Fügt eine Taste hinzu (ein bereits gehaltener Ton rückt nach oben).</summary>
    public void Push(int noteNumber)
    {
        Remove(noteNumber);
        if (_heldNoteCount == Capacity)
        {
            Array.Copy(_heldNoteNumbers, 1, _heldNoteNumbers, 0, Capacity - 1);
            _heldNoteCount--;
        }

        _heldNoteNumbers[_heldNoteCount] = noteNumber;
        _heldNoteCount++;
    }

    /// <summary>Entfernt eine losgelassene Taste.</summary>
    public void Remove(int noteNumber)
    {
        for (int noteIndex = 0; noteIndex < _heldNoteCount; noteIndex++)
        {
            if (_heldNoteNumbers[noteIndex] != noteNumber)
            {
                continue;
            }

            int followingNoteCount = _heldNoteCount - noteIndex - 1;
            if (followingNoteCount > 0)
            {
                Array.Copy(_heldNoteNumbers, noteIndex + 1, _heldNoteNumbers, noteIndex, followingNoteCount);
            }

            _heldNoteCount--;
            return;
        }
    }

    /// <summary>Löst alle Tasten.</summary>
    public void Clear() => _heldNoteCount = 0;
}
