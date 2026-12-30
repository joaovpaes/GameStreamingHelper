using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Sunshine;

/// <summary>E52b: what the app sees of Sunshine, over a pretend Program Files.</summary>
public sealed class WindowsSunshineConfigurationTests : IDisposable
{
    private readonly string _programFiles = Directory.CreateTempSubdirectory("gsh-program-files-").FullName;
    private readonly string _config;
    private bool _hasViGEmBus;
    private bool _hasPlaynite;

    public WindowsSunshineConfigurationTests() => _config = Directory.CreateDirectory(Path.Combine(_programFiles, "Sunshine", "config")).FullName;

    public void Dispose() => Directory.Delete(_programFiles, recursive: true);

    [Fact]
    public void Le_os_dois_arquivos_do_Sunshine_instalado()
    {
        File.WriteAllText(Path.Combine(_config, "sunshine.conf"), "a = é\n");
        File.WriteAllText(Path.Combine(_config, "apps.json"), "{}");

        Look().ShouldBe(new SunshineLook(IsInstalled: true, new SunshineFiles("a = é\n", "{}"), CanUndo: false));
    }

    [Fact]
    public void Sunshine_recem_instalado_ainda_sem_arquivos_conta_como_instalado() =>
        Look().ShouldBe(new SunshineLook(IsInstalled: true, new SunshineFiles(string.Empty, null), CanUndo: false));

    [Fact]
    public void Sem_o_servico_ou_sem_a_pasta_nao_ha_Sunshine()
    {
        Look(service: null).IsInstalled.ShouldBeFalse();
        Look(@"D:\Sunshine\tools\sunshinesvc.exe").IsInstalled.ShouldBeFalse();
        Directory.Delete(_config);
        Look().IsInstalled.ShouldBeFalse();
    }

    [Fact]
    public void Arquivo_preso_ou_grande_demais_nao_e_lido()
    {
        string conf = Path.Combine(_config, "sunshine.conf");
        File.WriteAllText(conf, "a = 1");
        using (new FileStream(conf, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Look().ShouldBe(new SunshineLook(IsInstalled: true, null, CanUndo: false));
        }

        using (var big = new FileStream(conf, FileMode.Open))
        {
            big.SetLength(SunshineSetupContract.MaxFileBytes + 1);
        }

        Look().Files.ShouldBeNull();
    }

    [Fact]
    public void Ha_o_que_desfazer_quando_o_auxiliar_deixou_o_registro()
    {
        string record = Directory.CreateDirectory(Path.Combine(_programFiles, "GameStreamingHelper", "sunshine")).FullName;
        Look().CanUndo.ShouldBeFalse();
        File.WriteAllText(Path.Combine(record, "changes.json"), "{}");

        Look().CanUndo.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "sunshine.log")]
    [InlineData("log_path = outro.log # aqui\n", "outro.log")]
    public void O_log_do_Sunshine_diz_se_ele_usa_a_placa_AMD(string conf, string log)
    {
        File.WriteAllText(Path.Combine(_config, "sunshine.conf"), conf);
        Look().UsesAmd.ShouldBeFalse("it has not opened yet");
        string path = Path.Combine(_config, log);

        // Sunshine keeps it open for writing.
        using var open = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        open.Write("[2026-12-29 14:41:58.627]: Info: Found H.264 encoder: h264_amf [amdvce]\r\n"u8);
        open.Flush();

        Look().UsesAmd.ShouldBeTrue();
    }

    [Fact]
    public void Diz_se_o_ViGEmBus_esta_no_PC()
    {
        Look().HasViGEmBus.ShouldBeFalse();
        _hasViGEmBus = true;
        Look().HasViGEmBus.ShouldBeTrue();
        Look().HasPlaynite.ShouldBeFalse();
        _hasPlaynite = true;
        Look().HasPlaynite.ShouldBeTrue();
    }

    [Fact]
    public async Task Sem_o_auxiliar_ao_lado_do_app_nada_e_mudado()
    {
        var configuration = new WindowsSunshineConfiguration(Path.Combine(_programFiles, "missing.exe"), () => null, _programFiles);

        (await configuration.ApplyAsync(new SunshineFiles(string.Empty, null), SunshineParts.All, TestContext.Current.CancellationToken)).Outcome.ShouldBe(SunshineSetupOutcome.Failed);
        (await configuration.UndoAsync(new SunshineFiles(string.Empty, null), TestContext.Current.CancellationToken)).Outcome.ShouldBe(SunshineSetupOutcome.Failed);
    }

    private SunshineLook Look() => Look($"\"{_programFiles}\\Sunshine\\tools\\sunshinesvc.exe\"");

    private SunshineLook Look(string? service) => new WindowsSunshineConfiguration("missing.exe", () => service, _programFiles, () => _hasViGEmBus, () => _hasPlaynite).Look();
}
