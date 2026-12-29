namespace GameStreamingHelper.Application.Updates;

/// <summary>What the button of the "Updates" row does when clicked.</summary>
public enum AppUpdateAction
{
    Look,
    Download,
    Install,
}

/// <summary>The "Updates" row of the General screen for each state: which sentence, which button and whether it can be clicked
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
/// <param name="Sentence">The UI string <c>Update.Row.&lt;Sentence&gt;</c>.</param>
/// <param name="Action">The next step, with the UI string <c>Update.Do.&lt;Action&gt;</c> on the button.</param>
/// <param name="CanClick">False while something is going on.</param>
public sealed record AppUpdateRow(string Sentence, AppUpdateAction Action, bool CanClick)
{
    public static AppUpdateRow For(AppUpdateState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var action = state.Step switch
        {
            AppUpdateStep.Available or AppUpdateStep.Downloading => AppUpdateAction.Download,
            AppUpdateStep.Downloaded or AppUpdateStep.Installing => AppUpdateAction.Install,
            _ => AppUpdateAction.Look,
        };
        bool canClick = state.Step is not (AppUpdateStep.Looking or AppUpdateStep.Downloading or AppUpdateStep.Installing);
        string sentence = state.Problem == AppUpdateProblem.None ? state.Step.ToString() : state.Problem.ToString();
        return new AppUpdateRow(sentence, action, canClick);
    }
}
