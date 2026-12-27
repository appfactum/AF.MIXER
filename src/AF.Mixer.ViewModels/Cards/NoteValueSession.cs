using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Cards;

/// <summary>
/// Gemeinsames Ändern der Werte aller ausgewählten Noten: Der Regler zeigt den Wert der angeklickten Note, alle anderen
/// rücken um denselben Betrag mit. Von Beginn bis Ende ist es ein Rückgängig-Schritt.
/// </summary>
/// <param name="editor">Editor.</param>
/// <param name="anchor">Angeklickte Note (muss ausgewählt sein).</param>
internal sealed class NoteValueSession(PianoRollViewModel editor, PianoNoteViewModel anchor)
{
    private readonly Dictionary<PianoNoteViewModel, NoteDefinition> _origins = [];

    /// <summary>Angeklickte Note.</summary>
    internal PianoNoteViewModel Anchor { get; } = anchor;

    /// <summary>True, solange es die angeklickte Note noch gibt.</summary>
    internal bool IsAlive => editor.Notes.Contains(Anchor);

    /// <summary>Beginnt eine Änderung und merkt sich die Werte davor.</summary>
    internal void Begin()
    {
        editor.BeginGesture();
        _origins.Clear();
        foreach (PianoNoteViewModel note in editor.Notes.Where(note => note.IsSelected || ReferenceEquals(note, Anchor)))
        {
            _origins[note] = note.Definition.Clone();
        }
    }

    /// <summary>Setzt den Wert der angeklickten Note; die anderen ändern sich um denselben Betrag.</summary>
    /// <param name="anchorValue">Neuer Wert der angeklickten Note.</param>
    /// <param name="read">Liest den Wert vor der Änderung.</param>
    /// <param name="write">Schreibt den neuen Wert.</param>
    /// <param name="minimum">Kleinster Wert.</param>
    /// <param name="maximum">Größter Wert.</param>
    internal void Shift(double anchorValue, Func<NoteDefinition, double> read, Action<PianoNoteViewModel, double> write, double minimum, double maximum)
    {
        if (!_origins.TryGetValue(Anchor, out NoteDefinition? anchorOrigin))
        {
            return;
        }

        double difference = anchorValue - read(anchorOrigin);
        foreach ((PianoNoteViewModel note, NoteDefinition origin) in _origins)
        {
            write(note, Math.Clamp(read(origin) + difference, minimum, maximum));
        }

        editor.NotifyNotesEditedDuringGesture();
    }

    /// <summary>Schließt die Änderung ab.</summary>
    /// <param name="descriptionKey">Name des Rückgängig-Schritts.</param>
    internal void End(string descriptionKey)
    {
        _origins.Clear();
        editor.CompleteGesture(descriptionKey);
    }

    /// <summary>Ändert alle ausgewählten Noten in einem eigenen Rückgängig-Schritt.</summary>
    /// <param name="change">Änderung je Note.</param>
    /// <param name="descriptionKey">Name des Rückgängig-Schritts.</param>
    internal void ApplyOnce(Action<PianoNoteViewModel> change, string descriptionKey)
    {
        Begin();
        foreach (PianoNoteViewModel note in _origins.Keys)
        {
            change(note);
        }

        editor.NotifyNotesEditedDuringGesture();
        End(descriptionKey);
    }

    /// <summary>Schieberegler über einen Wert aller ausgewählten Noten.</summary>
    internal CardSliderViewModel Slider(
        string title,
        string helpKey,
        (double Minimum, double Maximum, double Step) range,
        Func<NoteDefinition, double> read,
        Action<PianoNoteViewModel, double> write,
        Func<double, string> format,
        string descriptionKey,
        Action? onCompleted = null)
        => new(title, helpKey, range.Minimum, range.Maximum, range.Step, new CardSliderBinding(
            () => read(Anchor.Definition),
            value => Shift(value, read, write, range.Minimum, range.Maximum),
            Begin,
            () =>
            {
                End(descriptionKey);
                onCompleted?.Invoke();
            },
            format));
}
