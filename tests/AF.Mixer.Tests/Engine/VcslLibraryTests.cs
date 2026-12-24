using System.Net;
using System.Text;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Samples;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels.Samples;

namespace AF.Mixer.Tests.Engine;

/// <summary>Sample-Bibliothek VCSL: Dateinamen, Zonen, Kits, Laden mit Prüfung, Klangmenü und Einstellungen.</summary>
[Collection(PadSampleCacheGroup.Name)]
public sealed class VcslLibraryTests
{
    /// <summary>Note (C4 = 60) und Anschlagsstufe aus den verschiedenen Namensschemata der VCSL.</summary>
    [Fact]
    public void ParseName_ReadsNoteAndVelocity_FromTheVcslSchemes()
    {
        Assert.Equal(((int?)60, 2), VcslSounds.ParseName("JHPiano_NoSus_Close_C4_vl2_rr1"));
        Assert.Equal(((int?)10, 3), VcslSounds.ParseName("GPiano_sus_A#-1_v3_rr1_Player"));
        Assert.Equal(((int?)67, 7), VcslSounds.ParseName("glock_loud_G4_01"));
        Assert.Equal(((int?)47, 5), VcslSounds.ParseName("Marimba_hit_Outrigger_B2_med_01"));
        Assert.Equal(((int?)101, 6), VcslSounds.ParseName("KSHarp_F7_f1"));
        Assert.Equal(((int?)49, 5), VcslSounds.ParseName("C#3_mf_1"));
        Assert.Equal(((int?)47, 5), VcslSounds.ParseName("b2_mf_1"));
        Assert.Equal(((int?)67, 0), VcslSounds.ParseName("Hohner-Super64_Normal _G4"));
        Assert.Null(VcslSounds.ParseName("Timpani4_Hit_v4_rr2_Sum").Note);
    }

    /// <summary>Zonen: Grundtöne mit Versatz, bis zur Mitte zum Nachbarn, Anschlagsstufen ohne Lücken, Round-Robin.</summary>
    [Fact]
    public void BuildZones_SpreadsKeys_LayersVelocities_AndCyclesTakes()
    {
        SamplerParameters parameters = VcslSounds.BuildZones(
        [
            "Inst/X_C3_vl1_rr1.wav", "Inst/X_C3_vl1_rr2.wav", "Inst/X_C3_vl2_rr1.wav",
            "Inst/X_E3_vl2_rr1.wav",
            "Inst/X_G3_vl1_rr1.wav", "Inst/X_G3_vl2_rr1.wav",
            "Inst/Info.wav",
        ], octaveShift: 12);

        Assert.Equal(6, parameters.Zones.Count);
        SamplerZoneSettings soft = parameters.Zones.First(zone => zone.Name == "X_C3_vl1_rr2");
        Assert.Equal((0, 62, 60), (soft.LowKey, soft.HighKey, soft.RootKey));
        Assert.Equal((1, 64), (soft.LowVelocity, soft.HighVelocity));
        Assert.Equal((2, 2), (soft.SequenceLength, soft.SequencePosition));
        Assert.Equal(LibrarySamplePaths.Create("vcsl/Inst/X_C3_vl1_rr2.wav"), soft.FilePath);

        // E3 hat nur die laute Stufe: sie gilt für alle Anschläge, damit leise Töne nicht fehlen.
        SamplerZoneSettings onlyLoud = parameters.Zones.Single(zone => zone.RootKey == 64);
        Assert.Equal((1, 127), (onlyLoud.LowVelocity, onlyLoud.HighVelocity));
        Assert.Equal((63, 65), (onlyLoud.LowKey, onlyLoud.HighKey));
        Assert.Equal((66, 127), (parameters.Zones.First(zone => zone.RootKey == 67).LowKey, parameters.Zones.First(zone => zone.RootKey == 67).HighKey));
        Assert.Equal((65, 127), (parameters.Zones.Last(zone => zone.RootKey == 67).LowVelocity, parameters.Zones.Last(zone => zone.RootKey == 67).HighVelocity));
    }

    /// <summary>Jeder Klang und jedes Kit findet seine Dateien in der Dateiliste; jedes Paket hat Inhalt und Prüfsummen.</summary>
    [Fact]
    public void Manifest_CoversEverySoundAndKit_AndEveryPackageHasFiles()
    {
        VcslLibrary library = new(Path.GetTempPath());
        foreach (VcslPackage package in VcslPackages.All)
        {
            IReadOnlyList<VcslManifestEntry> files = library.FilesOf(package);
            Assert.NotEmpty(files);
            Assert.All(files, entry => Assert.Matches("^[0-9a-f]{40}$", entry.Sha1));
            Assert.InRange(library.SizeOf(package), 20_000_000L, 1_000_000_000L);
            HashSet<string> paths = [.. files.Select(entry => entry.Path)];
            foreach (VcslSamplerSound sound in VcslSounds.SamplerSounds.Where(sound => sound.Package == package.Identifier))
            {
                Assert.All(sound.Folders, folder => Assert.Contains(paths, path => path.StartsWith(folder + "/", StringComparison.Ordinal)));
                Assert.All(files.Where(entry => sound.Folders.Any(folder => entry.Path.StartsWith(folder + "/", StringComparison.Ordinal))),
                    entry => Assert.NotNull(VcslSounds.ParseName(Path.GetFileNameWithoutExtension(entry.Path)).Note));
            }

            foreach (VcslPadsKit kit in VcslSounds.PadsKits.Where(kit => kit.Package == package.Identifier))
            {
                Assert.All(kit.Pads.SelectMany(pad => pad.Files), file => Assert.Contains(file, paths));
            }
        }

        Assert.Equal(VcslSounds.SamplerSounds.Count, VcslSounds.SamplerSounds.Select(sound => sound.Identifier).Distinct().Count());
    }

