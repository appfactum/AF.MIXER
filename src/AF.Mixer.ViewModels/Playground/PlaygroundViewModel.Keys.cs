namespace AF.Mixer.ViewModels.Playground;

/// <summary>
/// Spielplatz, Teil Tastatur: die ganze Bühne ist mit der Computertastatur spielbar. Die Ansicht übersetzt die Tasten in
/// neutrale Namen („Y“, „F3“, „Tab“, „PageUp“, „Enter“, „Left“, „D4“) und gibt sie hierher.
/// </summary>
public sealed partial class PlaygroundViewModel
{
    // Bild auf: der erste Druck hebt die Energie, Halten (Tastenwiederholung) baut auf, Loslassen ist der Drop.
    private bool _isPageUpHeld;

    /// <summary>
    /// Taste gedrückt. Liefert true, wenn der Spielplatz sie verwendet hat (dann löst sie kein anderes Kürzel aus).
    /// </summary>
    /// <param name="key">Neutraler Tastenname.</param>
    /// <param name="isShift">Umschalttaste gehalten.</param>
    /// <param name="isControl">Strg gehalten.</param>
    /// <param name="isRepeat">Automatische Tastenwiederholung.</param>
    public bool HandleKeyDown(string key, bool isShift, bool isControl, bool isRepeat)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (isControl)
        {
            return handleControlKey(key, isRepeat);
        }

        int surfaceIndex = surfaceIndexOf(key);
        if (surfaceIndex >= 0)
        {
            if (!isRepeat)
            {
                PlayKey(surfaceIndex, true);
            }

            return true;
        }

        if (SelectedTab == PlaygroundTab.Sequence && handleSequenceKey(key, isShift, isRepeat))
        {
            return true;
        }

        switch (key)
        {
            case "Space":
                if (!isRepeat)
                {
                    saveActiveTake();
                }

                return true;
            case "Tab":
                if (!isRepeat)
                {
                    SelectNextBody(isShift ? -1 : 1);
                }

                return true;
            case "PageUp":
                if (!isRepeat)
                {
                    _isPageUpHeld = true;
                    Energy += EnergyStep;
                }
                else if (_isPageUpHeld && !IsBuildingUp)
                {
                    SetBuildingUp(true);
                }

                return true;
            case "PageDown":
                Energy -= EnergyStep;
                return true;
            case "Enter":
                if (!isRepeat)
                {
                    NextScene();
                }

                return true;
            default:
                break;
        }

        if (key == "F9")
        {
            if (!isRepeat)
            {
                if (isShift)
                {
                    StopAll();
                }
                else
                {
                    ToggleRunning(SelectedBody);
                }
            }

            return true;
        }

        if (key.Length == 2 && key[0] == 'F' && key[1] is >= '1' and <= '8')
        {
            if (!isRepeat)
            {
                ToggleSlotOfSelectedBody(key[1] - '1', exclusive: isShift);
            }

            return true;
        }

        if (key.Length == 2 && key[0] == 'D' && key[1] is >= '1' and <= '9')
        {
            if (!isRepeat)
            {
                StartScene(key[1] - '1');
            }

            return true;
        }

        return false;
    }

    /// <summary>Taste losgelassen. Liefert true, wenn der Spielplatz sie verwendet hat.</summary>
    public bool HandleKeyUp(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        int surfaceIndex = surfaceIndexOf(key);
        if (surfaceIndex >= 0)
        {
            PlayKey(surfaceIndex, false);
            return true;
        }

        if (key == "PageUp")
        {
            _isPageUpHeld = false;
            if (IsBuildingUp)
            {
                SetBuildingUp(false);
            }

            return true;
        }

        return false;
    }

    /// <summary>Fenster verliert den Fokus: Tasten und Aufbau loslassen.</summary>
    public void ReleaseKeyboard()
    {
        ReleaseAllKeys();
        _isPageUpHeld = false;
        if (IsBuildingUp)
        {
            SetBuildingUp(false);
        }
    }

    private static int surfaceIndexOf(string key)
    {
        for (int index = 0; index < ComputerKeys.Count; index++)
        {
            if (ComputerKeys[index] == key)
            {
                return index;
            }
        }

        return -1;
    }

    private bool handleControlKey(string key, bool isRepeat)
    {
        switch (key)
        {
            case "R":
                if (!isRepeat)
                {
                    ToggleRecordingCommand.Execute(null);
                }

                return true;
            case "Z" when SelectedTab == PlaygroundTab.Sequence && Sequence.HasSlot:
                Sequence.Undo();
                return true;
            case "A" when SelectedTab == PlaygroundTab.Sequence && Sequence.PianoRoll.HasClip:
                Sequence.PianoRoll.SelectAllCommand.Execute(null);
                return true;
            case "C" or "X" or "V" when SelectedTab == PlaygroundTab.Sequence && Sequence.PianoRoll.HasClip && !Sequence.IsDrumBody:
                (key switch
                {
                    "C" => Sequence.PianoRoll.CopySelectedCommand,
                    "X" => Sequence.PianoRoll.CutSelectedCommand,
                    _ => Sequence.PianoRoll.PasteCommand,
                }).Execute(null);
                return true;
            case "D" when SelectedTab == PlaygroundTab.Sequence && Sequence.PianoRoll.HasClip:
                Sequence.PianoRoll.DuplicateSelectedCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }

    // Reiter Sequenz (Piano-Roll): Entf löscht die Auswahl, Pfeil hoch/runter transponiert (mit Umschalt um eine Oktave).
    private bool handleSequenceKey(string key, bool isShift, bool isRepeat)
    {
        PianoRollViewModel pianoRoll = Sequence.PianoRoll;
        if (!pianoRoll.HasClip)
        {
            return false;
        }

        switch (key)
        {
            case "Delete" or "Back":
                if (!isRepeat)
                {
                    pianoRoll.DeleteSelectedCommand.Execute(null);
                }

                return true;
            case "Up":
                (isShift ? pianoRoll.OctaveUpCommand : pianoRoll.TransposeUpCommand).Execute(null);
                return true;
            case "Down":
                (isShift ? pianoRoll.OctaveDownCommand : pianoRoll.TransposeDownCommand).Execute(null);
                return true;
            default:
                return false;
        }
    }
}
