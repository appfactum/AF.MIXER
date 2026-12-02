using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.Tests.Dsp;

public sealed class ChordTheoryTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void Detect_RecognisesTriadsAndSevenths()
    {
        Assert.Equal("Am", ChordTheory.Detect([57, 60, 64], 0, false)!.Name(English));
        Assert.Equal("G7", ChordTheory.Detect([43, 59, 62, 65], 0, false)!.Name(English));
        Assert.Equal("vi", ChordTheory.Detect([57, 60, 64], 0, false)!.RomanNumeral);
        Assert.Null(ChordTheory.Detect([60], 0, false));
    }

    [Fact]
    public void DiatonicChords_FollowTheKey()
    {
        IReadOnlyList<Chord> major = ChordTheory.DiatonicChords(0, false);
        Assert.Equal(["C", "Dm", "Em", "F", "G", "Am", "B°"], major.Select(chord => chord.Name(English)));
        Assert.Equal("H°", major[6].Name(German));
        IReadOnlyList<Chord> minor = ChordTheory.DiatonicChords(9, true);
        Assert.Equal("Am", minor[0].Name(English));
        Assert.Equal("C", minor[2].Name(English));
    }

    [Fact]
    public void SuggestNext_AfterDominantPrefersTonic()
    {
        Chord dominant = ChordTheory.DiatonicChords(0, false)[4];
        Assert.Equal("C", ChordTheory.SuggestNext(dominant, 0, false)[0].Name(English));
        Assert.Equal(4, ChordTheory.SuggestProgression(0, false).Count);
    }

    [Fact]
    public void Voicing_StaysAroundTheCenter()
    {
        IReadOnlyList<int> voicing = new Chord(7, ChordQuality.Major, 5).Voicing(54);
        Assert.All(voicing, note => Assert.InRange(note, 48, 66));
        Assert.Equal(3, voicing.Count);
    }

    [Fact]
    public void KeyName_IsLocalised()
    {
        Assert.Equal("C-Dur", ChordTheory.KeyName(0, false, German));
        Assert.Equal("a-Moll", ChordTheory.KeyName(9, true, German));
        Assert.Equal("A minor", ChordTheory.KeyName(9, true, English));
    }
}
