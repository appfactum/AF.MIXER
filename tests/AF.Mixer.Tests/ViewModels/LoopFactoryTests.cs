using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Die mitgelieferten Loops: genug je Instrument, gültige Klänge, saubere Muster, viele Musikrichtungen.</summary>
public sealed class LoopFactoryTests
{
    private static readonly InstrumentKind[] RelevantKinds =
    [
        InstrumentKind.Pads, InstrumentKind.MonoSynth, InstrumentKind.Keys, InstrumentKind.Organ,
        InstrumentKind.Poly, InstrumentKind.Wavetable, InstrumentKind.FmSynth,
    ];

    [Fact]
    public void EveryInstrumentHasAtLeastTwentyLoops()
    {
        foreach (InstrumentKind kind in RelevantKinds)
        {
            int count = LoopLibrary.All.Count(loop => loop.InstrumentKind == kind);
            Assert.True(count >= 20, $"{kind}: {count}");
        }
    }

    [Fact]
    public void EveryInstrumentCoversManyGenres()
    {
        foreach (InstrumentKind kind in RelevantKinds)
        {
            int genres = LoopLibrary.All.Where(loop => loop.InstrumentKind == kind).Select(loop => loop.Genre).Distinct().Count();
            Assert.True(genres >= 8, $"{kind}: {genres}");
        }

        Assert.All(Enum.GetValues<LoopGenre>(), genre => Assert.Contains(LoopLibrary.All, loop => loop.Genre == genre));
    }

    [Fact]
    public void IdentifiersAndNamesAreUnique()
    {
        Assert.Equal(LoopLibrary.All.Count, LoopLibrary.All.Select(loop => loop.Identifier).Distinct().Count());
        foreach (IGrouping<(LoopCategory Category, string English), GeneratedLoopDefinition> group in LoopLibrary.All.GroupBy(loop => (loop.Category, loop.Name.English)))
        {
            Assert.True(group.Count() == 1 || group.Select(loop => loop.InstrumentKind).Distinct().Count() == group.Count(), group.Key.English);
        }
    }

    [Fact]
    public void EveryLoopUsesAnExistingPreset()
    {
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All)
        {
            Assert.True(
                InstrumentCatalog.PresetsFor(loop.InstrumentKind).Any(preset => preset.Identifier == loop.PresetIdentifier),
                $"{loop.Identifier}: {loop.PresetIdentifier}");
        }
    }

    [Fact]
    public void NotesStayInsideTheLoopAndThePlayableRange()
    {
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All)
        {
            foreach ((int root, bool minor) in new[] { (0, false), (9, true), (11, false), (6, true) })
            {
                List<NoteDefinition> notes = loop.CreateNotes(root, minor);
                Assert.True(notes.Count >= 2, loop.Identifier);
                foreach (NoteDefinition note in notes)
                {
                    Assert.True(note.StartBeat >= 0 && note.StartBeat < loop.LengthBeats, $"{loop.Identifier}: Beginn {note.StartBeat}");
                    Assert.True(note.LengthBeats > 0 && note.StartBeat + note.LengthBeats <= loop.LengthBeats + 1e-6, $"{loop.Identifier}: Ende {note.StartBeat + note.LengthBeats}");
                    Assert.True(note.NoteNumber is >= 21 and <= 108, $"{loop.Identifier}: Note {note.NoteNumber}");
                    Assert.True(note.Velocity is > 0 and <= 1.0, loop.Identifier);
                }

                // Der letzte Takt ist nicht leer – sonst klänge der Loop kürzer, als er ist.
                Assert.Contains(notes, note => note.StartBeat + note.LengthBeats > loop.LengthBeats - 4.0);
            }
        }
    }

    [Fact]
    public void MonophonicInstrumentsNeverGetOverlappingNotes()
    {
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All.Where(loop => loop.InstrumentKind == InstrumentKind.MonoSynth))
        {
            List<NoteDefinition> notes = [.. loop.CreateNotes(2, true).OrderBy(note => note.StartBeat)];
            for (int index = 1; index < notes.Count; index++)
            {
                Assert.True(notes[index].StartBeat >= notes[index - 1].StartBeat + notes[index - 1].LengthBeats - 1e-6, $"{loop.Identifier} bei {notes[index].StartBeat}");
            }
        }
    }

    [Fact]
    public void TonalLoopsFollowTheKey()
    {
        int[] major = [0, 2, 4, 5, 7, 9, 11];
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All.Where(loop => !loop.IsKeyless && loop.Identifier.Contains('.', StringComparison.Ordinal)))
        {
            List<NoteDefinition> inC = loop.CreateNotes(0, false);
            List<NoteDefinition> inD = loop.CreateNotes(2, false);
            int outside = inC.Count(note => !major.Contains(note.NoteNumber % 12));
            // Leittöne (Walking Bass) dürfen heraustreten, mehr nicht.
            Assert.True(outside <= (loop.Category == LoopCategory.Bass ? inC.Count / 5 : 0), $"{loop.Identifier}: {outside} von {inC.Count} außerhalb der Tonleiter");
            Assert.Equal(inC.Count, inD.Count);
            Assert.NotEqual(inC.Select(note => note.NoteNumber % 12), inD.Select(note => note.NoteNumber % 12));
        }
    }

    /// <summary>Die Synth-Riffs: genug Auswahl, und jeder Ton liegt in der Tonart des Projekts, in Dur und in Moll.</summary>
    [Fact]
    public void RiffsStayInsideTheKey_InMajorAndMinor()
    {
        List<GeneratedLoopDefinition> riffs = [.. LoopLibrary.All.Where(loop => loop.Category == LoopCategory.Riffs)];
        Assert.True(riffs.Count >= 20, riffs.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        int[] major = [0, 2, 4, 5, 7, 9, 11];
        int[] minor = [0, 2, 3, 5, 7, 8, 10];
        foreach (GeneratedLoopDefinition riff in riffs)
        {
            Assert.All(riff.CreateNotes(4, false), note => Assert.Contains((note.NoteNumber + 8) % 12, major));
            Assert.All(riff.CreateNotes(4, true), note => Assert.Contains((note.NoteNumber + 8) % 12, minor));
        }
    }

    [Fact]
    public void EveryLoopRendersAudibly()
    {
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All)
        {
            AudioSource rendered = LoopLibrary.Render(loop, 120.0, 0, loop.Genre is LoopGenre.Techno or LoopGenre.Trap, 24_000);
            float peak = 0f;
            for (int frame = 0; frame < rendered.FrameCount; frame++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(rendered.Left[frame]), Math.Abs(rendered.Right[frame])));
            }

            Assert.True(peak > 0.02f, $"{loop.Identifier}: zu leise ({peak:0.000})");
            Assert.True(peak <= 1.0f, $"{loop.Identifier}: übersteuert ({peak:0.000})");
        }
    }
}
