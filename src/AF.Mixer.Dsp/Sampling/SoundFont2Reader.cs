namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Liest SoundFont-2-Dateien (.sf2) nach der offenen Spezifikation 2.01: Presets, Instrumente, Zonen und Generatoren
/// (Tasten-/Anschlagsbereich, Grundton, Stimmung, Schleife, Lautstärke-Hüllkurve, Dämpfung, Panorama, Filter,
/// exklusive Klasse, Hall- und Chorus-Anteil, Vibrato, zweite Hüllkurve). Generatoren der Preset-Ebene werden – wie
/// vorgeschrieben – zu den Instrumentwerten addiert. Eigene Modulatoren einer Datei werden nicht ausgewertet; es gelten
/// die Standard-Modulatoren (Anschlag, Modulationsrad, Hall, Chorus), die AF GMSynth nachbildet.
/// Liest auch komprimierte Bänke (.sf3): dort ist jedes Sample ein eigener Ogg-Vorbis-Strom, den
/// <see cref="CompressedDecoder"/> beim ersten Gebrauch auspackt.
/// </summary>
public sealed class SoundFont2Bank
{
    private const int GeneratorStartOffset = 0;
    private const int GeneratorEndOffset = 1;
    private const int GeneratorStartLoopOffset = 2;
    private const int GeneratorEndLoopOffset = 3;
    private const int GeneratorStartCoarseOffset = 4;
    private const int GeneratorModLfoToPitch = 5;
    private const int GeneratorVibLfoToPitch = 6;
    private const int GeneratorModEnvToPitch = 7;
    private const int GeneratorFilterCutoff = 8;
    private const int GeneratorFilterQuality = 9;
    private const int GeneratorModEnvToFilter = 11;
    private const int GeneratorEndCoarseOffset = 12;
    private const int GeneratorChorusSend = 15;
    private const int GeneratorReverbSend = 16;
    private const int GeneratorPan = 17;
    private const int GeneratorFrequencyModLfo = 22;
    private const int GeneratorDelayVibLfo = 23;
    private const int GeneratorFrequencyVibLfo = 24;
    private const int GeneratorAttackModEnvelope = 26;
    private const int GeneratorDecayModEnvelope = 28;
    private const int GeneratorSustainModEnvelope = 29;
    private const int GeneratorReleaseModEnvelope = 30;
    private const int GeneratorDelayVolumeEnvelope = 33;
    private const int GeneratorAttackVolumeEnvelope = 34;
    private const int GeneratorHoldVolumeEnvelope = 35;
    private const int GeneratorDecayVolumeEnvelope = 36;
    private const int GeneratorSustainVolumeEnvelope = 37;
    private const int GeneratorReleaseVolumeEnvelope = 38;
    private const int GeneratorInstrument = 41;
    private const int GeneratorKeyRange = 43;
    private const int GeneratorVelocityRange = 44;
    private const int GeneratorStartLoopCoarseOffset = 45;
    private const int GeneratorInitialAttenuation = 48;
    private const int GeneratorEndLoopCoarseOffset = 50;
    private const int GeneratorCoarseTune = 51;
    private const int GeneratorFineTune = 52;
    private const int GeneratorSampleId = 53;
    private const int GeneratorSampleModes = 54;
    private const int GeneratorScaleTuning = 56;
    private const int GeneratorExclusiveClass = 57;
    private const int GeneratorOverridingRootKey = 58;
    private const int GeneratorCount = 61;
    private const short DefaultTimecents = -12_000;
    private const double AttenuationScale = 0.4;

    private readonly List<PresetHeader> _presetHeaders;
    private readonly List<Bag> _presetBags;
    private readonly List<Generator> _presetGenerators;
    private readonly List<InstrumentHeader> _instrumentHeaders;
    private readonly List<Bag> _instrumentBags;
    private readonly List<Generator> _instrumentGenerators;
    private readonly List<SampleHeader> _sampleHeaders;
    private readonly float[] _sampleMemory;
    private readonly byte[] _compressedMemory;
    private readonly Dictionary<int, SampleData?> _decodedSamples = [];

