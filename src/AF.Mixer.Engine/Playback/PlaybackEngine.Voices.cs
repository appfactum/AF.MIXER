using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Stimmen für Vocoder in Instrumenten und Effekten: andere Spur, Live-Eingang, Aufnahme oder mitgelieferter Satz. Eine
/// Stimmspur wird im Graph vor dem Vocoder gerechnet; ihre Verzögerung gleicht der Vocoder aus.
/// </summary>
public sealed partial class PlaybackEngine
{
    private const int MaximumLatencyPasses = 4;

    private readonly List<(AudioNode Destination, ChannelStripNode Source)> _voiceLinks = [];
    private readonly Dictionary<object, VoiceBinding> _voiceBindings = new(ReferenceEqualityComparer.Instance);
    private LiveVoiceSignal[] _liveVoices = [];

    /// <summary>Aufnahmen, die sich nicht laden ließen (Pfad und Grund).</summary>
    public IReadOnlyList<string> VoiceLoadProblems { get; private set; } = [];

    /// <summary>
    /// Übernimmt die Stimmen aller Instrumente und Vocoder-Effekte aus dem Projekt. Im UI-Thread nach einer Änderung der
    /// Quelle aufrufen; eine neue Stimmspur braucht einen Neuaufbau, weil sich die Reihenfolge im Graph ändert.
    /// </summary>
    public void RefreshVoices()
    {
        int scaleMask = new VoiceInput { KeyRoot = Project.KeyRootPitchClass, IsMinorKey = Project.KeyIsMinor }.ScaleMask;
        foreach (TrackRuntime track in _tracks)
        {
            track.InstrumentNode.SongScaleMask = scaleMask;
        }

        List<string> problems = [];
        for (int pass = 0; pass < MaximumLatencyPasses; pass++)
        {
            // Mehrere Durchgänge: Die Verzögerung einer Stimmspur kann selbst von einem Vocoder abhängen.
            problems.Clear();
            if (!bindVoices(problems))
            {
                break;
            }
        }

        VoiceLoadProblems = problems;
        Volatile.Write(ref _liveVoices, [.. _voiceBindings.Values.Select(binding => binding.Input?.Signal).OfType<LiveVoiceSignal>()]);
    }

    private IEnumerable<(object Owner, AudioNode Destination, VoiceSourceDefinition? Source, Action<VoiceInput?> Apply)> voiceConsumers()
    {
        foreach (TrackRuntime track in _tracks)
        {
            if (!track.IsAudioTrack && track.Definition.VoiceSource is { } source)
            {
                InstrumentNode node = track.InstrumentNode;
                yield return (node, node, source, input => node.VoiceInput = input);
            }
        }

        foreach ((AudioNode destination, EffectChainRuntime effects) in AllStrips().Select(strip => ((AudioNode)strip.Strip, strip.Effects)).Append((Master, MasterEffects)))
        {
            foreach (EffectDefinition definition in effects.Definitions)
            {
                if (effects.InstanceFor(definition) is VocoderEffect vocoder)
                {
                    yield return (vocoder, destination, definition.VoiceSource, input => vocoder.VoiceInput = input);
                }
            }
        }
    }

    private bool bindVoices(List<string> problems)
    {
        bool hasChanged = false;
        HashSet<object> used = new(ReferenceEqualityComparer.Instance);
        foreach ((object owner, AudioNode destination, VoiceSourceDefinition? source, Action<VoiceInput?> apply) in voiceConsumers().ToList())
        {
            used.Add(owner);
            string key = voiceKey(source, destination, out ChannelStripNode? strip, out LiveInputBuffer? live);
            if (_voiceBindings.TryGetValue(owner, out VoiceBinding? existing) && existing.Key == key)
            {
                if (existing.Problem.Length > 0)
                {
                    problems.Add(existing.Problem);
                }

                continue;
            }

            VoiceInput? input = createVoiceInput(source, strip, live, out string problem);
            if (problem.Length > 0)
            {
                problems.Add(problem);
            }

            _voiceBindings[owner] = new VoiceBinding(key, input, problem);
            apply(input);
            hasChanged = true;
        }

        foreach (object stale in _voiceBindings.Keys.Where(owner => !used.Contains(owner)).ToList())
        {
            if (stale is InstrumentNode node)
            {
                node.VoiceInput = null;
            }

            _voiceBindings.Remove(stale);
            hasChanged = true;
        }

        return hasChanged;
    }

