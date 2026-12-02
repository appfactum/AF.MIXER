using System.Diagnostics;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Lage und Form der Erhebung im Physik-Modus, für die Zeichnung im Pad.</summary>
/// <param name="X">Mitte waagerecht 0 … 1.</param>
/// <param name="Y">Mitte senkrecht 0 … 1.</param>
/// <param name="Radius">Radius in Pad-Breiten.</param>
/// <param name="Height">Höhe −1 (Mulde) … +1 (Hügel).</param>
/// <param name="IsWrapping">Ohne Wände (die Kugel läuft auf der Gegenseite wieder herein).</param>
public readonly record struct PadSurface(double X, double Y, double Radius, double Height, bool IsWrapping);

/// <summary>
/// Physik-Modus des Pads (Experte): Eine Kugel rollt über eine Fläche mit Hügel oder Mulde und bewegt X und Y. Schnippen
/// mit der Maus stößt sie an, auf Wunsch auch jede neue Note der Spur. Die Ansicht ruft <see cref="StepPhysics"/> einmal
/// pro Bild auf; die Bahn landet über die Pad-Achsen in der Automation wie eine Handbewegung.
/// </summary>
public sealed partial class SoundPadViewModel
{
    private readonly PadPhysicsBall _ball = new();
    private readonly Stopwatch _holdClock = new();
    private bool _isStepping;
    private bool _isBallPlaced;
    private int _lastNoteOnCount;

    /// <summary>Physik-Modus an/aus.</summary>
    public MonoToggleViewModel PhysicsEnabled { get; private set; } = null!;

    /// <summary>Hügel (+) oder Mulde (−).</summary>
    public MonoKnobViewModel PhysicsBump { get; private set; } = null!;

    /// <summary>Form der Flanken.</summary>
    public MonoChoiceViewModel PhysicsShape { get; private set; } = null!;

    /// <summary>Radius der Erhebung.</summary>
    public MonoKnobViewModel PhysicsRadius { get; private set; } = null!;

    /// <summary>Lage der Erhebung waagerecht.</summary>
    public MonoKnobViewModel PhysicsBumpX { get; private set; } = null!;

    /// <summary>Lage der Erhebung senkrecht.</summary>
    public MonoKnobViewModel PhysicsBumpY { get; private set; } = null!;

    /// <summary>Reibung.</summary>
    public MonoKnobViewModel PhysicsFriction { get; private set; } = null!;

    /// <summary>Wände oder Durchlaufen.</summary>
    public MonoChoiceViewModel PhysicsWalls { get; private set; } = null!;

    /// <summary>Sprungkraft der Wände.</summary>
    public MonoKnobViewModel PhysicsBounce { get; private set; } = null!;

    /// <summary>Jede Note stößt an.</summary>
    public MonoToggleViewModel PhysicsLaunchOnNote { get; private set; } = null!;

    /// <summary>Stärke des Anstoßes.</summary>
    public MonoKnobViewModel PhysicsLaunchSpeed { get; private set; } = null!;

    /// <summary>Richtung des Anstoßes.</summary>
    public MonoKnobViewModel PhysicsLaunchAngle { get; private set; } = null!;

    /// <summary>Streuung der Richtung.</summary>
    public MonoKnobViewModel PhysicsLaunchSpread { get; private set; } = null!;

    /// <summary>Drehregler der Physik (für die Reglerzeile unter dem Pad).</summary>
    public IReadOnlyList<MonoKnobViewModel> PhysicsKnobs { get; private set; } = [];

    /// <summary>Stößt die Kugel jetzt an (Knopf „Anstoßen“).</summary>
    public IRelayCommand KickCommand { get; private set; } = null!;

    /// <summary>Der Klang nutzt den Physik-Modus.</summary>
    public bool IsPhysics => Settings.PadPhysics.IsEnabled;

    /// <summary>Physik-Einstellungen zeigen (nur Experte).</summary>
    public bool ShowsPhysicsOptions => _editor.IsExpert;

