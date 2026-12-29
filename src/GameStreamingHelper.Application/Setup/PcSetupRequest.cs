using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Setup;

/// <summary>How the single prompt ended.</summary>
/// <param name="Programs">One for each program, in the order they were asked for.</param>
/// <param name="Sunshine">Null when the change was not even tried: what it needs did not install.</param>
public sealed record PcSetupResult(IReadOnlyList<ComponentInstallResult> Programs, SunshineSetupResult? Sunshine);

/// <summary>Installs programs for the whole PC and changes Sunshine, with one administrator prompt (P4).</summary>
public interface IPcSetup
{
    /// <param name="components">At least one.</param>
    /// <param name="seen">The files of Sunshine the person saw; null when there was none, and one of <paramref name="components"/> is it.</param>
    /// <param name="parts">At least one.</param>
    /// <param name="cancellationToken">Stops waiting. What already began goes on by itself.</param>
    Task<PcSetupResult> RunAsync(IReadOnlyList<ApprovedComponent> components, SunshineFiles? seen, SunshineParts parts, CancellationToken cancellationToken);
}

/// <summary>What the app says to the auxiliary for the two things at once, and what its answer means
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 13).</summary>
public static class PcSetupRequest
{
    /// <param name="sid">The account that clicked: the auxiliary refuses when another one approved the prompt.</param>
    /// <param name="components">What to install.</param>
    /// <param name="seen">What the person saw of Sunshine; null when there was none.</param>
    /// <param name="parts">What the person chose.</param>
    public static string ArgumentsFor(string sid, IReadOnlyList<ApprovedComponent> components, SunshineFiles? seen, SunshineParts parts)
    {
        ArgumentNullException.ThrowIfNull(components);
        return string.Join(
            ' ',
            [
                PcSetupContract.Verb,
                sid,
                seen?.Fingerprint ?? PcSetupContract.NewSunshine,
                .. components.Select(component => ComponentSetupContract.NameOf(component.Id)),
                .. SunshineSetupContract.EachPart.Where(part => parts.HasFlag(part)).Select(SunshineSetupContract.NameOf),
            ]);
    }

    /// <param name="components">What was asked for.</param>
    /// <param name="exitCode">Null when the prompt was refused.</param>
    public static PcSetupResult ResultOf(IReadOnlyList<ApprovedComponent> components, int? exitCode)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (exitCode is not { } code)
        {
            return new PcSetupResult(Each(null), new SunshineSetupResult(SunshineRequest.OutcomeOf(null), null));
        }

        (int programs, int? sunshine) = PcSetupAnswer.Read(code);
        return new PcSetupResult(Each(programs), sunshine is null ? null : new SunshineSetupResult(SunshineRequest.OutcomeOf(sunshine), exitCode));

        ComponentInstallResult[] Each(int? answer) =>
            [.. components.Select(component => new ComponentInstallResult(AdministratorRequest.OutcomeOf(component.Id, answer), exitCode))];
    }
}
