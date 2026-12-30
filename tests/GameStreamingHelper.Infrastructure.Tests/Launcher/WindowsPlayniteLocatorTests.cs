using System.Text.Json;
using GameStreamingHelper.Infrastructure.Launcher;
using Microsoft.Win32;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Launcher;

/// <summary>E22a (ADR 0062, addendum 16): the gate finds the Playnite of the person by itself.</summary>
public sealed class WindowsPlayniteLocatorTests : IDisposable
{
    private const string Entry = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Playnite_is1";

    private readonly string _keyPath = @"Software\GameStreamingHelperTests\" + Guid.NewGuid().ToString("n");
    private readonly string _folder = Directory.CreateTempSubdirectory("gsh-locator-").FullName;
    private readonly RegistryKey _user;

    public WindowsPlayniteLocatorTests() => _user = Registry.CurrentUser.CreateSubKey(_keyPath);

    private string Settings => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        _user.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Sem_Playnite_no_PC_nao_acha_nada() => Find().ShouldBeNull();

    [Fact]
    public void Acha_o_instalado_na_pasta_que_a_pessoa_escolheu()
    {
        string program = Playnite("escolhida por mim");
        // As its installer writes it, with the bar at the end.
        SayInstalledIn(Path.GetDirectoryName(program) + @"\");

        Find().ShouldBe(program);
    }

    [Fact]
    public void Acha_o_instalado_na_pasta_de_sempre_mesmo_sem_o_registro()
    {
        string program = Playnite(Path.Combine("local", "Playnite"));

        Find().ShouldBe(program);
    }

    // It was moved, or removed by hand: the entry stayed.
    [Fact]
    public void Registro_de_uma_pasta_sem_o_Playnite_nao_vale()
    {
        string program = Playnite(Path.Combine("local", "Playnite"));
        SayInstalledIn(Path.Combine(_folder, "sumiu"));

        Find().ShouldBe(program);
    }

    // The person told the app to use this one.
    [Fact]
    public void O_portatil_informado_no_app_vem_antes_do_instalado()
    {
        SayInstalledIn(Path.GetDirectoryName(Playnite("instalado"))!);
        string portable = Playnite("portatil");
        SaySettings(Path.GetDirectoryName(portable));

        Find().ShouldBe(portable);
    }

    // For an installed one, the folder in the settings is the one of its data, with no program in it.
    [Fact]
    public void Pasta_de_dados_nas_configuracoes_nao_atrapalha()
    {
        string program = Playnite("instalado");
        SayInstalledIn(Path.GetDirectoryName(program)!);
        SaySettings(Directory.CreateDirectory(Path.Combine(_folder, "dados")).FullName);

        Find().ShouldBe(program);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"playnite":null}""")]
    [InlineData("""{"playnite":{"folder":7}}""")]
    [InlineData("""{"playnite":{"folder":"Playnite"}}""")]
    public void Configuracao_estranha_so_deixa_de_ajudar(string settings)
    {
        string program = Playnite("instalado");
        SayInstalledIn(Path.GetDirectoryName(program)!);
        File.WriteAllText(Settings, settings);

        Find().ShouldBe(program);
    }

    // Read from wherever Sunshine started the gate, it could be any folder.
    [Theory]
    [InlineData("Playnite")]
    [InlineData("")]
    [InlineData(@"\Playnite")]
    public void Pasta_incompleta_no_registro_nao_vale(string folder)
    {
        SayInstalledIn(folder);

        Find().ShouldBeNull();
    }

    private string? Find() => new WindowsPlayniteLocator(_user, Settings, Path.Combine(_folder, "local")).Find();

    private string Playnite(string folder)
    {
        string program = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, folder)).FullName, WindowsPlayniteLocator.ProgramName);
        File.WriteAllText(program, "x");
        return program;
    }

    private void SayInstalledIn(string folder)
    {
        using var entry = _user.CreateSubKey(Entry);
        entry.SetValue("InstallLocation", folder);
    }

    private void SaySettings(string? folder) => File.WriteAllText(Settings, JsonSerializer.Serialize(new { schemaVersion = 1, playnite = new { folder } }));
}
