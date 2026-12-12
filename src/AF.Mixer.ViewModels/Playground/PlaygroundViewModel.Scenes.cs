using System.Globalization;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Szenen (Szenen-Pfad, gleitende Übergänge, Weiterschalten), Start-Band und Bibliothek.</summary>
public sealed partial class PlaygroundViewModel
{
    // Laufender Übergang: Ausgangs- und Ziellage je Körper, Anfang und Ende in Schlägen.
    private readonly Dictionary<Guid, (double Pan, double Depth, double Volume, double TargetPan, double TargetDepth, double TargetVolume)> _morph = [];
    private double _morphStartBeat = double.NaN;
    private double _morphEndBeat = double.NaN;
    private double _morphEnergyFrom;
    private double _morphEnergyTo;
    private int _pendingSceneIndex = -1;
    private double _sceneStartBeat = double.NaN;

    private void RebuildScenes()
    {
        Scenes.Clear();
        for (int index = 0; index < _definition.Scenes.Count; index++)
        {
            Scenes.Add(new PlaygroundSceneViewModel(_definition.Scenes[index], index));
        }

        RefreshSceneMarks();
    }

    private void RefreshSceneMarks()
    {
        CultureInfo culture = _localization.CurrentCulture;
        foreach (PlaygroundSceneViewModel scene in Scenes)
        {
            bool isCurrent = scene.Index == _definition.CurrentSceneIndex;
            bool isNext = scene.Index == _pendingSceneIndex;
            scene.IsCurrent = isCurrent;
            scene.IsNext = isNext;
            scene.HintText = isNext ? string.Format(culture, _localization[TransitionBars == 1 ? "Play_SceneInOneBar" : "Play_SceneInBars"], Math.Max(1, TransitionBars))
                : isCurrent ? _localization["Play_ScenePlaying"]
                : scene.Definition.AdvanceAfterBars > 0 ? string.Format(culture, _localization["Play_SceneAdvance"], scene.Definition.AdvanceAfterBars)
                : string.Empty;
        }
    }

    /// <summary>Merkt den aktuellen Stand als neue Szene (eingeschaltete Plätze, Energie, Lage der Körper).</summary>
    public void SaveScene()
    {
        PlaygroundSceneDefinition scene = new()
        {
            Name = string.Format(_localization.CurrentCulture, _localization["Play_SceneName"], _definition.Scenes.Count + 1),
            Energy = _definition.Energy,
        };
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            for (int slotIndex = 0; slotIndex < body.Definition.Slots.Count; slotIndex++)
            {
                if (body.Definition.Slots[slotIndex].IsActive)
                {
                    scene.ActiveSlots.Add(new PlaygroundSceneSlot(body.Identifier, slotIndex));
                }
            }

            scene.Placements.Add(new PlaygroundScenePlacement(body.Identifier, body.Pan, body.Depth, body.Volume));
        }

