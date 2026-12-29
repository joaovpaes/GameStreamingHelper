using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Components;

/// <summary>E21b: only the approved file, whole, is ever left in the folder.</summary>
public sealed class ComponentDownloadsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "gsh-downloads-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] _content = RandomNumberGenerator.GetBytes(300_000);
    private readonly FakeSite _site = new();
    private readonly List<int> _progress = [];

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task O_arquivo_aprovado_fica_na_pasta_e_o_andamento_chega_a_100()
    {
        _site.Answer = () => new ByteArrayContent(_content);
        var component = Component(_content);
        using var downloads = NewDownloads();
        downloads.IsHere(component).ShouldBeFalse();

        (await DownloadAsync(downloads, component)).ShouldBe(ComponentDownloadEnd.Here);

        downloads.IsHere(component).ShouldBeTrue();
        Files().ShouldBe(["program.exe"]);
        _progress[^1].ShouldBe(100);
        _progress.ShouldBe(_progress.Distinct().Order());
    }

    [Fact]
    public async Task O_pedido_nao_leva_nada_de_quem_usa()
    {
        _site.Answer = () => new ByteArrayContent(_content);
        using var downloads = NewDownloads();

        await DownloadAsync(downloads, Component(_content));

        var request = _site.Requests.ShouldHaveSingleItem();
        request.RequestUri.ShouldBe(new Uri("https://example.org/program.exe"));
        request.Headers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Um_byte_trocado_e_o_arquivo_vai_fora()
    {
        byte[] other = [.. _content];
        other[1234] ^= 1;
        _site.Answer = () => new ByteArrayContent(other);
        using var downloads = NewDownloads();

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.WrongFile);

        Files().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task Tamanho_diferente_do_aprovado_tambem_vai_fora(int extra)
    {
        _site.Answer = () => new ByteArrayContent([.. _content.Take(_content.Length + extra), .. new byte[Math.Max(0, extra)]]);
        using var downloads = NewDownloads();

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.WrongFile);

        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task Quem_manda_sem_parar_nao_enche_o_disco()
    {
        var endless = new EndlessStream();
        _site.Answer = () => new StreamContent(endless);
        using var downloads = NewDownloads();

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.WrongFile);

        endless.Given.ShouldBeLessThan(_content.Length + (1024 * 1024));
        Files().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Site_que_nao_da_o_arquivo_e_problema_do_site(HttpStatusCode status)
    {
        _site.Status = status;
        using var downloads = NewDownloads();

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.SiteOut);

        Files().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(SocketError.TimedOut)]
    [InlineData(SocketError.ConnectionRefused)]
    public async Task Site_que_nao_abre_a_conexao_e_problema_do_site(SocketError error)
    {
        _site.Failure = new HttpRequestException(HttpRequestError.ConnectionError, "no answer", new SocketException((int)error));
        using var downloads = NewDownloads();

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.SiteOut);

        Files().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, SocketError.HostNotFound)]
    [InlineData(HttpRequestError.ConnectionError, SocketError.NetworkUnreachable)]
    public async Task Sem_internet_a_culpa_nao_e_do_site(HttpRequestError kind, SocketError error)
    {
        _site.Failure = new HttpRequestException(kind, "no internet", new SocketException((int)error));
        using var downloads = NewDownloads();

        await Should.ThrowAsync<HttpRequestException>(() => DownloadAsync(downloads, Component(_content)));

        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task Site_que_aceita_e_nunca_responde_e_problema_do_site()
    {
        _site.IsSilent = true;
        using var downloads = NewDownloads(TimeSpan.FromMilliseconds(200));

        (await DownloadAsync(downloads, Component(_content))).ShouldBe(ComponentDownloadEnd.SiteOut);

        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task Download_que_para_de_andar_e_abandonado()
    {
        _site.Answer = () => new StreamContent(new SilentStream());
        using var downloads = NewDownloads(TimeSpan.FromMilliseconds(200));

        await Should.ThrowAsync<TimeoutException>(() => DownloadAsync(downloads, Component(_content)));

        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task Parar_no_meio_nao_deixa_arquivo_pela_metade()
    {
        _site.Answer = () => new StreamContent(new SilentStream());
        using var downloads = NewDownloads();
        using var stop = new CancellationTokenSource();
        Task<ComponentDownloadEnd> download = downloads.DownloadAsync(Component(_content), _progress.Add, stop.Token);

        await stop.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => download);
        Files().ShouldBeEmpty();
    }

    [Fact]
    public async Task Do_zip_so_fica_o_programa()
    {
        byte[] zip = Zip(("leia-me.txt", [1, 2, 3]), ("..\\..\\RTSS Setup.exe", _content));
        _site.Answer = () => new ByteArrayContent(zip);
        using var downloads = NewDownloads();
        var component = Zipped(zip, _content);

        (await DownloadAsync(downloads, component)).ShouldBe(ComponentDownloadEnd.Here);

        Files().ShouldBe(["program.exe"]);
        downloads.IsHere(component).ShouldBeTrue();
    }

    [Fact]
    public async Task Zip_sem_o_programa_aprovado_vai_fora()
    {
        byte[] other = [.. _content];
        other[0] ^= 1;
        foreach (byte[] zip in new[] { Zip(("setup.exe", other)), Zip(("leia-me.txt", [1, 2, 3])) })
        {
            _site.Answer = () => new ByteArrayContent(zip);
            using var downloads = NewDownloads();

            (await DownloadAsync(downloads, Zipped(zip, _content))).ShouldBe(ComponentDownloadEnd.WrongFile);

            Files().ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Apagar_tira_o_arquivo_e_nao_reclama_se_ele_nao_existe()
    {
        _site.Answer = () => new ByteArrayContent(_content);
        var component = Component(_content);
        using var downloads = NewDownloads();
        downloads.Delete(component);
        await DownloadAsync(downloads, component);

        downloads.Delete(component);

        Files().ShouldBeEmpty();
        downloads.IsHere(component).ShouldBeFalse();
    }

    [Fact]
    public async Task Arquivo_em_uso_nao_quebra_quem_apaga()
    {
        _site.Answer = () => new ByteArrayContent(_content);
        var component = Component(_content);
        using var downloads = NewDownloads();
        await DownloadAsync(downloads, component);
        using (new FileStream(Path.Combine(_folder, "program.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            downloads.IsHere(component).ShouldBeFalse();
            downloads.Delete(component);
        }

        Files().ShouldBe(["program.exe"]);
    }

    private static ApprovedFile File(string name, byte[] content) =>
        new(name, content.Length, Convert.ToHexStringLower(SHA256.HashData(content)));

    private static ApprovedComponent Component(byte[] content)
    {
        var file = File("program.exe", content);
        return new ApprovedComponent(ComponentId.Playnite, "1.0", new Uri("https://example.org/program.exe"), file, file, ForAllUsers: false);
    }

    private static ApprovedComponent Zipped(byte[] zip, byte[] program) => new(
        ComponentId.Rtss, "1.0", new Uri("https://example.org/program.zip"), File("program.zip", zip), File("program.exe", program), ForAllUsers: true);

    private static byte[] Zip(params (string Name, byte[] Content)[] files)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, byte[] content) in files)
            {
                using var entry = archive.CreateEntry(name).Open();
                entry.Write(content);
            }
        }

        return memory.ToArray();
    }

    private string[] Files() => Directory.Exists(_folder) ? [.. Directory.GetFiles(_folder).Select(Path.GetFileName)!] : [];

    private Task<ComponentDownloadEnd> DownloadAsync(ComponentDownloads downloads, ApprovedComponent component) =>
        downloads.DownloadAsync(component, _progress.Add, TestContext.Current.CancellationToken);

    private ComponentDownloads NewDownloads(TimeSpan? silence = null) => new(_folder, _site, silence);

    private sealed class FakeSite : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Func<HttpContent> Answer { get; set; } = () => new ByteArrayContent([]);

        /// <summary>The connection does not open.</summary>
        public HttpRequestException? Failure { get; set; }

        /// <summary>The connection opens, and nothing comes.</summary>
        public bool IsSilent { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (IsSilent)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return Failure is null ? new HttpResponseMessage(Status) { Content = Answer() } : throw Failure;
        }
    }

    private abstract class ReadStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class EndlessStream : ReadStream
    {
        public long Given { get; private set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Given += buffer.Length;
            return ValueTask.FromResult(buffer.Length);
        }
    }

    private sealed class SilentStream : ReadStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