    /// <summary>Die Regler der Physik zeigen (Experte und eingeschaltet).</summary>
    public bool ShowsPhysicsControls => _editor.IsExpert && IsPhysics;

    /// <summary>Erhebung für die Zeichnung (Höhe 0, wenn der Physik-Modus aus ist).</summary>
    public PadSurface Surface
    {
        get
        {
            PadPhysicsSettings physics = Settings.PadPhysics;
            return IsPhysics
                ? new PadSurface(physics.BumpX, physics.BumpY, physics.BumpRadius, physics.BumpHeight, physics.Walls == PadWallMode.Wrap)
                : default;
        }
    }

    /// <summary>
    /// Ein Bild weiter: neue Noten stoßen an (falls gewünscht), die Kugel rollt, X und Y folgen ihr. Liefert, ob die
    /// Kugel noch in Bewegung ist.
    /// </summary>
    public bool StepPhysics(double seconds)
    {
        if (!IsPhysics)
        {
            _isBallPlaced = false;
            return false;
        }

        PadPhysicsSettings physics = Settings.PadPhysics;
        int noteOnCount = _track.InstrumentNoteOnCount;
        if (!_isBallPlaced)
        {
            _ball.Place(X, Y);
            _isBallPlaced = true;
            _lastNoteOnCount = noteOnCount;
        }

        if (noteOnCount != _lastNoteOnCount)
        {
            _lastNoteOnCount = noteOnCount;
            if (physics.IsLaunchedOnNote && !_isPressed)
            {
                _ball.Launch(physics);
            }
        }

        if (_isPressed || !_ball.Step(physics, seconds))
        {
            return _ball.IsMoving;
        }

        _isStepping = true;
        try
        {
            MoveTo(_ball.X, _ball.Y);
        }
        finally
        {
            _isStepping = false;
        }

        return _ball.IsMoving;
    }

    /// <summary>Ziehen mit gedrückter Maus (in der Physik hält die Maus die Kugel und gibt ihr Schwung).</summary>
    public void Drag(double x, double y)
    {
        HoldBall(x, y);
        MoveTo(x, y);
    }

