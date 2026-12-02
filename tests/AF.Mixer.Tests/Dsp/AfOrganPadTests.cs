using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Pad, Morph, Speicherformat und Schnellregler der AF Organ (Etappe O4).</summary>
public sealed class AfOrganPadTests
{
    [Fact]
    public void PadAtRest_LeavesTheSoundUntouched()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters().Normalize();
        Assert.Same(sound, OrganPad.Resolve(sound));
    }

    [Fact]
    public void FactoryMapping_XTempo_YDriveAndExpression_ZBrilliance()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters { Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0], Drive = 0.2, Expression = 0.6 }.Normalize();
        sound.PadX = 0.5;
        sound.PadY = 1.0;
        sound.PadZ = 0.5;
        TonewheelOrganParameters resolved = OrganPad.Resolve(sound);
        Assert.Equal(0.5, resolved.LeslieTempoOffset, 6);
        Assert.Equal(0.8, resolved.Drive, 6);
        Assert.Equal(0.9, resolved.Expression, 6);
        Assert.Equal([8, 8, 8, 0, 0, 0, 4, 4, 4], resolved.Drawbars);
        Assert.Equal([8, 8, 8, 0, 0, 0, 0, 0, 0], sound.Drawbars);
    }

    [Fact]
    public void Morph_BlendsTheFourRegistrations()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters { PadMode = PadMode.Morph }.Normalize();
        double[][] bars = [[8, 8, 8, 0, 0, 0, 0, 0, 0], [8, 0, 8, 8, 0, 0, 0, 0, 0], [0, 0, 8, 8, 8, 8, 0, 0, 0], [8, 8, 8, 8, 8, 8, 8, 8, 8]];
        for (int corner = 0; corner < 4; corner++)
        {
            sound.MorphCorners[corner] = new TonewheelOrganParameters { Drawbars = bars[corner], Drive = corner * 0.2 }.Normalize();
        }

        sound.PadX = 1.0;
        Assert.Equal(bars[1], OrganPad.Resolve(sound).Drawbars);
        sound.PadX = 0.5;
        sound.PadY = 0.5;
        TonewheelOrganParameters middle = OrganPad.Resolve(sound);
        Assert.Equal(6.0, middle.Drawbars[0], 6);
        Assert.Equal(0.3, middle.Drive, 6);
        Assert.Equal(PadMode.Assign, middle.PadMode);
    }

    [Fact]
    public void Serializer_RoundTripsAllSettings()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters
        {
            Name = "Meine Orgel",
            Model = OrganModel.Farfisa,
            FarfisaVoices = [true, false, true, false, true, false, true, false],
            LeslieModel = OrganLeslieModel.Leslie147,
            KeyboardMode = OrganKeyboardMode.Split,
            PadPlayMode = PadPlayMode.Chord,
            PadMode = PadMode.Morph,
        }.Normalize();
        sound.MorphCorners[2] = new TonewheelOrganParameters { Drawbars = [1, 2, 3, 4, 5, 6, 7, 8, 0] }.Normalize();
        string text = OrganSerializer.Encode(sound);
        Assert.True(text.StartsWith(OrganSerializer.Prefix, StringComparison.Ordinal));
        TonewheelOrganParameters? decoded = OrganSerializer.TryDecode(text);
        Assert.True(decoded is not null);
        Assert.Equal(text, OrganSerializer.Encode(decoded!));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 0], decoded!.MorphCorners[2]!.Drawbars);
        Assert.Null(OrganSerializer.TryDecode("aforgan1:{kaputt"));
        Assert.Null(OrganSerializer.TryDecode("afmono1:{}"));
    }

    [Fact]
    public void OwnSound_IsPlayedFromTheTrack_AndNotTrimmed()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters { Name = "Eigen", Drawbars = [0, 0, 8, 0, 0, 0, 0, 0, 8] }.Normalize();
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Organ, PresetIdentifier = "organ.jazz", InstrumentData = OrganSerializer.Encode(sound) };
        TonewheelOrganParameters played = (TonewheelOrganParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(8, played.Drawbars[8]);
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(track));
        Assert.Equal("Eigen", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void CardDrawbars_FollowTheActiveRegistration_AndPadMacrosResolve()
    {
        TonewheelOrganParameters sound = new TonewheelOrganParameters { IsUpperB = true, UpperDrawbarsB = [0, 0, 8, 8, 0, 0, 0, 0, 0] }.Normalize();
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Organ, InstrumentData = OrganSerializer.Encode(sound) };
        track.InstrumentMacros["drawbar9"] = 6;
        track.InstrumentMacros["padX"] = 100;
        TonewheelOrganParameters played = (TonewheelOrganParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(6, played.UpperDrawbarsB[8]);
        Assert.Equal(1.0, played.LeslieTempoOffset, 6);
        Assert.Equal(6.0, InstrumentMacros.CurrentValue(track, "drawbar9"));
    }

    [Fact]
    public void ChordMode_PlaysTheScaleTriads()
    {
        Assert.Equal([60, 64, 67], PadScales.ChordAt(PadScale.Major, 60, 0.0));
        double secondDegree = 1.5 / PadScales.ZoneCount(PadScale.Major);
        Assert.Equal([62, 65, 69], PadScales.ChordAt(PadScale.Major, 60, secondDegree));
        Assert.Equal([57, 60, 64], PadScales.ChordAt(PadScale.Minor, 57, 0.0));
        Assert.Equal([61, 65, 68], PadScales.ChordAt(PadScale.Chromatic, 60, 1.5 / PadScales.ZoneCount(PadScale.Chromatic)));
    }
}