    // Alles, wovon die Stimme abhängt: Nur wenn sich davon etwas ändert, entsteht sie neu (sonst risse eine Aufnahme ab).
    private string voiceKey(VoiceSourceDefinition? source, AudioNode destination, out ChannelStripNode? strip, out LiveInputBuffer? live)
    {
        strip = null;
        live = null;
        if (source is null)
        {
            return string.Empty;
        }

        string common = $"{source.Kind}|{Project.KeyRootPitchClass}|{Project.KeyIsMinor}|{source.IsRetriggered}|{source.IsLooped}|{source.IsTempoFitted}";
        switch (source.Kind)
        {
            case VoiceSourceKind.Track:
                ChannelStripNode? sourceStrip = _tracks.FirstOrDefault(track => track.Definition.Identifier == source.TrackIdentifier)?.ChannelStrip;
                strip = sourceStrip is not null && (ReferenceEquals(destination, Master) || _voiceLinks.Contains((destination, sourceStrip))) ? sourceStrip : null;
                return $"{common}|{source.TrackIdentifier}|{source.IsPreFader}|{strip is not null}|{strip?.LatencySamples}";
            case VoiceSourceKind.Microphone:
                live = source.Input.Kind == RecordingSourceKind.Interface ? LiveInput : FindInputSource(source.Input.SourceKey());
                return $"{common}|{source.Input.SourceKey()}|{(live is null ? 0 : RuntimeHelpers.GetHashCode(live))}|{source.InputChannel}|{source.Input.SumsToMono}|{source.Input.GainDecibels}|{_maximumBlockSize}";
            case VoiceSourceKind.Sample:
                return $"{common}|{(source.FilePath.Length == 0 ? string.Empty : AudioFileResolver(source.FilePath))}|{source.Phrase}";
            default:
                return $"{common}|{source.BuiltInIdentifier}";
        }
    }

    private VoiceInput? createVoiceInput(VoiceSourceDefinition? source, ChannelStripNode? strip, LiveInputBuffer? live, out string problem)
    {
        problem = string.Empty;
        if (source is null)
        {
            return null;
        }

        ISidechainSignal? signal = null;
        VoiceSample? sample = null;
        switch (source.Kind)
        {
            case VoiceSourceKind.Track:
                signal = strip is null ? null : new StripSidechainSignal(strip, source.IsPreFader);
                break;
            case VoiceSourceKind.Microphone:
                signal = live is null ? null : new LiveVoiceSignal(live, source.InputChannel, source.Input.SumsToMono, source.Input.GainDecibels, _maximumBlockSize);
                break;
            case VoiceSourceKind.Sample when source.FilePath.Length > 0:
                sample = loadVoiceSample(AudioFileResolver(source.FilePath), out problem);
                break;
            case VoiceSourceKind.BuiltIn:
                sample = BuiltInVoices.Load(source.BuiltInIdentifier);
                break;
            default:
                break;
        }

        return new VoiceInput
        {
            Signal = signal,
            Sample = sample,
            IsRetriggered = source.IsRetriggered,
            IsLooped = source.IsLooped,
            IsTempoFitted = source.IsTempoFitted,
            KeyRoot = Project.KeyRootPitchClass,
            IsMinorKey = Project.KeyIsMinor,
            LatencySamples = strip?.LatencySamples ?? 0,
        };
    }

    private static VoiceSample? loadVoiceSample(string filePath, out string problem)
    {
        problem = string.Empty;
        try
        {
            AudioSource file = AudioSourceCache.Shared.Load(filePath);
            float[] mono = new float[file.FrameCount];
            for (int frame = 0; frame < mono.Length; frame++)
            {
                mono[frame] = 0.5f * (file.Left[frame] + file.Right[frame]);
            }

            return new VoiceSample(mono, file.SampleRate);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            problem = $"{filePath}: {exception.Message}";
            return null;
        }
    }

    private void buildVoiceDependencies()
    {
        IEnumerable<(AudioNode Destination, VoiceSourceDefinition? Source)> consumers = _tracks
            .Where(track => !track.IsAudioTrack)
            .Select(track => ((AudioNode)track.InstrumentNode, track.Definition.VoiceSource))
            .Concat(AllStrips().SelectMany(strip => strip.Effects.Definitions.Where(effect => effect.Kind == VocoderEffect.Kind).Select(effect => ((AudioNode)strip.Strip, effect.VoiceSource))));
        foreach ((AudioNode destination, VoiceSourceDefinition? source) in consumers.ToList())
        {
            if (source?.Kind != VoiceSourceKind.Track
                || _tracks.FirstOrDefault(track => track.Definition.Identifier == source.TrackIdentifier) is not { } sourceTrack
                || ReferenceEquals(sourceTrack.ChannelStrip, destination)
                || _voiceLinks.Contains((destination, sourceTrack.ChannelStrip)))
            {
                continue;
            }

            if (_graph.WouldCreateCycle(sourceTrack.ChannelStrip, destination))
            {
                _routingProblems.Add($"Vocoder {sourceTrack.Definition.Name} → {destination.Name}: loop");
                continue;
            }

            _graph.AddDependency(sourceTrack.ChannelStrip, destination);
            _voiceLinks.Add((destination, sourceTrack.ChannelStrip));
        }
    }

    private void addPreFaderVoices(HashSet<ChannelStripNode> preFaderSources)
    {
        foreach ((_, _, VoiceSourceDefinition? source, _) in voiceConsumers())
        {
            if (source is { Kind: VoiceSourceKind.Track, IsPreFader: true }
                && _tracks.FirstOrDefault(track => track.Definition.Identifier == source.TrackIdentifier) is { } sourceTrack)
            {
                preFaderSources.Add(sourceTrack.ChannelStrip);
            }
        }
    }

    private void beginLiveVoices(long blockStartSample, int blockFrameCount)
    {
        foreach (LiveVoiceSignal voice in Volatile.Read(ref _liveVoices))
        {
            voice.BeginBlock(blockStartSample, blockFrameCount);
        }
    }

    private sealed record VoiceBinding(string Key, VoiceInput? Input, string Problem);
}
