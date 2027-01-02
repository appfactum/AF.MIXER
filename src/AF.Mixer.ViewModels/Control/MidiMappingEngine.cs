using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Control;

/// <summary>Eine Eingabe eines Controllers, wie sie für Zuweisungen zählt.</summary>
/// <param name="Source">Art (Regler, Taste, Tonhöhenrad).</param>
/// <param name="Number">Regler- bzw. Notennummer.</param>
/// <param name="Channel">MIDI-Kanal 0 … 15.</param>
/// <param name="DeviceName">Gerät.</param>
/// <param name="Normalized">Stellung 0 … 1.</param>
/// <param name="RawValue">Rohwert (0 … 127, beim Tonhöhenrad 0 … 16383).</param>
/// <param name="IsPress">Taste gedrückt bzw. Regler in der oberen Hälfte.</param>
public readonly record struct MidiControlInput(MidiMappingSource Source, int Number, int Channel, string DeviceName, double Normalized, int RawValue, bool IsPress)
{
    /// <summary>Übersetzt eine MIDI-Nachricht; null für Nachrichten, die sich nicht zuweisen lassen (Aftertouch).</summary>
    public static MidiControlInput? From(MidiInputMessage message)
    {
        int? controller = message.Kind switch
        {
            MidiInputMessageKind.ControlChange => message.NoteNumber,
            MidiInputMessageKind.ModulationWheel => 1,
            MidiInputMessageKind.Breath => 2,
            MidiInputMessageKind.Expression => 11,
            MidiInputMessageKind.SustainPedal => 64,
            MidiInputMessageKind.SostenutoPedal => 66,
            MidiInputMessageKind.SoftPedal => 67,
            MidiInputMessageKind.Slide => 74,
            _ => null,
        };
        if (controller is int number)
        {
            double value = Math.Clamp(message.Value, 0.0, 1.0);
            return new(MidiMappingSource.ControlChange, number, message.Channel, message.DeviceName, value, (int)Math.Round(value * 127.0), value >= 0.5);
        }

        return message.Kind switch
        {
            MidiInputMessageKind.NoteOn => new(MidiMappingSource.Note, message.NoteNumber, message.Channel, message.DeviceName, Math.Clamp(message.Value, 0.0, 1.0), (int)Math.Round(message.Value * 127.0), true),
            MidiInputMessageKind.NoteOff => new(MidiMappingSource.Note, message.NoteNumber, message.Channel, message.DeviceName, 0.0, 0, false),
            MidiInputMessageKind.PitchBend => new(MidiMappingSource.PitchBend, 0, message.Channel, message.DeviceName, (Math.Clamp(message.Value, -1.0, 1.0) + 1.0) / 2.0, Math.Min(16_383, (int)Math.Round((message.Value * 8192.0) + 8192.0)), message.Value >= 0.0),
            _ => null,
        };
    }
}

/// <summary>Was eine Zuweisung mit einer Eingabe tun soll.</summary>
public enum MidiMappingActionKind
{
    /// <summary>Nichts (Loslassen einer Taste, Abholen noch nicht erreicht).</summary>
    None,

    /// <summary>Wert setzen (<see cref="MidiMappingAction.Normalized"/>, 0 … 1 im Bereich des Ziels).</summary>
    SetValue,

    /// <summary>Ein/Aus umschalten.</summary>
    Toggle,

    /// <summary>Befehl auslösen.</summary>
    Trigger,
}

/// <summary>Ergebnis einer Zuweisung.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Normalized">Neuer Wert 0 … 1 bei <see cref="MidiMappingActionKind.SetValue"/>.</param>
public readonly record struct MidiMappingAction(MidiMappingActionKind Kind, double Normalized = 0.0);

/// <summary>
/// Regeln von MIDI-Learn ohne Oberfläche: welche Zuweisung zu einer Eingabe passt, welcher Modus beim Lernen gewählt
/// wird und was eine Eingabe bewirkt (absolut, abholen, relativ, umschalten, auslösen).
/// </summary>
public sealed class MidiMappingEngine
{
    /// <summary>Abstand, ab dem „Abholen“ greift (Anteil des Bereichs).</summary>
    public const double PickupTolerance = 0.025;

