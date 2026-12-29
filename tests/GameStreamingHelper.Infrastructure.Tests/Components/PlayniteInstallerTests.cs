using System.Security.Cryptography;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Components;

/// <summary>E21b: a harmless program of Windows stands for the installer of Playnite.</summary>
public sealed class PlayniteInstallerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("gsh-playnite-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("doskey.exe", ComponentInstallOutcome.Done, 0)]
    [InlineData("where.exe", ComponentInstallOutcome.Failed, 2)]
    public async Task O_codigo_de_saida_diz_se_deu_certo(string program, ComponentInstallOutcome outcome, int code)
    {
        var result = await NewInstaller().InstallAsync([Standing(program)], TestContext.Current.CancellationToken);

        result.ShouldBe([new ComponentInstallResult(outcome, code)]);
    }

    [Fact]
    public async Task Arquivo_trocado_depois_do_download_nao_roda()
    {
        var component = Standing("doskey.exe");
        await using (var file = new FileStream(Path.Combine(_folder, "setup.exe"), FileMode.Open, FileAccess.Write))
        {
            file.Seek(-1, SeekOrigin.End);
            file.WriteByte(0x5A);
        }

        var result = await NewInstaller().InstallAsync([component], TestContext.Current.CancellationToken);

        result.ShouldBe([new ComponentInstallResult(ComponentInstallOutcome.WrongFile)]);
    }

    [Fact]
    public async Task Arquivo_que_sumiu_nao_derruba_o_app()
    {
        var component = Standing("doskey.exe");
        File.Delete(Path.Combine(_folder, "setup.exe"));

        var result = await NewInstaller().InstallAsync([component], TestContext.Current.CancellationToken);

        result.Single().Outcome.ShouldBe(ComponentInstallOutcome.Failed);
    }

    [Fact]
    public async Task O_que_nao_e_programa_nao_derruba_o_app()
    {
        byte[] text = "isto nao e um programa"u8.ToArray();
        await File.WriteAllBytesAsync(Path.Combine(_folder, "setup.exe"), text, TestContext.Current.CancellationToken);

        var result = await NewInstaller().InstallAsync([Component(text)], TestContext.Current.CancellationToken);

        result.Single().Outcome.ShouldBe(ComponentInstallOutcome.Failed);
        result.Single().Code.ShouldNotBeNull();
    }

    [Fact]
    public void Playnite_aberto_e_dito_antes()
    {
        new PlayniteInstaller(() => true, _folder).IsOpen(ComponentId.Playnite).ShouldBeTrue();
        new PlayniteInstaller(() => true, _folder).IsOpen(ComponentId.Rtss).ShouldBeFalse();
        NewInstaller().IsOpen(ComponentId.Playnite).ShouldBeFalse();
    }

    private static ApprovedComponent Component(byte[] content)
    {
        var file = new ApprovedFile("setup.exe", content.Length, Convert.ToHexStringLower(SHA256.HashData(content)));
        return new ApprovedComponent(ComponentId.Playnite, "1.0", new Uri("https://example.org/setup.exe"), file, file, ForAllUsers: false);
    }

    private ApprovedComponent Standing(string program)
    {
        byte[] content = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, program));
        File.WriteAllBytes(Path.Combine(_folder, "setup.exe"), content);
        return Component(content);
    }

    private PlayniteInstaller NewInstaller() => new(() => false, _folder);
}
