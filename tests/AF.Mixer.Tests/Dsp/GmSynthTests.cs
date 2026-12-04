using System.Text;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF GMSynth: Klangbänke (DLS, SF2, SF3), Klangwahl, Stimmen, Hüllkurven, Effekte, Betriebsarten.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class GmSynthTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    /// <summary>Eine DLS-Datei im Speicher: je Instrument (Bank, Programm, Schlagzeug, Name) eine Sinus-Welle.</summary>
    internal static byte[] BuildDls(params (int Bank, int Program, bool IsDrums, string Name, double Frequency, int KeyGroup)[] instruments)
    {
        static byte[] Chunk(string tag, byte[] data)
        {
            using MemoryStream stream = new();
            stream.Write(Encoding.ASCII.GetBytes(tag));
            stream.Write(BitConverter.GetBytes(data.Length));
            stream.Write(data);
            if ((data.Length & 1) == 1)
            {
                stream.WriteByte(0);
            }

            return stream.ToArray();
        }

        static byte[] List(string type, params byte[][] parts) => Chunk("LIST", [.. Encoding.ASCII.GetBytes(type), .. parts.SelectMany(part => part)]);
        static byte[] Bytes(params object[] values)
        {
            using MemoryStream stream = new();
            foreach (object value in values)
            {
                stream.Write(value switch
                {
                    ushort number => BitConverter.GetBytes(number),
                    short number => BitConverter.GetBytes(number),
                    uint number => BitConverter.GetBytes(number),
                    int number => BitConverter.GetBytes(number),
                    _ => throw new ArgumentException("type"),
                });
            }

            return stream.ToArray();
        }

        const int waveRate = 22_050;
        const int waveLength = 2_205;
        List<byte[]> waves = [];
        List<uint> offsets = [];
        uint offset = 0;
        foreach ((_, _, _, _, double frequency, _) in instruments)
        {
            // Ganze Perioden, damit die Schleife über die volle Welle nahtlos ist.
            double periods = Math.Round(frequency * waveLength / waveRate);
            byte[] data = new byte[waveLength * 2];
            for (int index = 0; index < waveLength; index++)
            {
                BitConverter.TryWriteBytes(data.AsSpan(index * 2), (short)(Math.Sin(2.0 * Math.PI * periods * index / waveLength) * 16_000));
            }

            byte[] wave = List("wave",
                Chunk("fmt ", Bytes((ushort)1, (ushort)1, (uint)waveRate, (uint)(waveRate * 2), (ushort)2, (ushort)16)),
                Chunk("data", data));
            offsets.Add(offset);
            offset += (uint)wave.Length;
            waves.Add(wave);
        }

        // Zeit als 1200 · log2(Sekunden) in 16.16; Haltepegel in Zehntelprozent.
        static int Time(double seconds) => (int)Math.Round(1_200.0 * Math.Log2(seconds) * 65_536.0);
        List<byte[]> instrumentLists = [];
        for (int index = 0; index < instruments.Length; index++)
        {
            (int bank, int program, bool isDrums, string name, double frequency, int keyGroup) = instruments[index];
            double root = 69.0 + (12.0 * Math.Log2(Math.Round(frequency * waveLength / waveRate) * waveRate / waveLength / 440.0));
            int unityNote = (int)Math.Round(root);
            short fineTune = (short)Math.Round((unityNote - root) * 100.0);
            byte[] articulation = List("lart", Chunk("art1", [
                .. Bytes((uint)8, (uint)4),
                .. Bytes((ushort)0, (ushort)0, (ushort)0x206, (ushort)0, Time(0.005)),
                .. Bytes((ushort)0, (ushort)0, (ushort)0x207, (ushort)0, Time(0.5)),
                .. Bytes((ushort)0, (ushort)0, (ushort)0x20A, (ushort)0, 1_000 * 65_536),
                .. Bytes((ushort)0, (ushort)0, (ushort)0x209, (ushort)0, Time(0.2))]));
            byte[] region = List("rgn ",
                Chunk("rgnh", Bytes((ushort)0, (ushort)127, (ushort)0, (ushort)127, (ushort)0, (ushort)keyGroup)),
                Chunk("wsmp", Bytes((uint)20, (ushort)unityNote, fineTune, 0, (uint)0, (uint)1, (uint)16, (uint)0, (uint)0, (uint)waveLength)),
                Chunk("wlnk", Bytes((ushort)0, (ushort)0, (uint)1, (uint)index)),
                articulation);
            uint bankValue = (uint)(bank << 8) | (isDrums ? 0x8000_0000u : 0u);
            instrumentLists.Add(List("ins ",
                Chunk("insh", Bytes((uint)1, bankValue, (uint)program)),
                List("lrgn", region),
                List("INFO", Chunk("INAM", Encoding.ASCII.GetBytes(name + "\0")))));
        }

        byte[] pool = Chunk("ptbl", [.. Bytes((uint)8, (uint)offsets.Count), .. offsets.SelectMany(BitConverter.GetBytes)]);
        byte[] body =
        [
            .. Encoding.ASCII.GetBytes("DLS "),
            .. Chunk("colh", Bytes((uint)instruments.Length)),
            .. List("lins", [.. instrumentLists]),
            .. pool,
            .. List("wvpl", [.. waves]),
            .. List("INFO", Chunk("INAM", Encoding.ASCII.GetBytes("Test Bank\0"))),
        ];
        return [.. Encoding.ASCII.GetBytes("RIFF"), .. BitConverter.GetBytes(body.Length), .. body];
    }

    internal static GmSoundBank TestBank(string name = "/virtual/gm-test.dls") => GmSoundBank.Load(new MemoryStream(BuildDls(
        (0, 0, false, "Piano A", 440.0, 0),
        (0, 1, false, "Piano B", 880.0, 0),
        (1, 0, false, "Piano Variation", 660.0, 0),
        (0, 0, true, "Standard Kit", 220.0, 1))), name);

    private static GmSynth Synth(GmSynthParameters parameters, GmBankSet? bankSet = null, GmSynthMode mode = GmSynthMode.Modern, int voices = 64)
    {
        GmSynth synth = new(GmSynth.PrepareForPlaying(parameters, bankSet ?? new GmBankSet([TestBank()]), mode, voices, GmBankSelectMode.FollowSender));
        synth.Prepare(SampleRate, BlockSize);
        return synth;
    }

    private static (float[] Left, float[] Right) Render(GmSynth synth, double seconds, Action<int>? beforeBlock = null)
    {
        int blocks = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
        float[] left = new float[blocks * BlockSize];
        float[] right = new float[blocks * BlockSize];
        for (int block = 0; block < blocks; block++)
        {
            beforeBlock?.Invoke(block);
            synth.Render(left.AsSpan(block * BlockSize, BlockSize), right.AsSpan(block * BlockSize, BlockSize));
        }

        return (left, right);
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    // Grundfrequenz aus den Nulldurchgängen nach oben.
    private static double Frequency(ReadOnlySpan<float> samples)
    {
        int crossings = 0;
        int first = -1;
        int last = -1;
        for (int index = 1; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                crossings++;
                first = first < 0 ? index : first;
                last = index;
            }
        }

        return crossings < 2 ? 0.0 : (crossings - 1) * SampleRate / (last - first);
    }

    private static MidiEvent NoteOn(int note, float velocity = 1f) => new(0, MidiEventType.NoteOn, note, velocity);

    private static MidiEvent NoteOff(int note) => new(0, MidiEventType.NoteOff, note, 0f);

    [Fact]
    public void DlsBank_ReadsInstrumentsRegionsLoopsAndEnvelope()
    {
        DlsBank bank = DlsBank.Read(new MemoryStream(BuildDls((0, 5, false, "Tine", 440.0, 0), (0, 0, true, "Kit", 220.0, 3))), "fallback");
        Assert.Equal("Test Bank", bank.BankName);
        Assert.Equal(2, bank.Presets.Count);
        SamplePresetInfo melodic = bank.Presets.Single(preset => preset.Bank == 0);
        SamplePresetInfo drums = bank.Presets.Single(preset => preset.Bank == 128);
        Assert.Equal(("Tine", 5), (melodic.Name, melodic.Program));
        Assert.Equal("Kit", drums.Name);

        SampleZone zone = Assert.Single(bank.CreateZones(melodic.Index));
        Assert.Equal((0, 127), (zone.LowKey, zone.HighKey));
        Assert.Equal(69.0, zone.RootKey);
        Assert.Equal(SampleLoopMode.Continuous, zone.LoopMode);
        Assert.Equal((0L, 2_205L), (zone.LoopStartIndex, zone.LoopEndIndex));
        Assert.Equal(22_050, zone.Sample.SampleRate);
        Assert.InRange(zone.AttackSeconds, 0.0049, 0.0051);
        Assert.InRange(zone.DecaySeconds, 0.49, 0.51);
        Assert.InRange(zone.ReleaseSeconds, 0.19, 0.21);
        Assert.InRange(zone.SustainLevel, 0.99, 1.0);
        Assert.Equal(3, Assert.Single(bank.CreateZones(drums.Index)).GroupNumber);
    }

    [Fact]
    public void DlsBank_RejectsOtherFiles()
    {
        Assert.Throws<InvalidDataException>(() => DlsBank.Read(new MemoryStream(Encoding.ASCII.GetBytes("RIFF\0\0\0\0WAVEfmt ")), "x"));
        Assert.Throws<InvalidDataException>(() => GmSoundBank.Load(new MemoryStream(Encoding.ASCII.GetBytes("RIFF\0\0\0\0WAVEfmt ")), "x.wav"));
    }

    [Fact]
    public void SoundBank_FindsPresetsAndFallsBackLikeGs()
    {
        GmBankSet bankSet = new([TestBank()]);
        Assert.Equal("DLS", bankSet.Banks[0].Format);
        Assert.Equal("Piano B", bankSet.Resolve(0, 1, false)!.Preset.Name);
        Assert.Equal("Piano Variation", bankSet.Resolve(1, 0, false)!.Preset.Name);
        Assert.False(bankSet.Resolve(1, 0, false)!.IsFallback);

        // Variation fehlt: der Grundklang desselben Programms.
        GmResolvedPreset missingVariation = bankSet.Resolve(9, 1, false)!;
        Assert.Equal(("Piano B", true), (missingVariation.Preset.Name, missingVariation.IsFallback));

        // Set fehlt: das Standard-Set. Programm fehlt ganz: irgendein Klang der passenden Art.
        Assert.Equal("Standard Kit", bankSet.Resolve(0, 40, true)!.Preset.Name);
        Assert.False(bankSet.Resolve(0, 77, false)!.Preset.IsDrums);
        Assert.Null(GmBankSet.Empty.Resolve(0, 0, false));
    }

    [Fact]
    public void BankSet_UpperBankWins_LowerBankFillsGaps()
    {
        GmSoundBank upper = GmSoundBank.Load(new MemoryStream(BuildDls((0, 0, false, "Better Piano", 330.0, 0))), "/virtual/upper.dls");
        GmBankSet bankSet = new([upper, TestBank()]);
        Assert.Equal("Better Piano", bankSet.Resolve(0, 0, false)!.Preset.Name);
        Assert.Equal("Piano B", bankSet.Resolve(0, 1, false)!.Preset.Name);
        Assert.False(bankSet.Resolve(0, 1, false)!.IsFallback);
        IReadOnlyList<GmResolvedPreset> all = bankSet.AllPresets();
        Assert.Equal(["Better Piano", "Piano Variation", "Piano B", "Standard Kit"], all.Select(entry => entry.Preset.Name));
    }

    [Theory]
    [InlineData(GmBankSelectMode.Gs, 8, 0, false, 8, false)]
    [InlineData(GmBankSelectMode.FollowSender, 8, 3, true, 8, true)]
    [InlineData(GmBankSelectMode.Xg, 0, 5, false, 5, false)]
    [InlineData(GmBankSelectMode.Xg, 127, 0, false, 0, true)]
    [InlineData(GmBankSelectMode.Gm2, 121, 2, true, 2, false)]
    [InlineData(GmBankSelectMode.Gm2, 120, 0, false, 0, true)]
    public void BankSelect_IsReadPerStandard(GmBankSelectMode mode, int msb, int lsb, bool drumChannel, int expectedBank, bool expectedDrums)
        => Assert.Equal((expectedBank, expectedDrums), GmBankSelect.Resolve(mode, msb, lsb, drumChannel));

    [Fact]
    public void Synth_PlaysTheChosenProgramAtTheRightPitch()
    {
        GmSynth synth = Synth(new GmSynthParameters { Program = 0, Reverb = 0.0 });
        Assert.Null(synth.LoadProblem);
        synth.HandleEvent(NoteOn(69));
        (float[] left, float[] right) = Render(synth, 0.5);
        Assert.InRange(Frequency(left.AsSpan(4_800)), 438.0, 442.0);
        Assert.InRange(Rms(left.AsSpan(4_800)), 0.05, 0.6);
        Assert.Equal(Rms(left.AsSpan(4_800)), Rms(right.AsSpan(4_800)), 3);

        // Eine Oktave höher gespielt: doppelte Frequenz. Programm 2 der Bank klingt von sich aus höher.
        synth.Reset();
        synth.HandleEvent(NoteOn(81));
        Assert.InRange(Frequency(Render(synth, 0.5).Left.AsSpan(4_800)), 876.0, 884.0);
        GmSynth second = Synth(new GmSynthParameters { Program = 1, Reverb = 0.0 });
        second.HandleEvent(NoteOn(69));
        Assert.InRange(Frequency(Render(second, 0.5).Left.AsSpan(4_800)), 438.0, 442.0);
    }

    [Fact]
    public void Synth_TransposeFineTuneAndBendMoveThePitch_DrumsIgnoreTranspose()
    {
        GmSynth transposed = Synth(new GmSynthParameters { TransposeSemitones = 12, Reverb = 0.0 });
        transposed.HandleEvent(NoteOn(69));
        Assert.InRange(Frequency(Render(transposed, 0.4).Left.AsSpan(4_800)), 876.0, 884.0);

        GmSynth bent = Synth(new GmSynthParameters { BendRangeSemitones = 12, Reverb = 0.0 });
        bent.HandleEvent(NoteOn(69));
        bent.HandleEvent(new MidiEvent(0, MidiEventType.PitchBend, 0, 1f));
        Assert.InRange(Frequency(Render(bent, 0.4).Left.AsSpan(4_800)), 876.0, 884.0);

        GmSynth drums = Synth(new GmSynthParameters { IsDrums = true, TransposeSemitones = 12, Reverb = 0.0 });
        Assert.Null(drums.LoadProblem);
        drums.HandleEvent(NoteOn(57));
        Assert.InRange(Frequency(Render(drums, 0.4).Left.AsSpan(4_800)), 218.0, 222.0);
    }

    [Fact]
    public void Synth_ReleasesAndFallsSilent_ReleaseControlStretchesIt()
    {
        static double TailAfterRelease(double release)
        {
            GmSynth synth = Synth(new GmSynthParameters { Reverb = 0.0, Release = release });
            synth.HandleEvent(NoteOn(69));
            Render(synth, 0.2);
            synth.HandleEvent(NoteOff(69));
            float[] tail = Render(synth, 1.5).Left;
            int lastLoud = Array.FindLastIndex(tail, sample => Math.Abs(sample) > 0.001f);
            Assert.Equal(0, synth.ActiveVoiceCount);
            return lastLoud / SampleRate;
        }

        double normal = TailAfterRelease(0.0);
        Assert.InRange(normal, 0.03, 0.2);
        Assert.True(TailAfterRelease(1.0) > normal * 2.5);
        Assert.True(TailAfterRelease(-1.0) < normal * 0.5);
    }

    [Fact]
    public void Synth_ReverbAddsATail_CompatibleModeStaysDryAndUsesThirtyTwoVoices()
    {
        static double Tail(GmSynth synth)
        {
            synth.HandleEvent(NoteOn(69));
            Render(synth, 0.2);
            synth.HandleEvent(NoteOff(69));
            Render(synth, 0.5);
            return Rms(Render(synth, 0.3).Left);
        }

        Assert.True(Tail(Synth(new GmSynthParameters { Reverb = 0.0 })) < 1e-5);
        Assert.True(Tail(Synth(new GmSynthParameters { Reverb = 0.8 })) > 1e-4);
        Assert.True(Tail(Synth(new GmSynthParameters { Reverb = 0.8, UseInternalEffects = false })) < 1e-5);

        GmSynth compatible = Synth(new GmSynthParameters { Reverb = 0.8 }, mode: GmSynthMode.Compatible, voices: 256);
        Assert.Equal(GmSynth.CompatibleVoices, compatible.VoiceCapacity);
        Assert.True(Tail(compatible) < 1e-5);
        Assert.Equal(128, Synth(new GmSynthParameters(), voices: 128).VoiceCapacity);
    }

    [Fact]
    public void Synth_ChorusWidensTheSound()
    {
        static double Difference(double chorus)
        {
            GmSynth synth = Synth(new GmSynthParameters { Reverb = 0.0, Chorus = chorus });
            synth.HandleEvent(NoteOn(69));
            (float[] left, float[] right) = Render(synth, 0.5);
            double sum = 0.0;
            for (int index = 4_800; index < left.Length; index++)
            {
                sum += Math.Abs(left[index] - right[index]);
            }

            return sum / left.Length;
        }

        Assert.True(Difference(0.0) < 1e-6);
        Assert.True(Difference(0.8) > 1e-3);
    }

    [Fact]
    public void Synth_BrightnessDarkensTheSound()
    {
        static double HighPart(double brightness)
        {
            GmSynth synth = Synth(new GmSynthParameters { Reverb = 0.0, Brightness = brightness });
            synth.HandleEvent(NoteOn(105));
            return Rms(Render(synth, 0.3).Left.AsSpan(4_800));
        }

        // Note 105 klingt bei 3520 Hz: bei „dunkel“ liegt das Filter weit darunter.
        Assert.True(HighPart(0.0) < HighPart(0.5) * 0.3);
        Assert.Equal(HighPart(0.5), HighPart(1.0), 3);
    }

    [Fact]
    public void Synth_ExclusiveGroupChokesTheEarlierNote()
    {
        GmSynth drums = Synth(new GmSynthParameters { IsDrums = true, Reverb = 0.0 });
        drums.HandleEvent(NoteOn(46));
        Render(drums, 0.1);
        Assert.Equal(1, drums.ActiveVoiceCount);
        drums.HandleEvent(NoteOn(42));
        Render(drums, 0.1);
        Assert.Equal(1, drums.ActiveVoiceCount);
    }

    [Fact]
    public void Synth_WithoutBankIsSilentAndSaysSo_FallbackIsReported()
    {
        GmSynth empty = Synth(new GmSynthParameters(), GmBankSet.Empty);
        Assert.Equal("no-bank", empty.LoadProblem);
        empty.HandleEvent(NoteOn(60));
        Assert.Equal(0.0, Rms(Render(empty, 0.1).Left));
        Assert.Equal("fallback", Synth(new GmSynthParameters { BankMsb = 9, Program = 1 }).LoadProblem);
    }

    [Fact]
    public void Synth_PortamentoGlidesFromThePreviousNote()
    {
        GmSynth synth = Synth(new GmSynthParameters { Reverb = 0.0, PortamentoMilliseconds = 400.0 });
        synth.HandleEvent(NoteOn(57));
        Render(synth, 0.1);
        synth.HandleEvent(NoteOff(57));
        Render(synth, 0.5);
        synth.HandleEvent(NoteOn(69));
        float[] glide = Render(synth, 0.8).Left;
        Assert.InRange(Frequency(glide.AsSpan(0, 4_800)), 225.0, 330.0);
        Assert.InRange(Frequency(glide.AsSpan(28_800)), 438.0, 442.0);
    }

    [Fact]
    public void Serializer_RoundTripsAndIdentifiersParse()
    {
        GmSynthParameters parameters = new() { Program = 48, BankMsb = 8, IsDrums = false, Reverb = 0.55, Chorus = 0.2, TransposeSemitones = -12, BendRangeSemitones = 7, Name = "Strings" };
        GmSynthParameters decoded = GmSynthSerializer.TryDecode(GmSynthSerializer.Encode(parameters))!;
        Assert.Equal((48, 8, 0.55, 0.2, -12, 7.0, "Strings"), (decoded.Program, decoded.BankMsb, decoded.Reverb, decoded.Chorus, decoded.TransposeSemitones, decoded.BendRangeSemitones, decoded.Name));
        Assert.Null(GmSynthSerializer.TryDecode("aforgan1:{}"));
        Assert.Equal((0, 73, false), GmSynthSerializer.ParseIdentifier(GmSynthSerializer.Identifier(0, 73, false)));
        Assert.Equal((0, 16, true), GmSynthSerializer.ParseIdentifier("gm.drums.16"));
        Assert.Null(GmSynthSerializer.ParseIdentifier("pads.rock"));
        Assert.Null(GmSynthSerializer.ParseIdentifier("gm.0.200"));
    }

    [Fact]
    public void Catalog_ListsAllGmSoundsAndKits_MacrosIncludeTheProgram()
    {
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.GmSynth);
        Assert.Equal(128 + GmNames.DrumKits.Count, presets.Count);
        Assert.Equal("Flügel", presets[0].Name.German);
        Assert.Equal("Piano", presets[0].Category);
        Assert.Equal("Schuss", presets[127].Name.German);
        Assert.Equal(InstrumentCatalog.GmDrumCategory, presets[128].Category);
        Assert.Contains(InstrumentCatalog.Kinds, info => info.Kind == InstrumentKind.GmSynth && info.Name.German == "AF GMSynth");
        Assert.Contains(InstrumentMacros.For(InstrumentKind.GmSynth), macro => macro.Identifier == "program" && macro.Minimum == 1 && macro.Maximum == 128);

        TrackDefinition drums = new() { InstrumentKind = InstrumentKind.GmSynth, PresetIdentifier = "gm.drums.0" };
        TrackDefinition melodic = new() { InstrumentKind = InstrumentKind.GmSynth, PresetIdentifier = "gm.0.40" };
        Assert.True(InstrumentCatalog.IsDrumTrack(drums));
        Assert.False(InstrumentCatalog.IsDrumTrack(melodic));
        Assert.Equal("Violine", InstrumentCatalog.DescribeSound(melodic, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("Schlagzeug: Standard", InstrumentCatalog.DescribeSound(drums, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("Violin", InstrumentCatalog.DescribeSound(melodic, CultureInfo.GetCultureInfo("en-US")));
    }

    [Fact]
    public void Macros_SetReverbAndSwitchTheProgram()
    {
        GmSynthParameters parameters = (GmSynthParameters)InstrumentMacros.Apply(
            InstrumentKind.GmSynth,
            GmSynthSerializer.FromIdentifier("gm.0.0"),
            new Dictionary<string, double> { ["reverb"] = 75.0, ["program"] = 41.0, ["release"] = -50.0 });
        Assert.Equal((0.75, 40, -0.5), (parameters.Reverb, parameters.Program, parameters.Release));
        Assert.Equal(41.0, GmMacros.Read(parameters, "program"));
        Assert.Equal(75.0, GmMacros.Read(parameters, "reverb"));
        Assert.Null(GmMacros.Read(parameters, "unknown"));
    }

    [Fact]
    public void Render_DoesNotAllocate()
    {
        GmSynth synth = Synth(new GmSynthParameters { Reverb = 0.5, Chorus = 0.5 });
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        for (int note = 48; note < 72; note++)
        {
            synth.HandleEvent(NoteOn(note));
        }

        synth.Render(left, right);
        long allocated = Allocations.FewestBytes(() =>
        {
            for (int block = 0; block < 200; block++)
            {
                if (block == 100)
                {
                    synth.HandleEvent(NoteOff(50));
                    synth.HandleEvent(NoteOn(80));
                }

                synth.Render(left, right);
            }
        });

        Assert.Equal(0, allocated);
    }
}
