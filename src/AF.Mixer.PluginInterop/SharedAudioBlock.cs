using System.IO.MemoryMappedFiles;

namespace AF.Mixer.PluginInterop;

/// <summary>Ereignis für das Plugin (16 Byte im gemeinsamen Speicher).</summary>
/// <param name="Offset">Sample im Block.</param>
/// <param name="Type">Art.</param>
/// <param name="Number">Taste bzw. Controller-Nummer.</param>
/// <param name="Value">Anschlag bzw. Controller-Wert 0 … 1.</param>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct PluginEvent(int Offset, short Type, short Number, float Value)
{
    /// <summary>Note an.</summary>
    public const short NoteOn = 0;

    /// <summary>Note aus.</summary>
    public const short NoteOff = 1;

    /// <summary>Alle Noten aus.</summary>
    public const short AllNotesOff = 2;

    /// <summary>MIDI-Controller (Number = CC, Value 0 … 1).</summary>
    public const short Controller = 3;

    /// <summary>Tonhöhenrad (Value −1 … +1).</summary>
    public const short PitchBend = 4;

    /// <summary>Kanal-Aftertouch (Value 0 … 1).</summary>
    public const short ChannelPressure = 5;

    /// <summary>Polyfoner Aftertouch (Number = Taste, Value 0 … 1).</summary>
    public const short PolyPressure = 6;

    /// <summary>Tonhöhe einer Note (Number = Taste, Value = Halbtöne).</summary>
    public const short NotePitch = 7;

    /// <summary>Klangfarbe einer Note (Number = Taste, Value 0 … 1, negativ = ohne Angabe).</summary>
    public const short NoteTimbre = 8;

    /// <summary>Lautstärke einer Note (Number = Taste, Value 0 … 1, 1 = unverändert).</summary>
    public const short NoteVolume = 9;

    /// <summary>Panorama einer Note (Number = Taste, Value −1 … +1).</summary>
    public const short NotePan = 10;
}

/// <summary>Parameteränderung (16 Byte).</summary>
/// <param name="Id">Parameter-Kennung.</param>
/// <param name="Offset">Sample im Block.</param>
/// <param name="Value">Wert (VST3 normalisiert, CLAP Klartext).</param>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct PluginParameterChange(uint Id, int Offset, double Value);

/// <summary>Takt- und Zeitangaben eines Blocks.</summary>
/// <param name="Tempo">BPM.</param>
/// <param name="BeatPosition">Position in Schlägen.</param>
/// <param name="TimelineSample">Position in Samples.</param>
/// <param name="IsPlaying">Wiedergabe läuft.</param>
/// <param name="TimeSignatureNumerator">Taktart oben.</param>
/// <param name="TimeSignatureDenominator">Taktart unten.</param>
public readonly record struct PluginTransport(double Tempo, double BeatPosition, long TimelineSample, bool IsPlaying, int TimeSignatureNumerator, int TimeSignatureDenominator);

/// <summary>
/// Gemeinsamer Speicher zwischen AF.MIXER und einem Plugin-Prozess. Zwei Anfrage-Plätze (Audio, Ereignisse,
/// Parameter, Takt) wechseln sich ab; die Ausgabe landet in einem Ringpuffer nach absoluter Sample-Position.
/// AF.MIXER liest das Ergebnis der vorigen Anfrage – der Plugin-Prozess hat so einen ganzen Block Zeit,
/// und die feste Verzögerung von einem Block wird im Latenzausgleich berücksichtigt.
/// Alle Zähler werden mit Speicherbarrieren gelesen und geschrieben (beide Prozesse sehen dieselben Seiten).
/// </summary>
public sealed unsafe class SharedAudioBlock : IDisposable
{
    /// <summary>Kanäle (immer Stereo; Mono-Plugins werden im Host angepasst).</summary>
    public const int Channels = 2;

    /// <summary>Höchstzahl Ereignisse je Block.</summary>
    public const int MaximumEvents = 512;

    /// <summary>Höchstzahl Parameteränderungen je Block (in jede Richtung).</summary>
    public const int MaximumParameterChanges = 512;

