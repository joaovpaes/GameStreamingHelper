using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>Does what the auxiliary does with one prompt: installs with <paramref name="installer"/>, and then changes
/// <paramref name="sunshine"/>.</summary>
internal sealed class FakePcSetup(FakeInstaller installer, FakeSunshine sunshine) : IPcSetup
{
    /// <summary>What each prompt was for.</summary>
    public List<(ComponentId[] Programs, bool IsNew, SunshineParts Parts)> Asked { get; } = [];

    /// <summary>The person said no.</summary>
    public bool IsRefused { get; set; }

    public async Task<PcSetupResult> RunAsync(
        IReadOnlyList<ApprovedComponent> components, SunshineFiles? seen, SunshineParts parts, CancellationToken cancellationToken)
    {
        Asked.Add(([.. components.Select(component => component.Id)], seen is null, parts));
        if (IsRefused)
        {
            return PcSetupRequest.ResultOf(components, null);
        }

        var programs = await installer.InstallAsync(components, cancellationToken);
        if (seen is null && installer.DoNothing.Contains(ComponentId.Sunshine))
        {
            return new PcSetupResult(programs, null);
        }

        sunshine.IsInstalled = true;
        sunshine.HasViGEmBus |= components.Any(component => component.Id == ComponentId.ViGEmBus);
        if (seen is null)
        {
            sunshine.Files = new SunshineFiles(string.Empty, """{"apps":[]}""");
        }

        return new PcSetupResult(programs, await sunshine.ApplyAsync(seen ?? sunshine.Files!, parts, cancellationToken));
    }
}
