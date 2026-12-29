using GameStreamingHelper.Application.Updates;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Updates;

public class UpdateArgumentsTests
{
    [Fact]
    public void O_app_que_reabre_sabe_de_que_versao_veio() =>
        UpdateArguments.ParseUpdatedFrom(["--minimized", .. UpdateArguments.UpdatedFrom("0.3.0-preview.1")]).ShouldBe("0.3.0-preview.1");

    [Fact]
    public void Sem_o_aviso_ou_sem_a_versao_e_uma_abertura_comum()
    {
        UpdateArguments.ParseUpdatedFrom(["--minimized"]).ShouldBeNull();
        UpdateArguments.ParseUpdatedFrom([UpdateArguments.UpdatedFromFlag]).ShouldBeNull();
    }

    [Theory]
    [InlineData("http://localhost:8099/")]
    [InlineData("http://127.0.0.1:8099/")]
    public void O_teste_aceita_um_endereco_deste_PC(string address) =>
        UpdateArguments.ParseTest([UpdateArguments.TestFlag, address]).ShouldBe(new Uri(address));

    /// <summary>A command line must never make the app install something from outside.</summary>
    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("http://192.168.0.10/")]
    [InlineData("http://localhost.example.com/")]
    [InlineData("file:///C:/packages/")]
    [InlineData("C:\\packages")]
    [InlineData("--minimized")]
    public void O_teste_recusa_qualquer_outro_lugar(string address) =>
        UpdateArguments.ParseTest([UpdateArguments.TestFlag, address]).ShouldBeNull();
}
