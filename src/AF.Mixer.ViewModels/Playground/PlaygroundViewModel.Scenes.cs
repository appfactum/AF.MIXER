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

        refreshSceneMembers();
        RefreshSceneMarks();
    }

    // Besetzungsleisten aller Szenen neu bilden (nach Laden, neuem oder entferntem Körper).
    private void refreshSceneMembers()
    {
        foreach (PlaygroundSceneViewModel scene in Scenes)
        {
            List<PlaygroundSceneMember> members = new(Bodies.Count);
            foreach (PlaygroundBodyViewModel body in Bodies)
            {
                Guid identifier = body.Identifier;
                bool isPlaying = scene.Definition.ActiveSlots.Exists(slot => slot.BodyIdentifier == identifier);
                members.Add(new PlaygroundSceneMember(body.ColorResourceKey, isPlaying));
            }

            scene.Members = members;
        }
    }

    // Fortschrittsbalken der laufenden Szene; nur in Schritten von 1 % melden, damit die Oberfläche nicht bei jedem Bild neu zeichnet.
    private void refreshSceneProgress(double beat)
    {
        int currentIndex = _definition.CurrentSceneIndex;
        foreach (PlaygroundSceneViewModel scene in Scenes)
        {
            double progress = 0.0;
            // Eine gerade gestartete Szene zeigt erst ab ihrem Einsatz Fortschritt (während des Übergangs schon).
            bool hasStarted = double.IsNaN(_sceneStartBeat) || beat >= _sceneStartBeat || _pendingSceneIndex != currentIndex;
            if (scene.Index == currentIndex && hasStarted)
            {
                int advanceBars = scene.Definition.AdvanceAfterBars;
                if (advanceBars > 0 && !double.IsNaN(_sceneStartBeat) && beat >= _sceneStartBeat)
                {
                    progress = (beat - _sceneStartBeat) / (advanceBars * PlaygroundEngine.BeatsPerBar);
                }
                else
                {
                    // Ohne Weiterschalten: Stelle in der Akkordfolge (eine Runde = alle Akkorde).
                    double cycleBeats = Math.Max(1, _definition.ChordDegrees.Count) * PlaygroundEngine.BeatsPerBar;
                    progress = ((beat % cycleBeats) + cycleBeats) % cycleBeats / cycleBeats;
                }

                progress = Math.Round(Math.Clamp(progress, 0.0, 1.0), 2);
            }

            scene.Progress = progress;
        }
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
                // Gestoppte Instrumente spielen in der Szene nicht mit.
                if (body.Definition.IsRunning && body.Definition.Slots[slotIndex].IsActive)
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

            // Wer in der Szene spielt, wird gestartet; die übrigen behalten ihren Zustand (ohne Auswahl klingen sie nicht).
            if (body.Definition.Slots.Any(slot => slot.IsActive))
            {
                body.SetRunning(true);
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

        refreshSceneProgress(beat);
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
            InstrumentKind.Rack => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Leads] : [LoopCategory.Pads, LoopCategory.Leads, LoopCategory.Sequences],
            InstrumentKind.Swarm => [LoopCategory.Pads, LoopCategory.Keys],
            InstrumentKind.Materia => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Keys] : [LoopCategory.Keys, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Pads],
            InstrumentKind.Vector => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Keys] : [LoopCategory.Keys, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Pads],
            InstrumentKind.Nebula => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Keys] : [LoopCategory.Keys, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Pads],
            InstrumentKind.Prisma => isBass ? [LoopCategory.Bass, LoopCategory.Sequences, LoopCategory.Keys] : [LoopCategory.Keys, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Pads],
            InstrumentKind.Keys => [LoopCategory.Keys],
            InstrumentKind.Organ => [LoopCategory.Organ, LoopCategory.Keys],
            InstrumentKind.Poly or InstrumentKind.Wavetable or InstrumentKind.FmSynth or InstrumentKind.Supersaw => [LoopCategory.Pads, LoopCategory.Sequences, LoopCategory.Leads, LoopCategory.Keys, LoopCategory.Bass, LoopCategory.Riffs],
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

    /// <summary>
    /// True, wenn ein Loop aus dem Browser auf diesen Körper passt: ein Loop mit Noten, Schlagzeug nur auf Schlagzeug,
    /// Melodisches nur auf Melodisches, und es ist noch ein Platz frei.
    /// </summary>
    public static bool CanAcceptLoop(PlaygroundBodyViewModel? body, GeneratedLoopDefinition? loop)
        => body is not null && loop is not null && !body.Definition.IsAudio && FirstEmptySlot(body) is not null && loop.InstrumentKind.IsDrumKit() == body.IsDrumKit;

    /// <summary>
    /// Legt einen Loop aus dem Browser auf einen Körper: in den angegebenen Platz, sonst in den nächsten freien. Der
    /// Platz wird eingeschaltet (setzt am nächsten Takt ein), solange noch keine drei laufen.
    /// </summary>
    /// <returns>Der belegte Platz oder null.</returns>
    public PlaygroundSlotViewModel? DropLoop(PlaygroundBodyViewModel? body, GeneratedLoopDefinition? loop, PlaygroundSlotViewModel? target = null)
    {
        if (body is null || loop is null || body.Definition.IsAudio || loop.InstrumentKind.IsDrumKit() != body.IsDrumKit)
        {
            return null;
        }

        PlaygroundSlotViewModel? slot = target is not null && ReferenceEquals(target.Body, body) ? target : FirstEmptySlot(body);
        if (slot is null)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return null;
        }

        FillSlotFromFactory(slot.Definition, loop);
        slot.Definition.IsActive = slot.Definition.IsActive || body.Definition.Slots.Count(candidate => candidate.IsActive) < PlaygroundDefinition.MaximumActiveSlots;
        SelectedBody = body;
        SlotContentChanged(slot);
        if (ReferenceEquals(Sequence.Slot, slot))
        {
            Sequence.Reload();
        }

        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_LoopPlaced"], slot.Definition.Name, slot.Index + 1));
        return slot;
    }

    /// <summary>
    /// Legt einen Loop aus dem Browser auf den gewählten Klangkörper (Doppelklick im Browser). Ohne gewählten oder
    /// passenden Körper sagt die Statuszeile, warum nichts passiert.
    /// </summary>
    /// <returns>Der belegte Platz oder null.</returns>
    public PlaygroundSlotViewModel? DropLoopOnSelectedBody(GeneratedLoopDefinition? loop)
    {
        if (loop is null)
        {
            return null;
        }

        if (SelectedBody is not { } body)
        {
            _context.ShowStatus(_localization["Play_LoopNeedsBody"]);
            return null;
        }

        if (body.Definition.IsAudio || loop.InstrumentKind.IsDrumKit() != body.IsDrumKit)
        {
            _context.ShowStatus(_localization["Play_LoopDoesNotFit"]);
            return null;
        }

        return DropLoop(body, loop);
    }

    /// <summary>Verschiebt einen Platz auf einen anderen (mit <paramref name="isCopy"/> als Kopie); ein belegtes Ziel tauscht.</summary>
    public void MoveSlot(PlaygroundSlotViewModel? source, PlaygroundSlotViewModel? target, bool isCopy)
    {
        if (source is null || target is null || ReferenceEquals(source, target) || !ReferenceEquals(source.Body, target.Body) || !source.HasLoop)
        {
            return;
        }

        List<PlaygroundSlotDefinition> slots = source.Body.Definition.Slots;
        if (isCopy)
        {
            PlaygroundSlotDefinition copy = slots[source.Index].Clone();
            copy.Source = PlaygroundSlotSource.Copied;
            copy.IsActive = false;
            slots[target.Index] = copy;
        }
        else
        {
            (slots[source.Index], slots[target.Index]) = (slots[target.Index], slots[source.Index]);
        }

        SlotContentChanged(source);
        SlotContentChanged(target);
        Sequence.Reload();
    }

    /// <summary>Leert alle Plätze eines Körpers.</summary>
    public void ClearAllSlots(PlaygroundBodyViewModel? body)
    {
        if (body is null)
        {
            return;
        }

        foreach (PlaygroundSlotViewModel slot in body.Slots.Where(slot => slot.HasLoop).ToList())
        {
            ClearSlot(slot);
        }
    }

    /// <summary>
    /// „In Meine Loops sichern“: schreibt den Platz als MIDI-Datei in den Ordner der eigenen Loops; danach steht er im
    /// Browser unter „Eigene“ – in jedem Projekt.
    /// </summary>
    public void SaveToMyLoops(PlaygroundSlotViewModel? slot)
    {
        slot ??= Sequence.Slot;
        if (slot is null || !slot.HasLoop)
        {
            return;
        }

        PlaygroundSlotDefinition definition = slot.Definition;
        if (definition.IsAudio)
        {
            saveAudioToMyLoops(definition);
            return;
        }

        MidiClipDefinition clip = new()
        {
            Name = definition.Name,
            StartBeat = 0,
            LengthBeats = definition.LengthBeats,
            Notes = [.. definition.Notes.Select(note => note.Clone())],
            DrumLanes = definition.DrumLanes is null ? null : [.. definition.DrumLanes.Select(lane => lane.Clone())],
            DrumRows = definition.DrumRows,
        };
        DrumLanes.Settle(clip);
        try
        {
            _context.SaveLoop(slot.Body.Definition.ToSoundDefinition(), clip);
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SavedToMyLoops"], definition.Name));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SaveFailed"], exception.Message));
        }
    }
}