    /// <summary>Schritt je Raste eines Endlos-Drehreglers (Anteil des Bereichs).</summary>
    public const double RelativeStep = 0.01;

    private readonly Dictionary<MidiMappingDefinition, double> _lastInputs = new(ReferenceEqualityComparer.Instance);

    /// <summary>True, wenn die Zuweisung auf diese Eingabe hört.</summary>
    public static bool Matches(MidiMappingDefinition mapping, in MidiControlInput input)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        return mapping.Source == input.Source
            && (mapping.Source == MidiMappingSource.PitchBend || mapping.Number == input.Number)
            && (mapping.Channel < 0 || mapping.Channel == input.Channel)
            && (mapping.DeviceName.Length == 0 || Midi.MidiDeviceNames.IsInput(mapping.DeviceName, input.DeviceName));
    }

    /// <summary>Modus beim Lernen: Tasten schalten bzw. lösen aus, Regler stellen absolut.</summary>
    public static MidiMappingMode DefaultMode(MidiMappingSource source, bool isBooleanTarget, bool isCommand)
        => isCommand ? MidiMappingMode.Trigger
            : isBooleanTarget ? MidiMappingMode.Toggle
            : source == MidiMappingSource.Note ? MidiMappingMode.Toggle
            : MidiMappingMode.Absolute;

    /// <summary>Rasten eines Endlos-Drehreglers: 1 … 63 vorwärts; rückwärts als Zweierkomplement (127 = −1) oder mit Vorzeichenbit (65 = −1).</summary>
    public static int RelativeTicks(int rawValue)
    {
        int value = Math.Clamp(rawValue, 0, 127);
        return value switch
        {
            0 or 64 => 0,
            < 64 => value,
            >= 96 => value - 128,
            _ => -(value - 64),
        };
    }

    /// <summary>Wirkung einer Eingabe auf eine Zuweisung; <paramref name="currentNormalized"/> = Wert des Ziels jetzt (0 … 1).</summary>
    public MidiMappingAction Evaluate(MidiMappingDefinition mapping, in MidiControlInput input, double currentNormalized)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        double previous = _lastInputs.TryGetValue(mapping, out double last) ? last : double.NaN;
        _lastInputs[mapping] = input.Normalized;
        bool isRisingPress = input.Source == MidiMappingSource.Note
            ? input.IsPress
            : input.Normalized >= 0.5 && (double.IsNaN(previous) || previous < 0.5);
        switch (mapping.Mode)
        {
            case MidiMappingMode.Trigger:
                return isRisingPress ? new(MidiMappingActionKind.Trigger) : default;

            case MidiMappingMode.Toggle:
                return isRisingPress ? new(MidiMappingActionKind.Toggle) : default;

            case MidiMappingMode.Relative:
            {
                int ticks = RelativeTicks(input.RawValue);
                return ticks == 0 ? default : new(MidiMappingActionKind.SetValue, Math.Clamp(currentNormalized + (ticks * RelativeStep), 0.0, 1.0));
            }

            case MidiMappingMode.Pickup:
            {
                bool isNear = Math.Abs(input.Normalized - currentNormalized) <= PickupTolerance;
                bool hasCrossed = !double.IsNaN(previous) && Math.Sign(previous - currentNormalized) != Math.Sign(input.Normalized - currentNormalized);
                return isNear || hasCrossed ? new(MidiMappingActionKind.SetValue, input.Normalized) : default;
            }

            default:
                return input.Source == MidiMappingSource.Note && !input.IsPress ? default : new(MidiMappingActionKind.SetValue, input.Normalized);
        }
    }

    /// <summary>Vergisst den Zustand einer entfernten Zuweisung.</summary>
    public void Forget(MidiMappingDefinition mapping) => _lastInputs.Remove(mapping);
}
