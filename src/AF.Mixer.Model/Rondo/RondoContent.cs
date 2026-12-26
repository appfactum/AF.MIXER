using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>Ein früherer Stand im Stammbaum. Das Muster darin wird nie verändert.</summary>
public sealed class RondoTreeNode
{
    /// <summary>Kein Vorgänger.</summary>
    public const int NoParent = 0;

    /// <summary>Nummer, ab 1.</summary>
    public int Number { get; set; }

    /// <summary>Nummer des Vorgängers oder <see cref="NoParent"/>.</summary>
    public int ParentNumber { get; set; }

    /// <summary>Muster dieses Stands.</summary>
    public RondoPattern Pattern { get; set; } = new();
}

/// <summary>
/// Rondo-Inhalt eines Clips: das Muster und sein Stammbaum. Die daraus gerechneten Noten stehen wie bei jedem
/// Noten-Clip in <see cref="MidiClipDefinition.Notes"/> – Wiedergabe, Launcher und Export brauchen Rondo nicht zu kennen.
/// </summary>
public sealed class RondoContent
{
    /// <summary>Höchstzahl gemerkter Stände.</summary>
    public const int MaximumNodeCount = 24;

    /// <summary>Aktuelles Muster.</summary>
    public RondoPattern Pattern { get; set; } = new();

    /// <summary>Gemerkte Stände.</summary>
    public List<RondoTreeNode> Tree { get; set; } = [];

    /// <summary>Stand, von dem das aktuelle Muster ausgeht.</summary>
    public int CurrentNodeNumber { get; set; }

    /// <summary>
    /// Fingerabdruck der zuletzt gerechneten Noten; 0 = noch nicht gerechnet. Weichen die Noten davon ab, hat jemand sie
    /// von Hand geändert.
    /// </summary>
    [JsonIgnore]
    public ulong ComposedFingerprint { get; set; }

    /// <summary>Merkt das aktuelle Muster und setzt ein neues als Nachfolger ein.</summary>
    public void Branch(RondoPattern successor)
    {
        ArgumentNullException.ThrowIfNull(successor);
        KeepCurrent();
        int number = nextNumber();
        Tree.Add(new RondoTreeNode { Number = number, ParentNumber = CurrentNodeNumber, Pattern = successor.Clone() });
        CurrentNodeNumber = number;
        double phaseBeats = Pattern.PhaseBeats;
        Pattern = successor.Clone();
        Pattern.PhaseBeats = phaseBeats;
        trim();
    }

    /// <summary>Kehrt zu einem gemerkten Stand zurück. False, wenn es ihn nicht gibt.</summary>
    public bool ReturnTo(int nodeNumber)
    {
        if (Tree.Find(node => node.Number == nodeNumber) is not RondoTreeNode target)
        {
            return false;
        }

        KeepCurrent();
        double phaseBeats = Pattern.PhaseBeats;
        Pattern = target.Pattern.Clone();
        Pattern.PhaseBeats = phaseBeats;
        CurrentNodeNumber = nodeNumber;
        return true;
    }

    /// <summary>Hält von Hand gemachte Änderungen im aktuellen Stand fest.</summary>
    public void KeepCurrent()
    {
        RondoTreeNode node = new() { Pattern = Pattern.Clone() };
        int position = Tree.FindIndex(candidate => candidate.Number == CurrentNodeNumber);
        if (position < 0)
        {
            node.Number = nextNumber();
            Tree.Add(node);
            CurrentNodeNumber = node.Number;
            return;
        }

        // Neuer Knoten statt Änderung: Kopien für „Rückgängig“ teilen sich die Knoten.
        node.Number = Tree[position].Number;
        node.ParentNumber = Tree[position].ParentNumber;
        Tree[position] = node;
    }

    /// <summary>Kopie; die unveränderlichen Stände im Stammbaum werden geteilt.</summary>
    public RondoContent Clone() => new()
    {
        Pattern = Pattern.Clone(),
        Tree = [.. Tree],
        CurrentNodeNumber = CurrentNodeNumber,
        ComposedFingerprint = ComposedFingerprint,
    };

    /// <summary>True, wenn Muster und Stammbaum gleich sind.</summary>
    public bool IsSameAs(RondoContent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return CurrentNodeNumber == other.CurrentNodeNumber && Tree.Count == other.Tree.Count
            && Tree.Zip(other.Tree).All(pair => ReferenceEquals(pair.First, pair.Second)
                || (pair.First.Number == pair.Second.Number && pair.First.Pattern.IsSameAs(pair.Second.Pattern)))
            && Pattern.IsSameAs(other.Pattern);
    }

    /// <summary>Fingerabdruck einer Notenliste (nie 0).</summary>
    public static ulong Fingerprint(IReadOnlyList<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        ulong hash = 14695981039346656037UL;
        for (int noteIndex = 0; noteIndex < notes.Count; noteIndex++)
        {
            NoteDefinition note = notes[noteIndex];
            hash = mix(hash, BitConverter.DoubleToUInt64Bits(note.StartBeat));
            hash = mix(hash, BitConverter.DoubleToUInt64Bits(note.LengthBeats));
            hash = mix(hash, BitConverter.DoubleToUInt64Bits(note.Velocity));
            hash = mix(hash, BitConverter.DoubleToUInt64Bits(note.Probability));
            hash = mix(hash, BitConverter.DoubleToUInt64Bits(note.Pan));
            hash = mix(hash, ((ulong)(uint)note.NoteNumber << 32) | ((ulong)(uint)note.Repeats << 2) | (note.IsMuted ? 2UL : 0UL) | (note.Glides ? 1UL : 0UL));
        }

        return hash == 0 ? 1UL : hash;
    }

    private static ulong mix(ulong hash, ulong value)
    {
        hash = (hash ^ value) * 0x9E3779B97F4A7C15UL;
        return hash ^ (hash >> 29);
    }

    private int nextNumber() => Tree.Count == 0 ? 1 : Tree.Max(node => node.Number) + 1;

    // Der älteste Stand fällt weg; seine Nachfolger hängen danach an dessen Vorgänger.
    private void trim()
    {
        while (Tree.Count > MaximumNodeCount)
        {
            RondoTreeNode removed = Tree[0];
            Tree.RemoveAt(0);
            for (int nodeIndex = 0; nodeIndex < Tree.Count; nodeIndex++)
            {
                if (Tree[nodeIndex].ParentNumber == removed.Number)
                {
                    Tree[nodeIndex] = new RondoTreeNode { Number = Tree[nodeIndex].Number, ParentNumber = removed.ParentNumber, Pattern = Tree[nodeIndex].Pattern };
                }
            }
        }
    }
}