    /// <summary>
    /// Packt einen Ogg-Vorbis-Strom einer komprimierten Bank (.sf3) aus: Bytes → Mono-Samples und Abtastrate; null, wenn
    /// es nicht gelingt. Die Audio-Schicht setzt ihn beim Start; ohne ihn bleiben komprimierte Samples stumm.
    /// </summary>
    public static Func<byte[], int, int, (float[] Samples, int SampleRate)?>? CompressedDecoder { get; set; }

    /// <summary>True, wenn die Bank komprimierte Samples enthält (.sf3).</summary>
    public bool IsCompressed => _compressedMemory.Length > 0;

    private SoundFont2Bank(
        string bankName,
        List<PresetHeader> presetHeaders,
        List<Bag> presetBags,
        List<Generator> presetGenerators,
        List<InstrumentHeader> instrumentHeaders,
        List<Bag> instrumentBags,
        List<Generator> instrumentGenerators,
        List<SampleHeader> sampleHeaders,
        float[] sampleMemory,
        byte[] compressedMemory)
    {
        _compressedMemory = compressedMemory;
        BankName = bankName;
        _presetHeaders = presetHeaders;
        _presetBags = presetBags;
        _presetGenerators = presetGenerators;
        _instrumentHeaders = instrumentHeaders;
        _instrumentBags = instrumentBags;
        _instrumentGenerators = instrumentGenerators;
        _sampleHeaders = sampleHeaders;
        _sampleMemory = sampleMemory;
        Presets = [.. presetHeaders
            .Take(Math.Max(0, presetHeaders.Count - 1))
            .Select((header, presetIndex) => new SamplePresetInfo(presetIndex, header.Name, header.Bank, header.Program))
            .OrderBy(preset => preset.Bank)
            .ThenBy(preset => preset.Program)];
    }

    /// <summary>Name der Bank (aus dem INFO-Block).</summary>
    public string BankName { get; }

    /// <summary>Presets, sortiert nach Bank und Programm.</summary>
    public IReadOnlyList<SamplePresetInfo> Presets { get; }

    /// <summary>Liest eine .sf2-Datei.</summary>
    public static SoundFont2Bank Read(string filePath)
    {
        using FileStream fileStream = File.OpenRead(filePath);
        return Read(fileStream, Path.GetFileNameWithoutExtension(filePath));
    }

