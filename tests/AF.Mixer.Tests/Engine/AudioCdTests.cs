using System.Buffers.Binary;
using System.Text;
using AF.Mixer.Engine.AudioCd;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.Tests.Engine;

/// <summary>Audio-CD: Inhaltsverzeichnis, CD-Text, bitgenaues Einlesen mit Vergleich, Echtzeit-Strom.</summary>
public sealed class AudioCdTests
{
    [Fact]
    public void Toc_GivesTracksWithStartAndLength_AndLeavesOutTheDataSessionGap()
    {
        // Drei Audiotitel und ein Datentitel (Enhanced CD), dann der Auslauf.
        byte[] toc = Toc((1, false, 0), (2, false, 20_000), (3, false, 45_000), (4, true, 80_000), (0xAA, true, 120_000));
        IReadOnlyList<CdTocTrack> tracks = CdTocParser.Parse(toc);

        Assert.Equal(4, tracks.Count);
        Assert.Equal(new CdTocTrack(1, 0, 20_000, true), tracks[0]);
        Assert.Equal(new CdTocTrack(2, 20_000, 25_000, true), tracks[1]);
        Assert.Equal(80_000 - 45_000 - CdAudioFormat.SessionGapSectors, tracks[2].SectorCount);
        Assert.False(tracks[3].IsAudio);
        Assert.Empty(CdTocParser.Parse([0, 2]));
    }

    [Fact]
    public void CdText_ReadsAlbumTitlesAcrossPacks_AndTheTabRepeat()
    {
        // Titel: Album „Blue Train“, 1 „Moment's Notice“, 2 „Locomotion“; Interpreten: Album „J. Coltrane“, 1 und 2 per Tabulator gleich.
        byte[] text = CdTextData(
            (0x80, "Blue Train\0Moment's Notice\0Locomotion\0"),
            (0x81, "J. Coltrane\0J. Coltrane\0\t\0"));
        CdText parsed = CdTextParser.Parse(text);

        Assert.Equal("Blue Train", parsed.AlbumTitle);
        Assert.Equal("J. Coltrane", parsed.AlbumPerformer);
        Assert.Equal("Moment's Notice", parsed.Titles[1]);
        Assert.Equal("Locomotion", parsed.Titles[2]);
        Assert.Equal("J. Coltrane", parsed.Performers[2]);
        Assert.Same(CdText.Empty, CdTextParser.Parse([0, 0]));
    }

