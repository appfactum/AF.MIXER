using System.Globalization;
using AF.Mixer.Dsp;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Akkord-Feld des Akkord-Spielers: ein Akkord der Tonart, der klingt, solange das Feld gehalten wird.</summary>
public sealed class ChordPadViewModel : ObservableObject
{
    private bool _isPressed;

    internal ChordPadViewModel(Editing.Chord chord, string name, int number)
    {
        Chord = chord;
        Name = name;
        Number = number;
    }

    /// <summary>Der Akkord.</summary>
    public Editing.Chord Chord { get; }

    /// <summary>Name („C“, „Am“).</summary>
    public string Name { get; }

    /// <summary>Stufe in der Tonart („I“, „vi“).</summary>
    public string RomanNumeral => Chord.RomanNumeral;

    /// <summary>Nummer des Felds (1 … 7): Die Zifferntaste spielt es.</summary>
    public int Number { get; }

    /// <summary>True für den Grundakkord der Tonart (hervorgehoben).</summary>
    public bool IsTonic => Chord.Degree == 1;

    /// <summary>Wird gerade gehalten.</summary>
    public bool IsPressed
    {
        get => _isPressed;
        internal set => SetProperty(ref _isPressed, value);
    }
}

/// <summary>
/// Virtuelles MIDI-Keyboard: eine komplette Klaviatur (88 Tasten, A0 bis C8) zum Spielen mit Maus und
/// Computer-Tastatur, dazu, was ein MIDI-Keyboard sonst bietet – Pitch-Bend- und Modulationsrad, Oktave und
/// Transponierung, Anschlagstärke, Haltepedal und „Alle Noten aus“. Die Noten gehen wie vom MIDI-Keyboard an die
/// ausgewählte Spur und werden bei laufender Aufnahme aufgenommen.
/// Tasten: A S D F … weiße, W E T Z U schwarze Tasten, Minus/Plus Oktave, C/V Anschlag leiser/lauter, X Haltepedal.
/// </summary>
public sealed class VirtualKeyboardViewModel : ObservableObject
{
    /// <summary>Tiefste Taste der Klaviatur (A0).</summary>
    public const int LowestNote = 21;

    /// <summary>Höchste Taste der Klaviatur (C8).</summary>
    public const int HighestNote = 108;

    /// <summary>Größte Transponierung in Halbtönen.</summary>
    public const int MaximumTranspose = 12;

    private const int VelocityStep = 16;

    private readonly ComputerKeyboardPiano _piano;
    private readonly Action<bool, int, double> _playNote;
    private readonly Action<MidiEventType, double> _sendController;
    private readonly ILocalizationService _localizationService;
    private readonly Func<string> _targetName;
    private readonly Dictionary<int, int> _soundingCounts = [];
    private readonly Dictionary<string, int> _computerNotes = new(StringComparer.Ordinal);
    private readonly Dictionary<int, List<int[]>> _oneFingerVoices = [];
    private readonly Dictionary<string, ChordPadViewModel> _padKeys = new(StringComparer.Ordinal);
    private IReadOnlyList<ChordPadViewModel> _chordPads = [];
    private ChordPadViewModel? _mousePad;
    private int[] _mousePadVoices = [];
    private bool _isBeginner;
    private bool _isOneFingerOn = true;
    private int _keyRootPitchClass;
    private bool _keyIsMinor;
    private int _transpose;
    private int _velocity = 100;
    private double _pitchBend;
    private double _modulation;
    private bool _isSustainOn;
    private int? _mouseNote;
    private bool _isShown;

