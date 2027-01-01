using AF.Mixer.Engine.Playback;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Verbindet die Engine mit der Tonausgabe: stereo oder mehrkanalig – dann liegt der Kopfhörer-Mix auf einem weiteren
/// Ausgangspaar. Läuft im Audio-Thread.
/// </summary>
/// <param name="engine">Engine.</param>
/// <param name="channelCount">Ausgangskanäle (2 = Stereo).</param>
/// <param name="cueFirstChannel">Erster Kanal des Kopfhörer-Mix (0-basiert); ohne Bedeutung bei Stereo.</param>
internal sealed class EngineRenderer(PlaybackEngine engine, int channelCount, int cueFirstChannel)
{
    /// <summary>Ausgangskanäle.</summary>
    public int ChannelCount { get; } = Math.Max(2, channelCount);

    /// <summary>Füllt einen Block.</summary>
    public void Render(Span<float> samples)
    {
        if (ChannelCount == 2)
        {
            engine.RenderInterleaved(samples);
        }
        else
        {
            engine.RenderMultichannel(samples, ChannelCount, cueFirstChannel);
        }
    }
}
