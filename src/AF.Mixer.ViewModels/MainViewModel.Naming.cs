using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Spuren umbenennen und einfärben; Song-Abschnitte im Lineal setzen, bearbeiten und löschen.</summary>
public sealed partial class MainViewModel
{
    private static readonly int[] SectionLengthBars = [1, 2, 4, 8, 12, 16];

    /// <summary>Arten von Song-Abschnitten in Menü-Reihenfolge (Schlüssel wie <see cref="SongSection.KindKey"/>).</summary>
    public static IReadOnlyList<string> SectionKinds { get; } = ["intro", "verse", "prechorus", "chorus", "bridge", "breakdown", "drop", "outro", "section"];

    /// <summary>Übliche Farbe einer Abschnittsart.</summary>
    public static string DefaultSectionColor(string kindKey) => kindKey switch
    {
        "verse" => "track-blue",
        "prechorus" => "track-teal",
        "chorus" => "track-orange",
        "bridge" => "track-violet",
        "breakdown" => "track-teal",
        "drop" => "track-red",
        _ => "track-grey",
    };

    /// <summary>Benennt eine Spur um (leer = keine Änderung; rückgängig zu machen).</summary>
    public void RenameTrack(TrackViewModel track, string name)
    {
        ArgumentNullException.ThrowIfNull(track);
        string trimmed = (name ?? string.Empty).Trim();
        string previous = track.Runtime.Definition.Name;
        if (trimmed.Length == 0 || string.Equals(trimmed, previous, StringComparison.Ordinal))
        {
            return;
        }

        Guid identifier = track.Runtime.Definition.Identifier;
        void Apply(string value) => ChangeTrackAppearance(identifier, definition => definition.Name = value);
        Apply(trimmed);
        UndoHistory.Record(new DelegateEdit(() => Apply(previous), () => Apply(trimmed), "Edit_RenameTrack"));
    }

    /// <summary>Setzt die Farbe einer Spur (rückgängig zu machen).</summary>
    public void SetTrackColor(TrackViewModel track, string colorToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        string previous = track.Runtime.Definition.ColorToken;
        if (string.IsNullOrEmpty(colorToken) || string.Equals(colorToken, previous, StringComparison.Ordinal))
        {
            return;
        }

        Guid identifier = track.Runtime.Definition.Identifier;
        void Apply(string value) => ChangeTrackAppearance(identifier, definition => definition.ColorToken = value);
        Apply(colorToken);
        UndoHistory.Record(new DelegateEdit(() => Apply(previous), () => Apply(colorToken), "Edit_TrackColor"));
    }

    private void ChangeTrackAppearance(Guid identifier, Action<TrackDefinition> change)
    {
        TrackViewModel? track = Tracks.FirstOrDefault(candidate => candidate.Runtime.Definition.Identifier == identifier);
        if (track is null)
        {
            return;
        }

        change(track.Runtime.Definition);
        track.NotifyAppearanceChanged();
        ClipLauncher.RefreshTrackAppearance(track);
        PianoRoll.NotifyTrackAppearanceChanged(track);
    }

    // Menüeinträge „Umbenennen“ und „Farbe“ im Spurkopf.
    private IEnumerable<MenuEntryViewModel> TrackAppearanceMenuEntries(TrackViewModel track) =>
    [
        MenuEntryViewModel.Item(_localizationService["Track_Rename"], track.BeginRenameCommand),
        MenuEntryViewModel.DynamicSubmenu(_localizationService["Menu_Color"],
            () => TrackColorPalette.Menu(_localizationService, track.Runtime.Definition.ColorToken, token => SetTrackColor(track, token))),
    ];

