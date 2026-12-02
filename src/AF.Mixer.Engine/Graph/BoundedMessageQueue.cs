using System.Numerics;

namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Sperrfreie Warteschlange fester Größe für mehrere Erzeuger und Verbraucher (nach Dmitry Vyukov).
/// Enthält Werte eines Strukturtyps; keine Allokationen, keine Locks – geeignet für Echtzeit-Threads.
/// </summary>
internal sealed class BoundedMessageQueue<TMessage>
    where TMessage : struct
{
    private readonly QueueCell[] _cells;
    private readonly int _indexMask;
    private PaddedCounter _enqueuePosition;
    private PaddedCounter _dequeuePosition;

    /// <summary>Legt die Warteschlange an; die Kapazität wird auf die nächste Zweierpotenz aufgerundet.</summary>
    public BoundedMessageQueue(int minimumCapacity)
    {
        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(2, minimumCapacity));
        _cells = new QueueCell[capacity];
        for (int cellIndex = 0; cellIndex < capacity; cellIndex++)
        {
            _cells[cellIndex].Sequence = cellIndex;
        }

        _indexMask = capacity - 1;
    }

    /// <summary>Fügt einen Wert an; false, wenn die Warteschlange voll ist.</summary>
    public bool TryEnqueue(in TMessage itemValue)
    {
        long position = Volatile.Read(ref _enqueuePosition.Value);
        while (true)
        {
            ref QueueCell cell = ref _cells[position & _indexMask];
            long sequence = Volatile.Read(ref cell.Sequence);
            long difference = sequence - position;
            if (difference == 0)
            {
                long observedPosition = Interlocked.CompareExchange(ref _enqueuePosition.Value, position + 1, position);
                if (observedPosition == position)
                {
                    cell.ItemValue = itemValue;
                    Volatile.Write(ref cell.Sequence, position + 1);
                    return true;
                }

                position = observedPosition;
            }
            else if (difference < 0)
            {
                return false;
            }
            else
            {
                position = Volatile.Read(ref _enqueuePosition.Value);
            }
        }
    }

    /// <summary>Entnimmt einen Wert; false, wenn die Warteschlange leer ist.</summary>
    public bool TryDequeue(out TMessage itemValue)
    {
        long position = Volatile.Read(ref _dequeuePosition.Value);
        while (true)
        {
            ref QueueCell cell = ref _cells[position & _indexMask];
            long sequence = Volatile.Read(ref cell.Sequence);
            long difference = sequence - (position + 1);
            if (difference == 0)
            {
                long observedPosition = Interlocked.CompareExchange(ref _dequeuePosition.Value, position + 1, position);
                if (observedPosition == position)
                {
                    itemValue = cell.ItemValue;
                    Volatile.Write(ref cell.Sequence, position + _cells.Length);
                    return true;
                }

                position = observedPosition;
            }
            else if (difference < 0)
            {
                itemValue = default;
                return false;
            }
            else
            {
                position = Volatile.Read(ref _dequeuePosition.Value);
            }
        }
    }

    private struct QueueCell
    {
        public long Sequence;
        public TMessage ItemValue;
    }
}

/// <summary>
/// Zähler auf eigener Cache-Zeile, damit Erzeuger und Verbraucher sich nicht ausbremsen.
/// Außerhalb der generischen Klasse, weil generische Typen kein explizites Layout haben dürfen.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 128)]
internal struct PaddedCounter
{
    [FieldOffset(64)]
    public long Value;
}