    private const int Magic = 0x4C504641;
    private const int LayoutVersion = 1;
    private const int HeaderSize = 128;
    private const int SlotHeaderSize = 64;
    private const int RecordSize = 16;

    // Kopf
    private const int MaxFramesOffset = 8;
    private const int RingFramesOffset = 16;
    private const int RequestSequenceOffset = 24;
    private const int DoneSequenceOffset = 32;
    private const int DoneFrameEndOffset = 40;
    private const int HeartbeatOffset = 48;
    private const int ProcessTicksOffset = 56;
    private const int TicksPerSecondOffset = 64;
    private const int LatencyOffset = 72;
    private const int OverloadCountOffset = 80;

    // Platz
    private const int FramesOffset = 0;
    private const int EventCountOffset = 4;
    private const int ParameterCountOffset = 8;
    private const int FlagsOffset = 12;
    private const int RingStartOffset = 16;
    private const int TempoOffset = 24;
    private const int BeatOffset = 32;
    private const int TimelineOffset = 40;
    private const int NumeratorOffset = 48;
    private const int DenominatorOffset = 52;
    private const int OutputParameterCountOffset = 56;

    private const int FlagPlaying = 1;
    private const int FlagReset = 2;

    private readonly FileStream _file;
    private readonly MemoryMappedFile _map;
    private readonly MemoryMappedViewAccessor _view;
    private readonly byte* _base;
    private readonly int _slotSize;
    private readonly long _ringOffset;
    private bool _isDisposed;

    private SharedAudioBlock(FileStream file, int maximumFrames, bool initialize)
    {
        _file = file;
        MaximumFrames = maximumFrames;
        RingFrames = maximumFrames * 4;
        _slotSize = SlotHeaderSize + (MaximumEvents * RecordSize) + (2 * MaximumParameterChanges * RecordSize) + (Channels * maximumFrames * sizeof(float));
        _ringOffset = HeaderSize + (2L * _slotSize);
        long size = SizeFor(maximumFrames);
        if (file.Length < size)
        {
            file.SetLength(size);
        }

        _map = MemoryMappedFile.CreateFromFile(file, null, size, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: true);
        _view = _map.CreateViewAccessor(0, size, MemoryMappedFileAccess.ReadWrite);
        byte* pointer = null;
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        _base = pointer + _view.PointerOffset;
        if (initialize)
        {
            new Span<byte>(_base, (int)Math.Min(size, int.MaxValue)).Clear();
            Write(MaxFramesOffset, maximumFrames);
            Write(RingFramesOffset, RingFrames);
            *(long*)(_base + TicksPerSecondOffset) = Stopwatch.Frequency;
            *(int*)(_base + 4) = LayoutVersion;
            Volatile.Write(ref *(int*)_base, Magic);
        }
        else if (Volatile.Read(ref *(int*)_base) != Magic || *(int*)(_base + 4) != LayoutVersion || *(int*)(_base + MaxFramesOffset) != maximumFrames)
        {
            Dispose();
            throw new InvalidDataException("Shared audio block has an unexpected layout.");
        }
    }

    /// <summary>Größte Blocklänge (= feste Zusatzlatenz in Samples).</summary>
    public int MaximumFrames { get; }

    /// <summary>Länge des Ausgabe-Rings je Kanal.</summary>
    public int RingFrames { get; }

    /// <summary>Bytes für eine Blocklänge.</summary>
    public static long SizeFor(int maximumFrames)
        => HeaderSize + (2L * (SlotHeaderSize + (MaximumEvents * RecordSize) + (2 * MaximumParameterChanges * RecordSize) + (Channels * maximumFrames * sizeof(float))))
           + (Channels * 4L * maximumFrames * sizeof(float));

    /// <summary>Legt den Speicher an (AF.MIXER).</summary>
    public static SharedAudioBlock Create(string path, int maximumFrames)
    {
        FileStream file = new(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 4_096, FileOptions.DeleteOnClose);
        return new SharedAudioBlock(file, maximumFrames, initialize: true);
    }

