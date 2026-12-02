using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.Engine.Audio;

/// <summary>Quelle der Aufnahme aufs Pad.</summary>
public enum PadsRecordingSource
{
    /// <summary>Eingang des Audio-Interfaces (ein Kanalpaar).</summary>
    Input,

    /// <summary>Summe (Master).</summary>
    Master,

    /// <summary>Ausgang einer Spur (nach Fader und Effekten).</summary>
    Track,
}

/// <summary>
/// Aufnahme für AF Pads in der Engine: hält die letzten 60 Sekunden von Eingang und Summe im Speicher
/// (Rückblick-Aufnahme) und speist die Aufnahme aufs Pad aus Eingang, Summe oder einer Spur. Der Audio-Thread ruft
/// <see cref="Process"/> einmal je Block auf; ohne Sperren und ohne Allokation.
/// </summary>
public sealed class PadsCapture
{
    private readonly float[] _scratchLeft;
    private readonly float[] _scratchRight;
    private int _source;
    private int _inputChannel;
    private Guid _trackIdentifier;

    /// <summary>Erzeugt die Puffer für eine Abtastrate.</summary>
    public PadsCapture(double sampleRate, int maximumBlockSize, double retroSeconds = 60.0)
    {
        SampleRate = sampleRate;
        Input = new RetroBuffer(sampleRate, retroSeconds);
        Master = new RetroBuffer(sampleRate, retroSeconds);
        Recorder = new PadsRecorder(sampleRate);
        _scratchLeft = new float[Math.Max(1, maximumBlockSize)];
        _scratchRight = new float[Math.Max(1, maximumBlockSize)];
    }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Rückblick des Eingangs (Kanalpaar <see cref="InputChannel"/>).</summary>
    public RetroBuffer Input { get; }

    /// <summary>Rückblick der Summe.</summary>
    public RetroBuffer Master { get; }

    /// <summary>Aufnahme aufs Pad.</summary>
    public PadsRecorder Recorder { get; }

    /// <summary>Quelle der Aufnahme aufs Pad.</summary>
    public PadsRecordingSource Source
    {
        get => (PadsRecordingSource)Volatile.Read(ref _source);
        set => Volatile.Write(ref _source, (int)value);
    }

    /// <summary>Erster Kanal des Eingangspaars (0 = Eingang 1/2); ein Mono-Eingang wird doppelt genommen.</summary>
    public int InputChannel
    {
        get => Volatile.Read(ref _inputChannel);
        set => Volatile.Write(ref _inputChannel, Math.Clamp(value, 0, LiveInputBuffer.MaximumChannelCount - 1));
    }

    /// <summary>Spur bei <see cref="PadsRecordingSource.Track"/>.</summary>
    public Guid TrackIdentifier
    {
        get => _trackIdentifier;
        set => _trackIdentifier = value;
    }

    /// <summary>Holt die letzten Sekunden aus dem Rückblick als Klang (Stille vorn und hinten abgeschnitten).</summary>
    public PadSample? TakeRetro(PadsRecordingSource source, double seconds, string name)
    {
        RetroBuffer buffer = source == PadsRecordingSource.Master ? Master : Input;
        (float[] left, float[] right, _) = buffer.Snapshot(seconds);
        if (left.Length == 0)
        {
            return null;
        }

        bool isStereo = !left.AsSpan().SequenceEqual(right);
        PadSample sample = PadsAudioTools.TrimSilence(new PadSample(name, left, isStereo ? right : null, (int)Math.Round(SampleRate)), -70.0);
        return sample.Length > 1 ? sample : null;
    }

    /// <summary>Ein Block (Audio-Thread, nach dem Rechnen aller Knoten).</summary>
    internal void Process(LiveInputBuffer liveInput, ReadOnlySpan<float> masterLeft, ReadOnlySpan<float> masterRight, IReadOnlyList<TrackRuntime> tracks, int frameCount)
    {
        int count = Math.Min(frameCount, _scratchLeft.Length);
        Span<float> inputLeft = _scratchLeft.AsSpan(0, count);
        Span<float> inputRight = _scratchRight.AsSpan(0, count);
        int channelCount = liveInput.ChannelCount;
        int first = InputChannel;
        if (channelCount > first)
        {
            liveInput.CopyChannel(first, inputLeft);
            if (channelCount > first + 1)
            {
                liveInput.CopyChannel(first + 1, inputRight);
            }
            else
            {
                inputLeft.CopyTo(inputRight);
            }
        }
        else
        {
            inputLeft.Clear();
            inputRight.Clear();
        }

        Input.Write(inputLeft, inputRight);
        Master.Write(masterLeft[..count], masterRight[..count]);
        if (Recorder.State is not (PadsRecorderState.Armed or PadsRecorderState.Recording))
        {
            return;
        }

        switch (Source)
        {
            case PadsRecordingSource.Master:
                Recorder.Write(masterLeft[..count], masterRight[..count]);
                break;
            case PadsRecordingSource.Track:
                Guid identifier = _trackIdentifier;
                for (int index = 0; index < tracks.Count; index++)
                {
                    if (tracks[index].Definition.Identifier == identifier)
                    {
                        Buffers.AudioBuffer output = tracks[index].ChannelStrip.OutputBuffer;
                        Recorder.Write(output.GetChannel(0, count), output.GetChannel(1, count));
                        break;
                    }
                }

                break;
            default:
                Recorder.Write(inputLeft, inputRight);
                break;
        }
    }
}
