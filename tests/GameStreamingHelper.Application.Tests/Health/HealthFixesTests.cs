using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Health;

/// <summary>E5c: what each button of the Health screen does.</summary>
public sealed class HealthFixesTests
{
    private const string SunshineLog = @"C:\Program Files\Sunshine\config\sunshine.log";
    private const string AppData = @"C:\Users\Ana\AppData\Roaming";
    private const string PlayniteData = AppData + @"\Playnite";

    private readonly FakeInstalled _installed = [];
    private readonly FakeWindows _windows = new();
    private readonly FakePlaynite _playnite = new();
    private readonly FakeInstaller _installer;
    private readonly HealthFixes _fixes;
    private AppSettings _settings = AppSettings.CreateDefault();

    public HealthFixesTests()
    {
        _installer = new FakeInstaller(_installed);
        var components = new ComponentService(
            _installed, new FakeDownloads(), _installer, _installer, () => false, new FakeTimeProvider(DateTimeOffset.UnixEpoch), new UpdateLog());
        _fixes = new HealthFixes(
            _windows,
            _windows,
            components,
            new PlayniteExtensionService(_playnite, FakePlaynite.Source),
            AppData,
            () => _settings,
            (change, _) =>
            {
                _settings = change(_settings);
                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task Instala_so_o_programa_da_linha()
    {
        (await RunAsync(HealthFix.InstallProgram, ComponentId.ViGEmBus)).ShouldBe(HealthAnswer.None);

        _installer.Runs.ShouldBe([[ComponentId.ViGEmBus]]);
        _installed.Keys.ShouldBe([ComponentId.ViGEmBus]);
    }

    [Fact]
    public async Task Passa_a_ler_o_registro_que_o_Sunshine_grava()
    {
        _windows.Log = SunshineLog;

        (await RunAsync(HealthFix.UseSunshineLog)).ShouldBe(HealthAnswer.None);

        _settings.SunshineLogPath.ShouldBe(SunshineLog);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(SunshineLog, false)]
    public async Task Sem_o_registro_no_PC_a_configuracao_fica_como_esta(string? log, bool isThere)
    {
        _settings = _settings with { SunshineLogPath = @"D:\old.log" };
        _windows.Log = log;
        _windows.IsLogThere = isThere;

        (await RunAsync(HealthFix.UseSunshineLog)).ShouldBe(HealthAnswer.Failed);

        _settings.SunshineLogPath.ShouldBe(@"D:\old.log");
    }

    [Fact]
    public async Task Instala_a_extensao_e_guarda_a_pasta()
    {
        _playnite.Folders.Add(PlayniteData);

        (await RunAsync(HealthFix.InstallExtension)).ShouldBe(HealthAnswer.None);

        _settings.Playnite.Folder.ShouldBe(PlayniteData);
        _playnite.Put.ShouldHaveSingleItem().ShouldStartWith(PlayniteData);
    }

    // E5f: it makes its data folder only when it opens.
    [Fact]
    public async Task Num_Playnite_recem_instalado_a_extensao_ja_entra()
    {
        await RunAsync(HealthFix.InstallProgram, ComponentId.Playnite);

        (await RunAsync(HealthFix.InstallExtension)).ShouldBe(HealthAnswer.None);

        _settings.Playnite.Folder.ShouldBe(PlayniteData);
        _playnite.Put.ShouldHaveSingleItem().ShouldStartWith(PlayniteData);
    }

    [Fact]
    public async Task Com_o_Playnite_aberto_a_extensao_espera_e_a_pessoa_sabe_por_que()
    {
        (await RunAsync(HealthFix.InstallExtension)).ShouldBe(HealthAnswer.Failed, "there is no folder of Playnite");
        _playnite.Folders.Add(PlayniteData);
        _playnite.IsHeld = true;

        (await RunAsync(HealthFix.InstallExtension)).ShouldBe(HealthAnswer.PlayniteOpen);

        _settings.Playnite.Folder.ShouldBeNull();
    }

    [Theory]
    [InlineData(HealthFix.StartRtss)]
    [InlineData(HealthFix.AllowRtss)]
    [InlineData(HealthFix.AllowAdministrator)]
    public async Task O_que_e_do_Windows_vai_a_quem_ja_fazia(HealthFix fix)
    {
        _windows.Answer = HealthAnswer.NotAllowed;

        (await RunAsync(fix)).ShouldBe(HealthAnswer.NotAllowed);

        _windows.Asked.ShouldBe([fix]);
    }

    // E22: each setting is in only one of the two programs of Playnite.
    [Theory]
    [InlineData(HealthFinding.PlayniteNotSetUp, false)]
    [InlineData(HealthFinding.PlayniteIgnoresController, true)]
    public async Task Abre_o_Playnite_onde_a_pessoa_resolve(HealthFinding finding, bool fullScreen)
    {
        _windows.Answer = HealthAnswer.PlayniteOpened;

        (await _fixes.RunAsync(new HealthItem(HealthSubject.Playnite, HealthLevel.Attention, finding, HealthFix.OpenPlaynite), TestContext.Current.CancellationToken))
            .ShouldBe(HealthAnswer.PlayniteOpened);

        _windows.InFullScreen.ShouldBe(fullScreen);
    }

    [Theory]
    [InlineData(HealthFix.None)]
    [InlineData(HealthFix.SetUpSunshine)]
    [InlineData(HealthFix.OpenSunshinePage)]
    [InlineData(HealthFix.OpenWindowsUpdate)]
    public async Task O_que_so_leva_a_outro_lugar_e_com_a_tela(HealthFix fix)
    {
        var before = _settings;

        (await RunAsync(fix)).ShouldBe(HealthAnswer.None);

        _settings.ShouldBeSameAs(before);
        _windows.Asked.ShouldBeEmpty();
        _installer.Runs.ShouldBeEmpty();
    }

    private Task<HealthAnswer> RunAsync(HealthFix fix, ComponentId? program = null) => _fixes.RunAsync(
        new HealthItem(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineMissing, fix, program), TestContext.Current.CancellationToken);

    private sealed class FakeWindows : IHealthActions, IHealthProbe
    {
        public HealthAnswer Answer { get; set; }

        public List<HealthFix> Asked { get; } = [];

        public string? Log { get; set; }

        public bool IsLogThere { get; set; } = true;

        /// <summary>How Playnite was opened; null when it was not.</summary>
        public bool? InFullScreen { get; private set; }

        public HealthAnswer OpenPlaynite(bool fullScreen)
        {
            InFullScreen = fullScreen;
            return Answer;
        }

        public Task<HealthAnswer> StartRtssAsync(CancellationToken cancellationToken) => Ask(HealthFix.StartRtss);

        public Task<HealthAnswer> AllowRtssAsync(CancellationToken cancellationToken) => Ask(HealthFix.AllowRtss);

        public Task<HealthAnswer> AllowAdministratorAsync(CancellationToken cancellationToken) => Ask(HealthFix.AllowAdministrator);

        public string? FindSunshineLog() => Log;

        public bool FileExists(string path) => IsLogThere;

        public IReadOnlyList<string> SampleLog(string path) => throw new NotSupportedException();

        public bool HasOldViGEmBusUpdater() => throw new NotSupportedException();

        public RtssFacts Rtss() => throw new NotSupportedException();

        public PlayniteOwnFacts Playnite(string? folder) => throw new NotSupportedException();

        public PlayniteExtensionState Extension(string? folder) => throw new NotSupportedException();

        public Task<ElevatedCloseSetupState> AdministratorAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public int WindowsBuild() => throw new NotSupportedException();

        private Task<HealthAnswer> Ask(HealthFix fix)
        {
            Asked.Add(fix);
            return Task.FromResult(Answer);
        }
    }

    /// <summary>A Playnite with its data in <see cref="Folders"/>, and the extension that comes with the app.</summary>
    private sealed class FakePlaynite : IPlayniteFiles
    {
        public const string Source = @"C:\App\playnite-extension\" + PlayniteExtensionService.FolderName;

        public HashSet<string> Folders { get; } = [];

        public List<string> Put { get; } = [];

        public bool IsHeld { get; set; }

        public bool DirectoryExists(string path) => Folders.Contains(path);

        public bool FileExists(string path) => Folders.Any(folder => path == folder + @"\config.json") || path.StartsWith(Source, StringComparison.Ordinal);

        public string? ReadText(string path) => path.StartsWith(Source, StringComparison.Ordinal) || Put.Any(folder => path.StartsWith(folder, StringComparison.Ordinal))
            ? "Id: " + PlayniteExtensionService.ExtensionId + "\nVersion: 1.0\n"
            : null;

        public void ReplaceDirectory(string source, string destination)
        {
            if (IsHeld)
            {
                throw new IOException("in use");
            }

            Put.Add(destination);
        }

        public void DeleteDirectory(string path) => throw new NotSupportedException();

        public bool IsPlayniteOpen() => IsHeld;
    }
}
