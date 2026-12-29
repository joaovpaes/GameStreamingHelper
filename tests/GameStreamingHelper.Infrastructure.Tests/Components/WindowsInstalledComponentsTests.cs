using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Components;

/// <summary>E21a: what each installer leaves in the registry, as seen on a clean machine (docs/plano/e21-resultado.md), on throwaway keys that
/// stand in for HKCU and HKLM.</summary>
public sealed class WindowsInstalledComponentsTests : IDisposable
{
    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";
    private const string Uninstall32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\";

    private readonly string _keyPath = @"Software\GameStreamingHelperTests\" + Guid.NewGuid().ToString("n");
    private readonly string _folder = Directory.CreateTempSubdirectory("gsh-components-").FullName;
    private readonly RegistryKey _user;
    private readonly RegistryKey _machine;
    private string? _portable;

    public WindowsInstalledComponentsTests()
    {
        _user = Registry.CurrentUser.CreateSubKey(_keyPath + @"\user");
        _machine = Registry.CurrentUser.CreateSubKey(_keyPath + @"\machine");
    }

    public void Dispose()
    {
        _user.Dispose();
        _machine.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(ComponentId.Sunshine)]
    [InlineData(ComponentId.Playnite)]
    [InlineData(ComponentId.ViGEmBus)]
    [InlineData(ComponentId.Rtss)]
    public void Num_PC_limpo_nada_e_encontrado(ComponentId id)
    {
        Add(_machine, Uninstall + "{11111111-1111-1111-1111-111111111111}", "Sunshine Settings", "9.9");

        Find(id).ShouldBeNull();
    }

    [Fact]
    public void Acha_o_Sunshine_do_msi()
    {
        Add(_machine, Uninstall + "{F4B3C08C-F867-4367-9465-6DAB091E5FB6}", "Sunshine", "2026.914.233613");

        Find(ComponentId.Sunshine).ShouldBe(new InstalledComponent("2026.914.233613"));
    }

    [Fact]
    public void Sunshine_do_instalador_antigo_so_a_pessoa_atualiza()
    {
        Add(_machine, Uninstall + "Sunshine", "Sunshine", "2025.924.154138");

        Find(ComponentId.Sunshine).ShouldBe(new InstalledComponent("2025.924.154138", CanUpdate: false));
    }

    [Fact]
    public void Com_os_dois_instaladores_vale_o_novo()
    {
        Add(_machine, Uninstall + "Sunshine", "Sunshine", "2025.924.154138");
        Add(_machine, Uninstall + "{F4B3C08C-F867-4367-9465-6DAB091E5FB6}", "Sunshine", "2026.914.233613");

        Find(ComponentId.Sunshine).ShouldBe(new InstalledComponent("2026.914.233613"));
    }

    [Fact]
    public void Acha_o_Playnite_instalado_para_a_pessoa()
    {
        Add(_user, Uninstall + "Playnite_is1", "Playnite", "10.67");

        Find(ComponentId.Playnite).ShouldBe(new InstalledComponent("10.67"));
    }

    [Fact]
    public void Playnite_portatil_conta_mas_se_atualiza_sozinho()
    {
        _portable = _folder;
        Find(ComponentId.Playnite).ShouldBeNull();

        File.WriteAllText(Path.Combine(_folder, "Playnite.dll"), string.Empty);

        Find(ComponentId.Playnite).ShouldBe(new InstalledComponent(null, CanUpdate: false));
    }

    [Fact]
    public void ViGEmBus_so_conta_com_o_driver_no_lugar()
    {
        Add(_machine, Uninstall + "{966606F3-2745-49E9-BF15-5C3EAA4E9077}", "ViGEm Bus Driver", "1.22.0");
        Find(ComponentId.ViGEmBus).ShouldBeNull();

        _machine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus").Dispose();

        Find(ComponentId.ViGEmBus).ShouldBe(new InstalledComponent("1.22.0"));
    }

    [Fact]
    public void Driver_sem_a_entrada_do_instalador_conta_sem_versao()
    {
        _machine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus").Dispose();

        Find(ComponentId.ViGEmBus).ShouldBe(new InstalledComponent(null));
    }

    [Theory]
    [InlineData(Uninstall)]
    [InlineData(Uninstall32)]
    public void Acha_o_RTSS_nas_duas_listas(string list)
    {
        Add(_machine, list + "RTSS", "RivaTuner Statistics Server 7.3.7", "7.3.7");

        Find(ComponentId.Rtss).ShouldBe(new InstalledComponent("7.3.7"));
    }

    [Fact]
    public void No_PC_de_verdade_so_le() =>
        Should.NotThrow(() => ApprovedComponents.All.Select(one => new WindowsInstalledComponents(() => null).Find(one.Id)).ToList());

    // E5b: the Health screen tells an unofficial Sunshine by who made it.
    [Fact]
    public void Diz_quem_fez_o_programa()
    {
        const string Path = Uninstall + "Sunshine";
        Add(_machine, Path, "Sunshine", "2026.914.233613");
        Find(ComponentId.Sunshine)!.Publisher.ShouldBeNull();

        using (RegistryKey key = _machine.CreateSubKey(Path))
        {
            key.SetValue("Publisher", "LizardByte");
        }

        Find(ComponentId.Sunshine)!.Publisher.ShouldBe("LizardByte");
    }

    private static void Add(RegistryKey root, string path, string name, string version)
    {
        using RegistryKey key = root.CreateSubKey(path);
        key.SetValue("DisplayName", name);
        key.SetValue("DisplayVersion", version);
    }

    private InstalledComponent? Find(ComponentId id) => new WindowsInstalledComponents(_user, _machine, () => _portable).Find(id);
}