    /// <summary>Erzeugt das Keyboard.</summary>
    /// <param name="piano">Belegung der Computer-Tastatur (Oktave).</param>
    /// <param name="playNote">Spielt eine Note (an/aus, Note, Anschlag 0 … 1).</param>
    /// <param name="sendController">Sendet einen Regler (Pitch-Bend −1 … 1, sonst 0 … 1).</param>
    /// <param name="localizationService">Texte.</param>
    /// <param name="targetName">Name der Spur, die gerade spielt.</param>
    /// <param name="close">Schaltet das virtuelle Keyboard aus.</param>
    public VirtualKeyboardViewModel(ComputerKeyboardPiano piano, Action<bool, int, double> playNote, Action<MidiEventType, double> sendController,
        ILocalizationService localizationService, Func<string> targetName, Action close)
    {
        _piano = piano;
        _playNote = playNote;
        _sendController = sendController;
        _localizationService = localizationService;
        _targetName = targetName;
        OctaveDownCommand = new RelayCommand(() => ShiftOctave(-1), () => _piano.Octave > ComputerKeyboardPiano.MinimumOctave);
        OctaveUpCommand = new RelayCommand(() => ShiftOctave(+1), () => _piano.Octave < ComputerKeyboardPiano.MaximumOctave);
        TransposeDownCommand = new RelayCommand(() => Transpose--, () => _transpose > -MaximumTranspose);
        TransposeUpCommand = new RelayCommand(() => Transpose++, () => _transpose < MaximumTranspose);
        ResetTransposeCommand = new RelayCommand(() => Transpose = 0, () => _transpose != 0);
        PanicCommand = new RelayCommand(Panic);
        CloseCommand = new RelayCommand(close);
        localizationService.CultureChanged += (_, _) =>
        {
            RebuildChordPads();
            OnPropertyChanged(string.Empty);
            NotesChanged?.Invoke(this, EventArgs.Empty);
        };
        RebuildChordPads();
    }

    /// <summary>Gehaltene Noten haben sich geändert (Anzeige neu zeichnen).</summary>
    public event EventHandler? NotesChanged;

    /// <summary>Oktave der Taste A (4 = C4).</summary>
    public int Octave => _piano.Octave;

    /// <summary>Oktave als Text („C4“).</summary>
    public string OctaveText => "C" + _piano.Octave.ToString(CultureInfo.InvariantCulture);