    /// <summary>Liest SoundFont-Daten aus einem Datenstrom.</summary>
    public static SoundFont2Bank Read(Stream soundFontStream, string fallbackName)
    {
        using BinaryReader reader = new(soundFontStream, System.Text.Encoding.ASCII, leaveOpen: true);
        if (ReadTag(reader) != "RIFF")
        {
            throw new InvalidDataException("Not a RIFF file.");
        }

        reader.ReadUInt32();
        if (ReadTag(reader) != "sfbk")
        {
            throw new InvalidDataException("Not a SoundFont 2 file.");
        }

        string bankName = fallbackName;
        float[] sampleMemory = [];
        byte[] compressedMemory = [];
        bool isVersion3 = false;
        List<PresetHeader> presetHeaders = [];
        List<Bag> presetBags = [];
        List<Generator> presetGenerators = [];
        List<InstrumentHeader> instrumentHeaders = [];
        List<Bag> instrumentBags = [];
        List<Generator> instrumentGenerators = [];
        List<SampleHeader> sampleHeaders = [];

        while (soundFontStream.Position + 12 <= soundFontStream.Length)
        {
            string listTag = ReadTag(reader);
            uint listSize = reader.ReadUInt32();
            long listEnd = soundFontStream.Position + listSize;
            if (listTag != "LIST")
            {
                soundFontStream.Position = listEnd + (listSize & 1);
                continue;
            }

            string listType = ReadTag(reader);
            while (soundFontStream.Position + 8 <= listEnd)
            {
                string chunkTag = ReadTag(reader);
                uint chunkSize = reader.ReadUInt32();
                long chunkEnd = soundFontStream.Position + chunkSize;
                switch (listType, chunkTag)
                {
                    case ("INFO", "INAM"):
                        bankName = ReadFixedString(reader, (int)chunkSize);
                        break;
                    case ("INFO", "ifil"):
                        isVersion3 = chunkSize >= 2 && reader.ReadUInt16() == 3;
                        break;
                    case ("sdta", "smpl"):
                        if (isVersion3)
                        {
                            compressedMemory = reader.ReadBytes((int)chunkSize);
                        }
                        else
                        {
                            sampleMemory = ReadSampleMemory(reader, chunkSize);
                        }

                        break;
                    case ("pdta", "phdr"):
                        for (long recordIndex = 0; recordIndex < chunkSize / 38; recordIndex++)
                        {
                            string presetName = ReadFixedString(reader, 20);
                            ushort program = reader.ReadUInt16();
                            ushort bank = reader.ReadUInt16();
                            ushort bagIndex = reader.ReadUInt16();
                            reader.ReadBytes(12);
                            presetHeaders.Add(new PresetHeader(presetName, program, bank, bagIndex));
                        }

                        break;
                    case ("pdta", "pbag"):
                        ReadBags(reader, chunkSize, presetBags);
                        break;
                    case ("pdta", "pgen"):
                        ReadGenerators(reader, chunkSize, presetGenerators);
                        break;
                    case ("pdta", "inst"):
                        for (long recordIndex = 0; recordIndex < chunkSize / 22; recordIndex++)
                        {
                            instrumentHeaders.Add(new InstrumentHeader(ReadFixedString(reader, 20), reader.ReadUInt16()));
                        }

                        break;
                    case ("pdta", "ibag"):
                        ReadBags(reader, chunkSize, instrumentBags);
                        break;
                    case ("pdta", "igen"):
                        ReadGenerators(reader, chunkSize, instrumentGenerators);
                        break;
                    case ("pdta", "shdr"):
                        for (long recordIndex = 0; recordIndex < chunkSize / 46; recordIndex++)
                        {
                            string sampleName = ReadFixedString(reader, 20);
                            uint start = reader.ReadUInt32();
                            uint end = reader.ReadUInt32();
                            uint loopStart = reader.ReadUInt32();
                            uint loopEnd = reader.ReadUInt32();
                            uint sampleRate = reader.ReadUInt32();
                            byte originalPitch = reader.ReadByte();
                            sbyte pitchCorrection = reader.ReadSByte();
                            reader.ReadUInt16();
                            ushort sampleType = reader.ReadUInt16();
                            sampleHeaders.Add(new SampleHeader(sampleName, start, end, loopStart, loopEnd, sampleRate, originalPitch, pitchCorrection, (sampleType & 0x10) != 0));
                        }

                        break;
                }

                soundFontStream.Position = chunkEnd + (chunkSize & 1);
            }

            soundFontStream.Position = listEnd;
        }

        if (presetHeaders.Count < 2 || sampleHeaders.Count == 0 || (sampleMemory.Length == 0 && compressedMemory.Length == 0))
        {
            throw new InvalidDataException("The SoundFont contains no presets or samples.");
        }

        return new SoundFont2Bank(bankName, presetHeaders, presetBags, presetGenerators, instrumentHeaders, instrumentBags, instrumentGenerators, sampleHeaders, sampleMemory, compressedMemory);
    }

