using GameStreamingHelper.Elevated.Setup;
using GameStreamingHelper.Elevated.Sunshine;
using GameStreamingHelper.Elevated.Tests.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Elevated.Tests.Setup;

/// <summary>E5e (ADR 0017, section 13): the two halves have tests of their own; here, what one says to the other.</summary>
public sealed class PcSetupTests : IDisposable
{
    private const string Sid = "S-1-5-21-1000-2000-3000-1001";
    private const string Conf = "encoder = amdvce\ndd_configuration_option = ensure_active\n";
    private const string Apps = """{"apps": [], "env": {}}""";
    private const SunshineParts Asked = SunshineParts.Screen | SunshineParts.Controller;

    private readonly string _root = Directory.CreateTempSubdirectory("gsh-pc-setup-").FullName;
    private readonly string _config;
    private readonly FakeSunshineService _service = new();
    private readonly Dictionary<ComponentId, ComponentSetupOutcome> _outcomes = [];
    private readonly List<string> _order = [];
    private bool _isSunshineThere;

    public PcSetupTests()
    {
        _config = Path.Combine(_root, "Sunshine", "config");
        _service.OnStop = () => _order.Add("change");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Instala_e_depois_configura_o_Sunshine_novo()
    {
        int code = Run(seen: null, Asked, ComponentId.Sunshine, ComponentId.ViGEmBus);

        _order.ShouldBe(["install", "change"]);
        Read(code).ShouldBe((ComponentSetupOutcome.Done, ComponentSetupOutcome.Done, SunshineSetupExitCode.Done));
        ReadConf().ShouldBe("encoder = amdvce\ndd_configuration_option = disabled\ngamepad = x360\ngamepad_driver = vigembus\n");
    }

    [Fact]
    public void Com_o_Sunshine_que_ja_estava_vale_a_impressao_do_que_a_pessoa_viu()
    {
        string seen = SunshineIsThere();

        Read(Run(seen, Asked, ComponentId.ViGEmBus)).Sunshine.ShouldBe(SunshineSetupExitCode.Done);
        Read(Run(seen, Asked, ComponentId.ViGEmBus)).Sunshine.ShouldBe(SunshineSetupExitCode.Changed);
    }

    /// <summary>Between the look of the app and the prompt, one arrived; or there is one the app does not understand.</summary>
    [Fact]
    public void Sunshine_que_a_pessoa_nao_viu_nao_e_mexido()
    {
        SunshineIsThere();

        var code = Read(Run(seen: null, Asked, ComponentId.Sunshine));

        code.Program.ShouldBe(ComponentSetupOutcome.Done);
        code.Sunshine.ShouldBe(SunshineSetupExitCode.Changed);
        ReadConf().ShouldBe(Conf);
        _service.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ComponentSetupOutcome.Failed)]
    [InlineData(ComponentSetupOutcome.WrongFile)]
    [InlineData(ComponentSetupOutcome.StreamOn)]
    [InlineData(ComponentSetupOutcome.Busy)]
    [InlineData(ComponentSetupOutcome.NotAsked)]
    public void Sunshine_que_nao_instalou_nao_e_configurado(ComponentSetupOutcome outcome)
    {
        _outcomes[ComponentId.Sunshine] = outcome;

        var code = Read(Run(seen: null, Asked, ComponentId.Sunshine));

        code.Program.ShouldBe(outcome);
        code.Sunshine.ShouldBeNull();
        _service.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ComponentSetupOutcome.Done, true)]
    [InlineData(ComponentSetupOutcome.RestartNeeded, true)]
    [InlineData(ComponentSetupOutcome.Failed, false)]
    public void Sem_o_ViGEmBus_o_controle_fica_como_estava(ComponentSetupOutcome outcome, bool changes)
    {
        _outcomes[ComponentId.ViGEmBus] = outcome;

        Read(Run(SunshineIsThere(), Asked, ComponentId.ViGEmBus)).Sunshine.ShouldBe(SunshineSetupExitCode.Done);

        ReadConf().Contains("gamepad", StringComparison.Ordinal).ShouldBe(changes);
        ReadConf().ShouldContain("dd_configuration_option = disabled");
    }

    [Fact]
    public void So_o_controle_pedido_e_sem_o_ViGEmBus_nada_e_tentado()
    {
        _outcomes[ComponentId.ViGEmBus] = ComponentSetupOutcome.Failed;

        Read(Run(SunshineIsThere(), SunshineParts.Controller, ComponentId.ViGEmBus)).Sunshine.ShouldBeNull();

        ReadConf().ShouldBe(Conf);
    }

    [Fact]
    public void Instalador_que_se_diz_pronto_sem_Sunshine_nenhum_no_PC_nao_engana()
    {
        var setup = new PcSetup(Install, () => false, () => null);

        Read(setup.Run(new PcSetupOrder(Sid, null, [ApprovedComponents.Sunshine], Asked))).Sunshine.ShouldBe(SunshineSetupExitCode.NotFound);
    }

    [Fact]
    public void Pasta_insegura_recusa_as_duas_coisas()
    {
        string seen = SunshineIsThere();
        var setup = new PcSetup(_ => (int)ElevatedCloseSetupExitCode.UnsafeFolder, () => _isSunshineThere, Changer);

        setup.Run(new PcSetupOrder(Sid, seen, [ApprovedComponents.Rtss], Asked)).ShouldBe((int)ElevatedCloseSetupExitCode.UnsafeFolder);

        ReadConf().ShouldBe(Conf);
    }

    [Theory]
    [InlineData()]
    [InlineData("set-up-pc")]
    [InlineData("set-up-pc", Sid, "new", "sunshine")]
    [InlineData("set-up-pc", Sid, "new", "rtss", "screen")]
    [InlineData("install-programs", Sid, "new", "sunshine", "screen")]
    public void Pedido_incompleto_ou_com_algo_a_mais_e_recusado(params string[] arguments) =>
        PcSetupMode.Run(arguments).ShouldBe((int)ElevatedCloseSetupExitCode.BadArguments);

    [Fact]
    public void Sem_administrador_nada_e_feito()
    {
        Assert.SkipWhen(GameStreamingHelper.Elevated.ElevatedClose.WindowsElevatedProcessSystem.IsCurrentProcessElevated(), "Já é administrador.");

        PcSetupMode.Run(["set-up-pc", Sid, "new", "sunshine", "screen"]).ShouldBe((int)ElevatedCloseSetupExitCode.NotElevated);
    }

    private int Run(string? seen, SunshineParts parts, params ComponentId[] programs) =>
        new PcSetup(Install, () => _isSunshineThere, Changer).Run(new PcSetupOrder(Sid, seen, [.. programs.Select(ApprovedComponents.Of)], parts));

    private int Install(IReadOnlyList<ApprovedComponent> programs)
    {
        _order.Add("install");
        var outcomes = programs.ToDictionary(program => program.Id, program => _outcomes.GetValueOrDefault(program.Id, ComponentSetupOutcome.Done));
        if (!_isSunshineThere && outcomes.GetValueOrDefault(ComponentId.Sunshine) == ComponentSetupOutcome.Done)
        {
            SunshineIsThere();
        }

        return ComponentSetupAnswer.Of(outcomes);
    }

    /// <returns>The fingerprint of its files.</returns>
    private string SunshineIsThere()
    {
        _isSunshineThere = true;
        Directory.CreateDirectory(_config);
        File.WriteAllText(Path.Combine(_config, "sunshine.conf"), Conf);
        File.WriteAllText(Path.Combine(_config, "apps.json"), Apps);
        return new SunshineFiles(Conf, Apps).Fingerprint;
    }

    private SunshineChanger? Changer() =>
        _isSunshineThere ? new SunshineChanger(_config, Path.Combine(_root, "bin"), Path.Combine(_root, "protected"), _ => true, _service) : null;

    private string ReadConf() => File.ReadAllText(Path.Combine(_config, "sunshine.conf"));

    private static (ComponentSetupOutcome? Program, ComponentSetupOutcome? ViGEmBus, SunshineSetupExitCode? Sunshine) Read(int code)
    {
        (int programs, int? sunshine) = PcSetupAnswer.Read(code);
        return (ComponentSetupAnswer.For(ComponentId.Sunshine, programs), ComponentSetupAnswer.For(ComponentId.ViGEmBus, programs), (SunshineSetupExitCode?)sunshine);
    }
}
