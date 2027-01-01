using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Prisma: Signalweg, Quellen, Verwandlung, Bühne, Live-Eingang, Variation, Texte und das Bild.</summary>
public sealed class PrismaEditorTests
{
    [Fact]
    public void Window_ShowsTheEditorWithItsCards()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = prismaTrack(main);
        InstrumentEditorViewModel window = openWindow(main, track);
        PrismaEditorViewModel editor = window.PrismaEditor!;
        Assert.True(window.ShowsPrismaEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.Contains("Prisma|Sound", window.LayoutScope, StringComparison.Ordinal);
        Assert.Contains("sources", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.Contains("refraction", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.All(editor.SignalPath.Modules, module => Assert.InRange(module.PrimaryControls.Count, 1, 2));
        Assert.All(editor.SynthSections, section => Assert.InRange(section.VisibleControls.Count, 1, 10));
        Assert.Equal(3, window.Demos.Count);
        editor.IsEffectsPage = true;
        Assert.Equal(4, editor.EffectSections.Count);
        editor.IsPresetsPage = true;
        Assert.True(editor.ShowsPresetsPage);
    }

    [Fact]
    public void DraggingAtThePrism_Morphs_AndUndoRestoresIt()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = prismaTrack(main);
        PrismaEditorViewModel editor = openWindow(main, track).PrismaEditor!;
        double before = editor.Sound.Morph;
        editor.PressStage(60f, PrismaStagePainter.MorphTop);
        Assert.Equal("morph", editor.SignalPath.SelectedModule!.Id);
        editor.MoveStage(60f, (PrismaStagePainter.MorphTop + PrismaStagePainter.MorphBottom) / 2f);
        editor.ReleaseStage();
        editor.MoveStage(60f, 0f);
        Assert.Equal(0.5, PrismaSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Morph, 2);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, editor.Sound.Morph, 3);

        // Zeichnen übernimmt die Kurve, die zu sehen war, und ändert nur die berührte Stelle.
        editor.PressStage(PrismaStagePainter.DesignWidth - 120f, 300f);
        editor.ReleaseStage();
        Assert.Equal(PrismaReliefType.Drawn, editor.Sound.Relief);
        Assert.Equal(1.0, editor.Sound.DrawnRelief[2], 1);
        Assert.Contains(editor.Sound.DrawnRelief.Skip(16), height => height < 0.2);

        // Ein Strahl allein: klingt nur, solange die Maustaste gedrückt ist.
        editor.PressStage(700f, 200f);
        editor.ReleaseStage();
        Assert.True(editor.Live is null || editor.Live.SoloPartial == -1);
    }

    [Fact]
    public void Parts_MorphTogetherOrSeparately_WithoutJumps()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PrismaEditorViewModel editor = openWindow(main, prismaTrack(main)).PrismaEditor!;
        editor.NewSoundCommand.Execute(null);
        editor.Morph = 0.4;
        Assert.All(editor.Shares, share => Assert.Equal(0.4, share.Value, 2));
        editor.MorphModes[1].IsSelected = true;
        Assert.True(editor.Sound.IsMorphSplit);
        Assert.All(editor.Shares, share => Assert.Equal(0.4, share.Value, 2));
        editor.Shares[1].Value = 0.9;
        Assert.Equal((0.4, 0.9), (Math.Round(editor.Sound.MorphPitch, 2), editor.Sound.MorphColor));
        editor.Morph = 0.3;
        Assert.Equal((0.3, 0.8), (Math.Round(editor.Sound.MorphPitch, 2), Math.Round(editor.Sound.MorphColor, 2)));