    [Fact]
    public void Ripper_WritesTheExactRange_WithReadOffset()
    {
        FakeDisc disc = new(2_000);
        string path = Path.Combine(Path.GetTempPath(), "afmixer-cd-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            // Frames 1000 … 3000 (über drei Sektoren), Laufwerk mit +6 Samples Versatz.
            int uncertain = CdRipper.Rip(disc, 1_000, 3_000, disc.Sectors, 6, 4, path, null, CancellationToken.None);
            byte[] file = File.ReadAllBytes(path);

            Assert.Equal(0, uncertain);
            Assert.Equal(44 + (2_000 * 4), file.Length);
            Assert.Equal("RIFF", Encoding.ASCII.GetString(file, 0, 4));
            Assert.Equal(44_100, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(24)));
            Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(34)));
            // Jeder Frame trägt seine Nummer: der erste ist Frame 1006 (Bereich + Versatz).
            Assert.Equal(1_006, FrameAt(file, 0));
            Assert.Equal(3_005, FrameAt(file, 1_999));
            Assert.False(File.Exists(path + ".part"));
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void Ripper_ReReadsDifferingBlocks_AndCountsWhatStaysUncertain()
    {
        // Sektor 2 liefert beim ersten Lesen einmal falsche Daten (wird durch Wiederholen korrigiert),
        // Sektor 5 jedes Mal andere (bleibt unsicher).
        FakeDisc disc = new(100) { FlakyOnce = 2, AlwaysNoisy = 5 };
        string path = Path.Combine(Path.GetTempPath(), "afmixer-cd-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            int uncertain = CdRipper.Rip(disc, 0, 10 * CdAudioFormat.FramesPerSector, disc.Sectors, 0, 4, path, null, CancellationToken.None);
            byte[] file = File.ReadAllBytes(path);

            Assert.Equal(1, uncertain);
            Assert.Equal(2 * CdAudioFormat.FramesPerSector, FrameAt(file, 2 * CdAudioFormat.FramesPerSector));
            Assert.Equal(9 * CdAudioFormat.FramesPerSector, FrameAt(file, 9 * CdAudioFormat.FramesPerSector));
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void Ripper_PadsSilenceBeforeTheDisc_AndStopsWhenCancelled()
    {
        FakeDisc disc = new(10);
        string path = Path.Combine(Path.GetTempPath(), "afmixer-cd-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            // Negativer Versatz am Anfang der Disc: vorne Stille.
            CdRipper.Rip(disc, 0, 100, disc.Sectors, -30, 2, path, null, CancellationToken.None);
            byte[] file = File.ReadAllBytes(path);
            Assert.Equal(0, FrameAt(file, 0));
            Assert.Equal(0, FrameAt(file, 29));
            Assert.Equal(0, FrameAt(file, 30));
            Assert.Equal(1, FrameAt(file, 31));

            using CancellationTokenSource cancelled = new();
            cancelled.Cancel();
            Assert.Throws<OperationCanceledException>(() => CdRipper.Rip(disc, 0, 100, disc.Sectors, 0, 2, path + "2", null, cancelled.Token));
        }
        finally
        {
            TestFiles.DeleteFile(path);
            TestFiles.DeleteFile(path + "2.part");
        }
    }

    [Fact]
    public void RealtimeFeed_ReadsAhead_AndDeliversOnlyWhilePlaying()
    {
        FakeDisc disc = new(400);
        using CdRealtimeFeed feed = new(disc, 1_000, 1_000 + (3 * CdAudioFormat.SampleRate), disc.Sectors, 48_000);
        Assert.True(WaitFor(() => feed.QueuedFrames > CdAudioFormat.SampleRate));
        Assert.Equal(0, feed.Buffer.Backlog);

        feed.BeginPlayback();
        Assert.True(WaitFor(() => feed.Buffer.Backlog > 1_000));
        Assert.True(feed.IsPlaying);
        float[] block = new float[256];
        feed.Buffer.BeginBlock(256);
        feed.Buffer.CopyChannel(0, block);
        // Erster Wert: der Anfang des Bereichs (Frame 1000, links = Frame-Nummer), höchstens ein paar Frames später.
        Assert.InRange(block[0] * 32_768f, 1_000f, 1_012f);

        feed.EndPlayback();
        Assert.False(feed.IsPlaying);
    }

    private static bool WaitFor(Func<bool> condition)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(5))
            {
                return false;
            }

            Thread.Sleep(5);
        }

        return true;
    }

    // Links = Frame-Nummer (16 Bit, umlaufend), rechts = 0.
    private static int FrameAt(byte[] wave, int frame) => (ushort)BinaryPrimitives.ReadInt16LittleEndian(wave.AsSpan(44 + (frame * 4)));

    private static byte[] Toc(params (int Number, bool IsData, long Lba)[] entries)
    {
        byte[] toc = new byte[4 + (entries.Length * 8)];
        BinaryPrimitives.WriteUInt16BigEndian(toc, (ushort)(toc.Length - 2));
        toc[2] = 1;
        toc[3] = (byte)entries.Where(entry => entry.Number != 0xAA).Max(entry => entry.Number);
        for (int index = 0; index < entries.Length; index++)
        {
            (int number, bool isData, long lba) = entries[index];
            long address = lba + 150;
            int offset = 4 + (index * 8);
            toc[offset + 1] = (byte)(isData ? 0x14 : 0x10);
            toc[offset + 2] = (byte)number;
            toc[offset + 5] = (byte)(address / (60 * 75));
            toc[offset + 6] = (byte)(address / 75 % 60);
            toc[offset + 7] = (byte)(address % 75);
        }

        return toc;
    }

    private static byte[] CdTextData(params (byte Type, string Text)[] blocks)
    {
        List<byte> packs = [];
        int sequence = 0;
        foreach ((byte type, string text) in blocks)
        {
            byte[] bytes = Encoding.Latin1.GetBytes(text);
            int track = 0;
            for (int start = 0; start < bytes.Length; start += 12)
            {
                byte[] pack = new byte[18];
                pack[0] = type;
                pack[1] = (byte)track;
                pack[2] = (byte)sequence++;
                pack[3] = 0;
                Array.Copy(bytes, start, pack, 4, Math.Min(12, bytes.Length - start));
                packs.AddRange(pack);
                track += bytes.Skip(start).Take(12).Count(value => value == 0);
            }
        }

        byte[] data = new byte[4 + packs.Count];
        BinaryPrimitives.WriteUInt16BigEndian(data, (ushort)(data.Length - 2));
        packs.CopyTo(data, 4);
        return data;
    }

    /// <summary>Eine Disc, deren Frames ihre eigene Nummer tragen (links), mit wackligen Sektoren.</summary>
    private sealed class FakeDisc(long sectors) : ICdSectorReader
    {
        private readonly Dictionary<long, int> _reads = [];
        private int _noise;

        public long Sectors => sectors;

        public long FlakyOnce { get; init; } = -1;

        public long AlwaysNoisy { get; init; } = -1;

        public void ReadSectors(long firstSector, int sectorCount, Span<byte> destination)
        {
            for (int index = 0; index < sectorCount; index++)
            {
                long sector = firstSector + index;
                int reads = _reads[sector] = _reads.GetValueOrDefault(sector) + 1;
                for (int frame = 0; frame < CdAudioFormat.FramesPerSector; frame++)
                {
                    long absolute = (sector * CdAudioFormat.FramesPerSector) + frame;
                    short value = (short)(absolute & 0xFFFF);
                    if ((sector == FlakyOnce && reads == 1) || sector == AlwaysNoisy)
                    {
                        value = (short)(value ^ (++_noise | 1));
                    }

                    int offset = ((index * CdAudioFormat.FramesPerSector) + frame) * 4;
                    BinaryPrimitives.WriteInt16LittleEndian(destination[offset..], value);
                    BinaryPrimitives.WriteInt16LittleEndian(destination[(offset + 2)..], 0);
                }
            }
        }

        public void Dispose()
        {
        }
    }
}
