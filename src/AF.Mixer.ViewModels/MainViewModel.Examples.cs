using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Ein Beispielprojekt in Menü und Ersteinrichtung.</summary>
public sealed class ExampleProjectItemViewModel
{
    /// <summary>Erzeugt den Eintrag.</summary>
    public ExampleProjectItemViewModel(ExampleProjectInfo info, string title, string description, IRelayCommand openCommand)
    {
        Info = info;
        Title = title;
        Description = description;
        OpenCommand = openCommand;
    }

    /// <summary>Angaben zum Beispiel.</summary>
    public ExampleProjectInfo Info { get; }

    /// <summary>Name („Morgenlicht – Pop“).</summary>
    public string Title { get; }

    /// <summary>Was man darin entdecken kann.</summary>
    public string Description { get; }

    /// <summary>Öffnet das Beispiel.</summary>
    public IRelayCommand OpenCommand { get; }
}

/// <summary>Beispielprojekte (Etappe 9 und 16; Menü „Projekt → Beispielprojekte“ und Ersteinrichtung).</summary>
public sealed partial class MainViewModel
{
    /// <summary>Befehle der Beispiele (Menü, Befehlspalette).</summary>
    public IReadOnlyDictionary<ExampleProjectKind, IRelayCommand> OpenExampleCommands { get; private set; } = new Dictionary<ExampleProjectKind, IRelayCommand>();

    /// <summary>Beispiele mit übersetzten Texten (für die Ersteinrichtung).</summary>
    public IReadOnlyList<ExampleProjectItemViewModel> ExampleProjectItems
        => [.. ExampleProjects.All.Select(info => new ExampleProjectItemViewModel(info, _localizationService[info.TitleKey], _localizationService[info.DescriptionKey], OpenExampleCommands[info.Kind]))];

    /// <summary>Öffnet ein Beispielprojekt (ungespeichert, Name des Beispiels).</summary>
    public void OpenExampleProject(ExampleProjectKind kind)
    {
        LoadProject(ExampleProjects.Create(kind, key => _localizationService[key]), projectFilePath: null);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Example_Opened"], _project.Name);
    }

    private static string ExampleCommandIdentifier(ExampleProjectKind kind) => "project.example." + kind.ToString().ToLowerInvariant();

    private void DefineExampleCommands()
    {
        Dictionary<ExampleProjectKind, IRelayCommand> commands = [];
        foreach (ExampleProjectInfo info in ExampleProjects.All)
        {
            RelayCommand command = new(() => OpenExampleProject(info.Kind));
            commands[info.Kind] = command;
            Define(ExampleCommandIdentifier(info.Kind), "Menu_Project", info.TitleKey, info.DescriptionKey, command);
        }

        OpenExampleCommands = commands;
    }

    private MenuEntryViewModel ExamplesSubmenu()
        => MenuEntryViewModel.Submenu(_localizationService["Menu_Examples"], [.. ExampleProjects.All.Select(info => Entry(ExampleCommandIdentifier(info.Kind)))]);
}
