using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>Stimme der Spur für die Module „Stimme“ und „Vocoder“.</summary>
public sealed partial class RackInstrument : IVoiceInputInstrument
{
    /// <summary>Typ des Moduls „Stimme“.</summary>
    public const string VoiceModuleType = "voice";

    private const int MinimumVoiceFrames = 4_096;

    private VoiceInput? _voiceInput;
    private long _voiceTimelineSample;

    /// <inheritdoc />
    public VoiceInput? VoiceInput
    {
        get => Volatile.Read(ref _voiceInput);
        set => Volatile.Write(ref _voiceInput, value);
    }

    /// <inheritdoc />
    public bool UsesVoice
    {
        get
        {
            foreach (RackModuleState module in Patch.Modules)
            {
                if (string.Equals(module.Type, VoiceModuleType, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Im Rack kann die Stimme überall stecken: Der Träger wird nicht verzögert.</summary>
    public int VoiceLatencySamples => 0;

    /// <inheritdoc />
    public VoiceMeter VoiceMeter { get; } = new();

    /// <inheritdoc />
    public void BeginVoiceBlock(long timelineSample) => _voiceTimelineSample = timelineSample;

    private void prepareVoice(int maximumBlockSize)
        => _context.VoiceSignal = new float[Math.Max(MinimumVoiceFrames, maximumBlockSize)];

    private void countNoteOn(in MidiEvent midiEvent)
    {
        if (midiEvent.EventType == MidiEventType.NoteOn && midiEvent.Velocity > 0f)
        {
            _context.NoteOnCount = unchecked(_context.NoteOnCount + 1);
        }
    }

    // Holt das laufende Signal (Spur, Mikrofon) für den ganzen Abschnitt; eine Aufnahme spielt das Modul selbst.
    private void fetchVoice(int frameCount)
    {
        VoiceInput? input = VoiceInput;
        _context.Voice = input;
        if (input?.Signal is not { } signal)
        {
            return;
        }

        Span<float> voice = _context.VoiceSignal.AsSpan(0, Math.Min(frameCount, _context.VoiceSignal.Length));
        if (signal.TryGetBlock(_voiceTimelineSample, voice.Length, out ReadOnlySpan<float> left, out ReadOnlySpan<float> right))
        {
            for (int frame = 0; frame < voice.Length; frame++)
            {
                voice[frame] = 0.5f * (left[frame] + right[frame]);
            }
        }
        else
        {
            voice.Clear();
        }

        _voiceTimelineSample += frameCount;
    }
}