        _definition.Scenes.Add(scene);
        _definition.CurrentSceneIndex = _definition.Scenes.Count - 1;
        RebuildScenes();
        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SceneSaved"], scene.Name));
        MarkChanged();
    }

    /// <summary>Startet die nächste Szene (Enter).</summary>
    public void NextScene()
    {
        if (_definition.Scenes.Count > 0)
        {
            StartScene((_definition.CurrentSceneIndex + 1) % _definition.Scenes.Count);
        }
    }

    /// <summary>
    /// Startet eine Szene: Plätze wechseln am nächsten Einsatzpunkt, Lage und Energie gleiten über die eingestellten
    /// Takte zur Szene.
    /// </summary>
    public void StartScene(int index)
    {
        if ((uint)index >= (uint)_definition.Scenes.Count)
        {
            return;
        }

        PlaygroundSceneDefinition scene = _definition.Scenes[index];
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            for (int slotIndex = 0; slotIndex < body.Definition.Slots.Count; slotIndex++)
            {
                body.Definition.Slots[slotIndex].IsActive = scene.ActiveSlots.Contains(new PlaygroundSceneSlot(body.Identifier, slotIndex));
            }

            foreach (PlaygroundSlotViewModel slot in body.Slots)
            {
                slot.RefreshTexts(_localization);
            }
        }

        double beat = _attachedEngine?.Playground.CurrentBeat ?? 0.0;
        double start = PlaygroundEngine.NextLaunchBeat(beat, PlaygroundLaunchMode.NextBar, null);
        _morph.Clear();
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            PlaygroundScenePlacement? placement = scene.Placements.FirstOrDefault(candidate => candidate.BodyIdentifier == body.Identifier);
            if (placement is not null)
            {
                _morph[body.Identifier] = (body.Pan, body.Depth, body.Volume, placement.Pan, placement.Depth, placement.Volume);
            }
        }

        _morphStartBeat = start;
        _morphEndBeat = start + (Math.Max(0, TransitionBars) * PlaygroundEngine.BeatsPerBar);
        _morphEnergyFrom = _definition.Energy;
        _morphEnergyTo = scene.Energy;
        _pendingSceneIndex = index;
        _sceneStartBeat = start;

        // Plätze wechseln am nächsten Takt; die Energie der Szene gilt für die Auswahl der Plätze sofort.
        _definition.Energy = scene.Energy;
        OnPropertyChanged(nameof(Energy));
        OnPropertyChanged(nameof(EnergyPercent));
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            PushMask(body);
        }

        if (TransitionBars == 0)
        {
            finishMorph();
        }

        RefreshSceneMarks();
        MarkChanged();
    }

    // Übergang und automatisches Weiterschalten (bei jedem Bild).
    private void RefreshScenes(double beat)
    {
        if (!double.IsNaN(_morphStartBeat))
        {
            double length = _morphEndBeat - _morphStartBeat;
            double progress = length <= 0 ? 1.0 : Math.Clamp((beat - _morphStartBeat) / length, 0.0, 1.0);
            if (beat >= _morphStartBeat && _pendingSceneIndex >= 0 && _definition.CurrentSceneIndex != _pendingSceneIndex)
            {
                _definition.CurrentSceneIndex = _pendingSceneIndex;
                RefreshSceneMarks();
            }

            if (beat >= _morphStartBeat)
            {
                double eased = progress * progress * (3.0 - (2.0 * progress));
                foreach (PlaygroundBodyViewModel body in Bodies)
                {
                    if (_morph.TryGetValue(body.Identifier, out var morph))
                    {
                        body.SetPlacementSilently(
                            morph.Pan + ((morph.TargetPan - morph.Pan) * eased),
                            morph.Depth + ((morph.TargetDepth - morph.Depth) * eased),
                            morph.Volume + ((morph.TargetVolume - morph.Volume) * eased));
                    }
                }
            }

            if (progress >= 1.0 && beat >= _morphStartBeat)
            {
                finishMorph();
            }
        }

        if (_definition.CurrentSceneIndex >= 0 && _definition.CurrentSceneIndex < _definition.Scenes.Count && _pendingSceneIndex < 0
            && _definition.Scenes[_definition.CurrentSceneIndex].AdvanceAfterBars is > 0 and int bars
            && !double.IsNaN(_sceneStartBeat) && beat >= _sceneStartBeat + ((bars - 0.25) * PlaygroundEngine.BeatsPerBar))
        {
            _sceneStartBeat = double.NaN;
            NextScene();
        }
    }

    private void finishMorph()
    {
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            if (_morph.TryGetValue(body.Identifier, out var morph))
            {
                body.SetPlacementSilently(morph.TargetPan, morph.TargetDepth, morph.TargetVolume);
            }
        }

        _morph.Clear();
        _morphStartBeat = double.NaN;
        _morphEndBeat = double.NaN;
        if (_pendingSceneIndex >= 0)
        {
            _definition.CurrentSceneIndex = _pendingSceneIndex;
            _pendingSceneIndex = -1;
        }

        RefreshSceneMarks();
    }

    // ===== Start-Band =====

    private void CreateStarterSet()
    {
        _isLoading = true;
        try
        {
            (InstrumentKind Kind, string LoopIdentifier, string Name, double Pan, double Depth, string? SecondLoop)[] band =
            [
                (InstrumentKind.Pads, "pads.pop-dance", "Play_Starter_Drums", -0.45, 0.35, "perc.shaker-16"),
                (InstrumentKind.MonoSynth, "mono.bass-pop", "Play_Starter_Bass", -0.05, 0.25, null),
                (InstrumentKind.Keys, "keys.pop-ballad", "Play_Starter_Chords", 0.4, 0.45, null),
                (InstrumentKind.Poly, "poly.pad-warm-strings", "Play_Starter_Pad", 0.05, 0.85, null),
            ];
            foreach ((InstrumentKind kind, string loopIdentifier, string nameKey, double pan, double depth, string? secondLoop) in band)
            {
                GeneratedLoopDefinition? loop = LoopLibrary.Find(loopIdentifier);
                PlaygroundBodyViewModel? body = AddBody(kind, loop?.PresetIdentifier);
                if (body is null)
                {
                    continue;
                }

                body.Name = _localization[nameKey];
                body.SetPlacementSilently(pan, depth, body.Volume);
                if (loop is not null)
                {
                    FillSlotFromFactory(body.Definition.Slots[0], loop);
                }

                if (secondLoop is not null && LoopLibrary.Find(secondLoop) is { } second)
                {
                    FillSlotFromFactory(body.Definition.Slots[1], second);
                    body.Definition.Slots[1].EnergyThreshold = 0.4;
                }

                foreach (PlaygroundSlotViewModel slot in body.Slots)
                {
                    slot.RefreshTexts(_localization);
                }

                PushPatterns(body);
            }

            // Zwei Szenen: ruhiger Anfang (Akkorde und Fläche), dann alle.
            PlaygroundSceneDefinition intro = new() { Name = _localization["Play_Starter_SceneIntro"], Energy = 0.3 };
            PlaygroundSceneDefinition groove = new() { Name = _localization["Play_Starter_SceneGroove"], Energy = 0.6 };
            foreach (PlaygroundBodyViewModel body in Bodies)
            {
                intro.Placements.Add(new PlaygroundScenePlacement(body.Identifier, body.Pan, Math.Min(1.0, body.Depth + 0.2), body.Volume));
                groove.Placements.Add(new PlaygroundScenePlacement(body.Identifier, body.Pan, body.Depth, body.Volume));
                if (body.Kind is InstrumentKind.Keys or InstrumentKind.Poly)
                {
                    intro.ActiveSlots.Add(new PlaygroundSceneSlot(body.Identifier, 0));
                }

                groove.ActiveSlots.Add(new PlaygroundSceneSlot(body.Identifier, 0));
                if (body.Definition.Slots[1].HasLoop)
                {
                    groove.ActiveSlots.Add(new PlaygroundSceneSlot(body.Identifier, 1));
                }
            }

            _definition.Scenes.Add(intro);
            _definition.Scenes.Add(groove);
            _definition.CurrentSceneIndex = -1;
            RebuildScenes();
            SelectedBody = Bodies.FirstOrDefault(body => body.Kind == InstrumentKind.MonoSynth) ?? Bodies.FirstOrDefault();
        }
        finally
        {
            _isLoading = false;
        }

        MarkChanged();
    }

    // ===== Bibliothek =====

    /// <summary>Werks-Loops, die zu einem Instrument passen (Kategorien nach Art des Instruments).</summary>
    internal static IEnumerable<GeneratedLoopDefinition> FactoryLoopsFor(InstrumentKind kind, bool isBass)
    {
        LoopCategory[] categories = kind switch
        {
            InstrumentKind.Pads or InstrumentKind.DrumMachine => [LoopCategory.Drums, LoopCategory.Percussion],
            InstrumentKind.MonoSynth => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Leads] : [LoopCategory.Leads, LoopCategory.Sequences, LoopCategory.Bass],
            InstrumentKind.Keys => [LoopCategory.Keys],
            InstrumentKind.Organ => [LoopCategory.Organ, LoopCategory.Keys],
            InstrumentKind.Poly or InstrumentKind.Wavetable or InstrumentKind.FmSynth or InstrumentKind.Supersaw => [LoopCategory.Pads, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Keys, LoopCategory.Bass],
            _ => [LoopCategory.Keys, LoopCategory.Leads],
        };
        return LoopLibrary.All
            .Where(loop => loop.SourceFilePath is null && categories.Contains(loop.Category))
            .OrderBy(loop => Array.IndexOf(categories, loop.Category))
            .ThenBy(loop => loop.InstrumentKind == kind ? 0 : 1);
    }

    // Erste Schleife für ein neues Instrument: dasselbe Instrument und, wenn möglich, dasselbe Preset.
    private static GeneratedLoopDefinition? StarterLoopFor(InstrumentKind kind, string presetIdentifier)
    {
        List<GeneratedLoopDefinition> candidates = [.. FactoryLoopsFor(kind, presetIdentifier.Contains("bass", StringComparison.OrdinalIgnoreCase))];
        return candidates.FirstOrDefault(loop => loop.PresetIdentifier == presetIdentifier)
            ?? candidates.FirstOrDefault(loop => loop.InstrumentKind == kind)
            ?? candidates.FirstOrDefault();
    }

    /// <summary>Füllt einen Platz mit einem Werks-Loop in der Tonart des Projekts.</summary>
    internal void FillSlotFromFactory(PlaygroundSlotDefinition slot, GeneratedLoopDefinition loop)
    {
        slot.Notes = [.. loop.CreateNotes(KeyRoot, _keyIsMinor).Select(note => note.Clone())];
        slot.Bars = Math.Clamp(loop.Bars, 1, 8);
        slot.Name = loop.Name.ForCulture(_localization.CurrentCulture);
        slot.Source = PlaygroundSlotSource.Library;
        slot.CreatedAt = default;
        slot.Swing = Math.Clamp((loop.SwingPercent - 50.0) / 50.0, 0.0, 0.5);
        slot.FollowsChords = false;
        slot.IsMuted = false;
    }

    private void RebuildLibrary()
    {
        LibraryItems.Clear();
        if (SelectedBody is not { } body)
        {
            return;
        }

        CultureInfo culture = _localization.CurrentCulture;
        if (IsLibraryShowingMyLoops)
        {
            foreach (PlaygroundLoopFile loop in PlaygroundLoopStore.LoadAll())
            {
                string meta = string.Format(culture, _localization[loop.Slot.Bars == 1 ? "Play_OneBar" : "Play_Bars"], loop.Slot.Bars);
                LibraryItems.Add(new PlaygroundLibraryItemViewModel(loop.Name, meta, loop.InstrumentKind == body.Kind, null, loop, PreviewOf(loop.Slot.Notes)));
            }

            return;
        }

        foreach (GeneratedLoopDefinition loop in FactoryLoopsFor(body.Kind, body.IsBass).Take(60))
        {
            string meta = string.Format(culture, _localization[loop.Bars == 1 ? "Play_OneBar" : "Play_Bars"], loop.Bars) + " · " + _localization["Loops_Genre" + loop.Genre];
            LibraryItems.Add(new PlaygroundLibraryItemViewModel(loop.Name.ForCulture(culture), meta, loop.InstrumentKind == body.Kind, loop, null, PreviewOf(loop.CreateNotes(KeyRoot, _keyIsMinor))));
        }
    }

    private static bool[] PreviewOf(IReadOnlyList<NoteDefinition> notes)
    {
        bool[] steps = new bool[16];
        foreach (NoteDefinition note in notes)
        {
            int step = (int)Math.Floor(note.StartBeat / 0.25);
            if ((uint)step < 16u)
            {
                steps[step] = true;
            }
        }

        return steps;
    }

    /// <summary>
    /// Legt einen Eintrag der Bibliothek in einen Platz: in den angegebenen, sonst in den Platz im Sequenz-Editor,
    /// wenn er leer ist, sonst in den ersten freien.
    /// </summary>
    public void AssignLibraryItem(PlaygroundLibraryItemViewModel? item, PlaygroundSlotViewModel? target)
    {
        if (item is null || SelectedBody is not { } body)
        {
            return;
        }

        PlaygroundSlotViewModel? slot = target
            ?? (Sequence.Slot is { IsEmpty: true } editing && ReferenceEquals(editing.Body, body) ? editing : null)
            ?? FirstEmptySlot(body);
        if (slot is null)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return;
        }

        if (item.FactoryLoop is { } factory)
        {
            FillSlotFromFactory(slot.Definition, factory);
        }
        else if (item.MyLoop is { } mine)
        {
            PlaygroundSlotDefinition copy = mine.Slot.Clone();
            int shift = body.IsDrumKit || mine.InstrumentKind.IsDrumKit() ? 0 : (((KeyRoot - mine.KeyRootPitchClass) % 12) + 12) % 12;
            shift = shift > 6 ? shift - 12 : shift;
            foreach (NoteDefinition note in copy.Notes)
            {
                note.NoteNumber = Math.Clamp(note.NoteNumber + shift, 0, 127);
            }

            slot.Definition.Notes = copy.Notes;
            slot.Definition.Bars = copy.Bars;
            slot.Definition.Name = mine.Name;
            slot.Definition.Swing = copy.Swing;
            slot.Definition.FollowsChords = copy.FollowsChords;
            slot.Definition.Source = PlaygroundSlotSource.MyLoops;
            slot.Definition.CreatedAt = default;
        }

        SlotContentChanged(slot);
        if (ReferenceEquals(Sequence.Slot, slot))
        {
            Sequence.Reload();
        }

        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_LoopPlaced"], slot.Definition.Name, slot.Index + 1));
    }

    /// <summary>Sichert einen Platz in „Meine Schleifen“ (für alle Projekte).</summary>
    public void SaveToMyLoops(PlaygroundSlotViewModel? slot)
    {
        slot ??= Sequence.Slot;
        if (slot is null || !slot.HasLoop)
        {
            return;
        }

        try
        {
            PlaygroundLoopStore.Save(new PlaygroundLoopFile
            {
                Name = slot.Definition.Name,
                InstrumentKind = slot.Body.Kind,
                KeyRootPitchClass = KeyRoot,
                KeyIsMinor = _keyIsMinor,
                Slot = slot.Definition.Clone(),
            });
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SavedToMyLoops"], slot.Definition.Name));
            if (IsLibraryShowingMyLoops)
            {
                RebuildLibrary();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SaveFailed"], exception.Message));
        }
    }
}
