using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Audio-Clips im Arranger dehnen und stauchen: Faktor, Grenzen, mitwandernde Marker/Blenden, Ende festhalten,
/// ganze Takte, Loop-Bereich, Rückgängig, Wiedergabe-Abbildung und Speichern.
/// </summary>
public sealed class AudioClipStretchTests
{
    private const double ProjectTempo = 120.0;

    /// <summary>Ein ungewarpter Clip folgt nach dem Dehnen dem Tempo; Marker, Blenden und Pegelkurve rücken mit.</summary>
    [Fact]
    public void StretchClip_ScalesContentAndTurnsWarpOn()
    {
        (MainViewModel main, TrackViewModel track, ClipViewModel clip) = create();
        using (main)
        {
            AudioClipContent audio = clip.Definition.Audio!;
            audio.FadeInBeats = 1.0;
            audio.GainPoints = [new GainPoint { Beat = 2.0, Decibels = -6.0 }];
            track.BeginClipEdit();
            MidiClipDefinition origin = clip.Definition.Clone();
            double? factor = track.StretchClip(clip, origin, 10.0, keepEnd: false);
            track.CommitClipEdit("Edit_StretchClip");

            Assert.Equal(1.25, factor!.Value, 9);
            Assert.True(audio.IsWarped);
            Assert.Equal(main.Tracks[0].ProjectTempoBeatsPerMinute, audio.SourceTempoBeatsPerMinute, 9);
            Assert.Equal(10.0, clip.LengthBeats, 9);
            Assert.Equal(100.0, clip.StartBeat, 9);
            Assert.Equal(1.25, audio.FadeInBeats, 9);
            Assert.Equal(2.5, audio.GainPoints[0].Beat, 9);
            Assert.True(clip.IsStretched);
            Assert.Equal("×1.25", clip.StretchText(System.Globalization.CultureInfo.InvariantCulture));

            main.UndoCommand.Execute(null);
            ClipViewModel restored = ourClip(main);
            Assert.Equal(8.0, restored.LengthBeats, 9);
            Assert.False(restored.IsStretched);
        }
    }

    /// <summary>Linker Rand: Das Ende bleibt stehen; Grenzen 0,25 … 4; Marker werden mitgestreckt.</summary>
    [Fact]
    public void StretchClip_KeepsEndAndClampsFactor()
    {
        (MainViewModel main, TrackViewModel track, ClipViewModel clip) = create();
        using (main)
        {
            AudioClipContent audio = clip.Definition.Audio!;
            audio.IsWarped = true;
            audio.SourceTempoBeatsPerMinute = 100.0;
            audio.WarpMarkers = [new WarpMarker { Beat = 4.0, SourceSeconds = 2.0 }];
            MidiClipDefinition origin = clip.Definition.Clone();

            track.StretchClip(clip, origin, 4.0, keepEnd: true);
            Assert.Equal(104.0, clip.StartBeat, 9);
            Assert.Equal(108.0, clip.EndBeat, 9);
            Assert.Equal(0.5, audio.StretchFactor, 9);
            Assert.Equal(100.0, audio.SourceTempoBeatsPerMinute, 9);
            Assert.Equal(2.0, audio.WarpMarkers[0].Beat, 9);
            Assert.Equal(2.0, audio.WarpMarkers[0].SourceSeconds, 9);

            track.StretchClip(clip, origin, 100.0, keepEnd: false);
            Assert.Equal(TrackViewModel.MaximumStretchFactor, audio.StretchFactor, 9);
            Assert.Equal(32.0, clip.LengthBeats, 9);
            track.StretchClip(clip, origin, 0.5, keepEnd: false);
            Assert.Equal(TrackViewModel.MinimumStretchFactor, audio.StretchFactor, 9);
            Assert.Equal(2.0, clip.LengthBeats, 9);
        }
    }

    /// <summary>Die Wiedergabe liest die Quelle im gedehnten Verhältnis (Marker-Abbildung und gleichmäßiger Faktor).</summary>
    [Fact]
    public void Playback_MapsBeatsWithTheStretchFactor()
    {
        AudioClipContent audio = new() { IsWarped = true, SourceTempoBeatsPerMinute = 120.0, StretchFactor = 2.0 };
        // 4 Schläge bei Quelltempo 120 wären 2 s; doppelt so lang gedehnt: nur 1 s der Quelle füllt 4 Schläge.
        Assert.Equal(1.0, ClipAudioRenderer.BeatToSourceSeconds(audio, 4.0), 9);
        Assert.Equal(4.0, ClipAudioRenderer.SourceSecondsToBeat(audio, 1.0), 9);
        Assert.Equal(2.0, audio.WarpLengthFactor(120.0), 9);
        Assert.Equal(1.0, new AudioClipContent { IsWarped = false, SourceTempoBeatsPerMinute = 90.0, StretchFactor = 2.0 }.WarpLengthFactor(120.0), 9);

        AudioClipContent plain = new() { IsWarped = true, SourceTempoBeatsPerMinute = 120.0 };
        Assert.NotEqual(
            ClipAudioRenderer.CacheKey(0.0, plain, 0.0, 4.0, TempoMap.Constant(120.0), 48_000),
            ClipAudioRenderer.CacheKey(0.0, audio, 0.0, 4.0, TempoMap.Constant(120.0), 48_000));
    }

