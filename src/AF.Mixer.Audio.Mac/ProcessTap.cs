using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Hört Programme mit (ab macOS 14.2): Core Audio mischt die Ausgabe der gewählten Prozesse, und ein nur für AF.MIXER
/// sichtbares Gerät liefert sie im Takt der Ausgabe. Beim ersten Mal fragt macOS nach der Erlaubnis; ohne sie bleibt es still.
/// </summary>
internal sealed unsafe class ProcessTap : IDisposable
{
    private const int ChannelsPerTap = 2;
    private const int BufferFrames = 512;

    private uint _tap;
    private uint _device;
    private CoreAudioStream? _stream;

    /// <summary>Beginnt mitzuhören.</summary>
    /// <param name="processes">Prozesse (Nummern bei Core Audio).</param>
    /// <param name="isExcluding">True: alles außer diesen Prozessen.</param>
    /// <param name="capture">Nimmt Stereo-Samples entgegen.</param>
    /// <exception cref="InvalidOperationException">macOS lehnt ab oder ist zu alt.</exception>
    public ProcessTap(IReadOnlyList<uint> processes, bool isExcluding, CaptureSamples capture)
    {
        if (ObjectiveC.Class("CATapDescription") == 0)
        {
            throw new InvalidOperationException("Recording programs needs macOS 14.2.");
        }

        using ObjectiveC.Pool pool = ObjectiveC.NewPool();
        nint description = describe(processes, isExcluding);
        try
        {
            uint tap = 0;
            Check(AudioHardwareCreateProcessTap(description, &tap), "Process tap");
            _tap = tap;
            StreamFormat format = Read<StreamFormat>(tap, "tfmt", Global);
            string tapIdentifier = CoreFoundation.Text(ObjectiveC.Send(ObjectiveC.Send(description, "UUID"), "UUIDString"));
            uint device = 0;
            Check(AudioHardwareCreateAggregateDevice(describeDevice(tapIdentifier), &device), "Process tap device");
            _device = device;
            SampleRate = format.SampleRate > 0 ? format.SampleRate : Read(device, "nsrt", Global, 48_000.0);
            start(capture);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            ObjectiveC.Release(description);
        }
    }

    /// <summary>Abtastrate der Samples.</summary>
    public double SampleRate { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
        if (_device != 0)
        {
            _ = AudioHardwareDestroyAggregateDevice(_device);
            _device = 0;
        }

        if (_tap != 0)
        {
            _ = AudioHardwareDestroyProcessTap(_tap);
            _tap = 0;
        }
    }

    private static nint describe(IReadOnlyList<uint> processes, bool isExcluding)
    {
        nint list = ObjectiveC.Send(ObjectiveC.Class("NSMutableArray"), "array");
        foreach (uint process in processes)
        {
            _ = ObjectiveC.Send(list, "addObject:", ObjectiveC.Send(ObjectiveC.Class("NSNumber"), "numberWithUnsignedInt:", (nint)process));
        }

        nint description = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("CATapDescription"), "alloc"),
            isExcluding ? "initStereoGlobalTapButExcludeProcesses:" : "initStereoMixdownOfProcesses:", list);
        ObjectiveC.SendFlag(description, "setPrivate:", true);
        return description;
    }

    // Das Standardgerät gibt den Takt vor; der Mitschnitt hängt daran.
    private static nint describeDevice(string tapIdentifier)
    {
        nint device = newDictionary();
        string output = CoreAudioDevice.DefaultOutput()?.Identifier ?? string.Empty;
        set(device, "uid", text(CoreAudioDevice.OwnPrefix + tapIdentifier));
        set(device, "name", text("AF.MIXER"));
        set(device, "private", number(1));
        set(device, "stacked", number(0));
        set(device, "tapautostart", number(1));
        if (output.Length > 0)
        {
            nint subDevice = newDictionary();
            set(subDevice, "uid", text(output));
            set(device, "master", text(output));
            set(device, "subdevices", ObjectiveC.Send(ObjectiveC.Class("NSArray"), "arrayWithObject:", subDevice));
        }

        nint tap = newDictionary();
        set(tap, "uid", text(tapIdentifier));
        set(tap, "drift", number(1));
        set(device, "taps", ObjectiveC.Send(ObjectiveC.Class("NSArray"), "arrayWithObject:", tap));
        return device;
    }

    private static nint newDictionary() => ObjectiveC.Send(ObjectiveC.Class("NSMutableDictionary"), "dictionary");

    private static nint text(string value) => ObjectiveC.Send(CoreFoundation.NewString(value), "autorelease");

    private static nint number(int value) => ObjectiveC.Send(ObjectiveC.Class("NSNumber"), "numberWithInt:", value);

    private static void set(nint dictionary, string key, nint value) => _ = ObjectiveC.Send(dictionary, "setObject:forKey:", value, text(key));

    private void start(CaptureSamples capture)
    {
        // Die Eingänge des neuen Geräts erscheinen einen Moment später; hat das Standardgerät selbst welche, stehen sie vorn.
        long deadline = Environment.TickCount64 + 2_000;
        int channelCount = ChannelCount(_device, Input);
        while (channelCount < ChannelsPerTap && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(20);
            channelCount = ChannelCount(_device, Input);
        }

        if (channelCount < ChannelsPerTap)
        {
            throw new InvalidOperationException("Process tap: no channels.");
        }

        _ = Write(_device, "fsiz", Global, (uint)BufferFrames);
        float[] pair = new float[16_384 * ChannelsPerTap];
        _stream = new CoreAudioStream(_device, BufferFrames, 0, null, channelCount, channelCount == ChannelsPerTap ? capture : samples =>
        {
            int frameCount = Math.Min(samples.Length / channelCount, pair.Length / ChannelsPerTap);
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                int last = ((frameIndex + 1) * channelCount) - ChannelsPerTap;
                pair[frameIndex * ChannelsPerTap] = samples[last];
                pair[(frameIndex * ChannelsPerTap) + 1] = samples[last + 1];
            }

            capture(pair.AsSpan(0, frameCount * ChannelsPerTap));
        });
        _stream.Start();
    }
}
