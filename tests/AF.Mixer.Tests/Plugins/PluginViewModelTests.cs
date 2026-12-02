using AF.Mixer.Model;
using AF.Mixer.Plugins;
using AF.Mixer.PluginInterop;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.PluginBrowser;

namespace AF.Mixer.Tests.Plugins;

public sealed class PluginViewModelTests
{
    private static readonly string[] PinnedThenTouched = ["42", "7"];
    private static readonly string[] InstrumentPinnedThenTouched = ["2", "1"];
    private static readonly string[] InstrumentPinned = ["2"];

    private static PluginDescription FakePlugin(string id, PluginKind kind, int parameterCount = 3) => new()
    {
        Format = PluginFormat.Clap,
        Path = "/nonexistent/" + id + ".clap",
        ClassId = id,
        Name = "Fake " + id,
        Vendor = "Test Vendor",
        Kind = kind,
        Parameters = [.. Enumerable.Range(0, parameterCount).Select(index => new PluginParameterDescription { Id = (uint)index, Name = "Param " + index, Minimum = 0, Maximum = 1, DefaultValue = 0.5 })],
    };

    [Fact]
    public void PluginTab_ListsFiltersAndGroupsPlugins()
    {
        PluginRuntime.Registry.Replace([new PluginFileRecord { Path = "/a.clap", Plugins = [FakePlugin("vm.fx", PluginKind.Effect), FakePlugin("vm.synth", PluginKind.Instrument)] }]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PluginBrowserViewModel plugins = main.Browser.Plugins;
        plugins.Refresh();
        Assert.Equal(2, plugins.FilteredPlugins.Count);
        plugins.Filter = PluginFilter.Instruments;
        PluginItemViewModel synth = Assert.Single(plugins.FilteredPlugins);
        Assert.True(synth.IsInstrument);
        plugins.Filter = PluginFilter.All;
        plugins.SearchText = "fx";
        Assert.Single(plugins.FilteredPlugins);
        plugins.SearchText = string.Empty;
        Assert.All(plugins.FilteredPlugins, item => Assert.Equal("Test Vendor", item.Vendor));
        main.Browser.ActiveTab = BrowserTab.Plugins;
        Assert.True(main.Browser.IsPluginsTab);
    }

    [Fact]
    public void PluginFavorites_AreStoredAndFilterTheList()
    {
        PluginRuntime.Registry.Replace([new PluginFileRecord { Path = "/a.clap", Plugins = [FakePlugin("fav.fx", PluginKind.Effect), FakePlugin("fav.synth", PluginKind.Instrument)] }]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PluginBrowserViewModel plugins = main.Browser.Plugins;
        plugins.Refresh();
        PluginItemViewModel synth = plugins.FilteredPlugins.Single(item => item.IsInstrument);
        Assert.False(synth.IsFavorite);

        plugins.Filter = PluginFilter.Favorites;
        Assert.Empty(plugins.FilteredPlugins);

        List<string?> raised = [];
        synth.PropertyChanged += (_, arguments) => raised.Add(arguments.PropertyName);
        synth.IsFavorite = true;
        Assert.Contains(nameof(synth.IsFavorite), raised);
        Assert.Same(synth, Assert.Single(plugins.FilteredPlugins));
        Assert.Contains(synth.Plugin.Key, main.AppSettings.FavoritePlugins);

        // Nach erneuter Prüfung der Plugins (neue Zeilen-Objekte) ist der Favorit noch da.
        plugins.Refresh();
        Assert.True(Assert.Single(plugins.FilteredPlugins).IsFavorite);

        plugins.FilteredPlugins[0].IsFavorite = false;
        Assert.Empty(plugins.FilteredPlugins);
        plugins.Filter = PluginFilter.All;
        Assert.Equal(2, plugins.FilteredPlugins.Count);
        PluginRuntime.Registry.Replace([]);
    }

    [Fact]
    public void AddingPlugins_PutsEffectsInTheChainAndInstrumentsOnNewTracks()
    {
        PluginDescription effect = FakePlugin("vm.fx2", PluginKind.Effect, parameterCount: 120);
        PluginDescription synth = FakePlugin("vm.synth2", PluginKind.Instrument);
        PluginRuntime.Registry.Replace([new PluginFileRecord { Path = "/b.clap", Plugins = [effect, synth] }]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        main.SelectTrack(track);
        main.AddPluginToTrack(effect, track);
        EffectDefinition definition = track.Runtime.Definition.Effects.Last();
        Assert.Equal(PluginParameters.KindFor(effect), definition.Kind);
        EffectViewModel card = main.Devices!.TargetFor(track)!.Effects.Last();
        Assert.True(card.IsPlugin);
        // Keine Reglerflut: Anfangs steht nur der Hinweis auf der Karte, kein einziger Regler.
        Assert.Empty(card.KnobParameters);
        Assert.Empty(card.ChoiceParameters);
        Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, main.Devices.Text("Plugins_CardHintEmpty"), 120), card.HiddenParameterText);
        card.ParameterFilter = "Param 11";
        Assert.Equal(11, card.PluginSearchResults.Count); // „Param 11“, „Param 110“ … „Param 119“
        card.ParameterFilter = "Param";
        Assert.Equal(InstrumentCardViewModel.MaximumPluginSearchResults, card.PluginSearchResults.Count);
        card.ParameterFilter = "Param 42";
        card.PluginSearchResults[0].TogglePinCommand.Execute(null);
        Assert.Equal("42", Assert.Single(card.KnobParameters).Info.Identifier);
        Assert.Contains("42", definition.PinnedPluginParameters);
        Assert.True(card.PluginSearchResults[0].IsPinned);
        card.ParameterFilter = string.Empty;
        Assert.Empty(card.PluginSearchResults);

        // Änderung in der Plugin-Oberfläche wird wie ein Reglerdreh übernommen (mit Rückgängig).
        main.QueuePluginEvent(new PluginInstanceEvent(definition.Identifier, PluginInstanceEventKind.ParameterEdited, 7, 0.9, string.Empty, effect.Name));
        main.ProcessPluginEvents();
        Assert.Equal(0.9, definition.Parameters["7"]);
        Assert.Equal(PinnedThenTouched, card.KnobParameters.Select(parameter => parameter.Info.Identifier).ToArray()); // angeheftet zuerst, dann zuletzt bewegt
        Assert.Equal(main.Devices.Text("Plugins_Pin"), card.KnobParameters.Last().ContextMenu[0].Title);
        main.UndoCommand.Execute(null);
        Assert.NotEqual(0.9, definition.Parameters.GetValueOrDefault("7", 0.5));

        int trackCount = main.Tracks.Count;
        main.AddPluginToTrack(synth, null);
        Assert.Equal(trackCount + 1, main.Tracks.Count);
        Assert.Equal(InstrumentKind.Plugin, main.Tracks[^1].Runtime.Definition.InstrumentKind);
        Assert.Equal(synth.Key, main.Tracks[^1].Runtime.Definition.PresetIdentifier);
        InstrumentCardViewModel instrument = main.Devices.TargetFor(main.Tracks[^1])!.InstrumentCard!;
        Assert.True(instrument.IsPlugin);
        Assert.Empty(instrument.KnobMacros);
        instrument.NotePluginParameterTouched("1");
        Assert.Equal("1", Assert.Single(instrument.KnobMacros).Identifier);
        instrument.MacroFilter = "Param 2";
        instrument.PluginSearchResults[0].TogglePinCommand.Execute(null);
        Assert.Equal(InstrumentPinnedThenTouched, instrument.KnobMacros.Select(macro => macro.Identifier).ToArray());
        Assert.Equal(InstrumentPinned, main.Tracks[^1].Runtime.Definition.PinnedPluginParameters.ToArray());
        Assert.Contains(main.AddInstrumentMenu, entry => entry.Children.Count > 0);
    }

    [Fact]
    public void EditsFromThePluginWindow_AreCoalescedPerFrame_AndKeepTheCardKnobsStable()
    {
        PluginDescription effect = FakePlugin("vm.flood.fx", PluginKind.Effect, parameterCount: 2_000);
        PluginDescription synth = FakePlugin("vm.flood.synth", PluginKind.Instrument, parameterCount: 2_000);
        PluginRuntime.Registry.Replace([new PluginFileRecord { Path = "/flood.clap", Plugins = [effect, synth] }]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        main.SelectTrack(track);
        main.AddPluginToTrack(effect, track);
        EffectDefinition definition = track.Runtime.Definition.Effects.Last();
        main.AddPluginToTrack(synth, null);
        TrackViewModel synthTrack = main.Tracks[^1];
        EffectViewModel card = main.Devices!.TargetFor(main.Tracks[0])!.Effects.Last();
        Assert.Same(definition, card.Definition);
        InstrumentCardViewModel instrument = main.Devices.TargetFor(synthTrack)!.InstrumentCard!;
        Guid synthKey = synthTrack.Runtime.Definition.Identifier;

        // Ein Regler im Plugin-Fenster wird gezogen: hunderte Meldungen je Bild, zwei Parameter im Wechsel.
        int knobListChanges = 0;
        card.PropertyChanged += (_, arguments) => knobListChanges += arguments.PropertyName == nameof(EffectViewModel.KnobParameters) ? 1 : 0;
        instrument.PropertyChanged += (_, arguments) => knobListChanges += arguments.PropertyName == nameof(InstrumentCardViewModel.KnobMacros) ? 1 : 0;
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        object? effectKnobs = null;
        object? instrumentKnobs = null;
        for (int frame = 0; frame < 20; frame++)
        {
            for (int index = 0; index < 300; index++)
            {
                double value = ((frame * 300) + index) / 6_000.0;
                main.QueuePluginEvent(new PluginInstanceEvent(definition.Identifier, PluginInstanceEventKind.ParameterEdited, (uint)(7 + (index % 2)), value, string.Empty, effect.Name));
                main.QueuePluginEvent(new PluginInstanceEvent(synthKey, PluginInstanceEventKind.ParameterEdited, (uint)(3 + (index % 2)), value, string.Empty, synth.Name));
            }

            main.ProcessPluginEvents();
            if (frame == 0)
            {
                effectKnobs = card.KnobParameters;
                instrumentKnobs = instrument.KnobMacros;
            }

            // Dieselbe Liste in jedem Bild: Die Regler der Karte werden nicht bei jeder Bewegung neu aufgebaut.
            Assert.Same(effectKnobs, card.KnobParameters);
            Assert.Same(instrumentKnobs, instrument.KnobMacros);
        }

        // 12 000 Meldungen in 20 Bildern – früher je Meldung eine volle Aktualisierung (Sekunden), jetzt je Bild eine.
        Assert.True(watch.ElapsedMilliseconds < 1_500, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal(2, knobListChanges);
        Assert.Equal(5_999 / 6_000.0, definition.Parameters["8"], 9);
        Assert.Equal(5_998 / 6_000.0, definition.Parameters["7"], 9);
        Assert.Equal(5_999 / 6_000.0, synthTrack.Runtime.Definition.InstrumentMacros["4"], 9);
        Assert.Equal("7,8", string.Join(',', card.KnobParameters.Select(parameter => parameter.Info.Identifier).Order()));
        Assert.Equal("3,4", string.Join(',', instrument.KnobMacros.Select(macro => macro.Identifier).Order()));

        // Preset-Wechsel im Plugin (alle Parameter auf einmal): übernommen, aber keine Reglerflut und kein Rückgängig je Parameter.
        for (int index = 0; index < 2_000; index++)
        {
            main.QueuePluginEvent(new PluginInstanceEvent(definition.Identifier, PluginInstanceEventKind.ParameterEdited, (uint)index, 0.25, string.Empty, effect.Name));
            main.QueuePluginEvent(new PluginInstanceEvent(synthKey, PluginInstanceEventKind.ParameterEdited, (uint)index, 0.25, string.Empty, synth.Name));
        }

        main.ProcessPluginEvents();
        Assert.Equal(0.25, definition.Parameters["1999"]);
        Assert.Equal(0.25, synthTrack.Runtime.Definition.InstrumentMacros["1999"]);
        Assert.Equal(2, card.KnobParameters.Count());
        Assert.Equal(2, instrument.KnobMacros.Count());
        Assert.Equal(2, knobListChanges);
    }

    [Fact]
    public void ParameterInfos_AreBuiltOncePerDescriptionAndSkipPlaceholders()
    {
        PluginDescription plugin = FakePlugin("vm.cache", PluginKind.Instrument, parameterCount: 5);
        plugin.Parameters.Add(new PluginParameterDescription { Id = 99, Name = "MIDI CC 0|1", IsAutomatable = false });
        IReadOnlyList<AF.Mixer.Dsp.Effects.EffectParameterInfo> first = PluginParameters.Infos(plugin, out uint[] firstIds);
        IReadOnlyList<AF.Mixer.Dsp.Effects.EffectParameterInfo> second = PluginParameters.Infos(plugin, out uint[] secondIds);
        Assert.Same(first, second);
        Assert.Same(firstIds, secondIds);
        Assert.Equal(5, first.Count);
        Assert.DoesNotContain(99u, firstIds);
    }

    [Fact]
    public void MissingPlugins_AreReportedAndSkipped()
    {
        PluginRuntime.Registry.Replace([]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        track.Runtime.Definition.Effects.Add(new EffectDefinition { Kind = "plugin:clap:not.installed" });
        Assert.Contains("clap:not.installed", main.MissingPluginKeys());
        Assert.Null(track.Runtime.Effects.InstanceFor(track.Runtime.Definition.Effects[^1]));
    }
}