    /// <summary>Menübefehle: halbe/doppelte Geschwindigkeit, ganze Takte, Loop-Bereich, Original – je ein Rückgängig-Schritt.</summary>
    [Fact]
    public void MenuCommands_StretchAsExpected()
    {
        (MainViewModel main, TrackViewModel track, ClipViewModel clip) = create();
        using (main)
        {
            track.SetClipStretchFactor(clip, 2.0);
            Assert.Equal(16.0, clip.LengthBeats, 9);
            track.SetClipStretchFactor(clip, 0.5);
            Assert.Equal(4.0, clip.LengthBeats, 9);

            track.StretchClipTo(clip, 7.0);
            track.FitClipToBars(clip);
            Assert.Equal(8.0, clip.LengthBeats, 9);
            Assert.Equal(1.0, clip.StretchFactor, 9);

            MainViewModel.StretchClipToRange(clip, 16.0, 32.0);
            Assert.Equal(16.0, clip.StartBeat, 9);
            Assert.Equal(16.0, clip.LengthBeats, 9);
            Assert.Equal(2.0, clip.StretchFactor, 9);

            IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> menu = main.BuildStretchMenu(clip);
            Assert.True(menu.Count >= 9);
            Assert.Contains(main.BuildClipMenu(clip), entry => entry.HasChildren && entry.Children.Count == menu.Count);

            main.UndoCommand.Execute(null);
            Assert.Equal(100.0, ourClip(main).StartBeat, 9);
        }
    }

    /// <summary>Taktlängen: Zweierpotenzen bis 8 Takte, darüber ganze Takte.</summary>
    [Theory]
    [InlineData(7.0, 8.0)]
    [InlineData(3.0, 4.0)]
    [InlineData(13.0, 16.0)]
    [InlineData(1.0, 4.0)]
    [InlineData(41.0, 40.0)]
    public void FittedBarLength_RoundsToMusicalLengths(double lengthBeats, double expected)
        => Assert.Equal(expected, TrackViewModel.FittedBarLength(lengthBeats, 4.0), 9);

    /// <summary>Tempo-Erkennung: die Lesart nahe am Projekttempo (halbes/doppeltes Tempo wird korrigiert).</summary>
    [Theory]
    [InlineData(60.0, 120.0, 120.0)]
    [InlineData(188.0, 100.0, 94.0)]
    [InlineData(126.0, 120.0, 126.0)]
    public void ChooseTempoNear_PicksTheReadingNearTheProjectTempo(double detected, double project, double expected)
        => Assert.Equal(expected, AudioClipEditorViewModel.ChooseTempoNear(detected, project), 9);

    /// <summary>Inspector: Prozent eingeben dehnt; Original setzt zurück.</summary>
    [Fact]
    public void Inspector_PercentAndReset()
    {
        (MainViewModel main, TrackViewModel _, ClipViewModel clip) = create();
        using (main)
        {
            AudioClipEditorViewModel editor = new(clip, new AudioRecoveryTests.KeyEchoLocalization(), _ => { });
            editor.StretchPercent = 150.0;
            Assert.Equal(12.0, clip.LengthBeats, 9);
            Assert.Equal(150.0, editor.StretchPercent, 9);
            Assert.True(editor.ResetStretchCommand.CanExecute(null));
            editor.ResetStretchCommand.Execute(null);
            Assert.Equal(8.0, clip.LengthBeats, 9);
            Assert.False(editor.IsStretched);
            editor.StretchPercent = 300.0;
            Assert.True(editor.IsStretchExtreme);
        }
    }

    /// <summary>Der Dehnfaktor wird gespeichert; ältere Projekte ohne ihn gelten als ×1.</summary>
    [Fact]
    public void StretchFactor_IsSavedAndDefaultsToOne()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { Name = "Audio", Clips = [new MidiClipDefinition { LengthBeats = 4, Audio = new AudioClipContent { IsWarped = true, SourceTempoBeatsPerMinute = 120, StretchFactor = 1.5 } }] });
        string json = ProjectSerializer.ToJson(project);
        Assert.False(json.Contains("ffectiveSourceTempo", StringComparison.Ordinal));
        Assert.Equal(1.5, ProjectSerializer.FromJson(json).Tracks[0].Clips[0].Audio!.StretchFactor, 9);
        Assert.Equal(1.0, ProjectSerializer.FromJson(json.Replace("\"stretchFactor\": 1.5,", string.Empty, StringComparison.Ordinal)).Tracks[0].Clips[0].Audio!.StretchFactor, 9);
    }

    private static ClipViewModel ourClip(MainViewModel main)
        => main.Tracks[0].Clips.Single(clip => clip.Definition.Audio?.Takes.FirstOrDefault()?.FilePath == "x.wav");

    private static (MainViewModel Main, TrackViewModel Track, ClipViewModel Clip) create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        ClipViewModel clip = track.AddClip(new MidiClipDefinition
        {
            StartBeat = 100.0,
            LengthBeats = 8.0,
            Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = "x.wav" }] },
        }, "Edit_CreateClip");
        return (main, track, clip);
    }
}
