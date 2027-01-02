namespace AF.Mixer.ViewModels.Midi;

/// <summary>
/// Findet gespeicherte MIDI-Geräte wieder. Windows nennt dasselbe Gerät je nach Schnittstelle etwas anders (die ältere
/// kürzt Namen auf 31 Zeichen): Fehlt der gespeicherte Name, gilt das einzige Gerät mit passendem Namen.
/// </summary>
public static class MidiDeviceNames
{
    private const int MinimumLength = 4;
    private static IReadOnlyList<string> knownInputs = [];

    /// <summary>Die gerade vorhandenen Eingänge (als Ganzes ersetzen; beliebiger Thread).</summary>
    public static IReadOnlyList<string> KnownInputs
    {
        get => Volatile.Read(ref knownInputs);
        set => Volatile.Write(ref knownInputs, value);
    }

    /// <summary>True, wenn ein gespeicherter Name den Eingang <paramref name="deviceName"/> meint.</summary>
    public static bool IsInput(string storedName, string deviceName)
        => string.Equals(storedName, deviceName, StringComparison.Ordinal) || (storedName.Length > 0 && string.Equals(Resolve(storedName, KnownInputs), deviceName, StringComparison.Ordinal));

    /// <summary>Der vorhandene Name zu einem gespeicherten; ohne eindeutigen Treffer der gespeicherte selbst.</summary>
    public static string Resolve(string storedName, IReadOnlyList<string> availableNames)
    {
        ArgumentNullException.ThrowIfNull(storedName);
        ArgumentNullException.ThrowIfNull(availableNames);
        string? candidate = null;
        foreach (string available in availableNames)
        {
            if (string.Equals(available, storedName, StringComparison.Ordinal))
            {
                return storedName;
            }

            if (Math.Min(available.Length, storedName.Length) >= MinimumLength
                && (available.Contains(storedName, StringComparison.OrdinalIgnoreCase) || storedName.Contains(available, StringComparison.OrdinalIgnoreCase)))
            {
                if (candidate is not null)
                {
                    return storedName;
                }

                candidate = available;
            }
        }

        return candidate ?? storedName;
    }
}