        // Die Regler der ersten Karte gelten für die gewählte Quelle, auch als Ziel der Modulation.
        editor.SourceChips[1].SelectCommand.Execute(null);
        Assert.Equal("sources", editor.SignalPath.SelectedModule!.Id);
        MonoKnobViewModel position = (MonoKnobViewModel)editor.SynthSections[0].AllControls[0];
        position.Position = 0.77;
        Assert.Equal(0.77, editor.Sound.Sources[1].Position, 2);
        Assert.Equal((int)PrismaModDestination.PositionB, position.ModulationDestination);
        editor.SourceMenu.Single(entry => entry.Title == "Prisma_UseDrawn").Command!.Execute(null);
        Assert.True(editor.IsDrawnSource);
        editor.DrawnEditor.SetValue(5, 0.25);
        Assert.Equal(0.25, editor.Sound.Sources[1].Drawn[5]);
    }

    [Fact]
    public void Recordings_ComeFromFactory_File_Library_OtherTracks_AndLiveInput()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = prismaTrack(main);
        PrismaEditorViewModel editor = openWindow(main, track).PrismaEditor!;
        editor.SourceMenu[0].Children[1].Command!.Execute(null);
        Assert.Equal(PrismaFactorySpectra.All[1].Identifier, editor.Sound.Sources[0].FactoryIdentifier);
        Assert.False(editor.UseRecording("gibt es nicht.wav"));

        string folder = Path.Combine(Path.GetTempPath(), "afprisma-" + Guid.NewGuid().ToString("N"));
        string previousRoot = LibrarySamplePaths.Root;
        try
        {
            string library = Path.Combine(folder, "Bibliothek");
            Directory.CreateDirectory(Path.Combine(library, "Flöten"));
            LibrarySamplePaths.Root = library;
            string own = Path.Combine(folder, "Eigene.wav");
            string shared = Path.Combine(library, "Flöten", "Ton.wav");
            AF.Mixer.Tests.Dsp.AfNebulaCoreTests.WriteWave(own, AF.Mixer.Tests.Dsp.AfNebulaCoreTests.Harmonics(220.0, 1.5));
            File.Copy(own, shared);

            // Eigene Datei: im Klang gespeichert, der Klang selbst bleibt klein.
            Assert.True(editor.UseRecording(own));
            PrismaSourceSettings source = editor.Sound.Sources[0];
            Assert.Equal(PrismaSourceKind.Recording, source.Kind);
            Assert.True(EmbeddedAudio.IsIdentifier(source.AudioIdentifier));
            Assert.True(track.Runtime.Definition.InstrumentData.Length < 20_000);
            Assert.Equal("Eigene", editor.SourceChips[0].Name);

            // Datei aus der Sample-Bibliothek: nur verknüpft.
            Assert.True(editor.UseRecording(shared));
            Assert.Equal(string.Empty, editor.Sound.Sources[0].AudioIdentifier);
            Assert.True(LibrarySamplePaths.IsLibraryPath(editor.Sound.Sources[0].FilePath));
            Assert.NotNull(PrismaPreview.SpectrumOf(editor.Sound.Sources[0]));
        }
        finally
        {
            LibrarySamplePaths.Root = previousRoot;
            Directory.Delete(folder, recursive: true);
        }

        // Klang einer anderen Spur.
        MenuEntryViewModel tracks = editor.SourceMenu.Single(entry => entry.Title == "Prisma_FromTrack");
        string otherName = main.Tracks.First(other => other != track && other.InstrumentKind == InstrumentKind.MonoSynth || (other != track && other.IsInstrumentTrack && !other.IsDrumTrack)).Name;
        tracks.Children.First(entry => entry.Title == otherName).Command!.Execute(null);
        Assert.True(EmbeddedAudio.IsIdentifier(editor.Sound.Sources[0].AudioIdentifier));
        Assert.Equal(otherName, editor.Sound.Sources[0].Name);

        editor.SourceMenu.Single(entry => entry.Title == "Prisma_UseLive").Command!.Execute(null);
        Assert.True(editor.IsLiveSource);
        Assert.True(editor.ShowsLive);
        Assert.NotNull(editor.VoiceSource);
        editor.IsLiveFrozen = true;
        Assert.True(editor.Sound.IsLiveFrozen);
        editor.CaptureLiveCommand.Execute(null);
        Assert.True(editor.IsLiveSource);
    }

    [Fact]
    public void Variation_MovesTheMorph_ButKeepsSourcesAndVolume_InOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PrismaEditorViewModel editor = openWindow(main, prismaTrack(main)).PrismaEditor!;
        string before = PrismaSerializer.Encode(editor.Sound);
        string recording = editor.Sound.Sources[0].FactoryIdentifier;
        double volume = editor.Sound.Volume;
        editor.VariationCommand.Execute(null);
        Assert.NotEqual(before, PrismaSerializer.Encode(editor.Sound));
        Assert.Equal(recording, editor.Sound.Sources[0].FactoryIdentifier);
        Assert.Equal(volume, editor.Sound.Volume);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, PrismaSerializer.Encode(editor.Sound));
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PrismaEditorViewModel editor = openWindow(main, prismaTrack(main)).PrismaEditor!;
        List<string> needed = ["Edit_PrismaSound", editor.StageView.SpectrumTitle, .. Enum.GetNames<PrismaMagnetTarget>().Select(name => "Prisma_DescMagnet" + name), .. Enum.GetNames<PrismaReliefType>().Select(name => "Prisma_DescRelief" + name),
            .. Enum.GetNames<PrismaMorphShare>().Select(name => "Help_Prisma_Morph" + name), .. Enum.GetNames<PrismaSourceKind>().Select(name => "Prisma_PrismaSourceKind_" + name), .. Enum.GetNames<PrismaSpectrumFamily>().Select(name => "Prisma_PrismaSpectrumFamily_" + name)];
        needed.AddRange(editor.Travels.Concat(editor.MorphModes).Concat(editor.MagnetTargets).Concat(editor.ReliefTypes).Concat(editor.FanPatterns).Select(option => option.Name));
        foreach (MonoSectionViewModel section in editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections).Concat(editor.SoundSections))
        {
            needed.Add(section.Title);
            needed.Add(section.HelpKey);
            foreach (MonoControlViewModel control in section.AllControls.SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control]))
            {
                needed.Add(control.Label);
                needed.Add(control.HelpKey);
                if (control is MonoChoiceViewModel choice)
                {
                    needed.AddRange(choice.OptionNames.Where(name => name.Contains('_', StringComparison.Ordinal)));
                }
            }
        }

        foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
        {
            needed.Add(module.ShortTitle);
            needed.Add(module.HelpKey);
        }

        foreach (ModulationTabViewModel tab in editor.ModulationStrip.Tabs)
        {
            needed.Add(tab.Title);
            needed.Add(tab.HelpKey);
        }

        needed.AddRange(editor.Slots[0].Source.OptionNames);
        needed.AddRange(editor.Slots[0].Destination.OptionNames);

        // Texte aus dem Quelltext (Beschreibungen, Gründe, Lösungen) und aus der Oberfläche.
        string folder = repositoryFolder();
        IEnumerable<string> sources = Directory.EnumerateFiles(Path.Combine(folder, "src", "AF.Mixer.ViewModels", "Instruments"), "Prisma*.cs")
            .Append(Path.Combine(folder, "src", "AF.Mixer.App", "Views", "PrismaEditorView.axaml"));
        foreach (string source in sources)
        {
            needed.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(source), "\"((?:Help_)?Prisma_[A-Za-z0-9_]*[A-Za-z0-9])\"|Loc (?<key>[A-Za-z0-9_]+)")
                .Select(match => match.Groups["key"].Success ? match.Groups["key"].Value : match.Groups[1].Value));
        }

        needed.RemoveAll(key => key.Contains(' ', StringComparison.Ordinal) || key is "Prisma_SignalPath" or "Prisma_Detail" or "Prisma_ModulationStrip" or "Prisma_DescMagnet" or "Prisma_DescRelief");
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            string[] missing = [.. needed.Where(key => !string.IsNullOrEmpty(key)).Distinct().Where(key => !keys.Contains(key))];
            Assert.True(missing.Length == 0, $"{file}: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void StagePicture_ShowsRays_ComesToRest_AndLocatesClicks()
    {
        using PrismaStagePainter painter = new();
        painter.Resize(1_562, 372);
        PrismaParameters sound = PrismaPresets.FindByIdentifier("prisma.chord-crystal")!.CreateParameters();
        PrismaSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(48_000, 480);
        PrismaStageView view = new("Stimme", "Glocke", "Spektrum und Relief");
        painter.Draw(sound, view, [], [], [], 0.02);
        uint[] still = painter.Pixels.ToArray();
        Assert.False(painter.IsMoving);
        PrismaVoiceView[] voices = new PrismaVoiceView[PrismaStagePainter.VoiceLimit];
        float[] pitches = new float[voices.Length * PrismaStagePainter.PartialsPerVoice];
        float[] levels = new float[pitches.Length];
        foreach (int note in (int[])[45, 57, 60, 64])
        {
            synthesizer.HandleEvent(new Mixer.Dsp.MidiEvent(0, Mixer.Dsp.MidiEventType.NoteOn, note, 0.8f));
        }

        for (int frame = 0; frame < 60; frame++)
        {
            for (int block = 0; block < 3; block++)
            {
                synthesizer.Render(new float[480], new float[480]);
            }

            int count = synthesizer.CopyPartials(voices, pitches, levels, PrismaStagePainter.PartialsPerVoice);
            Assert.Equal(4, count);
            painter.Draw(sound, view, voices.AsSpan(0, count), pitches, levels, 0.03);
        }

        Assert.False(painter.Pixels.SequenceEqual(still));
        Assert.True(painter.IsMoving);
        savePicture(painter, "Stage");
        for (int frame = 0; frame < 60; frame++)
        {
            painter.Draw(sound, view, [], [], [], 0.1);
        }

        Assert.False(painter.IsMoving);
        (float x, float y) = PrismaStagePainter.Locate(0.5, 0.25, 781, 186);
        Assert.Equal(PrismaStagePainter.DesignWidth / 2f, x, 2);
        Assert.Equal(PrismaStagePainter.DesignHeight / 4f, y, 2);
        Assert.Null(PrismaStagePainter.ReliefAt(400f, 100f));
        Assert.NotNull(PrismaStagePainter.ReliefAt(1_300f, 100f));

        PrismaSpectrum?[] spectra = [.. sound.Sources.Select(PrismaPreview.SpectrumOf)];
        HashSet<int> pictures = [.. Enum.GetValues<PrismaDetailPicture>().Select(picture =>
        {
            HashCode hash = default;
            hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(PrismaDetailPainter.Draw(picture, sound, spectra, 0, "vorher", "nachher", 240, 126)));
            return hash.ToHashCode();
        })];
        Assert.Equal(Enum.GetValues<PrismaDetailPicture>().Length, pictures.Count);
    }

    // Zum Ansehen: legt das Bild ab, wenn die Umgebungsvariable einen Pfad nennt.
    private static void savePicture(PrismaStagePainter painter, string name)
    {
        if (Environment.GetEnvironmentVariable("AFNEBULA_PICTURE") is not { Length: > 0 } picture)
        {
            return;
        }

        using SkiaSharp.SKBitmap bitmap = new();
        bitmap.InstallPixels(new SkiaSharp.SKImageInfo(painter.Width, painter.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul), painter.PixelAddress, painter.RowBytes);
        using FileStream file = File.Create(picture + name + ".png");
        bitmap.Encode(file, SkiaSharp.SKEncodedImageFormat.Png, 90);
    }

    private static TrackViewModel prismaTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Prisma, PrismaPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel openWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static string repositoryFolder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return folder ?? throw new InvalidOperationException("Repository nicht gefunden.");
    }
}