    /// <summary>
    /// Menü des Lineals an einer Stelle: auf einem Abschnitt umbenennen, Art, Farbe, Länge, löschen;
    /// daneben einen Abschnitt einfügen (auch aus dem Loop-Bereich).
    /// </summary>
    public IReadOnlyList<MenuEntryViewModel> BuildSectionMenu(double beat)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        int beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
        List<MenuEntryViewModel> entries = [];
        int sectionIndex = SectionIndexAt(beat);
        if (sectionIndex >= 0)
        {
            SongSection section = _project.Sections[sectionIndex];
            entries.Add(MenuEntryViewModel.Item(_localizationService["Section_Rename"], new RelayCommand(() => RenameSectionAt(beat))));
            entries.Add(MenuEntryViewModel.Action(_localizationService["Section_Loop"], new RelayCommand(
                () => SetLoopRange(section.StartBeat, section.StartBeat + section.LengthBeats)), string.Empty, "Help_SectionLoop"));
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Section_Kind"], [.. SectionKinds.Select(kind => MenuEntryViewModel.Item(
                _localizationService["Section_" + kind],
                new RelayCommand(() => SetSectionKind(sectionIndex, kind)),
                section.KindKey == kind && section.CustomName.Length == 0))]));
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Menu_Color"],
                TrackColorPalette.Menu(_localizationService, section.ColorToken, token => EditSections("Edit_SectionColor", sections => sections[sectionIndex].ColorToken = token))));
            int currentBars = (int)Math.Round(section.LengthBeats / beatsPerBar);
            List<MenuEntryViewModel> lengths = [.. SectionLengthBars.Select(bars => MenuEntryViewModel.Item(
                string.Format(culture, _localizationService["Section_LengthBars"], bars),
                new RelayCommand(() => SetSectionRange(sectionIndex, section.StartBeat, bars * beatsPerBar)),
                bars == currentBars))];
            if (_project.LoopEndBeat - _project.LoopStartBeat > 1e-6)
            {
                lengths.Add(MenuEntryViewModel.Separator());
                lengths.Add(MenuEntryViewModel.Item(_localizationService["Section_FitToLoop"], new RelayCommand(() =>
                    SetSectionRange(sectionIndex, _project.LoopStartBeat, _project.LoopEndBeat - _project.LoopStartBeat))));
            }

            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Section_Length"], lengths));
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(_localizationService["Section_Delete"], new RelayCommand(() =>
                EditSections("Edit_DeleteSection", sections => sections.RemoveAt(sectionIndex)))));
            entries.Add(MenuEntryViewModel.Separator());
            entries.AddRange(BuildTempoMenuEntries(beat));
            return entries;
        }

        double start = Math.Max(0.0, Math.Floor(beat / beatsPerBar) * beatsPerBar);
        double nextStart = _project.Sections.Where(candidate => candidate.StartBeat > start + 1e-6).Select(candidate => candidate.StartBeat).DefaultIfEmpty(double.MaxValue).Min();
        double length = Math.Min(8 * beatsPerBar, nextStart - start);
        if (length >= beatsPerBar - 1e-6)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Section_Add"], [.. SectionKinds.Select(kind => MenuEntryViewModel.Item(
                _localizationService["Section_" + kind],
                new RelayCommand(() => AddSection(kind, start, length))))]));
        }

        if (_project.LoopEndBeat - _project.LoopStartBeat > 1e-6)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Section_AddFromLoop"], [.. SectionKinds.Select(kind => MenuEntryViewModel.Item(
                _localizationService["Section_" + kind],
                new RelayCommand(() => AddSection(kind, _project.LoopStartBeat, _project.LoopEndBeat - _project.LoopStartBeat))))]));
        }

        if (entries.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
        }

        entries.AddRange(BuildTempoMenuEntries(beat));
        return entries;
    }

    /// <summary>Abschnitt an einer Stelle umbenennen (Doppelklick im Lineal); leerer Name = Name der Art.</summary>
    public void RenameSectionAt(double beat)
    {
        int sectionIndex = SectionIndexAt(beat);
        if (sectionIndex < 0)
        {
            return;
        }

        SongSection section = _project.Sections[sectionIndex];
        string currentName = section.CustomName.Length > 0 ? section.CustomName : _localizationService["Section_" + section.KindKey];
        string? newName = _dialogService.PromptText(_localizationService["Section_RenameTitle"], _localizationService["Section_RenameLabel"], currentName);
        if (newName is null)
        {
            return;
        }

        string trimmed = newName.Trim();
        string custom = trimmed == _localizationService["Section_" + section.KindKey] ? string.Empty : trimmed;
        if (custom != section.CustomName)
        {
            EditSections("Edit_RenameSection", sections => sections[sectionIndex].CustomName = custom);
        }
    }

    /// <summary>Index des Abschnitts an einer Stelle; −1, wenn dort keiner liegt.</summary>
    public int SectionIndexAt(double beat)
        => _project.Sections.FindIndex(section => beat >= section.StartBeat && beat < section.StartBeat + section.LengthBeats);

    /// <summary>Fügt einen Abschnitt ein; überlappende Nachbarn werden gekürzt (rückgängig zu machen).</summary>
    public void AddSection(string kindKey, double startBeat, double lengthBeats)
    {
        if (lengthBeats <= 1e-6)
        {
            return;
        }

        EditSections("Edit_AddSection", sections =>
        {
            SongSection added = new() { KindKey = kindKey, StartBeat = Math.Max(0.0, startBeat), LengthBeats = lengthBeats, ColorToken = DefaultSectionColor(kindKey) };
            MakeRoom(sections, added);
            sections.Add(added);
        });
    }

    private void SetSectionKind(int sectionIndex, string kindKey) => EditSections("Edit_SectionKind", sections =>
    {
        SongSection section = sections[sectionIndex];
        // Hatte der Abschnitt noch die übliche Farbe seiner Art, wechselt sie mit.
        if (section.ColorToken == DefaultSectionColor(section.KindKey))
        {
            section.ColorToken = DefaultSectionColor(kindKey);
        }

        section.KindKey = kindKey;
        section.CustomName = string.Empty;
    });

    private void SetSectionRange(int sectionIndex, double startBeat, double lengthBeats) => EditSections("Edit_SectionLength", sections =>
    {
        SongSection section = sections[sectionIndex];
        section.StartBeat = Math.Max(0.0, startBeat);
        section.LengthBeats = Math.Max(1e-3, lengthBeats);
        sections.RemoveAt(sectionIndex);
        MakeRoom(sections, section);
        sections.Add(section);
    });

    // Andere Abschnitte machen Platz: überlappende werden gekürzt, ganz verdeckte entfallen, ein umschließender wird geteilt.
    private static void MakeRoom(List<SongSection> sections, SongSection incoming)
    {
        double start = incoming.StartBeat;
        double end = incoming.StartBeat + incoming.LengthBeats;
        foreach (SongSection other in sections.ToList())
        {
            double otherStart = other.StartBeat;
            double otherEnd = other.StartBeat + other.LengthBeats;
            if (otherEnd <= start + 1e-6 || otherStart >= end - 1e-6)
            {
                continue;
            }

            if (otherStart >= start - 1e-6 && otherEnd <= end + 1e-6)
            {
                sections.Remove(other);
            }
            else if (otherStart < start && otherEnd > end)
            {
                other.LengthBeats = start - otherStart;
                sections.Add(new SongSection { KindKey = other.KindKey, CustomName = other.CustomName, ColorToken = other.ColorToken, StartBeat = end, LengthBeats = otherEnd - end });
            }
            else if (otherStart < start)
            {
                other.LengthBeats = start - otherStart;
            }
            else
            {
                other.StartBeat = end;
                other.LengthBeats = otherEnd - end;
            }
        }
    }

    // Abschnitte ändern: ein Rückgängig-Schritt mit vollständigen Kopien vorher/nachher.
    private void EditSections(string descriptionKey, Action<List<SongSection>> change)
    {
        List<SongSection> before = CloneSections(_project.Sections);
        List<SongSection> working = CloneSections(_project.Sections);
        change(working);
        working.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
        List<SongSection> after = CloneSections(working);
        void Apply(List<SongSection> sections)
        {
            _project.Sections.Clear();
            _project.Sections.AddRange(CloneSections(sections));
            Arrangement.ReloadSections(_project, _localizationService);
        }

        Apply(after);
        UndoHistory.Record(new DelegateEdit(() => Apply(before), () => Apply(after), descriptionKey));
    }

    private static List<SongSection> CloneSections(IEnumerable<SongSection> sections) => [.. sections.Select(section => new SongSection
    {
        KindKey = section.KindKey,
        CustomName = section.CustomName,
        StartBeat = section.StartBeat,
        LengthBeats = section.LengthBeats,
        ColorToken = section.ColorToken,
    })];
}
