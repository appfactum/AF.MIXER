using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Browser: Dreier-Wahl (alle, Favoriten, eigene) und zwei Auswahlfelder je Reiter, mit Trefferzahlen.</summary>
public sealed class BrowserFilterTests
{
    [Fact]
    public void InThePlayground_SoundsAndLoops_ShowOnlyWhatWorksThere()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        BrowserViewModel browser = main.Browser;
        int all = browser.FilteredSounds.Count;
        SoundItemViewModel outside = browser.FilteredSounds.First(sound => !AF.Mixer.ViewModels.Playground.PlaygroundViewModel.CanPlaceSound(sound.Kind));
        browser.SelectedInstrumentOption = browser.InstrumentOptions.First(option => Equals(option.Key, outside.Kind));
        browser.SelectedSound = outside;

        // Spielplatz zeigen: nur Klänge, die auf die Bühne dürfen; das Instrument-Feld kennt nur diese Instrumente.
        main.ActiveView = WorkspaceView.Playground;
        Assert.True(browser.IsPlaygroundScope);
        Assert.True(browser.Loops.IsPlaygroundScope);
        Assert.True(browser.InstrumentOptions[0].IsAll);
        Assert.Same(browser.InstrumentOptions[0], browser.SelectedInstrumentOption);
        Assert.Null(browser.SelectedSound);
        Assert.NotEmpty(browser.FilteredSounds);
        Assert.True(browser.FilteredSounds.Count < all);
        Assert.All(browser.FilteredSounds, sound => Assert.True(AF.Mixer.ViewModels.Playground.PlaygroundViewModel.CanPlaceSound(sound.Kind)));
        Assert.All(browser.InstrumentOptions.Skip(1), option => Assert.True(AF.Mixer.ViewModels.Playground.PlaygroundViewModel.CanPlaceSound((InstrumentKind)option.Key!)));
        Assert.Equal(browser.FilteredSounds.Count, browser.AllSoundsCount);
        // „Mikrofon / Audio“ steht ganz oben und gehört zu keinem Instrument.
        Assert.True(browser.FilteredSounds[0].IsMicrophone);
        Assert.False(browser.FilteredSounds[0].CanPreview);
        Assert.Equal(browser.FilteredSounds.Count - 1, browser.InstrumentOptions.Skip(1).Sum(option => option.Count));
        Assert.All(browser.Loops.FilteredLoops, loop => Assert.True(loop.HasMidi || loop.IsAudio));

