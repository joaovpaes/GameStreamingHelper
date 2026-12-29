using GameStreamingHelper.Infrastructure.Startup;
using Microsoft.Win32;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

// Uses a throwaway key under HKCU, never the real Run key, and removes it afterwards.
public sealed class WindowsStartupRegistrationTests : IDisposable
{
    private const string ExePath = @"C:\Program Files\GameStreamingHelper\GameStreamingHelper.exe";

    private readonly string _keyPath = string.Concat(@"Software\GameStreamingHelper.Tests\", Guid.NewGuid().ToString("N"));

    private string ApprovedKeyPath => _keyPath + @"\Approved";

    private WindowsStartupRegistration Create() => new(_keyPath, "GameStreamingHelperTest", ApprovedKeyPath);

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void Comeca_desligado()
    {
        Create().IsEnabled().ShouldBeFalse();
    }

    [Fact]
    public void Ligar_e_desligar_muda_o_estado()
    {
        var registration = Create();

        registration.Enable(ExePath);
        registration.IsEnabled().ShouldBeTrue();

        registration.Disable();
        registration.IsEnabled().ShouldBeFalse();
    }

    [Fact]
    public void Desligar_sem_estar_ligado_nao_da_erro()
    {
        Should.NotThrow(() => Create().Disable());
    }

    [Fact]
    public void O_comando_tem_o_caminho_entre_aspas_e_pede_minimizado()
    {
        WindowsStartupRegistration.BuildCommand(ExePath)
            .ShouldBe("\"C:\\Program Files\\GameStreamingHelper\\GameStreamingHelper.exe\" --minimized");
    }

    [Fact]
    public void Grava_o_comando_no_registro()
    {
        Create().Enable(ExePath);

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        key.ShouldNotBeNull();
        key.GetValue("GameStreamingHelperTest").ShouldBe(WindowsStartupRegistration.BuildCommand(ExePath));
    }

    [Fact]
    public void Corrige_o_caminho_quando_a_pasta_mudou()
    {
        var registration = Create();
        registration.Enable(@"C:\Old\GameStreamingHelper.exe");

        registration.RefreshIfStale(ExePath).ShouldBeTrue();

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        key.ShouldNotBeNull();
        key.GetValue("GameStreamingHelperTest").ShouldBe(WindowsStartupRegistration.BuildCommand(ExePath));
    }

    [Fact]
    public void Nao_mexe_quando_o_caminho_ja_esta_certo()
    {
        var registration = Create();
        registration.Enable(ExePath);

        registration.RefreshIfStale(ExePath).ShouldBeFalse();
    }

    [Fact]
    public void Nunca_liga_sozinho()
    {
        var registration = Create();

        registration.RefreshIfStale(ExePath).ShouldBeFalse();
        registration.IsEnabled().ShouldBeFalse();
    }

    // ADR 0028, section 4: the app that is being removed takes its own entry along, and only that.
    [Fact]
    public void Quem_desinstala_leva_a_propria_entrada()
    {
        Create().Enable(ExePath);

        Create().DisableFor(ExePath.ToUpperInvariant()).ShouldBeTrue();

        Create().IsEnabled().ShouldBeFalse();
    }

    [Fact]
    public void Quem_desinstala_deixa_a_entrada_de_outra_copia()
    {
        Create().Enable(@"C:\Zip\GameStreamingHelper.exe");

        Create().DisableFor(ExePath).ShouldBeFalse();

        ReadValue(_keyPath, "GameStreamingHelperTest").ShouldBe(WindowsStartupRegistration.BuildCommand(@"C:\Zip\GameStreamingHelper.exe"));
    }

    [Fact]
    public void Quem_desinstala_sem_entrada_nao_faz_nada() => Create().DisableFor(ExePath).ShouldBeFalse();

    // ADR 0071, item 5: the entry of the old name becomes the entry of the new one.
    [Fact]
    public void A_entrada_do_nome_antigo_vira_a_do_novo()
    {
        SetValue(_keyPath, "OldName", @"""C:\Old\Old.exe"" --minimized");

        Create().TakeOver("OldName", ExePath).ShouldBeTrue();

        ReadValue(_keyPath, "OldName").ShouldBeNull();
        ReadValue(_keyPath, "GameStreamingHelperTest").ShouldBe(WindowsStartupRegistration.BuildCommand(ExePath));
    }

    [Fact]
    public void Sem_a_entrada_antiga_nada_liga()
    {
        Create().TakeOver("OldName", ExePath).ShouldBeFalse();

        Create().IsEnabled().ShouldBeFalse();
    }

    [Theory]
    [InlineData(0x03, false)]
    [InlineData(0x07, false)]
    [InlineData(0x02, true)]
    [InlineData(0x06, true)]
    public void Quem_desligou_no_Gerenciador_de_Tarefas_continua_desligado(byte state, bool startsWithWindows)
    {
        SetValue(_keyPath, "OldName", @"""C:\Old\Old.exe"" --minimized");
        SetValue(ApprovedKeyPath, "OldName", new byte[] { state, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 });

        Create().TakeOver("OldName", ExePath).ShouldBeTrue();

        ReadValue(_keyPath, "OldName").ShouldBeNull();
        Create().IsEnabled().ShouldBe(startsWithWindows);
    }

    [Fact]
    public void Com_as_duas_entradas_fica_so_a_nova()
    {
        SetValue(_keyPath, "OldName", @"""C:\Old\Old.exe"" --minimized");
        Create().Enable(ExePath);

        Create().TakeOver("OldName", ExePath).ShouldBeTrue();

        ReadValue(_keyPath, "OldName").ShouldBeNull();
        Create().IsEnabled().ShouldBeTrue();
    }

    [Fact]
    public void Enquanto_o_nome_for_o_mesmo_a_entrada_fica_como_esta()
    {
        Create().Enable(@"C:\Old\GameStreamingHelper.exe");

        Create().TakeOver("gamestreaminghelperTEST", ExePath).ShouldBeFalse();

        ReadValue(_keyPath, "GameStreamingHelperTest").ShouldBe(WindowsStartupRegistration.BuildCommand(@"C:\Old\GameStreamingHelper.exe"));
    }

    private static void SetValue(string keyPath, string name, object value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);
        key.SetValue(name, value);
    }

    private static object? ReadValue(string keyPath, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(name);
    }

    [Theory]
    [InlineData("--minimized", true)]
    [InlineData("--MINIMIZED", true)]
    [InlineData("--other", false)]
    public void Reconhece_o_argumento_de_minimizado(string argument, bool expected)
    {
        WindowsStartupRegistration.IsMinimizedLaunch(["--first", argument]).ShouldBe(expected);
    }

    [Fact]
    public void Sem_argumentos_nao_e_minimizado()
    {
        WindowsStartupRegistration.IsMinimizedLaunch([]).ShouldBeFalse();
    }
}
