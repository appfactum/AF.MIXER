namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Liefert für eine gefilterte Auswahl dieselbe Liste, solange sich ihr Inhalt nicht ändert. Wichtig für Listen, an die
/// die Oberfläche Regler bindet: Eine neue Listen-Instanz ließe sie alle Regler neu aufbauen – ein Regler, der gerade
/// mit der Maus gezogen wird, verlöre dabei die Maus und bliebe stehen.
/// </summary>
internal sealed class StableList<T>
    where T : class
{
    private List<T>? _items;

    /// <summary>Die Auswahl als Liste; dieselbe Instanz wie beim letzten Aufruf, wenn Elemente und Reihenfolge gleich sind.</summary>
    public IReadOnlyList<T> Get(IEnumerable<T> items)
    {
        List<T> next = [.. items];
        if (_items is null || _items.Count != next.Count || !_items.Zip(next).All(pair => ReferenceEquals(pair.First, pair.Second)))
        {
            _items = next;
        }

        return _items;
    }
}