    private void InitializePhysics(ISoundPadHost editor)
    {
        static PadPhysicsSettings Physics(object sound) => ((IPadSoundSettings)sound).PadPhysics;
        static string Percent(double value) => $"{value * 100.0:0} %";
        static string SignedPercent(double value) => value > 0.0 ? $"+{value * 100.0:0} %" : $"{value * 100.0:0} %";
        static string Degrees(double value) => $"{value:0}°";
        MonoKnobViewModel Knob(string key, Func<PadPhysicsSettings, double> read, Action<PadPhysicsSettings, double> write, MonoKnobScale scale, Func<double, string> format)
            => new(editor, key, sound => read(Physics(sound)), (sound, value) => write(Physics(sound), value), scale, format, MonoControlLevel.Expert, null, null, "pad." + key);

        PhysicsEnabled = new MonoToggleViewModel(editor, "Mono_PadPhysics", sound => Physics(sound).IsEnabled, (sound, value) => Physics(sound).IsEnabled = value,
            MonoControlLevel.Expert, null, null, "pad.physics");
        PhysicsBump = Knob("Mono_PadPhysicsBump", physics => physics.BumpHeight, (physics, value) => physics.BumpHeight = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent);
        PhysicsShape = new MonoChoiceViewModel(editor, "Mono_PadPhysicsShape", sound => (int)Physics(sound).BumpShape, (sound, value) => Physics(sound).BumpShape = (PadBumpShape)value,
            Enum.GetValues<PadBumpShape>().Length, EnumNames<PadBumpShape>(), MonoControlLevel.Expert, null, null, "pad.physicsShape");
        PhysicsRadius = Knob("Mono_PadPhysicsRadius", physics => physics.BumpRadius, (physics, value) => physics.BumpRadius = value, new MonoKnobScale(0.1, 1.5, Step: 0.01), Percent);
        PhysicsBumpX = Knob("Mono_PadPhysicsBumpX", physics => physics.BumpX, (physics, value) => physics.BumpX = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsBumpY = Knob("Mono_PadPhysicsBumpY", physics => physics.BumpY, (physics, value) => physics.BumpY = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsFriction = Knob("Mono_PadPhysicsFriction", physics => physics.Friction, (physics, value) => physics.Friction = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsWalls = new MonoChoiceViewModel(editor, "Mono_PadPhysicsWalls", sound => (int)Physics(sound).Walls, (sound, value) => Physics(sound).Walls = (PadWallMode)value,
            Enum.GetValues<PadWallMode>().Length, EnumNames<PadWallMode>(), MonoControlLevel.Expert, null, null, "pad.physicsWalls");
        PhysicsBounce = Knob("Mono_PadPhysicsBounce", physics => physics.Bounciness, (physics, value) => physics.Bounciness = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsLaunchOnNote = new MonoToggleViewModel(editor, "Mono_PadPhysicsOnNote", sound => Physics(sound).IsLaunchedOnNote, (sound, value) => Physics(sound).IsLaunchedOnNote = value,
            MonoControlLevel.Expert, null, null, "pad.physicsOnNote");
        PhysicsLaunchSpeed = Knob("Mono_PadPhysicsLaunchSpeed", physics => physics.LaunchSpeed, (physics, value) => physics.LaunchSpeed = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsLaunchAngle = Knob("Mono_PadPhysicsLaunchAngle", physics => physics.LaunchAngleDegrees, (physics, value) => physics.LaunchAngleDegrees = value, new MonoKnobScale(0.0, 360.0, Step: 1.0), Degrees);
        PhysicsLaunchSpread = Knob("Mono_PadPhysicsLaunchSpread", physics => physics.LaunchSpread, (physics, value) => physics.LaunchSpread = value, new MonoKnobScale(0.0, 1.0, Step: 0.01), Percent);
        PhysicsKnobs = [PhysicsBump, PhysicsRadius, PhysicsBumpX, PhysicsBumpY, PhysicsFriction, PhysicsBounce, PhysicsLaunchSpeed, PhysicsLaunchAngle, PhysicsLaunchSpread];
        KickCommand = new RelayCommand(() =>
        {
            if (!_isBallPlaced)
            {
                _ball.Place(X, Y);
                _isBallPlaced = true;
            }

            _ball.Launch(Settings.PadPhysics);
        });
    }

    // Tastatur, Rückfedern, Automation: eine ruhende Kugel springt an die neue Stelle.
    private void PlaceBall(double x, double y)
    {
        if (IsPhysics && !_isStepping && !_isPressed)
        {
            _ball.Place(x, y);
            _isBallPlaced = true;
        }
    }

    private void HoldBall(double x, double y)
    {
        if (!IsPhysics)
        {
            return;
        }

        double seconds = _holdClock.IsRunning ? _holdClock.Elapsed.TotalSeconds : 0.0;
        _holdClock.Restart();
        _ball.Hold(x, y, seconds);
        _isBallPlaced = true;
    }

    private void RefreshPhysics()
    {
        PhysicsEnabled.Refresh();
        PhysicsShape.Refresh();
        PhysicsWalls.Refresh();
        PhysicsLaunchOnNote.Refresh();
        foreach (MonoKnobViewModel knob in PhysicsKnobs)
        {
            knob.Refresh();
        }

        if (!IsPhysics)
        {
            _isBallPlaced = false;
            return;
        }

        // Fläche geändert: die Kugel rollt wieder los. Wurde X/Y von außen gesetzt (Rückgängig, Automation), springt
        // eine ruhende Kugel dorthin.
        if (_isBallPlaced && !_isStepping && !_isPressed && !_ball.IsMoving
            && (Math.Abs(_ball.X - X) > 0.002 || Math.Abs(_ball.Y - Y) > 0.002))
        {
            _ball.Place(X, Y);
        }

        _ball.Wake();
    }
}
