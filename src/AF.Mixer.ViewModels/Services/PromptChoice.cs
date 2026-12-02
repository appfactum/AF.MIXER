namespace AF.Mixer.ViewModels.Services;

/// <summary>Ein Auswahlfeld in einer kurzen Eingabe (<see cref="IDialogService.PromptTextWithChoices"/>).</summary>
/// <param name="Label">Beschriftung über dem Feld.</param>
/// <param name="Options">Einträge zur Wahl.</param>
/// <param name="SelectedIndex">Anfangs gewählter Eintrag.</param>
public sealed record PromptChoice(string Label, IReadOnlyList<string> Options, int SelectedIndex);

/// <summary>Antwort auf eine Eingabe mit Auswahlfeldern.</summary>
/// <param name="Text">Eingegebener Text.</param>
/// <param name="SelectedIndices">Gewählter Eintrag je Auswahlfeld, in deren Reihenfolge.</param>
public sealed record PromptAnswer(string Text, IReadOnlyList<int> SelectedIndices);