    /// <summary>Öffnet den Speicher (Plugin-Prozess).</summary>
    public static SharedAudioBlock Open(string path, int maximumFrames)
    {
        FileStream file = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        return new SharedAudioBlock(file, maximumFrames, initialize: false);
    }

    // ── Zähler ─────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Zuletzt gestellte Anfrage (AF.MIXER schreibt).</summary>
    public long RequestSequence
    {
        get => Volatile.Read(ref *(long*)(_base + RequestSequenceOffset));
        set => Volatile.Write(ref *(long*)(_base + RequestSequenceOffset), value);
    }

    /// <summary>Zuletzt fertige Anfrage (Plugin-Prozess schreibt).</summary>
    public long DoneSequence
    {
        get => Volatile.Read(ref *(long*)(_base + DoneSequenceOffset));
        set => Volatile.Write(ref *(long*)(_base + DoneSequenceOffset), value);
    }

    /// <summary>Bis zu dieser absoluten Sample-Position liegt die Ausgabe im Ring.</summary>
    public long DoneFrameEnd
    {
        get => Volatile.Read(ref *(long*)(_base + DoneFrameEndOffset));
        set => Volatile.Write(ref *(long*)(_base + DoneFrameEndOffset), value);
    }

    /// <summary>Lebenszeichen des Plugin-Prozesses (zählt hoch, auch ohne Anfragen).</summary>
    public long Heartbeat
    {
        get => Volatile.Read(ref *(long*)(_base + HeartbeatOffset));
        set => Volatile.Write(ref *(long*)(_base + HeartbeatOffset), value);
    }

    /// <summary>Rechenzeit des letzten Blocks im Plugin (Stopwatch-Ticks des Plugin-Prozesses).</summary>
    public long LastProcessTicks
    {
        get => Volatile.Read(ref *(long*)(_base + ProcessTicksOffset));
        set => Volatile.Write(ref *(long*)(_base + ProcessTicksOffset), value);
    }

    /// <summary>Stopwatch-Frequenz (gleich in beiden Prozessen).</summary>
    public long TicksPerSecond => *(long*)(_base + TicksPerSecondOffset);

    /// <summary>Eigene Latenz des Plugins (Plugin-Prozess schreibt).</summary>
    public int PluginLatency
    {
        get => Volatile.Read(ref *(int*)(_base + LatencyOffset));
        set => Volatile.Write(ref *(int*)(_base + LatencyOffset), value);
    }

    /// <summary>Anzahl Blöcke, die nicht rechtzeitig fertig waren (AF.MIXER zählt).</summary>
    public long OverloadCount
    {
        get => Volatile.Read(ref *(long*)(_base + OverloadCountOffset));
        set => Volatile.Write(ref *(long*)(_base + OverloadCountOffset), value);
    }

    // ── Anfrage schreiben (AF.MIXER) ───────────────────────────────────────────────────────────────────────────

    /// <summary>Eingangskanal eines Platzes zum Beschreiben.</summary>
    public Span<float> InputChannel(long sequence, int channel)
        => new(Slot(sequence) + SlotHeaderSize + (MaximumEvents * RecordSize) + (2 * MaximumParameterChanges * RecordSize) + (channel * MaximumFrames * sizeof(float)), MaximumFrames);

    /// <summary>Ereignisse eines Platzes.</summary>
    public Span<PluginEvent> Events(long sequence) => new(Slot(sequence) + SlotHeaderSize, MaximumEvents);

    /// <summary>Parameteränderungen hin zum Plugin.</summary>
    public Span<PluginParameterChange> ParameterChanges(long sequence) => new(Slot(sequence) + SlotHeaderSize + (MaximumEvents * RecordSize), MaximumParameterChanges);

    /// <summary>Parameteränderungen vom Plugin (z. B. CLAP-Ausgabeereignisse) zurück.</summary>
    public Span<PluginParameterChange> OutputParameterChanges(long sequence) => new(Slot(sequence) + SlotHeaderSize + ((MaximumEvents + MaximumParameterChanges) * RecordSize), MaximumParameterChanges);

