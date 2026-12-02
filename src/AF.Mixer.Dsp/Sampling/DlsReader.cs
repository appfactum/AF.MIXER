namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Liest Klangbänke im Format „Downloadable Sounds“ (.dls, Stufe 1 und 2) – das Format des Klangsatzes, den Windows
/// für seinen eigenen MIDI-Synthesizer mitbringt (gm.dls). Gelesen werden Instrumente, Regionen (Tasten- und
/// Anschlagsbereich, Grundton, Stimmung, Schleife, Dämpfung, Ausschlussgruppe), die Wellen (8 und 16 Bit) und die
/// Artikulation (Lautstärke-Hüllkurve, Panorama, Vibrato, bei Stufe 2 auch Filter, Hall und Chorus).
/// Die Datei wird nur gelesen, nie verändert oder kopiert.
/// </summary>
public sealed class DlsBank
{
    private const uint DrumFlag = 0x8000_0000;
    private const int SourceNone = 0;
    private const int SourceLfo = 1;
    private const int SourceEnvelope2 = 5;
    private const int SourceVibrato = 9;
    private const int SourceModWheel = 0x81;
    private const int DestinationGain = 1;
    private const int DestinationPitch = 3;
    private const int DestinationPan = 4;
    private const int DestinationChorus = 0x80;
    private const int DestinationReverb = 0x81;
    private const int DestinationLfoFrequency = 0x104;
    private const int DestinationLfoDelay = 0x105;
    private const int DestinationVibratoFrequency = 0x114;
    private const int DestinationVibratoDelay = 0x115;
    private const int DestinationAttack = 0x206;
    private const int DestinationDecay = 0x207;
    private const int DestinationRelease = 0x209;
    private const int DestinationSustain = 0x20A;
    private const int DestinationDelay = 0x20B;
    private const int DestinationHold = 0x20C;
    private const int DestinationAttack2 = 0x30A;
    private const int DestinationDecay2 = 0x30B;
    private const int DestinationRelease2 = 0x30D;
    private const int DestinationSustain2 = 0x30E;
    private const int DestinationFilterCutoff = 0x500;
    private const int DestinationFilterQuality = 0x501;

    private readonly List<Instrument> _instruments;
    private readonly List<SampleData?> _waves;
    private readonly List<WaveSampleInfo?> _waveInfos;

    private DlsBank(string bankName, List<Instrument> instruments, List<SampleData?> waves, List<WaveSampleInfo?> waveInfos)
    {
        BankName = bankName;
        _instruments = instruments;
        _waves = waves;
        _waveInfos = waveInfos;
        Presets = [.. instruments
            .Select((instrument, index) => new SamplePresetInfo(index, instrument.Name, instrument.IsDrums ? 128 : instrument.Bank, instrument.Program))
            .OrderBy(preset => preset.Bank)
            .ThenBy(preset => preset.Program)];
    }

    /// <summary>Name der Bank (aus dem INFO-Block, sonst der Dateiname).</summary>
    public string BankName { get; }

    /// <summary>Klänge der Bank; Schlagzeug-Sets tragen die Bank 128 (wie bei SoundFonts).</summary>
    public IReadOnlyList<SamplePresetInfo> Presets { get; }

    /// <summary>Liest eine DLS-Datei.</summary>
    public static DlsBank Read(string filePath)
    {
        using FileStream fileStream = File.OpenRead(filePath);
        return Read(fileStream, Path.GetFileNameWithoutExtension(filePath));
    }