    /// <summary>Baut die Zonen eines Presets (Index aus <see cref="SamplePresetInfo.Index"/>).</summary>
    public IReadOnlyList<SampleZone> CreateZones(int presetIndex)
    {
        List<SampleZone> zones = [];
        if (presetIndex < 0 || presetIndex >= _presetHeaders.Count - 1)
        {
            return zones;
        }

        Dictionary<int, SampleData> sampleCache = [];
        int firstBag = _presetHeaders[presetIndex].BagIndex;
        int lastBag = _presetHeaders[presetIndex + 1].BagIndex;
        short[]? presetGlobal = null;
        bool[]? presetGlobalSet = null;
        for (int bagIndex = firstBag; bagIndex < lastBag && bagIndex + 1 < _presetBags.Count; bagIndex++)
        {
            short[] presetValues = CollectGenerators(_presetGenerators, _presetBags[bagIndex].GeneratorIndex, _presetBags[bagIndex + 1].GeneratorIndex, out bool[] presetSet);
            if (!presetSet[GeneratorInstrument])
            {
                if (presetGlobal is null)
                {
                    presetGlobal = presetValues;
                    presetGlobalSet = presetSet;
                }

                continue;
            }

            short[] effectivePreset = MergeGlobal(presetValues, presetSet, presetGlobal);
            bool[] effectivePresetSet = MergeSet(presetSet, presetGlobalSet);
            int instrumentIndex = (ushort)presetValues[GeneratorInstrument];
            if (instrumentIndex + 1 >= _instrumentHeaders.Count)
            {
                continue;
            }

            AddInstrumentZones(instrumentIndex, effectivePreset, effectivePresetSet, zones, sampleCache);
        }

        return zones;
    }

    private static short[] MergeGlobal(short[] localValues, bool[] localSet, short[]? globalValues)
    {
        if (globalValues is null)
        {
            return localValues;
        }

        short[] mergedValues = (short[])globalValues.Clone();
        for (int generatorIndex = 0; generatorIndex < GeneratorCount; generatorIndex++)
        {
            if (localSet[generatorIndex])
            {
                mergedValues[generatorIndex] = localValues[generatorIndex];
            }
        }

        return mergedValues;
    }

    private static bool[] MergeSet(bool[] localSet, bool[]? globalSet)
    {
        if (globalSet is null)
        {
            return localSet;
        }

        bool[] mergedSet = new bool[GeneratorCount];
        for (int generatorIndex = 0; generatorIndex < GeneratorCount; generatorIndex++)
        {
            mergedSet[generatorIndex] = localSet[generatorIndex] || globalSet[generatorIndex];
        }

        return mergedSet;
    }

    private static short[] CollectGenerators(List<Generator> generators, int firstGenerator, int lastGenerator, out bool[] isSet)
    {
        short[] values = new short[GeneratorCount];
        isSet = new bool[GeneratorCount];
        for (int generatorIndex = firstGenerator; generatorIndex < lastGenerator && generatorIndex < generators.Count; generatorIndex++)
        {
            Generator generator = generators[generatorIndex];
            if (generator.Operator < GeneratorCount)
            {
                values[generator.Operator] = generator.Amount;
                isSet[generator.Operator] = true;
            }
        }

        return values;
    }

    private static short[] InstrumentDefaults()
    {
        short[] defaults = new short[GeneratorCount];
        defaults[GeneratorFilterCutoff] = 13_500;
        defaults[GeneratorDelayVolumeEnvelope] = DefaultTimecents;
        defaults[GeneratorAttackVolumeEnvelope] = DefaultTimecents;
        defaults[GeneratorHoldVolumeEnvelope] = DefaultTimecents;
        defaults[GeneratorDecayVolumeEnvelope] = DefaultTimecents;
        defaults[GeneratorReleaseVolumeEnvelope] = DefaultTimecents;
        defaults[GeneratorDelayVibLfo] = DefaultTimecents;
        defaults[GeneratorAttackModEnvelope] = DefaultTimecents;
        defaults[GeneratorDecayModEnvelope] = DefaultTimecents;
        defaults[GeneratorReleaseModEnvelope] = DefaultTimecents;
        defaults[GeneratorKeyRange] = 127 << 8;
        defaults[GeneratorVelocityRange] = 127 << 8;
        defaults[GeneratorScaleTuning] = 100;
        defaults[GeneratorOverridingRootKey] = -1;
        return defaults;
    }

    private static (int Low, int High) RangeOf(short packedRange) => (packedRange & 0xFF, (packedRange >> 8) & 0xFF);

