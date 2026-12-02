namespace AF.Mixer.ViewModels.Editing;

/// <summary>Rückgängig-Schritt aus zwei Aktionen (Vorschläge von Mix-Check und Smart Doctor).</summary>
/// <param name="undo">Macht rückgängig.</param>
/// <param name="redo">Führt erneut aus.</param>
/// <param name="descriptionKey">Beschreibung.</param>
public sealed class DelegateEdit(Action undo, Action redo, string descriptionKey) : IUndoableEdit
{
    /// <inheritdoc />
    public string DescriptionKey { get; } = descriptionKey;

    /// <inheritdoc />
    public void Undo() => undo();

    /// <inheritdoc />
    public void Redo() => redo();
}
