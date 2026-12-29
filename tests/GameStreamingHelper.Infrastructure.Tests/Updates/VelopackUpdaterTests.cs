using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Infrastructure.Updates;
using Shouldly;
using Velopack.Locators;
using Velopack.Sources;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Updates;

/// <summary>The real Velopack over a folder of the test, with the internet faked (ADR 0028, section 3): which version it offers and what it
/// leaves on the PC. Installing is proved by <c>scripts/ci-smoke-update.ps1</c>.</summary>
public sealed class VelopackUpdaterTests : IDisposable
{
    private const string Newest = "0.3.1";

    private readonly string _packages = Path.Combine(Path.GetTempPath(), "gsh-packages-" + Guid.NewGuid().ToString("N"));
    private readonly OnePackageOnline _internet = new(Newest);

    public VelopackUpdaterTests() => Directory.CreateDirectory(_packages);

    public void Dispose() => Directory.Delete(_packages, recursive: true);

    /// <summary>T8: a preview and a candidate go to the stable version, also to the one of their own number.</summary>
    [Theory]
    [InlineData("0.3.0")]
    [InlineData("0.3.0-preview.2")]
    [InlineData("0.3.1-rc.1")]
    public async Task Oferece_a_estavel_mais_nova_a_quem_usa_estavel_preview_ou_candidata(string installed)
    {
        var updater = NewUpdater(installed);

        var update = await updater.LookAsync(CancellationToken.None);

        updater.CurrentVersion.ShouldBe(installed);
        update.ShouldBe(new AppUpdate(Newest, _internet.Package.Length, Downloaded: false));
    }

    /// <summary>T8: whoever is ahead of the stable version is told nothing, and never goes back.</summary>
    [Theory]
    [InlineData("0.3.1")]
    [InlineData("0.4.0-preview.1")]
    public async Task Nao_oferece_a_mesma_versao_nem_uma_mais_velha(string installed) =>
        (await NewUpdater(installed).LookAsync(CancellationToken.None)).ShouldBeNull();

    [Fact]
    public async Task Baixa_o_pacote_conta_o_andamento_e_na_proxima_vez_sabe_que_ele_ja_esta_no_PC()
    {
        var updater = NewUpdater("0.3.0");
        await updater.LookAsync(CancellationToken.None);
        var progress = new List<int>();

        await updater.DownloadAsync(progress.Add, CancellationToken.None);

        progress.ShouldNotBeEmpty();
        progress[^1].ShouldBe(100);
        Directory.GetFiles(_packages, "*.nupkg").Select(Path.GetFileName).ShouldBe([_internet.FileName]);
        var again = await NewUpdater("0.3.0").LookAsync(CancellationToken.None);
        again.ShouldNotBeNull().Downloaded.ShouldBeTrue();
    }

    [Fact]
    public async Task Pacote_que_chega_estragado_e_recusado()
    {
        var updater = NewUpdater("0.3.0");
        await updater.LookAsync(CancellationToken.None);
        _internet.Broken = true;

        await Should.ThrowAsync<Exception>(() => updater.DownloadAsync(_ => { }, CancellationToken.None));

        Directory.GetFiles(_packages, "*.nupkg").ShouldBeEmpty();
    }

    [Fact]
    public async Task Quem_desiste_da_procura_nao_espera_a_internet()
    {
        _internet.Hold = new TaskCompletionSource();
        using var closing = new CancellationTokenSource();
        var look = NewUpdater("0.3.0").LookAsync(closing.Token);

        await closing.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => look);
        _internet.Hold.SetResult();
    }

    [Fact]
    public async Task Sem_ter_achado_nada_nao_baixa_nem_instala()
    {
        var updater = NewUpdater("0.3.0");

        await Should.ThrowAsync<InvalidOperationException>(() => updater.DownloadAsync(_ => { }, CancellationToken.None));
        Should.Throw<InvalidOperationException>(() => updater.InstallOnceClosed([]));
    }

    private VelopackUpdater NewUpdater(string installed) => new(
        new Uri("https://example.invalid/releases/"), _internet, new TestVelopackLocator(ProductName.InstallerId, installed, _packages));

    /// <summary>A releases page with one stable version, whose package is as small as Velopack accepts.</summary>
    private sealed class OnePackageOnline(string version) : IFileDownloader
    {
        public byte[] Package { get; } = NewPackage(version);

        public string FileName { get; } = $"{ProductName.InstallerId}-{version}-stable-full.nupkg";

        public bool Broken { get; set; }

        /// <summary>Keeps the answer from coming until it is set.</summary>
        public TaskCompletionSource? Hold { get; set; }

        public async Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            if (Hold is not null)
            {
                await Hold.Task;
            }

            string size = Package.Length.ToString(CultureInfo.InvariantCulture);
            string sha256 = Convert.ToHexString(SHA256.HashData(Package));
            return Encoding.UTF8.GetBytes(
                $$"""{"Assets":[{"PackageId":"{{ProductName.InstallerId}}","Version":"{{version}}","Type":"Full","FileName":"{{FileName}}","SHA256":"{{sha256}}","Size":{{size}}}]}""");
        }

        public Task DownloadFile(
            string url, string targetFile, Action<int> progress, IDictionary<string, string>? headers = null, double timeout = 30, CancellationToken cancelToken = default)
        {
            progress(50);
            return File.WriteAllBytesAsync(targetFile, Broken ? [.. Package.Reverse()] : Package, cancelToken);
        }

        public Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30) =>
            throw new NotSupportedException();

        private static byte[] NewPackage(string version)
        {
            using var bytes = new MemoryStream();
            using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create))
            {
                using var nuspec = new StreamWriter(zip.CreateEntry(ProductName.InstallerId + ".nuspec").Open());
                nuspec.Write(
                    $"""
                    <?xml version="1.0" encoding="utf-8"?>
                    <package xmlns="http://schemas.microsoft.com/packaging/2010/07/nuspec.xsd"><metadata>
                    <id>{ProductName.InstallerId}</id><version>{version}</version><title>test</title><authors>test</authors><description>test</description>
                    <channel>stable</channel><mainExe>test.exe</mainExe>
                    </metadata></package>
                    """);
            }

            return bytes.ToArray();
        }
    }
}