    private static double TimecentsToSeconds(int timecents) => timecents <= -12_000 ? 0.0 : Math.Pow(2.0, timecents / 1_200.0);

    private static float[] ReadSampleMemory(BinaryReader reader, uint chunkSize)
    {
        byte[] sampleBytes = reader.ReadBytes((int)chunkSize);
        float[] sampleMemory = new float[sampleBytes.Length / 2];
        for (int sampleIndex = 0; sampleIndex < sampleMemory.Length; sampleIndex++)
        {
            sampleMemory[sampleIndex] = BitConverter.ToInt16(sampleBytes, sampleIndex * 2) / 32_768f;
        }

        return sampleMemory;
    }

    private static void ReadBags(BinaryReader reader, uint chunkSize, List<Bag> bags)
    {
        for (long recordIndex = 0; recordIndex < chunkSize / 4; recordIndex++)
        {
            bags.Add(new Bag(reader.ReadUInt16(), reader.ReadUInt16()));
        }
    }

    private static void ReadGenerators(BinaryReader reader, uint chunkSize, List<Generator> generators)
    {
        for (long recordIndex = 0; recordIndex < chunkSize / 4; recordIndex++)
        {
            generators.Add(new Generator(reader.ReadUInt16(), reader.ReadInt16()));
        }
    }

    private static string ReadFixedString(BinaryReader reader, int byteCount)
    {
        byte[] stringBytes = reader.ReadBytes(byteCount);
        int terminatorIndex = Array.IndexOf(stringBytes, (byte)0);
        return System.Text.Encoding.Latin1.GetString(stringBytes, 0, terminatorIndex < 0 ? stringBytes.Length : terminatorIndex).Trim();
    }

    private static string ReadTag(BinaryReader reader) => new(reader.ReadChars(4));

    private void AddInstrumentZones(int instrumentIndex, short[] presetValues, bool[] presetSet, List<SampleZone> zones, Dictionary<int, SampleData> sampleCache)
    {
        int firstBag = _instrumentHeaders[instrumentIndex].BagIndex;
        int lastBag = _instrumentHeaders[instrumentIndex + 1].BagIndex;
        short[] instrumentGlobal = InstrumentDefaults();
        (int presetLowKey, int presetHighKey) = presetSet[GeneratorKeyRange] ? RangeOf(presetValues[GeneratorKeyRange]) : (0, 127);
        (int presetLowVelocity, int presetHighVelocity) = presetSet[GeneratorVelocityRange] ? RangeOf(presetValues[GeneratorVelocityRange]) : (0, 127);

        for (int bagIndex = firstBag; bagIndex < lastBag && bagIndex + 1 < _instrumentBags.Count; bagIndex++)
        {
            short[] zoneValues = CollectGenerators(_instrumentGenerators, _instrumentBags[bagIndex].GeneratorIndex, _instrumentBags[bagIndex + 1].GeneratorIndex, out bool[] zoneSet);
            if (!zoneSet[GeneratorSampleId])
            {
                // Globale Zone des Instruments: setzt Vorgaben für alle folgenden Zonen.
                instrumentGlobal = MergeGlobal(zoneValues, zoneSet, instrumentGlobal);
                continue;
            }

            short[] effectiveValues = MergeGlobal(zoneValues, zoneSet, instrumentGlobal);
            int sampleIndex = (ushort)effectiveValues[GeneratorSampleId];
            if (sampleIndex >= _sampleHeaders.Count)
            {
                continue;
            }

            SampleZone? zone = CreateZone(effectiveValues, presetValues, presetSet, sampleIndex, sampleCache);
            if (zone is null)
            {
                continue;
            }

            zone.LowKey = Math.Max(zone.LowKey, presetLowKey);
            zone.HighKey = Math.Min(zone.HighKey, presetHighKey);
            zone.LowVelocity = Math.Max(zone.LowVelocity, presetLowVelocity);
            zone.HighVelocity = Math.Min(zone.HighVelocity, presetHighVelocity);
            if (zone.LowKey <= zone.HighKey && zone.LowVelocity <= zone.HighVelocity)
            {
                zones.Add(zone);
            }
        }
    }

