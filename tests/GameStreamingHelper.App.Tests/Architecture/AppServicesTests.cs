using System.Text.RegularExpressions;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>M15 (ADR 0006, addendum 1): the list of the pieces of the app. The compiler no longer checks that a piece has all it needs,
/// so these tests do. Making a piece changes nothing on the PC: what acts only acts when it is asked to.</summary>
public sealed class AppServicesTests : IDisposable
{
    private static readonly string[] _sessionOrder =
    [
        "PrimaryDisplayModule",
        "HdrModule",
        "RtssFpsLimitModule",
        "LauncherModule",
        "PlayniteAudioModule",
        "PlayniteDesktopModule",
        "PlayniteSessionModule",
        "SilentLaunchersModule",
        "HideTaskbarModule",
        "SessionBackdropModule",
        "PlayniteInputModule",
        "RtssOsdModule",
        "HideCursorModule",
    ];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-services-" + Guid.NewGuid().ToString("N"));

    public AppServicesTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Every_piece_has_all_it_needs_and_there_is_one_of_each(bool offline)
    {
        await using var services = Build(offline, new NoBackdrop());
        var pieces = Pieces();
        pieces.Length.ShouldBeGreaterThan(50);

        foreach (var piece in pieces)
        {
            object? made = services.GetService(piece);
            if (!offline)
            {
                made.ShouldNotBeNull(piece.Name);
            }

            services.GetService(piece).ShouldBeSameAs(made);
        }
    }

    [Fact]
    public async Task A_session_starts_in_the_same_order_as_always()
    {
        await using var services = Build(offline: false, new NoBackdrop());

        Order(services).ShouldBe(_sessionOrder);
    }

    [Fact]
    public async Task Without_the_black_window_the_order_is_the_same_without_it()
    {
        await using var services = Build(offline: false, backdrop: null);

        Order(services).ShouldBe(_sessionOrder.Where(name => name != "SessionBackdropModule"));
    }

    [Fact]
    public async Task What_the_session_uses_is_what_the_app_asks_by_name()
    {
        await using var services = Build(offline: false, new NoBackdrop());

        foreach (var module in services.GetServices<IEnvironmentModule>())
        {
            services.GetService(module.GetType()).ShouldBeSameAs(module);
        }
    }

    [Fact]
    public async Task An_offline_host_has_nothing_that_changes_the_pc()
    {
        await using var services = Build(offline: true, new NoBackdrop());

        services.GetServices<IEnvironmentModule>().ShouldBeEmpty();
    }

    /// <summary>A piece of the list that the host also makes by hand would be a second one, with a state of its own.</summary>
    [Fact]
    public void The_host_makes_none_of_the_pieces_by_hand()
    {
        var listed = Regex.Matches(ListText(), @"\bAdd\w+<(?:\w+,\s*)?(\w+)>\(").Select(match => match.Groups[1].Value).Distinct().ToArray();
        listed.ShouldContain("WindowsProcessController");
        // These two are made to be handed to the list: the settings are read before anything else exists.
        string[] before = ["FeatureFlags", "FileSettingsFileStore"];

        foreach (string piece in listed.Except(before))
        {
            SourceCode.FilesWith(new Regex($@"\bnew\s+{piece}\("))
                .Where(file => file.StartsWith("AppHost", StringComparison.Ordinal))
                .ShouldBeEmpty(piece);
        }
    }

    private static string ListText() =>
        File.ReadAllText(Path.Combine(ReferencePictures.RepositoryRoot, "src", "GameStreamingHelper.App", "Services", "AppServices.cs"));

    /// <summary>The types of the list, read from the container itself: a new line is checked with no change here.</summary>
    private Type[] Pieces()
    {
        var services = new ServiceCollection();
        AppServices.Describe(services, Paths(), Settings(), new SettingsService(new FileSettingsFileStore()), new ListDiagnosticLog(), new NoBackdrop(), offline: false);
        return [.. services.Where(piece => !piece.IsKeyedService).Select(piece => piece.ServiceType).Distinct()];
    }

    private static string[] Order(ServiceProvider services) =>
        [.. services.GetServices<IEnvironmentModule>().Select(module => module.GetType().Name)];

    private ServiceProvider Build(bool offline, ISessionBackdrop? backdrop) =>
        AppServices.Build(Paths(), Settings(), new SettingsService(new FileSettingsFileStore()), new ListDiagnosticLog(), backdrop, offline);

    private static CurrentSettingsHolder Settings() => new(AppSettings.CreateDefault());

    private AppPaths Paths() => new(
        Path.Combine(_folder, "settings.json"),
        Path.Combine(_folder, "session.json"),
        Path.Combine(_folder, "paused.json"),
        Path.Combine(_folder, "devices.json"));

    private sealed class NoBackdrop : ISessionBackdrop
    {
        public Task ShowAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> HideAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