    /// <summary>Liest eine DLS-Bank aus einem Datenstrom.</summary>
    public static DlsBank Read(Stream stream, string fallbackName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using BinaryReader reader = new(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        if (ReadTag(reader) != "RIFF")
        {
            throw new InvalidDataException("Not a RIFF file.");
        }

        long fileEnd = Math.Min(stream.Length, stream.Position + 4 + reader.ReadUInt32());
        if (ReadTag(reader) != "DLS ")
        {
            throw new InvalidDataException("Not a DLS file.");
        }

        string bankName = fallbackName;
        List<Instrument> instruments = [];
        List<uint> poolOffsets = [];
        Dictionary<long, int> waveIndexByOffset = [];
        List<SampleData?> waves = [];
        List<WaveSampleInfo?> waveInfos = [];
        while (stream.Position + 8 <= fileEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(fileEnd, stream.Position + size);
            if (tag == "ptbl" && size >= 8)
            {
                uint headerSize = reader.ReadUInt32();
                uint cueCount = reader.ReadUInt32();
                stream.Position = end - size + headerSize;
                for (uint cueIndex = 0; cueIndex < cueCount && stream.Position + 4 <= end; cueIndex++)
                {
                    poolOffsets.Add(reader.ReadUInt32());
                }
            }
            else if (tag == "LIST" && size >= 4)
            {
                string listType = ReadTag(reader);
                switch (listType)
                {
                    case "lins":
                        ReadInstruments(reader, end, instruments);
                        break;
                    case "wvpl":
                        ReadWavePool(reader, end, waveIndexByOffset, waves, waveInfos);
                        break;
                    case "INFO":
                        bankName = ReadInfoName(reader, end) ?? bankName;
                        break;
                }
            }

            stream.Position = end + (size & 1);
        }

        // Die Regionen nennen einen Platz in der Tabelle; die Tabelle nennt den Ort der Welle.
        foreach (Region region in instruments.SelectMany(instrument => instrument.Regions))
        {
            region.WaveIndex = region.TableIndex < poolOffsets.Count && waveIndexByOffset.TryGetValue(poolOffsets[region.TableIndex], out int waveIndex)
                ? waveIndex
                : poolOffsets.Count == 0 && region.TableIndex < waves.Count ? region.TableIndex : -1;
        }

        if (instruments.Count == 0 || waves.Count == 0)
        {
            throw new InvalidDataException("The DLS file contains no instruments or waves.");
        }

        return new DlsBank(bankName, instruments, waves, waveInfos);
    }

    /// <summary>Erzeugt die Zonen eines Klangs (Index aus <see cref="Presets"/>).</summary>
    public IReadOnlyList<SampleZone> CreateZones(int presetIndex)
    {
        List<SampleZone> zones = [];
        if ((uint)presetIndex >= (uint)_instruments.Count)
        {
            return zones;
        }

        Instrument instrument = _instruments[presetIndex];
        foreach (Region region in instrument.Regions)
        {
            if ((uint)region.WaveIndex >= (uint)_waves.Count || _waves[region.WaveIndex] is not { } wave)
            {
                continue;
            }

            WaveSampleInfo? info = region.SampleInfo ?? _waveInfos[region.WaveIndex];
            SampleZone zone = new()
            {
                Sample = wave,
                LowKey = Math.Clamp(region.LowKey, 0, 127),
                HighKey = Math.Clamp(region.HighKey, 0, 127),
                LowVelocity = Math.Clamp(region.LowVelocity, 0, 127),
                HighVelocity = region.HighVelocity <= 0 ? 127 : Math.Clamp(region.HighVelocity, 0, 127),
                RootKey = info?.UnityNote ?? 60,
                TuneCents = info?.FineTune ?? 0,
                VolumeDecibels = Math.Clamp((info?.Attenuation ?? 0) / 655_360.0, -96.0, 12.0),
                LoopMode = info?.LoopLength > 0 ? SampleLoopMode.Continuous : SampleLoopMode.NoLoop,
                LoopStartIndex = info?.LoopStart ?? 0,
                LoopEndIndex = (info?.LoopStart ?? 0) + (info?.LoopLength ?? 0),
                GroupNumber = region.KeyGroup,
                OffByGroupNumber = region.KeyGroup,
                AttackSeconds = 0.001,
                DecaySeconds = 0.001,
                SustainLevel = 1.0,
                ReleaseSeconds = 0.05,
                ModWheelVibratoCents = 0.0,
            };
            ApplyArticulation(zone, region.Connections.Count > 0 ? region.Connections : instrument.Connections);
            zone.ClampPositions();
            if (zone.LowKey <= zone.HighKey)
            {
                zones.Add(zone);
            }
        }

        return zones;
    }

    // Zeit: 1200 · log2(Sekunden), als 16.16-Festkomma. Der kleinste Wert steht für „keine Zeit“.
    private static double Seconds(int scale) => scale == int.MinValue ? 0.0 : Math.Clamp(Math.Pow(2.0, scale / 65_536.0 / 1_200.0), 0.0, 60.0);

    private static double Frequency(int scale) => Math.Clamp(8.176 * Math.Pow(2.0, scale / 65_536.0 / 1_200.0), 0.1, 30.0);

    // Haltepegel in Zehntelprozent des Wegs von −96 dB bis 0 dB.
    private static double SustainLevel(int scale) => Math.Pow(10.0, -(1.0 - Math.Clamp(scale / 65_536.0 / 1_000.0, 0.0, 1.0)) * 96.0 / 20.0);

    private static void ApplyArticulation(SampleZone zone, List<Connection> connections)
    {
        foreach (Connection connection in connections)
        {
            double value = connection.Scale / 65_536.0;
            switch (connection.Source, connection.Control, connection.Destination)
            {
                case (SourceNone, SourceNone, DestinationAttack):
                    zone.AttackSeconds = Math.Max(0.001, Seconds(connection.Scale));
                    break;
                case (SourceNone, SourceNone, DestinationDecay):
                    zone.DecaySeconds = Math.Max(0.001, Seconds(connection.Scale));
                    break;
                case (SourceNone, SourceNone, DestinationSustain):
                    zone.SustainLevel = SustainLevel(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationRelease):
                    zone.ReleaseSeconds = Math.Max(0.01, Seconds(connection.Scale));
                    break;
                case (SourceNone, SourceNone, DestinationDelay):
                    zone.DelaySeconds = Seconds(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationHold):
                    zone.HoldSeconds = Seconds(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationPan):
                    zone.Pan = Math.Clamp(value / 500.0, -1.0, 1.0);
                    break;
                case (SourceNone, SourceNone, DestinationGain):
                    zone.VolumeDecibels = Math.Clamp(zone.VolumeDecibels + (value / 10.0), -96.0, 12.0);
                    break;
                case (SourceNone, SourceNone, DestinationReverb):
                    zone.ReverbSend = Math.Clamp(value / 1_000.0, 0.0, 1.0);
                    break;
                case (SourceNone, SourceNone, DestinationChorus):
                    zone.ChorusSend = Math.Clamp(value / 1_000.0, 0.0, 1.0);
                    break;
                case (SourceNone, SourceNone, DestinationFilterCutoff):
                    double cutoff = 8.176 * Math.Pow(2.0, value / 1_200.0);
                    zone.FilterCutoffHz = cutoff >= 19_000.0 ? 0.0 : cutoff;
                    break;
                case (SourceNone, SourceNone, DestinationFilterQuality):
                    zone.FilterQuality = Math.Max(0.5, Math.Pow(10.0, value / 200.0) * 0.707);
                    break;
                case (SourceNone, SourceNone, DestinationLfoFrequency) or (SourceNone, SourceNone, DestinationVibratoFrequency):
                    zone.VibratoRateHz = Frequency(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationLfoDelay) or (SourceNone, SourceNone, DestinationVibratoDelay):
                    zone.VibratoDelaySeconds = Seconds(connection.Scale);
                    break;
                case (SourceLfo, SourceNone, DestinationPitch) or (SourceVibrato, SourceNone, DestinationPitch):
                    zone.VibratoCents = Math.Clamp(value, -1_200.0, 1_200.0);
                    break;
                case (SourceLfo, SourceModWheel, DestinationPitch) or (SourceVibrato, SourceModWheel, DestinationPitch):
                    zone.ModWheelVibratoCents = Math.Clamp(Math.Abs(value), 0.0, 1_200.0);
                    break;
                case (SourceEnvelope2, SourceNone, DestinationPitch):
                    zone.PitchEnvelopeCents = Math.Clamp(value, -12_000.0, 12_000.0);
                    break;
                case (SourceEnvelope2, SourceNone, DestinationFilterCutoff):
                    zone.FilterEnvelopeCents = Math.Clamp(value, -12_000.0, 12_000.0);
                    break;
                case (SourceNone, SourceNone, DestinationAttack2):
                    zone.ModEnvelopeAttackSeconds = Seconds(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationDecay2):
                    zone.ModEnvelopeDecaySeconds = Seconds(connection.Scale);
                    break;
                case (SourceNone, SourceNone, DestinationSustain2):
                    zone.ModEnvelopeSustainLevel = Math.Clamp(value / 1_000.0, 0.0, 1.0);
                    break;
                case (SourceNone, SourceNone, DestinationRelease2):
                    zone.ModEnvelopeReleaseSeconds = Seconds(connection.Scale);
                    break;
            }
        }
    }

    private static void ReadInstruments(BinaryReader reader, long listEnd, List<Instrument> instruments)
    {
        Stream stream = reader.BaseStream;
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag == "LIST" && size >= 4 && ReadTag(reader) == "ins ")
            {
                instruments.Add(ReadInstrument(reader, end, instruments.Count));
            }

            stream.Position = end + (size & 1);
        }
    }

    private static Instrument ReadInstrument(BinaryReader reader, long listEnd, int number)
    {
        Stream stream = reader.BaseStream;
        Instrument instrument = new() { Name = "Instrument " + (number + 1).ToString(CultureInfo.InvariantCulture) };
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag == "insh" && size >= 12)
            {
                reader.ReadUInt32();
                uint bank = reader.ReadUInt32();
                instrument.IsDrums = (bank & DrumFlag) != 0;
                int coarse = (int)((bank >> 8) & 0x7F);
                int fine = (int)(bank & 0x7F);
                instrument.Bank = coarse != 0 ? coarse : fine;
                instrument.Program = (int)(reader.ReadUInt32() & 0x7F);
            }
            else if (tag == "LIST" && size >= 4)
            {
                string listType = ReadTag(reader);
                switch (listType)
                {
                    case "lrgn":
                        ReadRegions(reader, end, instrument.Regions);
                        break;
                    case "lart" or "lar2":
                        ReadArticulation(reader, end, instrument.Connections);
                        break;
                    case "INFO":
                        instrument.Name = ReadInfoName(reader, end) ?? instrument.Name;
                        break;
                }
            }

            stream.Position = end + (size & 1);
        }

        return instrument;
    }

    private static void ReadRegions(BinaryReader reader, long listEnd, List<Region> regions)
    {
        Stream stream = reader.BaseStream;
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag == "LIST" && size >= 4 && ReadTag(reader) is "rgn " or "rgn2")
            {
                regions.Add(ReadRegion(reader, end));
            }

            stream.Position = end + (size & 1);
        }
    }

    private static Region ReadRegion(BinaryReader reader, long listEnd)
    {
        Stream stream = reader.BaseStream;
        Region region = new();
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            switch (tag)
            {
                case "rgnh" when size >= 12:
                    region.LowKey = reader.ReadUInt16();
                    region.HighKey = reader.ReadUInt16();
                    region.LowVelocity = reader.ReadUInt16();
                    region.HighVelocity = reader.ReadUInt16();
                    reader.ReadUInt16();
                    region.KeyGroup = reader.ReadUInt16();
                    break;
                case "wsmp" when size >= 20:
                    region.SampleInfo = ReadSampleInfo(reader, end);
                    break;
                case "wlnk" when size >= 12:
                    reader.ReadUInt16();
                    reader.ReadUInt16();
                    reader.ReadUInt32();
                    region.TableIndex = (int)Math.Min(int.MaxValue, reader.ReadUInt32());
                    break;
                case "LIST" when size >= 4:
                    if (ReadTag(reader) is "lart" or "lar2")
                    {
                        ReadArticulation(reader, end, region.Connections);
                    }

                    break;
            }

            stream.Position = end + (size & 1);
        }

        return region;
    }

    private static WaveSampleInfo ReadSampleInfo(BinaryReader reader, long chunkEnd)
    {
        Stream stream = reader.BaseStream;
        long start = stream.Position;
        uint headerSize = reader.ReadUInt32();
        int unityNote = reader.ReadUInt16();
        int fineTune = reader.ReadInt16();
        int attenuation = reader.ReadInt32();
        reader.ReadUInt32();
        uint loopCount = reader.ReadUInt32();
        long loopStart = 0;
        long loopLength = 0;
        stream.Position = start + Math.Max(20, headerSize);
        if (loopCount > 0 && stream.Position + 16 <= chunkEnd)
        {
            reader.ReadUInt32();
            reader.ReadUInt32();
            loopStart = reader.ReadUInt32();
            loopLength = reader.ReadUInt32();
        }

        return new WaveSampleInfo(Math.Clamp(unityNote, 0, 127), fineTune, attenuation, loopStart, loopLength);
    }

    private static void ReadArticulation(BinaryReader reader, long listEnd, List<Connection> connections)
    {
        Stream stream = reader.BaseStream;
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag is "art1" or "art2" && size >= 8)
            {
                long start = stream.Position;
                uint headerSize = reader.ReadUInt32();
                uint count = reader.ReadUInt32();
                stream.Position = start + Math.Max(8, headerSize);
                for (uint index = 0; index < count && stream.Position + 12 <= end; index++)
                {
                    int source = reader.ReadUInt16();
                    int control = reader.ReadUInt16();
                    int destination = reader.ReadUInt16();
                    reader.ReadUInt16();
                    connections.Add(new Connection(source, control, destination, reader.ReadInt32()));
                }
            }

            stream.Position = end + (size & 1);
        }
    }

    private static void ReadWavePool(BinaryReader reader, long listEnd, Dictionary<long, int> waveIndexByOffset, List<SampleData?> waves, List<WaveSampleInfo?> waveInfos)
    {
        Stream stream = reader.BaseStream;
        long poolStart = stream.Position;
        while (stream.Position + 8 <= listEnd)
        {
            long offset = stream.Position - poolStart;
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag == "LIST" && size >= 4 && ReadTag(reader) == "wave")
            {
                waveIndexByOffset[offset] = waves.Count;
                (SampleData? wave, WaveSampleInfo? info) = ReadWave(reader, end, waves.Count);
                waves.Add(wave);
                waveInfos.Add(info);
            }

            stream.Position = end + (size & 1);
        }
    }

    private static (SampleData? Wave, WaveSampleInfo? Info) ReadWave(BinaryReader reader, long listEnd, int number)
    {
        Stream stream = reader.BaseStream;
        int format = 0;
        int channels = 1;
        int sampleRate = 22_050;
        int bitsPerSample = 16;
        byte[]? data = null;
        WaveSampleInfo? info = null;
        string name = "Wave " + (number + 1).ToString(CultureInfo.InvariantCulture);
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            switch (tag)
            {
                case "fmt " when size >= 16:
                    format = reader.ReadUInt16();
                    channels = Math.Max(1, (int)reader.ReadUInt16());
                    sampleRate = (int)Math.Clamp(reader.ReadUInt32(), 1_000, 384_000);
                    reader.ReadUInt32();
                    reader.ReadUInt16();
                    bitsPerSample = reader.ReadUInt16();
                    break;
                case "data":
                    data = reader.ReadBytes((int)Math.Min(int.MaxValue, end - stream.Position));
                    break;
                case "wsmp" when size >= 20:
                    info = ReadSampleInfo(reader, end);
                    break;
                case "LIST" when size >= 4:
                    if (ReadTag(reader) == "INFO")
                    {
                        name = ReadInfoName(reader, end) ?? name;
                    }

                    break;
            }

            stream.Position = end + (size & 1);
        }

        if (data is null || format != 1 || bitsPerSample is not (8 or 16))
        {
            return (null, info);
        }

        int bytesPerFrame = channels * (bitsPerSample / 8);
        int frameCount = data.Length / bytesPerFrame;
        float[] samples = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            // Mehrkanalige Wellen: der erste Kanal (DLS-Bänke sind in aller Regel mono).
            int position = frame * bytesPerFrame;
            samples[frame] = bitsPerSample == 8 ? (data[position] - 128) / 128f : BitConverter.ToInt16(data, position) / 32_768f;
        }

        return (frameCount > 0 ? new SampleData(name, samples, sampleRate) : null, info);
    }

    private static string? ReadInfoName(BinaryReader reader, long listEnd)
    {
        Stream stream = reader.BaseStream;
        string? name = null;
        while (stream.Position + 8 <= listEnd)
        {
            string tag = ReadTag(reader);
            uint size = reader.ReadUInt32();
            long end = Math.Min(listEnd, stream.Position + size);
            if (tag == "INAM")
            {
                byte[] bytes = reader.ReadBytes((int)Math.Min(256, end - stream.Position));
                int terminator = Array.IndexOf(bytes, (byte)0);
                string text = System.Text.Encoding.Latin1.GetString(bytes, 0, terminator < 0 ? bytes.Length : terminator).Trim();
                name = text.Length > 0 ? text : name;
            }

            stream.Position = end + (size & 1);
        }

        return name;
    }

    private static string ReadTag(BinaryReader reader) => new(reader.ReadChars(4));

    private sealed class Instrument
    {
        public string Name { get; set; } = string.Empty;

        public int Bank { get; set; }

        public int Program { get; set; }

        public bool IsDrums { get; set; }

        public List<Region> Regions { get; } = [];

        public List<Connection> Connections { get; } = [];
    }

    private sealed class Region
    {
        public int LowKey { get; set; }

        public int HighKey { get; set; } = 127;

        public int LowVelocity { get; set; }

        public int HighVelocity { get; set; } = 127;

        public int KeyGroup { get; set; }

        public int TableIndex { get; set; }

        public int WaveIndex { get; set; } = -1;

        public WaveSampleInfo? SampleInfo { get; set; }

        public List<Connection> Connections { get; } = [];
    }

    private sealed record WaveSampleInfo(int UnityNote, int FineTune, int Attenuation, long LoopStart, long LoopLength);

    private readonly record struct Connection(int Source, int Control, int Destination, int Scale);
}
