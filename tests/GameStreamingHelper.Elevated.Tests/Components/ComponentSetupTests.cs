using System.Diagnostics;
using System.Security.Cryptography;
using GameStreamingHelper.Elevated.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Elevated.Tests.Components;

/// <summary>E21c (ADR 0017, section 11), over real folders in a throwaway place and an installer that only takes notes: this runs as
/// administrator on the person's PC, so what it refuses matters as much as what it installs.</summary>
public sealed class ComponentSetupTests : IDisposable
{
    private static readonly byte[] _content = RandomNumberGenerator.GetBytes(200_000);

    private readonly string _root = Directory.CreateTempSubdirectory("gsh-component-setup-").FullName;
    private readonly string _downloads;
    private readonly string _protected;
    private readonly FakeSystem _system = new();

    public ComponentSetupTests()
    {
        _downloads = Directory.CreateDirectory(Path.Combine(_root, "downloads")).FullName;
        _protected = Path.Combine(_root, "protected");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Cada_um_roda_da_pasta_protegida_e_nada_fica_para_tras()
    {
        var programs = new[] { Downloaded(ComponentId.Sunshine, "sunshine.msi"), Downloaded(ComponentId.ViGEmBus, "vigembus.exe"), Downloaded(ComponentId.Rtss, "rtss.exe") };

        int code = Install(programs);

        foreach (var program in programs)
        {
            ComponentSetupAnswer.For(program.Id, code).ShouldBe(ComponentSetupOutcome.Done);
        }

        string msiexec = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
        string work = Path.Combine(_protected, "setup");
        _system.Runs.ShouldBe(
        [
            (msiexec, $"/i \"{work}\\sunshine\\sunshine.msi\" /qn /norestart", $@"{work}\sunshine\temp"),
            ($@"{work}\vigembus\vigembus.exe", "/exenoui /extract", $@"{work}\vigembus\temp"),
            (msiexec, $"/i \"{work}\\vigembus\\A4E9077\\ViGEmBus.x64.msi\" /qn /norestart", $@"{work}\vigembus\temp"),
            ($@"{work}\rtss\rtss.exe", @"/S /D=C:\Program Files (x86)\RivaTuner Statistics Server", $@"{work}\rtss\temp"),
        ]);
        _system.TemporaryFoldersWereThere.ShouldBeTrue();
        Directory.Exists(_protected).ShouldBeFalse("it was made only for this");
        File.Exists(Path.Combine(_downloads, "sunshine.msi")).ShouldBeTrue("the app deletes it once it sees the program installed");
    }

    [Fact]
    public void O_auxiliar_que_ja_mora_na_pasta_protegida_fica()
    {
        Directory.CreateDirectory(_protected);
        File.WriteAllText(Path.Combine(_protected, ElevatedCloseContract.ExecutableName), "auxiliary");

        Install(Downloaded(ComponentId.Rtss, "rtss.exe"));

        Directory.GetFileSystemEntries(_protected).Select(Path.GetFileName).ShouldBe([ElevatedCloseContract.ExecutableName]);
    }

    [Fact]
    public void Arquivo_trocado_na_pasta_da_pessoa_nao_roda()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        byte[] other = [.. _content];
        other[^1] ^= 1;
        File.WriteAllBytes(Path.Combine(_downloads, "rtss.exe"), other);

        Outcome(program).ShouldBe(ComponentSetupOutcome.WrongFile);

        _system.Runs.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(199_999)]
    [InlineData(200_001)]
    public void Arquivo_de_outro_tamanho_nem_e_copiado(int bytes)
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        File.WriteAllBytes(Path.Combine(_downloads, "rtss.exe"), new byte[bytes]);

        Outcome(program).ShouldBe(ComponentSetupOutcome.WrongFile);

