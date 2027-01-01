using AF.Mixer.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace AF.Mixer.ViewModels;

/// <summary>Woher die Einträge einer Browser-Liste kommen (Dreier-Wahl über der Liste).</summary>
public enum BrowserSource
{
    /// <summary>Alle Einträge.</summary>
    All,

    /// <summary>Nur Favoriten.</summary>
    Favorites,

    /// <summary>Nur eigene (selbst gespeicherte Klänge, Dateien aus den eigenen Loop-Ordnern).</summary>
    Own,
}

/// <summary>Art eines Klangs über alle Instrumente hinweg (Auswahlfeld „Art“ im Reiter „Klänge“).</summary>
public enum SoundArt
{
    /// <summary>Bass.</summary>
    Bass,

    /// <summary>Lead, Melodie.</summary>
    Lead,

    /// <summary>Fläche.</summary>
    Pad,

    /// <summary>Tasten (Klavier, E-Piano, Akkorde).</summary>
    Keys,

    /// <summary>Orgel.</summary>
    Organ,

    /// <summary>Gezupft.</summary>
    Pluck,

    /// <summary>Bläser und Streicher.</summary>
    BrassStrings,

    /// <summary>Glocken und Mallets.</summary>
    Bells,

    /// <summary>Sequenzen, Arpeggios, bewegte Klänge.</summary>
    Sequence,

    /// <summary>Schlagzeug und Percussion.</summary>
    Drums,

    /// <summary>Effekte und Texturen.</summary>
    Effects,

    /// <summary>Klangbänke klassischer Geräte (ohne eigene Einteilung).</summary>
    Classics,

    /// <summary>Alles andere.</summary>
    Other,
}

/// <summary>Ordnet die Gruppen der Instrumente („AF Mono · Bass“, „AF Wave · Keys &amp; Pluck“) einer gemeinsamen Art zu.</summary>
public static class SoundArts
{
    private static readonly (string Word, SoundArt Art)[] Words =
    [
        ("bass", SoundArt.Bass), ("lead", SoundArt.Lead), ("pad", SoundArt.Pad), ("cinematic", SoundArt.Pad), ("drone", SoundArt.Pad),
        ("key", SoundArt.Keys), ("stab", SoundArt.Keys), ("chord", SoundArt.Keys), ("grand", SoundArt.Keys), ("upright", SoundArt.Keys),
        ("electric", SoundArt.Keys), ("clav", SoundArt.Keys), ("piano", SoundArt.Keys),
        ("organ", SoundArt.Organ), ("pluck", SoundArt.Pluck), ("brass", SoundArt.BrassStrings), ("string", SoundArt.BrassStrings),
        ("bell", SoundArt.Bells), ("mallet", SoundArt.Bells), ("seq", SoundArt.Sequence), ("arp", SoundArt.Sequence),
        ("motion", SoundArt.Sequence), ("gate", SoundArt.Sequence), ("percussion", SoundArt.Drums), ("drum", SoundArt.Drums),
        ("fx", SoundArt.Effects), ("effect", SoundArt.Effects), ("texture", SoundArt.Effects),
    ];

    /// <summary>
    /// Arten eines Klangs: aus dem Instrument (Orgel, Tasten, Schlagzeug) oder aus den Wörtern seiner Gruppe. Eine
    /// Gruppe wie „Keys &amp; Pluck“ gehört zu beiden Arten. Ohne Treffer: <see cref="SoundArt.Other"/>.
    /// </summary>
    /// <param name="kind">Instrument.</param>
    /// <param name="category">Gruppe des Klangs im Instrument (darf fehlen).</param>
    public static IReadOnlyList<SoundArt> Of(InstrumentKind kind, string? category)
    {
        if (kind == InstrumentKind.Organ)
        {
            return [SoundArt.Organ];
        }

        if (kind is InstrumentKind.Pads or InstrumentKind.DrumMachine)
        {
            return [SoundArt.Drums];
        }

        // „AF Mono · Bass“: Es zählt der Teil hinter dem Instrumentnamen.
        string group = category ?? string.Empty;
        int separator = group.LastIndexOf('·');
        if (separator >= 0)
        {
            group = group[(separator + 1)..];
        }

        group = group.Trim();
        if (group.StartsWith("ROM", StringComparison.OrdinalIgnoreCase) || group.StartsWith("Juno", StringComparison.OrdinalIgnoreCase))
        {
            return [SoundArt.Classics];
        }

        List<SoundArt> arts = [];
        foreach ((string word, SoundArt art) in Words)
        {
            if (group.Contains(word, StringComparison.OrdinalIgnoreCase) && !arts.Contains(art))
            {
                arts.Add(art);
            }
        }

        if (arts.Count == 0)
        {
            arts.Add(kind == InstrumentKind.Keys ? SoundArt.Keys : SoundArt.Other);
        }

        return arts;
    }
}

/// <summary>Eine Wahl in einem Auswahlfeld des Browsers („Alle Instrumente“, „AF Poly“ …) mit der Zahl ihrer Treffer.</summary>
public sealed class BrowserFilterOption : ObservableObject
{
    private string _title;
    private int _count;

    internal BrowserFilterOption(object? key, string title)
    {
        Key = key;
        _title = title;
    }

    /// <summary>Wofür die Wahl steht (Instrument, Art, Stil); null für „Alle“.</summary>
    public object? Key { get; }

    /// <summary>True für den ersten Eintrag „Alle …“.</summary>
    public bool IsAll => Key is null;

    /// <summary>Beschriftung.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }

    /// <summary>Zahl der Einträge, die mit dieser Wahl (und den übrigen Filtern) in der Liste stünden.</summary>
    public int Count
    {
        get => _count;
        internal set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    /// <summary>True, wenn die Wahl derzeit nichts zeigen würde (sie steht dann blass in der Liste).</summary>
    public bool IsEmpty => _count == 0;

    /// <summary>
    /// Gleicht die Einträge eines Auswahlfelds an, ohne die Liste oder vorhandene Einträge auszutauschen: Bei einer neuen
    /// Liste verlöre das Feld in der Oberfläche seine Auswahl und bliebe leer.
    /// </summary>
    /// <param name="options">Einträge des Auswahlfelds.</param>
    /// <param name="wanted">Schlüssel und Beschriftung der gewünschten Einträge; die Reihenfolge ist bei jedem Aufruf dieselbe.</param>
    internal static void Synchronize(ObservableCollection<BrowserFilterOption> options, IReadOnlyList<(object? Key, string Title)> wanted)
    {
        HashSet<object?> wantedKeys = [.. wanted.Select(entry => entry.Key)];
        for (int position = options.Count - 1; position >= 0; position--)
        {
            if (!wantedKeys.Contains(options[position].Key))
            {
                options.RemoveAt(position);
            }
        }

        for (int position = 0; position < wanted.Count; position++)
        {
            (object? key, string title) = wanted[position];
            if (position < options.Count && Equals(options[position].Key, key))
            {
                options[position].Title = title;
            }
            else
            {
                options.Insert(position, new BrowserFilterOption(key, title));
            }
        }
    }
}
