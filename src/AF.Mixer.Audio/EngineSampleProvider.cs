using AF.Mixer.Engine.Playback;
using NAudio.Wave;

namespace AF.Mixer.Audio;

/// <summary>
/// Verbindet die AF.MIXER-Engine mit NAudio: Jede Leseanforderung des Audiogeräts wird direkt von der Engine
/// gerechnet (32-Bit-Float). Stereo oder mehrkanalig – dann liegt der Kopfhörer-Mix auf einem weiteren Ausgangspaar.
/// Läuft im Audio-Thread von NAudio.
/// </summary>
public sealed class EngineSampleProvider : ISampleProvider
{
    private readonly PlaybackEngine _playbackEngine;
    private readonly int _channelCount;
    private readonly int _cueFirstChannel;

    /// <summary>Erzeugt den Adapter für eine vorbereitete Engine.</summary>
    /// <param name="playbackEngine">Engine.</param>
    /// <param name="channelCount">Ausgangskanäle (2 = Stereo).</param>
    /// <param name="cueFirstChannel">Erster Kanal des Kopfhörer-Mix (0-basiert); ignoriert bei Stereo.</param>
    public EngineSampleProvider(PlaybackEngine playbackEngine, int channelCount = 2, int cueFirstChannel = 2)
    {
        _playbackEngine = playbackEngine;
        _channelCount = Math.Max(2, channelCount);
        _cueFirstChannel = cueFirstChannel;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat((int)playbackEngine.SampleRate, channels: _channelCount);
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        int sampleCount = buffer.Length - (buffer.Length % _channelCount);
        if (_channelCount == 2)
        {
            _playbackEngine.RenderInterleaved(buffer[..sampleCount]);
        }
        else
        {
            _playbackEngine.RenderMultichannel(buffer[..sampleCount], _channelCount, _cueFirstChannel);
        }

        return sampleCount;
    }
}