        _system.Runs.ShouldBeEmpty();
    }

    [Fact]
    public void Sem_o_arquivo_nada_roda()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        Directory.Delete(_downloads, recursive: true);

        Outcome(program).ShouldBe(ComponentSetupOutcome.WrongFile);

        _system.Runs.ShouldBeEmpty();
    }

    [Fact]
    public void Pasta_de_downloads_que_e_um_link_nao_e_seguida()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        string elsewhere = Path.Combine(_root, "elsewhere");
        Directory.Move(_downloads, elsewhere);
        Junction(_downloads, elsewhere);

        Outcome(program).ShouldBe(ComponentSetupOutcome.WrongFile);

        _system.Runs.ShouldBeEmpty();
        Directory.Delete(_downloads);
    }

    [Fact]
    public void Pasta_protegida_que_e_um_link_para_tudo()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        string elsewhere = Directory.CreateDirectory(Path.Combine(_root, "elsewhere")).FullName;
        File.WriteAllText(Path.Combine(elsewhere, "important.txt"), "x");
        Junction(_protected, elsewhere);

        Install(program).ShouldBe((int)ElevatedCloseSetupExitCode.UnsafeFolder);

        _system.Runs.ShouldBeEmpty();
        Directory.GetFileSystemEntries(elsewhere).Length.ShouldBe(1);
        Directory.Delete(_protected);
    }

    [Fact]
    public void Link_no_lugar_da_pasta_de_trabalho_para_tudo()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        string elsewhere = Directory.CreateDirectory(Path.Combine(_root, "elsewhere")).FullName;
        File.WriteAllText(Path.Combine(elsewhere, "important.txt"), "x");
        Directory.CreateDirectory(_protected);

        // Made while the folder was being locked: the links are looked for again after it.
        int code = Setup(folder =>
        {
            Junction(Path.Combine(folder, "setup"), elsewhere);
            return true;
        }).Install([program]);

        code.ShouldBe((int)ElevatedCloseSetupExitCode.UnsafeFolder);
        _system.Runs.ShouldBeEmpty();
        File.Exists(Path.Combine(elsewhere, "important.txt")).ShouldBeTrue();
        Directory.Delete(Path.Combine(_protected, "setup"));
    }

    [Fact]
    public void Pasta_que_nao_deu_para_trancar_nao_e_usada()
    {
        Setup(_ => false).Install([Downloaded(ComponentId.Rtss, "rtss.exe")]).ShouldBe((int)ElevatedCloseSetupExitCode.UnsafeFolder);

        _system.Runs.ShouldBeEmpty();
    }

    [Fact]
    public void O_que_uma_instalacao_interrompida_deixou_sai_antes()
    {
        string left = Directory.CreateDirectory(Path.Combine(_protected, "setup", "rtss", "temp")).FullName;
        File.WriteAllText(Path.Combine(left, "version.dll"), "left behind");
        bool wasThere = true;
        _system.OnRun = _ => wasThere = File.Exists(Path.Combine(left, "version.dll"));

        Outcome(Downloaded(ComponentId.Rtss, "rtss.exe")).ShouldBe(ComponentSetupOutcome.Done);

        wasThere.ShouldBeFalse();
    }

    [Fact]
    public void Duas_ao_mesmo_tempo_nao_se_atrapalham()
    {
        var program = Downloaded(ComponentId.Rtss, "rtss.exe");
        ComponentSetupOutcome? second = null;
        _system.OnRun = _ =>
        {
            _system.OnRun = null;
            second = Outcome(program);
        };

        Outcome(program).ShouldBe(ComponentSetupOutcome.Done);

        second.ShouldBe(ComponentSetupOutcome.Busy);
        _system.Runs.Count.ShouldBe(1);
    }

    [Fact]
    public void Com_transmissao_nada_roda_nem_o_que_viria_depois()
    {
        var sunshine = Downloaded(ComponentId.Sunshine, "sunshine.msi");
        var rtss = Downloaded(ComponentId.Rtss, "rtss.exe");
        _system.OnRun = _ => _system.StreamOn = true;

        int code = Install(sunshine, rtss);

        ComponentSetupAnswer.For(ComponentId.Sunshine, code).ShouldBe(ComponentSetupOutcome.Done);
        ComponentSetupAnswer.For(ComponentId.Rtss, code).ShouldBe(ComponentSetupOutcome.StreamOn);
        _system.Runs.Count.ShouldBe(1);
    }

    [Fact]
    public void Programa_em_uso_nao_chega_a_perguntar_se_reinicia_o_PC()
    {
        _system.InUse.Add(ComponentId.Rtss);

        Outcome(Downloaded(ComponentId.Rtss, "rtss.exe")).ShouldBe(ComponentSetupOutcome.InUse);

        _system.Runs.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, ComponentSetupOutcome.Done)]
    [InlineData(3010, ComponentSetupOutcome.RestartNeeded)]
    [InlineData(1641, ComponentSetupOutcome.RestartNeeded)]
    [InlineData(1618, ComponentSetupOutcome.Busy)]
    [InlineData(1603, ComponentSetupOutcome.Failed)]
    [InlineData(null, ComponentSetupOutcome.Failed)]
    public void O_codigo_do_instalador_vira_resposta(int? code, ComponentSetupOutcome expected)
    {
        _system.Answer = _ => code;

        Outcome(Downloaded(ComponentId.Sunshine, "sunshine.msi")).ShouldBe(expected);
    }

    [Fact]
    public void ViGEmBus_que_nao_extraiu_nao_instala()
    {
        _system.Answer = program => program.EndsWith("vigembus.exe", StringComparison.Ordinal) ? 1 : 0;

        Outcome(Downloaded(ComponentId.ViGEmBus, "vigembus.exe")).ShouldBe(ComponentSetupOutcome.Failed);

        _system.Runs.Count.ShouldBe(1);
    }

    [Fact]
    public void Um_que_falha_nao_para_os_outros()
    {
        var sunshine = Downloaded(ComponentId.Sunshine, "sunshine.msi");
        var rtss = Downloaded(ComponentId.Rtss, "rtss.exe");
        File.Delete(Path.Combine(_downloads, "sunshine.msi"));

        int code = Install(sunshine, rtss);

        ComponentSetupAnswer.For(ComponentId.Sunshine, code).ShouldBe(ComponentSetupOutcome.WrongFile);
        ComponentSetupAnswer.For(ComponentId.Rtss, code).ShouldBe(ComponentSetupOutcome.Done);
    }

    private static void Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        process.WaitForExit(10_000).ShouldBeTrue();
        process.ExitCode.ShouldBe(0);
    }

    private ApprovedComponent Downloaded(ComponentId id, string name)
    {
        File.WriteAllBytes(Path.Combine(_downloads, name), _content);
        var file = new ApprovedFile(name, _content.Length, Convert.ToHexStringLower(SHA256.HashData(_content)));
        return new ApprovedComponent(id, "1.0", new Uri("https://example.org/" + name), file, file, ForAllUsers: true);
    }

    private ComponentSetupOutcome? Outcome(ApprovedComponent program) => ComponentSetupAnswer.For(program.Id, Install(program));

    private int Install(params ApprovedComponent[] programs) => Setup(_ => true).Install(programs);

    private ComponentSetup Setup(Func<string, bool> lockFolder) => new(_downloads, _protected, lockFolder, _system);

    private sealed class FakeSystem : IComponentSetupSystem
    {
        public bool StreamOn { get; set; }

        public HashSet<ComponentId> InUse { get; } = [];

        public List<(string Program, string Arguments, string Temporary)> Runs { get; } = [];

        public Func<string, int?> Answer { get; set; } = _ => 0;

        public Action<string>? OnRun { get; set; }

        public bool TemporaryFoldersWereThere { get; private set; } = true;

        public string RtssFolder => @"C:\Program Files (x86)\RivaTuner Statistics Server";

        public bool IsStreamOn() => StreamOn;

        public bool IsInUse(ComponentId id) => InUse.Contains(id);

        public int? Run(string program, string arguments, string temporary)
        {
            Runs.Add((program, arguments, temporary));
            TemporaryFoldersWereThere &= Directory.Exists(temporary);
            OnRun?.Invoke(program);
            return Answer(program);
        }
    }
}
