using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>Ein Tongerät. Die Nummer gilt nur, solange es angeschlossen ist; gemerkt wird die dauerhafte Kennung.</summary>
/// <param name="Number">Nummer bei Core Audio.</param>
/// <param name="Identifier">Dauerhafte Kennung (UID).</param>
/// <param name="Name">Name.</param>
/// <param name="OutputChannelCount">Ausgänge.</param>
/// <param name="InputChannelCount">Eingänge.</param>
internal sealed record CoreAudioDevice(uint Number, string Identifier, string Name, int OutputChannelCount, int InputChannelCount)
{
    /// <summary>Anfang der Kennung von Geräten, die AF.MIXER selbst zum Mitschneiden anlegt.</summary>
    public const string OwnPrefix = "AF.MIXER.Tap.";

    /// <summary>Abtastrate, mit der das Gerät gerade läuft.</summary>
    public int SampleRate => (int)Math.Round(Read(Number, "nsrt", Global, 48_000.0));

    /// <summary>Anschlussart („bltn“, „usb “, „blue“ …).</summary>
    public uint Transport => Read<uint>(Number, "tran", Global);

    /// <summary>True bei Bluetooth.</summary>
    public bool IsBluetooth => Transport == Code("blue") || Transport == Code("blea");

    /// <summary>Kopfhörer, Lautsprecher oder unbekannt (null).</summary>
    public bool? IsHeadphone
    {
        get
        {
            uint source = Read<uint>(Number, "ssrc", Output);
            return source == Code("hdpn") ? true
                : source == Code("ispk") || source == Code("espk") ? false
                : Name.Contains("AirPods", StringComparison.OrdinalIgnoreCase) || Name.Contains("headphone", StringComparison.OrdinalIgnoreCase)
                    || Name.Contains("kopfhörer", StringComparison.OrdinalIgnoreCase) ? true
                : null;
        }
    }

    /// <summary>True, solange das Gerät da ist.</summary>
    public bool IsAlive => Read<uint>(Number, "livn", Global) != 0;

    /// <summary>Alle Geräte, ohne die eigenen zum Mitschneiden.</summary>
    public static IReadOnlyList<CoreAudioDevice> All()
    {
        List<CoreAudioDevice> devices = [];
        foreach (uint number in ReadList<uint>(SystemObject, "dev#", Global))
        {
            if (Read<uint>(number, "hidn", Global) == 0 && describe(number) is { } device && !device.Identifier.StartsWith(OwnPrefix, StringComparison.Ordinal))
            {
                devices.Add(device);
            }
        }

        return devices;
    }

    /// <summary>Standardgerät für die Ausgabe; null, wenn es keins gibt.</summary>
    public static CoreAudioDevice? DefaultOutput() => describe(Read<uint>(SystemObject, "dOut", Global));

    /// <summary>Standardgerät für die Eingabe; null, wenn es keins gibt.</summary>
    public static CoreAudioDevice? DefaultInput() => describe(Read<uint>(SystemObject, "dIn ", Global));

    /// <summary>Abtastraten, die das Gerät kann: die üblichen und die, mit der es gerade läuft.</summary>
    public IReadOnlyList<int> SampleRates(IReadOnlyList<int> usual)
    {
        ValueRange[] ranges = ReadList<ValueRange>(Number, "nsr#", Global);
        int current = SampleRate;
        return [.. usual.Where(rate => rate == current || ranges.Any(range => rate >= range.Minimum - 0.5 && rate <= range.Maximum + 0.5)).Append(current).Distinct().Order()];
    }

    /// <summary>Kleinster und größter Takt in Samples.</summary>
    public (int Minimum, int Maximum) BufferRange()
    {
        ValueRange range = Read(Number, "fsz#", Global, new ValueRange { Minimum = 16, Maximum = 4_096 });
        return ((int)range.Minimum, (int)range.Maximum);
    }

    /// <summary>Stellt den Takt ein und liefert den, der gilt.</summary>
    public int SetBufferFrames(int frameCount)
    {
        (int minimum, int maximum) = BufferRange();
        _ = Write(Number, "fsiz", Global, (uint)Math.Clamp(frameCount, minimum, Math.Max(minimum, maximum)));
        return (int)Read(Number, "fsiz", Global, (uint)frameCount);
    }

    /// <summary>Stellt die Abtastrate ein. Das dauert je nach Gerät einen Moment; gewartet wird, bis sie gilt.</summary>
    /// <exception cref="InvalidOperationException">Das Gerät kann sie nicht.</exception>
    public void SetSampleRate(int sampleRate)
    {
        if (SampleRate == sampleRate)
        {
            return;
        }

        string subject = string.Create(CultureInfo.InvariantCulture, $"{Name}, {sampleRate} Hz");
        Check(Write(Number, "nsrt", Global, (double)sampleRate), subject);
        long deadline = Environment.TickCount64 + 3_000;
        while (SampleRate != sampleRate)
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new InvalidOperationException(subject + ": the device stays at " + SampleRate.ToString(CultureInfo.InvariantCulture) + " Hz.");
            }

            Thread.Sleep(10);
        }
    }

    /// <summary>Laufzeit im Gerät samt Sicherheitsabstand, ohne den Takt.</summary>
    public int LatencyFrames(uint scope)
    {
        uint[] streams = ReadList<uint>(Number, "stm#", scope);
        uint stream = streams.Length > 0 ? Read<uint>(streams[0], "ltnc", Global) : 0;
        return (int)(Read<uint>(Number, "ltnc", scope) + Read<uint>(Number, "saft", scope) + stream);
    }

    /// <summary>Auflösung des ersten Eingangs in Bit.</summary>
    public int InputBits()
    {
        uint[] streams = ReadList<uint>(Number, "stm#", Input);
        return streams.Length > 0 ? (int)Read<StreamFormat>(streams[0], "pft ", Global).BitsPerChannel : 0;
    }

    /// <summary>Namen der Eingänge; ohne eigenen Namen die Nummer.</summary>
    public IReadOnlyList<string> InputNames(int channelCount)
        => [.. Enumerable.Range(1, channelCount).Select(channel => ReadText(Number, "lchn", Input, (uint)channel) is { Length: > 0 } name ? name : channel.ToString(CultureInfo.InvariantCulture))];

    private static CoreAudioDevice? describe(uint number)
        => number == 0 || ReadText(number, "uid ", Global) is not { Length: > 0 } identifier ? null
            : new CoreAudioDevice(number, identifier, ReadText(number, "lnam", Global), ChannelCount(number, Output), ChannelCount(number, Input));

    [StructLayout(LayoutKind.Sequential)]
    private struct ValueRange
    {
        public double Minimum;
        public double Maximum;
    }
}
