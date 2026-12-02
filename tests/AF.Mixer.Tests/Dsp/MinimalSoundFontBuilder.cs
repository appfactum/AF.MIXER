using System.Text;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Baut minimale, gültige SF2- und WAV-Dateien im Speicher – für Tests der Leser ohne Testdateien.</summary>
internal static class MinimalSoundFontBuilder
{
    public static byte[] Build(int rootKey, int lowKey, int highKey)
    {
        const int sampleLength = 1_000;
        byte[] sampleBytes = new byte[(sampleLength + 46) * 2];
        for (int sampleIndex = 0; sampleIndex < sampleLength; sampleIndex++)
        {
            short sampleValue = (short)(16_000 * Math.Sin(2.0 * Math.PI * sampleIndex / 100.0));
            BitConverter.GetBytes(sampleValue).CopyTo(sampleBytes, sampleIndex * 2);
        }

        byte[] info = List("INFO", Chunk("ifil", [2, 0, 1, 0]), Chunk("INAM", NullTerminated("Test Bank")));
        byte[] sampleData = List("sdta", Chunk("smpl", sampleBytes));

        using MemoryStream presetHeaders = new();
        WritePresetHeader(presetHeaders, "Sine Lead", 0, 0, 0);
        WritePresetHeader(presetHeaders, "EOP", 0, 0, 1);
        byte[] presetBags = Concat(Bag(0, 0), Bag(1, 0));
        byte[] presetModulators = new byte[10];
        byte[] presetGenerators = Concat(Generator(41, 0), Generator(0, 0));
        byte[] instruments = Concat(InstrumentHeader("Sine Inst", 0), InstrumentHeader("EOI", 1));
        byte[] instrumentBags = Concat(Bag(0, 0), Bag(5, 0));
        byte[] instrumentModulators = new byte[10];
        byte[] instrumentGenerators = Concat(
            RangeGenerator(43, lowKey, highKey),
            Generator(58, (short)rootKey),
            Generator(54, 1),
            Generator(48, 150),
            Generator(53, 0),
            Generator(0, 0));
        byte[] sampleHeaders = Concat(SampleHeader("Sine", 0, sampleLength, 100, 900, 48_000, 60), SampleHeader("EOS", 0, 0, 0, 0, 0, 0));

        byte[] presetData = List(
            "pdta",
            Chunk("phdr", presetHeaders.ToArray()),
            Chunk("pbag", presetBags),
            Chunk("pmod", presetModulators),
            Chunk("pgen", presetGenerators),
            Chunk("inst", instruments),
            Chunk("ibag", instrumentBags),
            Chunk("imod", instrumentModulators),
            Chunk("igen", instrumentGenerators),
            Chunk("shdr", sampleHeaders));

        byte[] body = Concat(Encoding.ASCII.GetBytes("sfbk"), info, sampleData, presetData);
        return Concat(Encoding.ASCII.GetBytes("RIFF"), BitConverter.GetBytes(body.Length), body);
    }

    public static byte[] BuildWave16BitStereo(int frameCount, int rootKey, uint loopStart, uint loopEndInclusive)
    {
        byte[] audioBytes = new byte[frameCount * 4];
        BitConverter.GetBytes((short)16_384).CopyTo(audioBytes, 4);
        BitConverter.GetBytes((short)-16_384).CopyTo(audioBytes, 6);
        byte[] format = Concat(
            BitConverter.GetBytes((ushort)1),
            BitConverter.GetBytes((ushort)2),
            BitConverter.GetBytes(48_000),
            BitConverter.GetBytes(48_000 * 4),
            BitConverter.GetBytes((ushort)4),
            BitConverter.GetBytes((ushort)16));
        byte[] sampler = Concat(
            new byte[12],
            BitConverter.GetBytes((uint)rootKey),
            new byte[12],
            BitConverter.GetBytes(1u),
            new byte[4],
            new byte[8],
            BitConverter.GetBytes(loopStart),
            BitConverter.GetBytes(loopEndInclusive),
            new byte[8]);
        byte[] body = Concat(Encoding.ASCII.GetBytes("WAVE"), Chunk("fmt ", format), Chunk("smpl", sampler), Chunk("data", audioBytes));
        return Concat(Encoding.ASCII.GetBytes("RIFF"), BitConverter.GetBytes(body.Length), body);
    }

    private static byte[] Chunk(string chunkTag, byte[] chunkData)
    {
        byte[] paddedData = chunkData.Length % 2 == 0 ? chunkData : [.. chunkData, 0];
        return Concat(Encoding.ASCII.GetBytes(chunkTag), BitConverter.GetBytes(chunkData.Length), paddedData);
    }

    private static byte[] List(string listType, params byte[][] chunks)
    {
        byte[] listBody = Concat([Encoding.ASCII.GetBytes(listType), .. chunks]);
        return Concat(Encoding.ASCII.GetBytes("LIST"), BitConverter.GetBytes(listBody.Length), listBody);
    }

    private static byte[] NullTerminated(string text) => [.. Encoding.ASCII.GetBytes(text), 0];

    private static byte[] FixedName(string name, int length)
    {
        byte[] nameBytes = new byte[length];
        Encoding.ASCII.GetBytes(name).CopyTo(nameBytes, 0);
        return nameBytes;
    }

    private static void WritePresetHeader(Stream stream, string name, ushort program, ushort bank, ushort bagIndex)
    {
        stream.Write(FixedName(name, 20));
        stream.Write(BitConverter.GetBytes(program));
        stream.Write(BitConverter.GetBytes(bank));
        stream.Write(BitConverter.GetBytes(bagIndex));
        stream.Write(new byte[12]);
    }

    private static byte[] InstrumentHeader(string name, ushort bagIndex) => Concat(FixedName(name, 20), BitConverter.GetBytes(bagIndex));

    private static byte[] Bag(ushort generatorIndex, ushort modulatorIndex) => Concat(BitConverter.GetBytes(generatorIndex), BitConverter.GetBytes(modulatorIndex));

    private static byte[] Generator(ushort generatorOperator, short amount) => Concat(BitConverter.GetBytes(generatorOperator), BitConverter.GetBytes(amount));

    private static byte[] RangeGenerator(ushort generatorOperator, int lowValue, int highValue) => [.. BitConverter.GetBytes(generatorOperator), (byte)lowValue, (byte)highValue];

    private static byte[] SampleHeader(string name, uint start, uint end, uint loopStart, uint loopEnd, uint sampleRate, byte originalPitch)
        => Concat(
            FixedName(name, 20),
            BitConverter.GetBytes(start),
            BitConverter.GetBytes(end),
            BitConverter.GetBytes(loopStart),
            BitConverter.GetBytes(loopEnd),
            BitConverter.GetBytes(sampleRate),
            [originalPitch, 0],
            BitConverter.GetBytes((ushort)0),
            BitConverter.GetBytes((ushort)1));

    private static byte[] Concat(params byte[][] parts)
    {
        using MemoryStream combined = new();
        foreach (byte[] part in parts)
        {
            combined.Write(part);
        }

        return combined.ToArray();
    }
}
