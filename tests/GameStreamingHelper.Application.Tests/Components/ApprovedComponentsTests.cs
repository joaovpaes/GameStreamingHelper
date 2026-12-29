using System.Text;
using System.Text.RegularExpressions;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21a: the approved list only has stable versions of the original projects (docs/adr/0041).</summary>
public sealed partial class ApprovedComponentsTests
{
    public static TheoryData<ComponentId> Ids => [.. Enum.GetValues<ComponentId>()];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Todo_componente_tem_uma_versao_estavel_e_arquivos_conferiveis(ComponentId id)
    {
        var component = ApprovedComponents.Of(id);

        component.Version.ShouldMatch(@"^\d+(\.\d+)+$");
        component.Address.Scheme.ShouldBe(Uri.UriSchemeHttps);
        foreach (var file in new[] { component.Download, component.Setup })
        {
            Sha256().IsMatch(file.Sha256).ShouldBeTrue();
            file.Bytes.ShouldBeGreaterThan(1_000_000);
            Path.GetFileName(file.Name).ShouldBe(file.Name);
        }
    }

    /// <summary>Written by hand: a new address means a new source, and that is a decision, not a version bump.</summary>
    [Theory]
    [InlineData(ComponentId.Sunshine, "https://github.com/SunshineStream/Sunshine/releases/download/")]
    [InlineData(ComponentId.Playnite, "https://github.com/JosefNemec/Playnite/releases/download/")]
    [InlineData(ComponentId.ViGEmBus, "https://github.com/nefarius/ViGEmBus/releases/download/")]
    [InlineData(ComponentId.Rtss, "https://ftp.nluug.nl/pub/games/PC/guru3d/afterburner/")]
    public void Cada_um_vem_do_projeto_original(ComponentId id, string source) =>
        ApprovedComponents.Of(id).Address.AbsoluteUri.ShouldStartWith(source);

    [Fact]
    public void So_o_RTSS_vem_dentro_de_um_zip() =>
        ApprovedComponents.All.Where(component => component.Download != component.Setup).Select(component => component.Id).ShouldBe([ComponentId.Rtss]);

    [Fact]
    public void So_o_Playnite_dispensa_administrador() =>
        ApprovedComponents.All.Where(component => !component.ForAllUsers).Select(component => component.Id).ShouldBe([ComponentId.Playnite]);

    [Fact]
    public void Nenhum_arquivo_toma_o_lugar_de_outro()
    {
        var names = ApprovedComponents.All.SelectMany(component => new[] { component.Download, component.Setup }.Distinct()).Select(file => file.Name).ToList();

        names.Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(names.Count);
    }

    [Theory]
    [InlineData("abc", true)]
    [InlineData("abd", false)]
    [InlineData("abcd", false)]
    public void Um_arquivo_so_e_o_aprovado_com_o_tamanho_e_o_SHA_256_certos(string content, bool expected)
    {
        // The SHA-256 of "abc", from the standard that defines it (FIPS 180-2).
        var file = new ApprovedFile("abc.txt", 3, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");

        file.Matches(new MemoryStream(Encoding.ASCII.GetBytes(content))).ShouldBe(expected);
    }

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256();
}