        // Zurück ins Arrangement: wieder alles.
        main.ActiveView = WorkspaceView.Arrangement;
        Assert.False(browser.IsPlaygroundScope);
        Assert.False(browser.Loops.IsPlaygroundScope);
        Assert.Equal(all, browser.FilteredSounds.Count);
        Assert.DoesNotContain(browser.FilteredSounds, sound => sound.IsMicrophone);
        Assert.DoesNotContain(browser.SuggestedSounds, sound => sound.IsMicrophone);
    }

    [Fact]
    public void FilterFields_KeepTheirListAndSelection_WhenScopeOrLanguageChange()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        BrowserViewModel browser = main.Browser;
        IReadOnlyList<BrowserFilterOption>[] lists = [browser.InstrumentOptions, browser.ArtOptions, browser.Loops.ArtOptions, browser.Loops.StyleOptions];
        object?[] keys = [.. browser.InstrumentOptions.Select(option => option.Key)];
        BrowserFilterOption kept = browser.InstrumentOptions.Skip(1).First(option => AF.Mixer.ViewModels.Playground.PlaygroundViewModel.CanPlaceSound((InstrumentKind)option.Key!));
        browser.SelectedInstrumentOption = kept;
        BrowserFilterOption?[] selected = [kept, browser.SelectedArtOption, browser.Loops.SelectedArtOption, browser.Loops.SelectedStyleOption];

        main.ActiveView = WorkspaceView.Playground;
        main.ActiveView = WorkspaceView.Arrangement;
        main.ToggleLanguageCommand.Execute(null);

        // Dieselben Listen und dieselben gewählten Einträge: Nur so bleibt die Auswahl in der Oberfläche stehen.
        Assert.Equal<object>(lists, [browser.InstrumentOptions, browser.ArtOptions, browser.Loops.ArtOptions, browser.Loops.StyleOptions]);
        Assert.Same(selected[0], browser.SelectedInstrumentOption);
        Assert.Same(selected[1], browser.SelectedArtOption);
        Assert.Same(selected[2], browser.Loops.SelectedArtOption);
        Assert.Same(selected[3], browser.Loops.SelectedStyleOption);
        Assert.Equal(keys, browser.InstrumentOptions.Select(option => option.Key));
    }

    [Fact]
    public void Sounds_CombineSourceInstrumentAndType_AndCountTheirHits()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        BrowserViewModel browser = main.Browser;
        int all = browser.FilteredSounds.Count;

        // Am Anfang: alles; die ersten Einträge der Felder stehen für „Alle“ und zählen die ganze Liste.
        Assert.Equal(BrowserSource.All, browser.Source);
        Assert.True(browser.InstrumentOptions[0].IsAll);
        Assert.True(browser.ArtOptions[0].IsAll);
        Assert.Same(browser.InstrumentOptions[0], browser.SelectedInstrumentOption);
        Assert.Equal(all, browser.InstrumentOptions[0].Count);
        Assert.Equal(all, browser.ArtOptions[0].Count);
        Assert.Equal(all, browser.AllSoundsCount);
        Assert.False(browser.HasSoundFilter);
        Assert.Equal(all, browser.InstrumentOptions.Skip(1).Sum(option => option.Count));

        // Instrument wählen: Liste und die Zahlen des anderen Felds folgen.
        BrowserFilterOption mono = browser.InstrumentOptions.First(option => Equals(option.Key, InstrumentKind.MonoSynth));
        List<string> changed = [];
        browser.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        browser.SelectedInstrumentOption = mono;
        Assert.Contains(nameof(BrowserViewModel.FilteredSounds), changed);
        Assert.Contains(nameof(BrowserViewModel.SoundResultText), changed);
        Assert.True(browser.HasInstrumentFilter);
        Assert.True(browser.HasSoundFilter);
        Assert.Equal(mono.Count, browser.FilteredSounds.Count);
        Assert.All(browser.FilteredSounds, sound => Assert.Equal(InstrumentKind.MonoSynth, sound.Kind));
        Assert.Equal(browser.FilteredSounds.Count, browser.ArtOptions[0].Count);
        Assert.Same(browser.Categories.First(category => category.Kind == InstrumentKind.MonoSynth), browser.SelectedCategory);

        // Dazu eine Art: nur noch Bässe des AF Mono.
        BrowserFilterOption bass = browser.ArtOptions.First(option => Equals(option.Key, SoundArt.Bass));
        Assert.True(bass.Count > 0);
        int expected = bass.Count;
        browser.SelectedArtOption = bass;
        Assert.Equal(expected, browser.FilteredSounds.Count);
        Assert.All(browser.FilteredSounds, sound => Assert.Contains(SoundArt.Bass, sound.Arts));
        Assert.Null(browser.SelectedCategory); // mehr, als eine Kategorie sagen kann

        // Ein Auswahlfeld, das kurz „nichts“ meldet, ändert nichts.
        browser.SelectedArtOption = null;
        Assert.Same(bass, browser.SelectedArtOption);

        // Favoriten zählen mit, ohne dass die Liste neu aufgebaut werden muss.
        Assert.Equal(0, browser.FavoriteSoundsCount);
        browser.FilteredSounds[0].IsFavorite = true;
        Assert.Equal(1, browser.FavoriteSoundsCount);
        browser.Source = BrowserSource.Favorites;
        Assert.Single(browser.FilteredSounds);

        // Zurücksetzen: beide Felder auf „Alle“, die Dreier-Wahl bleibt.
        browser.ResetSoundFiltersCommand.Execute(null);
        Assert.False(browser.HasSoundFilter);
        Assert.Equal(BrowserSource.Favorites, browser.Source);
        Assert.Single(browser.FilteredSounds);
        browser.Source = BrowserSource.All;
        Assert.Equal(all, browser.FilteredSounds.Count);
    }

    [Fact]
    public void SoundTypes_ComeFromTheGroupsOfTheInstruments()
    {
        Assert.Equal([SoundArt.Bass], SoundArts.Of(InstrumentKind.MonoSynth, "AF Mono · Bass"));
        Assert.Equal([SoundArt.Keys, SoundArt.Pluck], SoundArts.Of(InstrumentKind.Wavetable, "AF Wave · Keys & Pluck"));
        Assert.Equal([SoundArt.Pad], SoundArts.Of(InstrumentKind.MonoSynth, "AF Mono · Pad & Drone"));
        Assert.Equal([SoundArt.Organ], SoundArts.Of(InstrumentKind.Organ, "AF Organ · Jazz"));
        Assert.Equal([SoundArt.Drums], SoundArts.Of(InstrumentKind.Pads, "House"));
        Assert.Equal([SoundArt.Keys], SoundArts.Of(InstrumentKind.Keys, "AF Keys · Layers & Splits"));
        Assert.Equal([SoundArt.Classics], SoundArts.Of(InstrumentKind.FmSynth, "ROM 1A"));
        Assert.Equal([SoundArt.Classics], SoundArts.Of(InstrumentKind.Poly, "AF Poly · Juno-60"));
        Assert.Equal([SoundArt.Other], SoundArts.Of(InstrumentKind.Poly, null));

        // Jeder Werksklang hat mindestens eine Art, und jede angebotene Art kommt vor.
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        Assert.All(main.Browser.FilteredSounds, sound => Assert.NotEmpty(sound.Arts));
        Assert.All(main.Browser.ArtOptions.Skip(1), option => Assert.True(option.Count > 0, option.Title));
    }

    [Fact]
    public void Loops_CombineSourceTypeAndStyle_AndCountTheirHits()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        LoopBrowserViewModel loops = main.Browser.Loops;
        int all = loops.FilteredLoops.Count;
        Assert.Equal(all, loops.ArtOptions[0].Count);
        Assert.Equal(all, loops.StyleOptions[0].Count);
        Assert.Equal(all, loops.AllLoopsCount);
        Assert.DoesNotContain(loops.ArtOptions, option => Equals(option.Key, LoopCategory.User));
        Assert.False(loops.HasLoopFilter);

        BrowserFilterOption drums = loops.ArtOptions.First(option => Equals(option.Key, LoopCategory.Drums));
        loops.SelectedArtOption = drums;
        Assert.True(loops.HasArtFilter);
        Assert.Equal(drums.Count, loops.FilteredLoops.Count);
        Assert.All(loops.FilteredLoops, loop => Assert.Equal(LoopCategory.Drums, loop.Category));
        Assert.Same(loops.Categories.First(choice => choice.Category == LoopCategory.Drums), loops.SelectedCategory);

        // Stil dazu: Die Zahl hinter dem Stil gilt schon für die gewählte Art.
        BrowserFilterOption style = loops.StyleOptions.Skip(1).First(option => option.Count > 0);
        int expected = style.Count;
        loops.SelectedStyleOption = style;
        Assert.Equal(expected, loops.FilteredLoops.Count);
        Assert.All(loops.FilteredLoops, loop => Assert.Equal(style.Key, loop.Genre));
        Assert.Null(loops.SelectedCategory);

        loops.ResetLoopFiltersCommand.Execute(null);
        Assert.False(loops.HasLoopFilter);
        Assert.Equal(all, loops.FilteredLoops.Count);

        // Eigene: ohne eigene Loop-Ordner leer; die ältere Kategorie „Eigene Loops“ meint dasselbe.
        loops.Source = BrowserSource.Own;
        Assert.Empty(loops.FilteredLoops);
        Assert.Equal(0, loops.OwnLoopsCount);
        Assert.Same(loops.Categories.First(choice => choice.Category == LoopCategory.User), loops.SelectedCategory);
        loops.SelectedCategory = loops.Categories[0];
        Assert.Equal(BrowserSource.All, loops.Source);
        Assert.Equal(all, loops.FilteredLoops.Count);
    }
}