    private SampleZone? CreateZone(short[] values, short[] presetValues, bool[] presetSet, int sampleIndex, Dictionary<int, SampleData> sampleCache)
    {
        SampleHeader header = _sampleHeaders[sampleIndex];
        bool isCompressed = header.IsCompressed && _compressedMemory.Length > 0;
        if (header.End <= header.Start || header.End > (isCompressed ? _compressedMemory.Length : _sampleMemory.Length))
        {
            return null;
        }

        if (!sampleCache.TryGetValue(sampleIndex, out SampleData? sampleData))
        {
            sampleData = isCompressed ? Decode(sampleIndex, header) : new SampleData(header.Name, _sampleMemory, (int)Math.Max(1, header.SampleRate));
            if (sampleData is null)
            {
                return null;
            }

            sampleCache[sampleIndex] = sampleData;
        }

        // Komprimiert: das Sample hat eigenen Speicher, die Schleife zählt ab seinem Anfang.
        long sampleStart = isCompressed ? 0 : header.Start;
        long sampleEnd = isCompressed ? sampleData.Samples.Length : header.End;
        long loopStart = header.LoopStart;
        long loopEnd = header.LoopEnd;

        int PresetAdd(int generator) => presetSet[generator] ? presetValues[generator] : 0;
        int Value(int generator) => values[generator] + PresetAdd(generator);

        (int lowKey, int highKey) = RangeOf(values[GeneratorKeyRange]);
        (int lowVelocity, int highVelocity) = RangeOf(values[GeneratorVelocityRange]);
        int rootKey = values[GeneratorOverridingRootKey] >= 0 ? values[GeneratorOverridingRootKey] : header.OriginalPitch;
        if (rootKey > 127)
        {
            rootKey = 60;
        }

        int sampleModes = values[GeneratorSampleModes] & 3;
        double attenuationCentibels = Math.Max(0, Value(GeneratorInitialAttenuation));
        double sustainCentibels = Math.Clamp(Value(GeneratorSustainVolumeEnvelope), 0, 1_440);
        double cutoffCents = Value(GeneratorFilterCutoff);

        SampleZone zone = new()
        {
            Sample = sampleData,
            StartIndex = sampleStart + values[GeneratorStartOffset] + (values[GeneratorStartCoarseOffset] * 32_768L),
            EndIndex = sampleEnd + values[GeneratorEndOffset] + (values[GeneratorEndCoarseOffset] * 32_768L),
            LoopStartIndex = loopStart + values[GeneratorStartLoopOffset] + (values[GeneratorStartLoopCoarseOffset] * 32_768L),
            LoopEndIndex = loopEnd + values[GeneratorEndLoopOffset] + (values[GeneratorEndLoopCoarseOffset] * 32_768L),
            LoopMode = sampleModes switch
            {
                1 => SampleLoopMode.Continuous,
                3 => SampleLoopMode.Sustain,
                _ => SampleLoopMode.NoLoop,
            },
            LowKey = lowKey,
            HighKey = highKey,
            LowVelocity = lowVelocity,
            HighVelocity = highVelocity,
            RootKey = rootKey,
            TuneCents = (Value(GeneratorCoarseTune) * 100.0) + Value(GeneratorFineTune) + header.PitchCorrection,
            KeyTrackingCents = values[GeneratorScaleTuning],
            VolumeDecibels = -attenuationCentibels / 10.0 * AttenuationScale,
            Pan = Math.Clamp(Value(GeneratorPan) / 500.0, -1.0, 1.0),
            DelaySeconds = TimecentsToSeconds(Value(GeneratorDelayVolumeEnvelope)),
            AttackSeconds = Math.Max(0.001, TimecentsToSeconds(Value(GeneratorAttackVolumeEnvelope))),
            HoldSeconds = TimecentsToSeconds(Value(GeneratorHoldVolumeEnvelope)),
            DecaySeconds = Math.Max(0.001, TimecentsToSeconds(Value(GeneratorDecayVolumeEnvelope))),
            SustainLevel = Math.Pow(10.0, -sustainCentibels / 200.0),
            ReleaseSeconds = Math.Max(0.01, TimecentsToSeconds(Value(GeneratorReleaseVolumeEnvelope))),
            FilterCutoffHz = cutoffCents >= 13_500 ? 0.0 : 8.176 * Math.Pow(2.0, cutoffCents / 1_200.0),
            FilterQuality = Math.Max(0.5, Math.Pow(10.0, Value(GeneratorFilterQuality) / 200.0) * 0.707),
            GroupNumber = values[GeneratorExclusiveClass],
            OffByGroupNumber = values[GeneratorExclusiveClass],
            ReverbSend = Math.Clamp(Value(GeneratorReverbSend) / 1_000.0, 0.0, 1.0),
            ChorusSend = Math.Clamp(Value(GeneratorChorusSend) / 1_000.0, 0.0, 1.0),
            VibratoCents = Value(GeneratorVibLfoToPitch) != 0 ? Value(GeneratorVibLfoToPitch) : Value(GeneratorModLfoToPitch),
            VibratoRateHz = Math.Clamp(8.176 * Math.Pow(2.0, Value(Value(GeneratorVibLfoToPitch) != 0 || Value(GeneratorModLfoToPitch) == 0 ? GeneratorFrequencyVibLfo : GeneratorFrequencyModLfo) / 1_200.0), 0.1, 30.0),
            VibratoDelaySeconds = TimecentsToSeconds(Value(GeneratorDelayVibLfo)),
            FilterEnvelopeCents = Value(GeneratorModEnvToFilter),
            PitchEnvelopeCents = Value(GeneratorModEnvToPitch),
            ModEnvelopeAttackSeconds = TimecentsToSeconds(Value(GeneratorAttackModEnvelope)),
            ModEnvelopeDecaySeconds = TimecentsToSeconds(Value(GeneratorDecayModEnvelope)),
            ModEnvelopeSustainLevel = 1.0 - Math.Clamp(Value(GeneratorSustainModEnvelope) / 1_000.0, 0.0, 1.0),
            ModEnvelopeReleaseSeconds = TimecentsToSeconds(Value(GeneratorReleaseModEnvelope)),
        };
        zone.ClampPositions();
        return zone;
    }