    /// <summary>Laden: Dateien geprüft und abgelegt, Vermerk gesetzt, Klänge im Menü; beschädigte Dateien werden verworfen.</summary>
    [Fact]
    public async Task Install_VerifiesTheFiles_ListsTheSounds_AndRemoveDeletesThem()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-vcsl-" + Guid.NewGuid().ToString("N"));
        string previousRoot = LibrarySamplePaths.Root;
        try
        {
            LibrarySamplePaths.Root = root;
            VcslPackage percussion = VcslPackages.Find(VcslPackages.Percussion)!;
            (VcslManifestEntry[] manifest, Dictionary<string, byte[]> contents) = fakeManifest(percussion, corrupt: false);
            VcslLibrary library = new(VcslSounds.LibraryRoot, manifest);
            FakeGitHub server = new(contents);

            Assert.DoesNotContain(InstrumentCatalog.PresetsFor(InstrumentKind.Pads), preset => preset.Identifier == "vcsl.pads.acoustic");
            using (HttpClient http = new(server))
            {
                await library.InstallAsync(percussion, http);
            }

            Assert.True(library.IsInstalled(percussion));
            Assert.True(VcslSounds.IsPackageInstalled(VcslPackages.Percussion));
            Assert.Equal(manifest.Length, server.Requests.Count);
            Assert.All(server.Requests, uri => Assert.StartsWith(VcslLibrary.RawBaseUrl, uri.ToString(), StringComparison.Ordinal));
            Assert.Contains(server.Requests, uri => uri.AbsoluteUri.Contains("Snare%20Drum%2C%20Modern%201", StringComparison.Ordinal));
            Assert.Contains(InstrumentCatalog.PresetsFor(InstrumentKind.Pads), preset => preset.Identifier == "vcsl.pads.acoustic");
            Assert.Equal(manifest.Sum(entry => entry.Size), library.InstalledBytes(percussion));

            // Das Kit spielt die geladenen Dateien (Bibliothekspfade), auch über die Kennung bei AF Pads.
            VcslSounds.Register();
            PadsParameters kit = PadsKits.FindByIdentifier("vcsl.pads.acoustic")!.CreateParameters();
            PadSettings snare = kit.Pads[38 - PadsParameters.FirstNote];
            Assert.Equal(5, snare.Layers.Count);
            Assert.All(snare.Layers, layer => Assert.True(File.Exists(LibrarySamplePaths.Resolve(layer.FilePath)), layer.FilePath));
            Assert.Equal((1, 25), (snare.Layers[0].VelocityLow, snare.Layers[0].VelocityHigh));
            Assert.Equal(1, kit.Pads[42 - PadsParameters.FirstNote].ChokeGroup);

            // Ein zweites Laden holt nichts mehr.
            server.Requests.Clear();
            using (HttpClient http = new(server))
            {
                await library.InstallAsync(percussion, http);
            }

            Assert.Empty(server.Requests);
            library.Remove(percussion);
            Assert.False(library.IsInstalled(percussion));
            Assert.Equal(0, library.InstalledBytes(percussion));
            Assert.DoesNotContain(InstrumentCatalog.PresetsFor(InstrumentKind.Pads), preset => preset.Identifier == "vcsl.pads.acoustic");

            // Beschädigt angekommen: verworfen, kein Vermerk.
            (VcslManifestEntry[] badManifest, Dictionary<string, byte[]> badContents) = fakeManifest(percussion, corrupt: true);
            VcslLibrary badLibrary = new(VcslSounds.LibraryRoot, badManifest);
            using (HttpClient http = new(new FakeGitHub(badContents)))
            {
                await Assert.ThrowsAsync<InvalidDataException>(() => badLibrary.InstallAsync(percussion, http));
            }

            Assert.False(badLibrary.IsInstalled(percussion));
            Assert.Empty(Directory.EnumerateFiles(root, "*.part", SearchOption.AllDirectories));
        }
        finally
        {
            LibrarySamplePaths.Root = previousRoot;
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>Ein geladener Sampler-Klang steht im Klangmenü, und die Spur baut ihre Zonen aus den Dateien.</summary>
    [Fact]
    public void InstalledSamplerSound_IsListed_AndTheTrackBuildsItsZones()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-vcsl-" + Guid.NewGuid().ToString("N"));
        string previousRoot = LibrarySamplePaths.Root;
        try
        {
            LibrarySamplePaths.Root = root;
            VcslSamplerSound marimba = VcslSounds.FindSamplerSound("vcsl.marimba")!;
            string folder = Path.Combine(VcslSounds.LibraryRoot, marimba.Folders[0].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "Marimba_hit_Outrigger_C4_loud_01.wav"), [0]);
            File.WriteAllBytes(Path.Combine(folder, "Marimba_hit_Outrigger_C4_soft_01.wav"), [0]);
            Assert.DoesNotContain(InstrumentCatalog.PresetsFor(InstrumentKind.Sampler), preset => preset.Identifier == "vcsl.marimba");

            File.WriteAllText(VcslLibrary.MarkerPath(VcslSounds.LibraryRoot, VcslPackages.Mallets), VcslLibrary.Commit);
            InstrumentPresetInfo listed = Assert.Single(InstrumentCatalog.PresetsFor(InstrumentKind.Sampler), preset => preset.Identifier == "vcsl.marimba");
            Assert.Equal(VcslSounds.MalletsCategory, listed.Category);

            SamplerParameters parameters = VcslSounds.CreateParameters(marimba);
            Assert.Equal(2, parameters.Zones.Count);
            Assert.All(parameters.Zones, zone => Assert.Equal(72, zone.RootKey));
            Assert.Equal("Marimba", InstrumentCatalog.SamplerSoundName(new TrackDefinition { InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = "vcsl.marimba" }, CultureInfo.GetCultureInfo("en")));
        }
        finally
        {
            LibrarySamplePaths.Root = previousRoot;
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>Einstellungen: Laden über die Zeile meldet Fortschritt und frischt den Browser auf; Entfernen fragt nach.</summary>
    [Fact]
    public async Task SettingsRow_DownloadsAndRemoves_AndRefreshesTheBrowser()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-vcsl-" + Guid.NewGuid().ToString("N"));
        try
        {
            VcslPackage percussion = VcslPackages.Find(VcslPackages.Percussion)!;
            (VcslManifestEntry[] manifest, Dictionary<string, byte[]> contents) = fakeManifest(percussion, corrupt: false);
            AudioRecoveryTests.ImmediateDialogService dialogs = new() { ConfirmResult = true };
            int refreshed = 0;
            SampleLibraryViewModel viewModel = new(new VcslLibrary(root, manifest), new AudioRecoveryTests.KeyEchoLocalization(), dialogs, () => refreshed++)
            {
                HttpClientFactory = () => new HttpClient(new FakeGitHub(contents)),
            };
            Assert.Equal(VcslPackages.All.Count, viewModel.Rows.Count);
            SamplePackageRowViewModel row = viewModel.Rows.First(candidate => candidate.Package == percussion);
            Assert.Equal("SampleLibrary_Download", row.ActionText);

            await row.ActionCommand.ExecuteAsync(null);
            Assert.True(row.IsInstalled);
            Assert.Equal(1.0, row.Fraction);
            Assert.Equal("SampleLibrary_Installed", row.StateText);
            Assert.Equal("SampleLibrary_Remove", row.ActionText);
            Assert.Equal(1, refreshed);

            await row.ActionCommand.ExecuteAsync(null);
            Assert.False(row.IsInstalled);
            Assert.Equal(2, refreshed);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    // Dateiliste für ein Paket mit kleinen Inhalten (Prüfsummen echt bzw. absichtlich falsch).
    private static (VcslManifestEntry[] Manifest, Dictionary<string, byte[]> Contents) fakeManifest(VcslPackage package, bool corrupt)
    {
        VcslManifestEntry[] real = [.. new VcslLibrary(Path.GetTempPath()).FilesOf(package)];
        Dictionary<string, byte[]> contents = new(StringComparer.Ordinal);
        List<VcslManifestEntry> manifest = [];
        foreach (VcslManifestEntry entry in real)
        {
            byte[] content = Encoding.UTF8.GetBytes("RIFF fake " + entry.Path);
            contents[VcslLibrary.DownloadUri(entry).AbsoluteUri] = content;
            string sha = corrupt ? new string('0', 40) : VcslLibrary.GitBlobSha1(content);
            manifest.Add(new VcslManifestEntry(entry.Path, content.Length, sha));
        }

        return ([.. manifest], contents);
    }

    // GitHub im Kleinen: liefert die Inhalte zu den Adressen und merkt sich die Anfragen.
    private sealed class FakeGitHub(Dictionary<string, byte[]> contents) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri uri = request.RequestUri!;
            lock (Requests)
            {
                Requests.Add(uri);
            }

            return Task.FromResult(contents.TryGetValue(uri.AbsoluteUri, out byte[]? content)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
