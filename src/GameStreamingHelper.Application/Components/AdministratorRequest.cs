using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>What the app says to the auxiliary that installs programs as administrator, and what its answer means
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 11).</summary>
public static class AdministratorRequest
{
    /// <param name="sid">The account that clicked: the auxiliary refuses when another one approved the prompt.</param>
    /// <param name="components">What to install.</param>
    public static string ArgumentsFor(string sid, IReadOnlyList<ApprovedComponent> components) =>
        string.Join(' ', [ComponentSetupContract.Verb, sid, .. components.Select(component => ComponentSetupContract.NameOf(component.Id))]);

    /// <param name="id">The program asked about.</param>
    /// <param name="exitCode">Null when the prompt was refused.</param>
    public static ComponentInstallOutcome OutcomeOf(ComponentId id, int? exitCode) => exitCode switch
    {
        null => ComponentInstallOutcome.NotAllowed,
        (int)ElevatedCloseSetupExitCode.OtherAccount => ComponentInstallOutcome.OtherAccount,
        { } code => ComponentSetupAnswer.For(id, code) switch
        {
            ComponentSetupOutcome.Done => ComponentInstallOutcome.Done,
            ComponentSetupOutcome.RestartNeeded => ComponentInstallOutcome.RestartNeeded,
            ComponentSetupOutcome.WrongFile => ComponentInstallOutcome.WrongFile,
            ComponentSetupOutcome.InUse => ComponentInstallOutcome.InUse,
            ComponentSetupOutcome.StreamOn => ComponentInstallOutcome.StreamOn,
            ComponentSetupOutcome.Busy => ComponentInstallOutcome.Busy,
            _ => ComponentInstallOutcome.Failed,
        },
    };
}
