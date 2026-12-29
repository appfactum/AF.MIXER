using AF.Mixer.Dsp.Instruments.Materia;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Wie stark beide Körper gerade schwingen (für die Bilder der Karten Kopplung und Ausgang).</summary>
/// <param name="BodyA">Körper A 0 … 1.</param>
/// <param name="BodyB">Körper B 0 … 1.</param>
public readonly record struct MateriaAmplitudes(double BodyA, double BodyB);

/// <summary>
/// Bühne des Editors von AF Materia: Anschlagen mit der Maus, Art der Kopplung, Beschriftung und die Variation des
/// Klangs.
/// </summary>
public sealed partial class MateriaEditorViewModel
{
    private const double StageVelocity = 0.85;
    private const int StageNote = 57;

    private readonly float[] _stageA = new float[MateriaSynthesizer.StagePartials];
    private readonly float[] _stageB = new float[MateriaSynthesizer.StagePartials];
    private bool _isStageHeld;

    /// <summary>Das spielende Instrument (die Bühne liest daraus die Teiltöne).</summary>
    public MateriaSynthesizer? Live => Synthesizer;

    /// <summary>Der Klang, wie ihn die Bühne zeigt: mit Automation und Schnellreglern, sobald das Instrument ihn spielt.</summary>
    public MateriaParameters StageSound => Synthesizer?.Parameters ?? _sound;

    /// <summary>Momentane Stärke beider Körper.</summary>
    internal MateriaAmplitudes Amplitudes { get; private set; }

    /// <summary>„Körper A · Saite · Holz“.</summary>
    public string StageTitleA => stageTitle(0);

    /// <summary>„Körper B · Platte · Stein“ oder der Hinweis, wie er dazukommt.</summary>
    public string StageTitleB => _sound.Bodies[1].IsEnabled ? stageTitle(1) : Text("Materia_StageBodyBOff");

    /// <summary>Körper B klingt nicht mit.</summary>
    public bool IsBodyBOff => !_sound.Bodies[1].IsEnabled;

    /// <summary>Kopplung „Nebeneinander“.</summary>
    public bool IsParallel
    {
        get => _sound.Coupling == MateriaCoupling.Parallel;
        set => selectCoupling(value, MateriaCoupling.Parallel);
    }

    /// <summary>Kopplung „Reihe“.</summary>
    public bool IsSeries
    {
        get => _sound.Coupling == MateriaCoupling.Series;
        set => selectCoupling(value, MateriaCoupling.Series);
    }

    /// <summary>Kopplung „Wechselwirkung“.</summary>
    public bool IsInteraction
    {
        get => _sound.Coupling == MateriaCoupling.Interaction;
        set => selectCoupling(value, MateriaCoupling.Interaction);
    }

    /// <summary>
    /// Schlägt einen Körper auf der Bühne an: setzt den Anschlagpunkt, zeigt seine Karte und spielt einen Ton, bis
    /// <see cref="ReleaseStage"/> ihn loslässt. Ein Klick auf den ausgeschalteten Körper B schaltet ihn ein.
    /// </summary>
    public void StrikeStage(bool isBodyB, double position)
    {
        ReleaseStage();
        int bodyIndex = isBodyB ? 1 : 0;
        SignalPath.Select(isBodyB ? "bodyB" : "bodyA");
        ChangeWhole("stage.position" + bodyIndex.ToString(CultureInfo.InvariantCulture), sound =>
        {
            if (sound.Bodies[bodyIndex].IsEnabled)
            {
                sound.Bodies[bodyIndex].Position = Math.Round(Math.Clamp(position, 0.0, 1.0), 3);
            }

            sound.Bodies[bodyIndex].IsEnabled = true;
        });
        if (bodyIndex == 0)
        {
            // Der Anschlagpunkt steht auch als Schnellregler auf der Karte; dort gewinnt sonst der alte Wert.
            Definition.InstrumentMacros.Remove("position");
            _card.RefreshEngine();
        }

        _isStageHeld = true;
        _track.SendLiveNote(true, StageNote, StageVelocity);
    }

    /// <summary>Lässt den auf der Bühne angeschlagenen Ton los.</summary>
    public void ReleaseStage()
    {
        if (_isStageHeld)
        {
            _isStageHeld = false;
            _track.SendLiveNote(false, StageNote, 0.0);
        }
    }

    internal string MaterialName(double material) => Text("Materia_Material_" + MateriaMaterials.NearestIndex(material).ToString(CultureInfo.InvariantCulture));

    private string stageTitle(int bodyIndex)
    {
        MateriaBodySettings body = _sound.Bodies[bodyIndex];
        return Text(bodyIndex == 0 ? "Materia_BodyA" : "Materia_BodyB") + " · " + EnumName(body.Shape) + " · " + MaterialName(body.Material);
    }

    private void selectCoupling(bool isSelected, MateriaCoupling coupling)
    {
        if (isSelected && _sound.Coupling != coupling)
        {
            ChangeWhole("coupling", sound =>
            {
                sound.Coupling = coupling;
                sound.Bodies[1].IsEnabled = true;
            });
        }
    }

    private MateriaAmplitudes liveAmplitudes(MateriaSynthesizer synthesizer)
    {
        synthesizer.CopyStage(_stageA, _stageB);
        return new MateriaAmplitudes(levelOf(_stageA), levelOf(_stageB));
    }

    private static double levelOf(float[] partials)
    {
        double energy = 0.0;
        foreach (float partial in partials)
        {
            energy += partial * partial;
        }

        return double.IsFinite(energy) ? Math.Min(1.0, Math.Sqrt(energy)) : 0.0;
    }

    // Variation: verschiebt Material, Ausklang, Anschlag und Kopplung ein Stück; Formen, Stimmen und Pegel bleiben, damit
    // der Klang seinen Charakter behält.
    private void vary()
    {
        Random random = Random.Shared;
        double near(double value, double range, double minimum = 0.0, double maximum = 1.0)
            => Math.Round(Math.Clamp(value + (((random.NextDouble() * 2.0) - 1.0) * range), minimum, maximum), 3);
        ChangeWhole("variation" + Environment.TickCount64.ToString(CultureInfo.InvariantCulture), sound =>
        {
            foreach (MateriaBodySettings body in sound.Bodies)
            {
                body.Material = near(body.Material, 0.18);
                body.DecaySeconds = Math.Clamp(body.DecaySeconds * Math.Pow(2.0, (random.NextDouble() * 1.6) - 0.8), 0.05, 20.0);
                body.Position = near(body.Position, 0.15, 0.03, 0.97);
                body.Damping = near(body.Damping, 0.12);
                body.Detune = near(body.Detune, body.Shape == MateriaShape.Alien ? 0.2 : 0.06);
                body.PickupLeft = near(body.PickupLeft, 0.15);
                body.PickupRight = near(body.PickupRight, 0.15);
            }

            sound.Strike.Hardness = near(sound.Strike.Hardness, 0.18);
            sound.Strike.Noise = near(sound.Strike.Noise, 0.12);
            sound.Friction.Pressure = near(sound.Friction.Pressure, 0.15);
            sound.Friction.Speed = near(sound.Friction.Speed, 0.15);
            sound.CouplingAmount = near(sound.CouplingAmount, 0.18);
        });
    }
}