    /// <summary>Kopf eines Platzes setzen.</summary>
    public void WriteSlotHeader(long sequence, int frames, long ringStart, int eventCount, int parameterCount, in PluginTransport transport, bool isReset)
    {
        byte* slot = Slot(sequence);
        *(int*)(slot + FramesOffset) = frames;
        *(int*)(slot + EventCountOffset) = eventCount;
        *(int*)(slot + ParameterCountOffset) = parameterCount;
        *(int*)(slot + FlagsOffset) = (transport.IsPlaying ? FlagPlaying : 0) | (isReset ? FlagReset : 0);
        *(long*)(slot + RingStartOffset) = ringStart;
        *(double*)(slot + TempoOffset) = transport.Tempo;
        *(double*)(slot + BeatOffset) = transport.BeatPosition;
        *(long*)(slot + TimelineOffset) = transport.TimelineSample;
        *(int*)(slot + NumeratorOffset) = transport.TimeSignatureNumerator;
        *(int*)(slot + DenominatorOffset) = transport.TimeSignatureDenominator;
        *(int*)(slot + OutputParameterCountOffset) = 0;
    }

    /// <summary>Kopf eines Platzes lesen (Plugin-Prozess).</summary>
    public (int Frames, long RingStart, int EventCount, int ParameterCount, PluginTransport Transport, bool IsReset) ReadSlotHeader(long sequence)
    {
        byte* slot = Slot(sequence);
        int flags = *(int*)(slot + FlagsOffset);
        PluginTransport transport = new(
            *(double*)(slot + TempoOffset),
            *(double*)(slot + BeatOffset),
            *(long*)(slot + TimelineOffset),
            (flags & FlagPlaying) != 0,
            *(int*)(slot + NumeratorOffset),
            *(int*)(slot + DenominatorOffset));
        return (
            Math.Clamp(*(int*)(slot + FramesOffset), 0, MaximumFrames),
            *(long*)(slot + RingStartOffset),
            Math.Clamp(*(int*)(slot + EventCountOffset), 0, MaximumEvents),
            Math.Clamp(*(int*)(slot + ParameterCountOffset), 0, MaximumParameterChanges),
            transport,
            (flags & FlagReset) != 0);
    }

    /// <summary>Anzahl Rückmeldungen des Plugins in einem Platz.</summary>
    public int OutputParameterCount(long sequence) => Math.Clamp(Volatile.Read(ref *(int*)(Slot(sequence) + OutputParameterCountOffset)), 0, MaximumParameterChanges);

    /// <summary>Anzahl Rückmeldungen setzen (Plugin-Prozess).</summary>
    public void SetOutputParameterCount(long sequence, int count) => Volatile.Write(ref *(int*)(Slot(sequence) + OutputParameterCountOffset), count);

    // ── Ausgabe-Ring ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Schreibt Ausgabe ab einer absoluten Position (Plugin-Prozess).</summary>
    public void WriteOutput(int channel, long absoluteFrame, ReadOnlySpan<float> samples)
    {
        float* ring = (float*)(_base + _ringOffset) + (channel * RingFrames);
        int position = (int)(absoluteFrame % RingFrames);
        int first = Math.Min(samples.Length, RingFrames - position);
        samples[..first].CopyTo(new Span<float>(ring + position, first));
        samples[first..].CopyTo(new Span<float>(ring, samples.Length - first));
    }

    /// <summary>Liest Ausgabe ab einer absoluten Position (AF.MIXER); noch nicht berechnete Samples werden 0.</summary>
    public void ReadOutput(int channel, long absoluteFrame, Span<float> destination, long availableEnd)
    {
        float* ring = (float*)(_base + _ringOffset) + (channel * RingFrames);
        for (int index = 0; index < destination.Length; index++)
        {
            long frame = absoluteFrame + index;
            destination[index] = frame < 0 || frame >= availableEnd || frame < availableEnd - RingFrames ? 0f : ring[frame % RingFrames];
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _map.Dispose();
        _file.Dispose();
    }

    private byte* Slot(long sequence) => _base + HeaderSize + ((sequence & 1) * _slotSize);

    private void Write(int offset, int value) => *(int*)(_base + offset) = value;
}
