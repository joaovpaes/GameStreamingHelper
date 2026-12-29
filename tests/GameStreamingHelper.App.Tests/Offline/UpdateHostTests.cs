using System.Windows.Controls;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Offline;

/// <summary>E4c (ADR 0028, section 3): the app looking for a new version by itself, and the texts of its notices.</summary>
[Collection(Sta.Collection)]
public sealed class UpdateHostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-updates-" + Guid.NewGuid().ToString("N"));

    public UpdateHostTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_copy_of_the_zip_never_looks_for_a_version()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);

        host.PrepareUpdates(testReleases: null);
        host.StartUpdateWatch();

        host.Updates.ShouldBeNull();
        host.UpdateWatch.ShouldBeNull();
    }

    [Fact]
    public async Task Closing_the_app_does_not_wait_for_the_next_look()
    {
        var updater = new IdleUpdater();
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        host.UseUpdater(updater, () => false);
        host.StartUpdateWatch();

        // The first look comes 2 minutes after the app opens: closing must cut that wait short.
        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        updater.Looks.ShouldBe(0);
    }

    [Fact]
    public async Task The_click_on_a_notice_goes_to_the_General_screen()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);

        string? page = Sta.Run(() =>
        {
            var window = new MainWindow(host, new FakeMainWindowEnvironment());
            window.ShowGeneral();
            return ((ListBoxItem)((ListBox)window.FindName("NavList")).SelectedItem).Name;
        });

        page.ShouldBe("NavGeneral");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_notice_has_a_title_and_a_text_that_names_the_version(string language)
    {
        AppUpdateNotice[] notices =
        [
            AppUpdateNotice.Waiting(new AppUpdate("0.3.1", 1, Downloaded: false)),
            AppUpdateNotice.Waiting(new AppUpdate("0.3.1", 1, Downloaded: true)),
            AppUpdateNotice.Reopened(updated: true, "0.3.1"),
            AppUpdateNotice.Reopened(updated: false, "0.3.0"),
        ];

        var wrong = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            try
            {
                var resources = System.Windows.Application.Current;
                return notices
                    .Where(notice => resources.TryFindResource(notice.TextKey + ".Title") is not string { Length: > 0 }
                        || resources.TryFindResource(notice.TextKey + ".Text") is not string text
                        || !text.Contains("{0}", StringComparison.Ordinal))
                    .Select(notice => notice.TextKey)
                    .ToArray();
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }
        });

        wrong.ShouldBeEmpty();
    }

    private sealed class IdleUpdater : IAppUpdater
    {
        public string CurrentVersion => "0.3.0";

        public int Looks { get; private set; }

        public Task<AppUpdate?> LookAsync(CancellationToken cancellationToken)
        {
            Looks++;
            return Task.FromResult<AppUpdate?>(null);
        }

        public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

        public void InstallOnceClosed(IReadOnlyList<string> restartArguments) => throw new NotSupportedException();
    }
}
