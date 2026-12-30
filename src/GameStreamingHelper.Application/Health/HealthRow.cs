using GameStreamingHelper.Application.Components;

namespace GameStreamingHelper.Application.Health;

/// <summary>What a line of the Health screen offers, and what it says about the last click
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5).</summary>
/// <param name="Fix">What the button does; <see cref="HealthFix.None"/> without one.</param>
/// <param name="Do">The UI string <c>Health.Do.&lt;Do&gt;</c> of the button; null without one.</param>
/// <param name="CanClick">False while something is going on, with this line or another.</param>
/// <param name="Note">The UI string of a second line; null without one. A <c>Component.Row</c> one takes the version on the PC in {0}, the
/// approved one in {1} and the percentage in {2}.</param>
public sealed record HealthRow(HealthFix Fix, string? Do, bool CanClick, string? Note)
{
    /// <param name="item">The line.</param>
    /// <param name="state">What the screen shows.</param>
    /// <param name="program">Where the program of the line stands; null for a line about something else.</param>
    /// <param name="busy">Programs are being installed, or Sunshine is being changed.</param>
    public static HealthRow For(HealthItem item, HealthState state, ComponentState? program, bool busy)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(state);

        // A Sunshine that has just arrived only works after the person makes a user and a password on its page.
        var row = program is null ? null : ComponentRow.For(program, busy);
        var fix = item.Fix == HealthFix.None && row?.Action == ComponentAction.Open ? HealthFix.OpenSunshinePage : item.Fix;
        return new HealthRow(fix, LabelOf(item, fix), !busy && state.Fixing is null && fix != HealthFix.None, NoteOf(item, state, program, row));
    }

    /// <summary>The line the warning on top of the screen is about: the first one a click can fix, or else the first one.</summary>
    public static HealthItem? First(HealthState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var attention = state.Attention;
        return attention.FirstOrDefault(item => item.Fix != HealthFix.None) ?? (attention is [var first, ..] ? first : null);
    }

    private static string? LabelOf(HealthItem item, HealthFix fix) => fix switch
    {
        HealthFix.None => null,
        HealthFix.InstallProgram => item.Detail is null ? "Install" : "Update",
        HealthFix.SetUpSunshine => "See",
        HealthFix.OpenSunshinePage => "OpenPage",
        HealthFix.OpenPlaynite => "OpenPlaynite",
        HealthFix.OpenWindowsUpdate => "OpenUpdate",
        HealthFix.InstallExtension => item.Finding == HealthFinding.ExtensionOld ? "Update" : "Install",
        HealthFix.AllowAdministrator when item.Level != HealthLevel.Attention => "Allow",
        _ => "Fix",
    };

    private static string? NoteOf(HealthItem item, HealthState state, ComponentState? program, ComponentRow? row)
    {
        if (program is { Problem: not ComponentProblem.None } or { Step: ComponentStep.Downloading or ComponentStep.Installing }
            or { RestartNeeded: true } or { JustArrived: true })
        {
            return row?.Sentence is { } sentence ? "Component.Row." + sentence : null;
        }

        return state.Fixing == item.Subject ? "Health.Fixing"
            : state.Answered == item.Subject && state.Answer != HealthAnswer.None ? "Health.Answer." + state.Answer
            : null;
    }
}
