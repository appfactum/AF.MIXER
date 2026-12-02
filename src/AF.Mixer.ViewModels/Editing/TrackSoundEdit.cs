using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>Klang einer Spur: Instrument, Preset und geladene Klangdaten.</summary>
/// <param name="Kind">Instrument.</param>
/// <param name="PresetIdentifier">Preset.</param>
/// <param name="InstrumentData">Eigene Klangdaten (z. B. DX7-Voice).</param>
/// <param name="SoundFilePath">Sound-Datei des Samplers.</param>
/// <param name="SoundFilePresetIndex">Klang in der Sound-Datei.</param>
public sealed record TrackSoundState(InstrumentKind Kind, string PresetIdentifier, string InstrumentData, string SoundFilePath, int SoundFilePresetIndex)
{
    /// <summary>Schnellregler des Instruments; ein neuer Klang beginnt ohne (Preset unverändert).</summary>
    public IReadOnlyDictionary<string, double> Macros { get; init; } = new Dictionary<string, double>();

    /// <summary>Liest den Klang einer Spurdefinition.</summary>
    public static TrackSoundState From(TrackDefinition trackDefinition) => new(
        trackDefinition.InstrumentKind,
        trackDefinition.PresetIdentifier,
        trackDefinition.InstrumentData,
        trackDefinition.SoundFilePath,
        trackDefinition.SoundFilePresetIndex)
    {
        Macros = new Dictionary<string, double>(trackDefinition.InstrumentMacros),
    };

    /// <inheritdoc />
    public bool Equals(TrackSoundState? other) => other is not null
        && Kind == other.Kind
        && PresetIdentifier == other.PresetIdentifier
        && InstrumentData == other.InstrumentData
        && SoundFilePath == other.SoundFilePath
        && SoundFilePresetIndex == other.SoundFilePresetIndex
        && Macros.Count == other.Macros.Count
        && Macros.All(entry => other.Macros.TryGetValue(entry.Key, out double otherValue) && otherValue.Equals(entry.Value));

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Kind, PresetIdentifier, InstrumentData, SoundFilePath, SoundFilePresetIndex, Macros.Count);

    /// <summary>Schreibt den Klang in eine Spurdefinition.</summary>
    public void ApplyTo(TrackDefinition trackDefinition)
    {
        trackDefinition.InstrumentKind = Kind;
        trackDefinition.PresetIdentifier = PresetIdentifier;
        trackDefinition.InstrumentData = InstrumentData;
        trackDefinition.SoundFilePath = SoundFilePath;
        trackDefinition.SoundFilePresetIndex = SoundFilePresetIndex;
        trackDefinition.InstrumentMacros = new Dictionary<string, double>(Macros);
    }
}

/// <summary>Rückgängig machbarer Klangwechsel einer Spur.</summary>
public sealed class TrackSoundEdit : IUndoableEdit
{
    private readonly TrackViewModel _track;
    private readonly TrackSoundState _soundBefore;
    private readonly TrackSoundState _soundAfter;

    /// <summary>Erzeugt den Schritt.</summary>
    public TrackSoundEdit(TrackViewModel track, TrackSoundState soundBefore, TrackSoundState soundAfter, string descriptionKey)
    {
        _track = track;
        _soundBefore = soundBefore;
        _soundAfter = soundAfter;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => _ = _track.ApplySoundAsync(_soundBefore, DescriptionKey, recordUndo: false);

    /// <inheritdoc />
    public void Redo() => _ = _track.ApplySoundAsync(_soundAfter, DescriptionKey, recordUndo: false);
}