    /// <summary>Transponierung in Halbtönen (−12 … +12) für Maus und Computer-Tastatur.</summary>
    public int Transpose
    {
        get => _transpose;
        set
        {
            if (SetProperty(ref _transpose, Math.Clamp(value, -MaximumTranspose, MaximumTranspose)))
            {
                OnPropertyChanged(nameof(TransposeText));
                RaiseCommandStates();
                NotesChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Transponierung als Text („+2“, „0“).</summary>
    public string TransposeText => _transpose.ToString("+0;−0;0", CultureInfo.InvariantCulture);

    /// <summary>Anschlagstärke 1 … 127.</summary>
    public int Velocity
    {
        get => _velocity;
        set => SetProperty(ref _velocity, Math.Clamp(value, 1, 127));
    }

    /// <summary>Pitch-Bend −1 … +1 (federt beim Loslassen auf 0 zurück).</summary>
    public double PitchBend
    {
        get => _pitchBend;
        set
        {
            double clamped = Math.Clamp(value, -1.0, 1.0);
            if (SetProperty(ref _pitchBend, clamped))
            {
                _sendController(MidiEventType.PitchBend, clamped);
            }
        }
    }

    /// <summary>Modulationsrad 0 … 1.</summary>
    public double Modulation
    {
        get => _modulation;
        set
        {
            double clamped = Math.Clamp(value, 0.0, 1.0);
            if (SetProperty(ref _modulation, clamped))
            {
                _sendController(MidiEventType.ModulationWheel, clamped);
            }
        }
    }

    /// <summary>Haltepedal gedrückt.</summary>
    public bool IsSustainOn
    {
        get => _isSustainOn;
        set
        {
            if (SetProperty(ref _isSustainOn, value))
            {
                _sendController(MidiEventType.SustainPedal, value ? 1.0 : 0.0);
            }
        }
    }

    /// <summary>Spur, die gerade spielt („spielt: Piano“).</summary>
    public string TargetText => string.Format(CultureInfo.CurrentCulture, _localizationService["VirtualKeyboard_Target"], _targetName());

    /// <summary>Oktave tiefer.</summary>
    public IRelayCommand OctaveDownCommand { get; }

    /// <summary>Oktave höher.</summary>
    public IRelayCommand OctaveUpCommand { get; }

    /// <summary>Einen Halbton tiefer transponieren.</summary>
    public IRelayCommand TransposeDownCommand { get; }

    /// <summary>Einen Halbton höher transponieren.</summary>
    public IRelayCommand TransposeUpCommand { get; }

    /// <summary>Transponierung zurücksetzen.</summary>
    public IRelayCommand ResetTransposeCommand { get; }

    /// <summary>Alle Noten aus, Pedal los, Räder in Ruhe.</summary>
    public IRelayCommand PanicCommand { get; }

    /// <summary>Virtuelles Keyboard ausschalten.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Eingeblendet (das virtuelle Keyboard ist eingeschaltet).</summary>
    public bool IsShown
    {
        get => _isShown;
        internal set
        {
            if (SetProperty(ref _isShown, value))
            {
                OnPropertyChanged(nameof(IsChordPlayerVisible));
            }
        }
    }

    /// <summary>
    /// Akkord-Spieler rechts neben der Klaviatur: nur für Einsteiger, solange das Keyboard eingeblendet ist. Damit
    /// lässt sich mit einem Finger begleiten.
    /// </summary>
    public bool IsChordPlayerVisible => _isShown && _isBeginner;

    /// <summary>Einsteiger-Stufe (setzt das Hauptfenster; schaltet den Akkord-Spieler ein und aus).</summary>
    public bool IsBeginner
    {
        get => _isBeginner;
        set
        {
            if (SetProperty(ref _isBeginner, value))
            {
                ReleaseAll();
                OnPropertyChanged(nameof(IsChordPlayerVisible));
                NotesChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>
    /// „Ein Finger“: Jede Taste der Klaviatur (Maus oder Computer-Tastatur) spielt den Akkord der Tonart auf diesem
    /// Ton statt eines einzelnen Tons. Wirkt nur, solange der Akkord-Spieler zu sehen ist.
    /// </summary>
    public bool IsOneFingerOn
    {
        get => _isOneFingerOn;
        set
        {
            if (SetProperty(ref _isOneFingerOn, value))
            {
                ReleaseAll();
            }
        }
    }

    /// <summary>Die sieben Akkorde der Tonart des Projekts als Felder (gehalten klingt der Akkord; Zifferntasten 1 … 7).</summary>
    public IReadOnlyList<ChordPadViewModel> ChordPads => _chordPads;

    /// <summary>„Akkorde in C-Dur“ – Überschrift des Akkord-Spielers.</summary>
    public string ChordPlayerTitle => string.Format(CultureInfo.CurrentCulture, _localizationService["ChordPlayer_Title"],
        Editing.ChordTheory.KeyName(_keyRootPitchClass, _keyIsMinor, _localizationService.CurrentCulture));

    /// <summary>Tonart des Projekts (setzt das Hauptfenster): Felder und Ein-Finger-Akkorde richten sich danach.</summary>
    public void SetKey(int keyRootPitchClass, bool isMinor)
    {
        keyRootPitchClass = ((keyRootPitchClass % 12) + 12) % 12;
        if (_chordPads.Count > 0 && keyRootPitchClass == _keyRootPitchClass && isMinor == _keyIsMinor)
        {
            return;
        }

        ReleaseAll();
        _keyRootPitchClass = keyRootPitchClass;
        _keyIsMinor = isMinor;
        RebuildChordPads();
    }

    /// <summary>Name einer Taste für ihre Beschriftung („C“, „F♯“, im Deutschen „H“ und „B“).</summary>
    public string NoteName(int noteNumber) => Editing.ChordTheory.PitchClassName(((noteNumber % 12) + 12) % 12, _localizationService.CurrentCulture);

    /// <summary>Maus hält ein Akkord-Feld: Der Akkord klingt in enger Lage um das mittlere C.</summary>
    public void PressPad(ChordPadViewModel? pad)
    {
        if (pad is null || ReferenceEquals(_mousePad, pad))
        {
            return;
        }

        ReleasePad();
        _mousePad = pad;
        _mousePadVoices = StartChord(pad);
    }

    /// <summary>Maus lässt das Akkord-Feld los.</summary>
    public void ReleasePad()
    {
        if (_mousePad is { } pad)
        {
            _mousePad = null;
            StopChord(pad, _mousePadVoices);
            _mousePadVoices = [];
        }
    }

    private void RebuildChordPads()
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        _chordPads = [.. Editing.ChordTheory.DiatonicChords(_keyRootPitchClass, _keyIsMinor).Select((chord, index) => new ChordPadViewModel(chord, chord.Name(culture), index + 1))];
        OnPropertyChanged(nameof(ChordPads));
        OnPropertyChanged(nameof(ChordPlayerTitle));
    }

    private int[] StartChord(ChordPadViewModel pad)
    {
        int[] voices = [.. pad.Chord.Voicing(60).Select(note => Math.Clamp(note + _transpose, 0, 127)).Distinct()];
        foreach (int voice in voices)
        {
            Start(voice, _velocity / 127.0);
        }

        pad.IsPressed = true;
        return voices;
    }

    private void StopChord(ChordPadViewModel pad, int[] voices)
    {
        foreach (int voice in voices)
        {
            Stop(voice);
        }

        pad.IsPressed = ReferenceEquals(_mousePad, pad) || _padKeys.ContainsValue(pad);
    }

    // Eine gespielte Taste: im Ein-Finger-Betrieb der Akkord der Tonart auf diesem Ton, sonst der Ton selbst.
    private void StartPlayed(int note, double velocity)
    {
        if (!IsChordPlayerVisible || !_isOneFingerOn)
        {
            Start(note, velocity);
            return;
        }

        Editing.Chord chord = Editing.ChordTheory.DiatonicChordOn(note, _keyRootPitchClass, _keyIsMinor, withSeventh: false);
        int[] voices = [.. chord.Intervals.Select(interval => note + interval).Where(voice => voice <= 127)];
        if (!_oneFingerVoices.TryGetValue(note, out List<int[]>? held))
        {
            _oneFingerVoices[note] = held = [];
        }

        held.Add(voices);
        foreach (int voice in voices)
        {
            Start(voice, velocity);
        }
    }

    private void StopPlayed(int note)
    {
        if (!_oneFingerVoices.TryGetValue(note, out List<int[]>? held))
        {
            Stop(note);
            return;
        }

        int[] voices = held[^1];
        held.RemoveAt(held.Count - 1);
        if (held.Count == 0)
        {
            _oneFingerVoices.Remove(note);
        }

        foreach (int voice in voices)
        {
            Stop(voice);
        }
    }

    /// <summary>Klingt die Taste gerade (von Maus oder Computer-Tastatur)?</summary>
    public bool IsSounding(int noteNumber) => _soundingCounts.ContainsKey(noteNumber);

    /// <summary>Beschriftung der Computer-Taste, die diese Klaviertaste spielt (sonst null).</summary>
    public string? ComputerKeyFor(int noteNumber)
    {
        int offset = noteNumber - _transpose - _piano.BaseNoteNumber;
        foreach ((int semitoneOffset, string keyName) in ComputerKeyboardPiano.KeyLabels)
        {
            if (semitoneOffset == offset)
            {
                // Die Taste zwischen T und U heißt auf deutschen Tastaturen Z, auf englischen Y.
                return keyName == "Z" && !_localizationService.CurrentCulture.TwoLetterISOLanguageName.Equals("de", StringComparison.Ordinal) ? "Y" : keyName;
            }
        }

        return null;
    }

    /// <summary>Maus drückt eine Klaviertaste (Anschlag-Anteil 0 … 1 aus der Höhe auf der Taste).</summary>
    public void PressWithMouse(int noteNumber, double velocityShare)
    {
        if (_mouseNote == noteNumber)
        {
            return;
        }

        int? previous = _mouseNote;
        _mouseNote = noteNumber;
        double velocity = _velocity / 127.0 * Math.Clamp(0.55 + (0.45 * velocityShare), 0.05, 1.0);
        StartPlayed(noteNumber, velocity);
        if (previous is int previousNote)
        {
            StopPlayed(previousNote);
        }
    }

    /// <summary>Maus lässt die Klaviertaste los.</summary>
    public void ReleaseMouse()
    {
        if (_mouseNote is int note)
        {
            _mouseNote = null;
            StopPlayed(note);
        }
    }

    /// <summary>
    /// Taste der Computer-Tastatur gedrückt (Name wie <c>Key.ToString()</c>). True, wenn sie zum Keyboard gehört.
    /// </summary>
    public bool KeyDown(string keyName)
    {
        switch (keyName)
        {
            case "C":
                Velocity -= VelocityStep;
                return true;
            case "V":
                Velocity += VelocityStep;
                return true;
            case "X":
                IsSustainOn = true;
                return true;
        }

        // Akkord-Spieler: Die Zifferntasten 1 … 7 halten die Akkord-Felder.
        if (IsChordPlayerVisible && PadForKey(keyName) is { } pad)
        {
            if (!_padKeys.ContainsKey(keyName))
            {
                _padKeys[keyName] = pad;
                _padKeyVoices[keyName] = StartChord(pad);
            }

            return true;
        }

        int previousOctave = _piano.Octave;
        int? keyNote = _piano.KeyDown(keyName, out bool isHandled);
        if (keyNote is int note)
        {
            int sounding = Math.Clamp(note + _transpose, 0, 127);
            _computerNotes[keyName] = sounding;
            StartPlayed(sounding, _velocity / 127.0);
        }

        if (previousOctave != _piano.Octave)
        {
            OnPropertyChanged(nameof(Octave));
            OnPropertyChanged(nameof(OctaveText));
            RaiseCommandStates();
            NotesChanged?.Invoke(this, EventArgs.Empty);
        }

        return isHandled;
    }

    /// <summary>Taste der Computer-Tastatur losgelassen. True, wenn sie zum Keyboard gehört.</summary>
    public bool KeyUp(string keyName)
    {
        switch (keyName)
        {
            case "C" or "V":
                return true;
            case "X":
                IsSustainOn = false;
                return true;
        }

        if (_padKeys.Remove(keyName, out ChordPadViewModel? pad))
        {
            _padKeyVoices.Remove(keyName, out int[]? padVoices);
            StopChord(pad, padVoices ?? []);
            return true;
        }

        _piano.KeyUp(keyName, out bool isHandled);
        if (_computerNotes.Remove(keyName, out int sounding))
        {
            StopPlayed(sounding);
        }

        return isHandled;
    }

    private readonly Dictionary<string, int[]> _padKeyVoices = new(StringComparer.Ordinal);

    // „D1“ … „D7“ und „NumPad1“ … „NumPad7“ (Namen wie Key.ToString()).
    private ChordPadViewModel? PadForKey(string keyName)
    {
        string digit = keyName.StartsWith("NumPad", StringComparison.Ordinal) ? keyName[6..] : keyName.Length == 2 && keyName[0] == 'D' ? keyName[1..] : string.Empty;
        return digit.Length == 1 && digit[0] is >= '1' and <= '7' && digit[0] - '1' < _chordPads.Count ? _chordPads[digit[0] - '1'] : null;
    }

    /// <summary>Lässt alle Noten von Maus und Computer-Tastatur los (Fenster verliert den Fokus); das Pedal bleibt.</summary>
    public void ReleaseAll()
    {
        _piano.ReleaseAll();
        _computerNotes.Clear();
        _oneFingerVoices.Clear();
        _padKeys.Clear();
        _padKeyVoices.Clear();
        _mousePad = null;
        _mousePadVoices = [];
        foreach (ChordPadViewModel pad in _chordPads)
        {
            pad.IsPressed = false;
        }

        _mouseNote = null;
        foreach (int note in _soundingCounts.Keys.ToList())
        {
            _playNote(false, note, 0.0);
        }

        _soundingCounts.Clear();
        NotesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Spur gewechselt: Anzeige der Ziel-Spur nachziehen.</summary>
    public void RefreshTarget() => OnPropertyChanged(nameof(TargetText));

    /// <summary>Ausgeschaltet: Noten los, Pedal los, Pitch-Bend in die Mitte.</summary>
    internal void Reset()
    {
        ReleaseAll();
        IsSustainOn = false;
        PitchBend = 0.0;
    }

    private void Panic()
    {
        ReleaseAll();
        IsSustainOn = false;
        PitchBend = 0.0;
        _sendController(MidiEventType.AllNotesOff, 0.0);
    }

    private void ShiftOctave(int direction)
    {
        KeyDown(direction < 0 ? "OemMinus" : "OemPlus");
    }

    // Gleiche Note von Maus und Tastatur gleichzeitig: erst die letzte gibt sie frei.
    private void Start(int note, double velocity)
    {
        _soundingCounts[note] = _soundingCounts.GetValueOrDefault(note) + 1;
        _playNote(true, note, velocity);
        NotesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Stop(int note)
    {
        if (!_soundingCounts.TryGetValue(note, out int count))
        {
            return;
        }

        if (count > 1)
        {
            _soundingCounts[note] = count - 1;
        }
        else
        {
            _soundingCounts.Remove(note);
            _playNote(false, note, 0.0);
        }

        NotesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RaiseCommandStates()
    {
        OctaveDownCommand.NotifyCanExecuteChanged();
        OctaveUpCommand.NotifyCanExecuteChanged();
        TransposeDownCommand.NotifyCanExecuteChanged();
        TransposeUpCommand.NotifyCanExecuteChanged();
        ResetTransposeCommand.NotifyCanExecuteChanged();
    }
}
