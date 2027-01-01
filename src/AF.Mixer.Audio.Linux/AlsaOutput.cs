using static AF.Mixer.Audio.Linux.AlsaInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Tonausgabe direkt an ein ALSA-Gerät, ohne Tonserver (exklusiver Modus): kleinste Puffer, feste Abtastrate, andere
/// Programme sind solange stumm. Ein eigener Thread rechnet je Takt einen Block und wartet dann auf das Gerät.
/// </summary>
internal sealed unsafe class AlsaOutput : IDisposable
{
    private const int PeriodCount = 2;

    private readonly IntPtr _pcm;
    private readonly RenderSamples _render;
    private readonly int _channelCount;
    private readonly Thread _thread;
    private volatile bool _isStopping;

    private AlsaOutput(IntPtr pcm, int channelCount, int periodFrames, int bufferFrames, RenderSamples render)
    {
        _pcm = pcm;
        _channelCount = channelCount;
        _render = render;
        PeriodFrames = periodFrames;
        BufferFrames = bufferFrames;
        _thread = new Thread(run) { IsBackground = true, Name = "AF.MIXER ALSA", Priority = ThreadPriority.Highest };
    }

    /// <summary>Das Gerät ist ausgefallen (abgezogen); Thread des Pools.</summary>
    public event EventHandler? Failed;

    /// <summary>Takt in Samples.</summary>
    public int PeriodFrames { get; }

    /// <summary>Puffer in Samples.</summary>
    public int BufferFrames { get; }

    /// <summary>Öffnet ein Gerät, ohne schon zu spielen.</summary>
    /// <param name="deviceName">ALSA-Name („plughw:0,0“, „default“).</param>
    /// <param name="channelCount">Kanäle.</param>
    /// <param name="sampleRate">Abtastrate; das Gerät muss sie können.</param>
    /// <param name="periodFrames">Gewünschter Takt in Samples.</param>
    /// <param name="render">Liefert die Samples.</param>
    /// <exception cref="InvalidOperationException">Gerät belegt, fehlt oder kann das Format nicht.</exception>
    public static AlsaOutput Open(string deviceName, int channelCount, int sampleRate, int periodFrames, RenderSamples render)
    {
        check(snd_pcm_open(out IntPtr pcm, deviceName, PlaybackDirection, 0), deviceName);
        IntPtr parameters = IntPtr.Zero;
        try
        {
            check(snd_pcm_hw_params_malloc(out parameters), deviceName);
            check(snd_pcm_hw_params_any(pcm, parameters), deviceName);
            check(snd_pcm_hw_params_set_rate_resample(pcm, parameters, 0), deviceName);
            check(snd_pcm_hw_params_set_access(pcm, parameters, AccessInterleaved), deviceName);
            check(snd_pcm_hw_params_set_format(pcm, parameters, FormatFloatLittleEndian), deviceName);
            check(snd_pcm_hw_params_set_channels(pcm, parameters, (uint)channelCount), deviceName);
            check(snd_pcm_hw_params_set_rate(pcm, parameters, (uint)sampleRate, 0), deviceName + ", " + sampleRate.ToString(CultureInfo.InvariantCulture) + " Hz");
            nuint period = (nuint)periodFrames;
            check(snd_pcm_hw_params_set_period_size_near(pcm, parameters, ref period, IntPtr.Zero), deviceName);
            nuint buffer = period * PeriodCount;
            check(snd_pcm_hw_params_set_buffer_size_near(pcm, parameters, ref buffer), deviceName);
            check(snd_pcm_hw_params(pcm, parameters), deviceName);
            return new AlsaOutput(pcm, channelCount, (int)period, (int)buffer, render);
        }
        catch
        {
            _ = snd_pcm_close(pcm);
            throw;
        }
        finally
        {
            if (parameters != IntPtr.Zero)
            {
                snd_pcm_hw_params_free(parameters);
            }
        }
    }

    /// <summary>Was ein Gerät kann; leer, wenn es sich nicht öffnen lässt.</summary>
    public static (IReadOnlyList<int> SampleRates, int MinimumPeriodFrames, int ChannelCount) Query(string deviceName)
    {
        if (snd_pcm_open(out IntPtr pcm, deviceName, PlaybackDirection, NonBlocking) < 0)
        {
            return ([], 0, 0);
        }

        _ = snd_pcm_hw_params_malloc(out IntPtr parameters);
        try
        {
            _ = snd_pcm_hw_params_any(pcm, parameters);
            _ = snd_pcm_hw_params_set_rate_resample(pcm, parameters, 0);
            List<int> sampleRates = [];
            foreach (int sampleRate in ViewModels.Services.AudioOutputSettings.StandardSampleRates)
            {
                if (snd_pcm_hw_params_test_rate(pcm, parameters, (uint)sampleRate, 0) == 0)
                {
                    sampleRates.Add(sampleRate);
                }
            }

            _ = snd_pcm_hw_params_get_period_size_min(parameters, out nuint minimumPeriod, IntPtr.Zero);
            _ = snd_pcm_hw_params_get_channels_max(parameters, out uint channelCount);
            return (sampleRates, (int)Math.Min(minimumPeriod, 8_192), (int)Math.Min(channelCount, 32));
        }
        finally
        {
            snd_pcm_hw_params_free(parameters);
            _ = snd_pcm_close(pcm);
        }
    }

    /// <summary>Soundkarten ohne Tonserver: ALSA-Name und Anzeigename.</summary>
    public static IReadOnlyList<(string DeviceName, string Description)> Cards()
    {
        List<(string, string)> cards = [];
        int card = -1;
        while (snd_card_next(ref card) >= 0 && card >= 0)
        {
            string name = snd_card_get_name(card, out IntPtr nameText) >= 0 ? PulseConnection.Text(nameText) : string.Empty;
            cards.Add(("plughw:" + card.ToString(CultureInfo.InvariantCulture) + ",0", name.Length > 0 ? name : "ALSA " + card.ToString(CultureInfo.InvariantCulture)));
        }

        return cards;
    }

    /// <summary>Beginnt die Ausgabe.</summary>
    public void Start() => _thread.Start();

    /// <inheritdoc />
    public void Dispose()
    {
        _isStopping = true;
        if (_thread.IsAlive)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _ = snd_pcm_drop(_pcm);
        _ = snd_pcm_close(_pcm);
    }

    private static void check(int result, string subject)
    {
        if (result < 0)
        {
            throw new InvalidOperationException("ALSA (" + subject + "): " + ErrorText(result));
        }
    }

    private void run()
    {
        nint priority = Engine.Graph.RealtimeThreadPriority.Enter();
        float[] block = GC.AllocateArray<float>(PeriodFrames * _channelCount, pinned: true);
        fixed (float* samples = block)
        {
            while (!_isStopping)
            {
                _render(block);
                int written = 0;
                while (written < PeriodFrames && !_isStopping)
                {
                    nint result = snd_pcm_writei(_pcm, samples + (written * _channelCount), (nuint)(PeriodFrames - written));
                    if (result >= 0)
                    {
                        written += (int)result;
                        continue;
                    }

                    // Aussetzer und Ruhezustand lassen sich beheben; alles andere heißt: Gerät weg.
                    if (snd_pcm_recover(_pcm, (int)result, 1) < 0)
                    {
                        if (!_isStopping)
                        {
                            _isStopping = true;
                            ThreadPool.QueueUserWorkItem(static failed => failed.Failed?.Invoke(failed, EventArgs.Empty), this, preferLocal: false);
                        }

                        break;
                    }
                }
            }
        }

        Engine.Graph.RealtimeThreadPriority.Leave(priority);
    }
}
