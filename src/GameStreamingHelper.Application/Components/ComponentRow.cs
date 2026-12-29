using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>What the button of a program does when clicked.</summary>
public enum ComponentAction
{
    /// <summary>No button.</summary>
    None,

    /// <summary>Downloads and installs one that is missing, in one click.</summary>
    Install,

    /// <summary>Only downloads the new version of one that is there.</summary>
    Download,

    /// <summary>Installs the new version, already downloaded.</summary>
    Update,

    /// <summary>Opens the page of a Sunshine that was just installed: it only works after the person makes a user and a password there.</summary>
    Open,
}

/// <summary>The row of one program on the General screen: what it says, the button and the "Installed" mark
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E21).</summary>
/// <param name="Sentence">The UI string <c>Component.Row.&lt;Sentence&gt;</c>, whose {0} is the version on the PC, {1} the approved one and
/// {2} the percentage; null when there is nothing to say.</param>
/// <param name="Action">The next step, with the UI string <c>Component.Do.&lt;Action&gt;</c> on the button.</param>
/// <param name="CanClick">False while something is going on, with this program or another.</param>
/// <param name="Installed">It is on the PC, whatever the version.</param>
public sealed record ComponentRow(string? Sentence, ComponentAction Action, bool CanClick, bool Installed)
{
    public static ComponentRow For(ComponentState state, bool busy)
    {
        ArgumentNullException.ThrowIfNull(state);

        var action = ActionOf(state);
        return new ComponentRow(SentenceOf(state), action, !busy && action != ComponentAction.None, state.Standing != ComponentStanding.Missing);
    }

    private static ComponentAction ActionOf(ComponentState state) => state switch
    {
        { Standing: ComponentStanding.Missing } => ComponentAction.Install,
        { Standing: ComponentStanding.Old, Step: ComponentStep.Downloaded or ComponentStep.Installing } => ComponentAction.Update,
        { Standing: ComponentStanding.Old } => ComponentAction.Download,
        { Id: ComponentId.Sunshine, JustArrived: true, RestartNeeded: false } => ComponentAction.Open,
        _ => ComponentAction.None,
    };

    private static string? SentenceOf(ComponentState state) => state switch
    {
        // How to close each one is different.
        { Problem: ComponentProblem.ProgramOpen, Id: ComponentId.Playnite } => "ProgramOpen.Playnite",
        // The app works without this one.
        { Problem: ComponentProblem.SiteOut, Id: ComponentId.Rtss } => "SiteOut.Rtss",
        { Problem: not ComponentProblem.None } => state.Problem.ToString(),
        { Step: ComponentStep.Downloading or ComponentStep.Installing } => state.Step.ToString(),
        { RestartNeeded: true } => "RestartNeeded",
        { Id: ComponentId.Sunshine, JustArrived: true } => "JustArrived.Sunshine",
        { Standing: ComponentStanding.Old, Step: ComponentStep.Downloaded } => "Downloaded",
        // Why the app does not update it is different.
        { Standing: ComponentStanding.ByHand, Id: ComponentId.Playnite } => "ByHand.Playnite",
        { Standing: ComponentStanding.Ready or ComponentStanding.Missing } => null,
        _ => state.Standing.ToString(),
    };
}
