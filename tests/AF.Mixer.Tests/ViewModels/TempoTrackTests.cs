using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Tempo;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Tempospur und Taktartwechsel: Bearbeiten, Rückgängig, Anbindung ans Hauptfenster.</summary>
public sealed class TempoTrackTests
{
    [Fact]
    public void AddPoint_InsertsAJumpWithTheCurrentTempoAndShowsTheTrack()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, Counter changed) = Create(100.0);
        Assert.False(tempoTrack.IsVisible);

        tempoTrack.AddPoint(8.0);

        TempoChangeDefinition change = Assert.Single(project.TempoChanges);
        Assert.Equal(8.0, change.Beat);
        Assert.Equal(100.0, change.BeatsPerMinute);
        Assert.False(change.IsRamp);
        Assert.Equal(2, tempoTrack.Points.Count);
        Assert.True(tempoTrack.HasTempoChanges);
        Assert.True(tempoTrack.IsVisible);
        Assert.True(tempoTrack.Points[1].IsSelected);
        Assert.Equal(1, changed.Count);
        Assert.True(undo.CanUndo);
    }

    [Fact]
    public void AddPoint_IgnoresTheStartAndDuplicates()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, Counter changed) = Create(120.0);

        tempoTrack.AddPoint(0.0);
        tempoTrack.AddPoint(4.0);
        tempoTrack.AddPoint(4.0);

        Assert.Single(project.TempoChanges);
        Assert.Equal(1, changed.Count);
        Assert.True(undo.CanUndo);
    }

    [Fact]
    public void MovePoint_ChangesBeatAndTempo_AndUndoRestoresIt()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, Counter changed) = Create(120.0);
        tempoTrack.AddPoint(8.0);
        TempoPointViewModel point = tempoTrack.Points[1];

        TempoTrackViewModel.PreviewPoint(point, 12.0, 90.0);
        Assert.Equal(8.0, project.TempoChanges[0].Beat);
        tempoTrack.MovePoint(point, 12.0, 90.0);

        Assert.Equal(12.0, project.TempoChanges[0].Beat);
        Assert.Equal(90.0, project.TempoChanges[0].BeatsPerMinute);
        Assert.Equal(90.0, tempoTrack.TempoMap.TempoAt(12.0));
        Assert.Equal(2, changed.Count);

        undo.Undo();
        Assert.Equal(8.0, project.TempoChanges[0].Beat);
        Assert.Equal(120.0, project.TempoChanges[0].BeatsPerMinute);
        Assert.Equal(3, changed.Count);

        undo.Redo();
        Assert.Equal(12.0, project.TempoChanges[0].Beat);
        Assert.Equal(90.0, tempoTrack.Points[1].BeatsPerMinute);
    }

    [Fact]
    public void MovingTheStartPoint_ChangesOnlyTheStartTempo()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, _, _) = Create(120.0);

        tempoTrack.MovePoint(tempoTrack.Points[0], 6.0, 133.333);

        Assert.Empty(project.TempoChanges);
        Assert.Equal(133.33, project.TempoBeatsPerMinute);
        Assert.Equal(0.0, tempoTrack.Points[0].Beat);
    }

    [Fact]
    public void ToggleRamp_AndDelete_AreUndoable()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, _) = Create(120.0);
        tempoTrack.AddPoint(4.0);
        tempoTrack.MovePoint(tempoTrack.Points[1], 4.0, 150.0);

        tempoTrack.ToggleRamp(tempoTrack.Points[1]);
        Assert.True(project.TempoChanges[0].IsRamp);
        Assert.Equal(135.0, tempoTrack.TempoMap.TempoAt(2.0), 9);

        tempoTrack.Select(tempoTrack.Points[1]);
        tempoTrack.DeleteSelected();
        Assert.Empty(project.TempoChanges);
        Assert.False(tempoTrack.HasTempoChanges);

        undo.Undo();
        Assert.True(Assert.Single(project.TempoChanges).IsRamp);
        undo.Undo();
        Assert.False(project.TempoChanges[0].IsRamp);
    }

    [Fact]
    public void StartPoint_CannotBeDeletedOrRamped()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, Counter changed) = Create(120.0);

        tempoTrack.ToggleRamp(tempoTrack.Points[0]);
        tempoTrack.DeletePoint(tempoTrack.Points[0]);

        Assert.Single(tempoTrack.Points);
        Assert.Equal(120.0, project.TempoBeatsPerMinute);
        Assert.Equal(0, changed.Count);
        Assert.False(undo.CanUndo);
    }

    [Fact]
    public void SetTempoAt_EditsThePointThatGovernsThePosition()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, _, _) = Create(120.0);
        tempoTrack.AddPoint(16.0);

        tempoTrack.SetTempoAt(4.0, 100.0);
        tempoTrack.SetTempoAt(20.0, 80.0);

        Assert.Equal(100.0, project.TempoBeatsPerMinute);
        Assert.Equal(80.0, project.TempoChanges[0].BeatsPerMinute);
    }

    [Fact]
    public void SelectedTempoText_ParsesAndRejectsValues()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, _, _) = Create(120.0);

        tempoTrack.SelectedTempoText = "95.5";
        Assert.Equal(95.5, project.TempoBeatsPerMinute);
        tempoTrack.SelectedTempoText = "900";
        tempoTrack.SelectedTempoText = "abc";
        Assert.Equal(95.5, project.TempoBeatsPerMinute);
        Assert.Equal("95.5", tempoTrack.SelectedTempoText);

        tempoTrack.AddPoint(8.0);
        tempoTrack.SelectedTempoText = "140 BPM";
        Assert.Equal(140.0, project.TempoChanges[0].BeatsPerMinute);
        Assert.Equal("003.1.1", tempoTrack.SelectedPositionText);
    }

    [Fact]
    public void SetTimeSignature_AddsChangesAndChangesTheStart()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, UndoHistory undo, Counter changed) = Create(120.0);

        tempoTrack.SetTimeSignature(2, 3, 4);
        TimeSignatureChangeDefinition signature = Assert.Single(project.TimeSignatureChanges);
        Assert.Equal((2, 3, 4), (signature.Bar, signature.Numerator, signature.Denominator));
        Assert.Equal(11.0, tempoTrack.MeterMap.BarStartBeat(3), 9);
        Assert.True(tempoTrack.HasTimeSignatureChangeAt(2));
        Assert.Equal("3/4", Assert.Single(tempoTrack.TimeSignatureMarkers).Text);

        tempoTrack.SetTimeSignature(0, 6, 8);
        Assert.Equal(6, project.TimeSignatureNumerator);
        Assert.Equal(8, project.TimeSignatureDenominator);
        Assert.Equal(3, tempoTrack.MeterMap.StartBeatsPerBar);

        tempoTrack.RemoveTimeSignature(2);
        Assert.Empty(project.TimeSignatureChanges);
        Assert.Equal(3, changed.Count);

        undo.Undo();
        undo.Undo();
        Assert.Equal(4, project.TimeSignatureNumerator);
        Assert.Single(project.TimeSignatureChanges);
    }

    [Fact]
    public void Menus_OfferTheEditingActions()
    {
        (TempoTrackViewModel tempoTrack, ProjectDocument project, _, _) = Create(120.0);
        tempoTrack.AddPoint(8.0);

        IReadOnlyList<MenuEntryViewModel> pointMenu = tempoTrack.PointMenu(tempoTrack.Points[1]);
        Assert.Contains(pointMenu, entry => entry.Title == "Tempo_Ramp");
        Assert.Contains(pointMenu, entry => entry.Title == "Tempo_DeleteChange");
        Assert.DoesNotContain(tempoTrack.PointMenu(tempoTrack.Points[0]), entry => entry.Title == "Tempo_DeleteChange");

        pointMenu.Single(entry => entry.Title == "Tempo_Double").Command!.Execute(null);
        Assert.Equal(240.0, project.TempoChanges[0].BeatsPerMinute);

        IReadOnlyList<MenuEntryViewModel> laneMenu = tempoTrack.LaneMenu(13.1);
        laneMenu.Single(entry => entry.Title == "Tempo_AddChangeHere").Command!.Execute(null);
        Assert.Contains(project.TempoChanges, change => change.Beat == 13.0);
        laneMenu.Single(entry => entry.Title == "Tempo_AddChangeAtBar").Command!.Execute(null);
        Assert.Contains(project.TempoChanges, change => change.Beat == 16.0);
    }

    [Fact]
    public void PointLabel_MarksRamps()
    {
        (TempoTrackViewModel tempoTrack, _, _, _) = Create(120.0);
        tempoTrack.AddPoint(4.0);
        tempoTrack.ToggleRamp(tempoTrack.Points[1]);

        Assert.Equal("120 BPM", tempoTrack.PointLabel(tempoTrack.Points[0]));
        Assert.Equal("↗ 120 BPM", tempoTrack.PointLabel(tempoTrack.Points[1]));
    }

    [Fact]
    public void MainViewModel_FollowsTheTempoTrack()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.Same(main.TempoTrack, main.Arrangement.TempoTrack!);

        main.TempoTrack.SetTempoAt(0.0, 100.0);
        Assert.Equal("100", main.TempoText);
        Assert.Equal(100.0, main.CurrentTempo);

        main.TempoTrack.AddPoint(16.0);
        main.ChangeTempo(90.0);
        Assert.Equal(90.0, main.TempoTrack.Points[0].BeatsPerMinute);
        Assert.Equal(90.0, main.TempoTrack.TempoMap.TempoAt(0.0));
    }

    [Fact]
    public void MainViewModel_ChangeTimeSignature_IsUndoableAndUpdatesTheGrid()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        int before = main.Arrangement.BeatsPerBar;

        main.ChangeTimeSignature(3, 4);
        Assert.Equal("3/4", main.TimeSignatureText);
        Assert.Equal(3, main.Arrangement.BeatsPerBar);
        Assert.Equal(3, main.Arrangement.Meter.Segments[0].Numerator);

        main.UndoCommand.Execute(null);
        Assert.Equal(before, main.Arrangement.BeatsPerBar);
        Assert.Equal("4/4", main.TimeSignatureText);
    }

    [Fact]
    public void MainViewModel_RulerMenu_OffersTimeSignatureAndTempo()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());

        IReadOnlyList<MenuEntryViewModel> entries = main.BuildSectionMenu(9.0);

        MenuEntryViewModel signatureMenu = entries.Single(entry => entry.Title == "Tempo_TimeSignatureFromBar");
        signatureMenu.Children.Single(entry => entry.Title == "7/8").Command!.Execute(null);
        TimeSignatureChangeDefinition change = Assert.Single(main.TempoTrack.MeterMap.Segments.Skip(1).Select(segment => new TimeSignatureChangeDefinition { Bar = segment.StartBar, Numerator = segment.Numerator, Denominator = segment.Denominator }));
        Assert.Equal((2, 7, 8), (change.Bar, change.Numerator, change.Denominator));

        entries.Single(entry => entry.Title == "Tempo_AddChangeAtBar").Command!.Execute(null);
        Assert.Equal(8.0, main.TempoTrack.Points[1].Beat);
    }

    private static (TempoTrackViewModel TempoTrack, ProjectDocument Project, UndoHistory Undo, Counter Changed) Create(double tempo)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = tempo };
        UndoHistory undo = new();
        Counter changed = new();
        TempoTrackViewModel tempoTrack = new(() => project, undo, () => changed.Count++, new AudioRecoveryTests.KeyEchoLocalization());
        tempoTrack.Reload();
        return (tempoTrack, project, undo, changed);
    }

    private sealed class Counter
    {
        public int Count { get; set; }
    }
}