    // Ein komprimiertes Sample auspacken; je Bank nur einmal (mehrere Klänge teilen sich Samples).
    private SampleData? Decode(int sampleIndex, SampleHeader header)
    {
        lock (_decodedSamples)
        {
            if (_decodedSamples.TryGetValue(sampleIndex, out SampleData? known))
            {
                return known;
            }

            SampleData? decoded = null;
            try
            {
                if (CompressedDecoder?.Invoke(_compressedMemory, (int)header.Start, (int)(header.End - header.Start)) is { Samples.Length: > 0 } result)
                {
                    decoded = new SampleData(header.Name, result.Samples, (int)Math.Max(1, header.SampleRate > 0 ? header.SampleRate : (uint)result.SampleRate));
                }
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or ArgumentException or NotSupportedException or IndexOutOfRangeException)
            {
                decoded = null;
            }

            _decodedSamples[sampleIndex] = decoded;
            return decoded;
        }
    }

    private readonly record struct PresetHeader(string Name, int Program, int Bank, int BagIndex);

    private readonly record struct InstrumentHeader(string Name, int BagIndex);

    private readonly record struct Bag(int GeneratorIndex, int ModulatorIndex);

    private readonly record struct Generator(int Operator, short Amount);

    private readonly record struct SampleHeader(string Name, uint Start, uint End, uint LoopStart, uint LoopEnd, uint SampleRate, byte OriginalPitch, sbyte PitchCorrection, bool IsCompressed);
}
