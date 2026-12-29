using System.Net;
using System.Text;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Infrastructure.Updates;
using Shouldly;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Updates;

/// <summary>Where the app looks for a new version, and what it leaves out of the list (ADR 0028, sections 3 and 5).</summary>
public class StableReleaseSourceTests
{
    private const string Page = "https://github.com/joaovpaes/GameStreamingHelper/releases/";

    private readonly FakeDownloader _internet = new();
    private readonly NullVelopackLogger _logger = new();

    [Fact]
    public void A_pagina_e_a_do_projeto() => VelopackUpdater.OfficialReleases.ShouldBe(new Uri(Page));

    /// <summary>The same address for everyone: no version, no Windows, no identifier (P11).</summary>
    [Fact]
    public async Task A_lista_vem_da_ultima_estavel_sem_dizer_nada_de_quem_pergunta()
    {
        await NewSource().GetReleaseFeed(_logger, ProductName.InstallerId, "stable", Guid.NewGuid(), Full("0.3.0"));

        _internet.Asked.ShouldBe([Page + "latest/download/releases.stable.json"]);
        _internet.Headers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sem_nenhuma_estavel_com_instalador_nao_ha_nada_novo()
    {
        _internet.Fails = new HttpRequestException("not found", null, HttpStatusCode.NotFound);

        var feed = await FeedForAsync("0.3.0");

        feed.Assets.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sem_internet_e_uma_falha_e_nao_a_resposta_de_que_esta_em_dia()
    {
        _internet.Fails = new HttpRequestException("no such host");

        await Should.ThrowAsync<HttpRequestException>(() => FeedForAsync("0.3.0"));
    }

    [Fact]
    public async Task Quem_tem_a_versao_de_onde_o_pacote_pequeno_saiu_pode_usa_lo()
    {
        var feed = await FeedForAsync("0.3.0");

        feed.Assets.Select(asset => asset.FileName).ShouldBe(["app-0.3.1-full.nupkg", "app-0.3.1-delta.nupkg", "app-0.3.0-full.nupkg"]);
    }

    /// <summary>Over any other version it could leave files of the two, with no error.</summary>
    [Theory]
    [InlineData("0.2.9")]
    [InlineData("0.3.1-preview.1")]
    [InlineData(null)]
    public async Task Quem_tem_outra_versao_baixa_o_pacote_inteiro(string? local)
    {
        var feed = await FeedForAsync(local);

        feed.Assets.ShouldAllBe(asset => asset.Type == VelopackAssetType.Full);
        feed.Assets.ShouldContain(asset => asset.FileName == "app-0.3.1-full.nupkg");
    }

    [Fact]
    public async Task O_pacote_vem_da_release_do_proprio_numero()
    {
        await NewSource().DownloadReleaseEntry(_logger, Full("0.3.1"), "C:\\somewhere", _ => { }, CancellationToken.None);

        _internet.Asked.ShouldBe([Page + "download/v0.3.1/app-0.3.1-full.nupkg"]);
    }

    private Task<VelopackAssetFeed> FeedForAsync(string? local) =>
        NewSource().GetReleaseFeed(_logger, ProductName.InstallerId, "stable", null, local is null ? null : Full(local));

    private StableReleaseSource NewSource() => new(_internet, new Uri(Page));

    private static VelopackAsset Full(string version) => new()
    {
        PackageId = ProductName.InstallerId,
        Version = SemanticVersion.Parse(version),
        Type = VelopackAssetType.Full,
        FileName = $"app-{version}-full.nupkg",
    };

    private sealed class FakeDownloader : IFileDownloader
    {
        private const string List = """
            {"Assets":[
              {"PackageId":"GameStreamingHelperApp","Version":"0.3.1","Type":"Full","FileName":"app-0.3.1-full.nupkg","SHA1":"A","SHA256":"A","Size":75000000},
              {"PackageId":"GameStreamingHelperApp","Version":"0.3.1","Type":"Delta","FileName":"app-0.3.1-delta.nupkg","SHA1":"B","SHA256":"B","Size":500000},
              {"PackageId":"GameStreamingHelperApp","Version":"0.3.0","Type":"Full","FileName":"app-0.3.0-full.nupkg","SHA1":"C","SHA256":"C","Size":75000000}
            ]}
            """;

        public Exception? Fails { get; set; }

        public List<string> Asked { get; } = [];

        public List<string> Headers { get; } = [];

        public Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            Ask(url, headers);
            return Fails is null ? Task.FromResult(Encoding.UTF8.GetBytes(List)) : Task.FromException<byte[]>(Fails);
        }

        public Task DownloadFile(
            string url, string targetFile, Action<int> progress, IDictionary<string, string>? headers = null, double timeout = 30, CancellationToken cancelToken = default)
        {
            Ask(url, headers);
            return Task.CompletedTask;
        }

        public Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30) =>
            throw new NotSupportedException();

        private void Ask(string url, IDictionary<string, string>? headers)
        {
            Asked.Add(url);
            Headers.AddRange(headers?.Keys ?? []);
        }
    }
}
