using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5d (ADR 0027, decision of E5): the assistant reads the PC and goes from step to step without changing anything.</summary>
public sealed class SetupAssistantTests : IDisposable
{
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeSunshine _sunshine = new(@"C:\Data\bin");
    private readonly TimerClock _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly HealthService _health;
    private readonly ComponentService _components;
    private readonly SunshineSetupService _setup;
    private readonly SetupAssistant _assistant;
    private bool _streamOn;

    public SetupAssistantTests()
    {
        _health = new HealthService(
            _ => Task.FromResult<IReadOnlyList<HealthItem>>([new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady)]),
            (_, _) => Task.FromResult(HealthAnswer.None),
            () => _streamOn,
            _time,
            _log);
        _components = new ComponentService(
            _installed, _downloads, new FakeInstaller(_installed), new FakeInstaller(_installed), () => _streamOn, _time, _log);
        _setup = new SunshineSetupService(_sunshine, @"C:\Data\bin", () => true, () => _streamOn, _log);
        _assistant = new SetupAssistant(_health, _components, _setup, () => false, _time);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _health.Dispose();

    [Fact]
    public async Task Olhar_monta_a_proposta_e_nao_muda_nada()
    {
        _assistant.State.CanGoOn.ShouldBeFalse("nothing was read yet");
        List<bool> looking = [];
        _assistant.Changed += () => looking.Add(_assistant.State.IsLooking);

        await _assistant.LookAsync(Token);

        looking[0].ShouldBeTrue();
        _assistant.State.IsLooking.ShouldBeFalse();
        _assistant.State.Items.ShouldHaveSingleItem();
        _assistant.State.CanGoOn.ShouldBeTrue();
        _assistant.State.Work!.Settings.ShouldBe([SetupSettings.SunshineLog, SetupSettings.StartWithWindows]);
        _downloads.Downloaded.ShouldBeEmpty();
        _sunshine.Asked.ShouldBeEmpty();
        _setup.State.ShouldBeNull("the card shows what is there now, not what will be");
    }

    // On a clean PC the two programs are installed first, so what will change in Sunshine can already be said.
    [Fact]
    public async Task Sem_o_Sunshine_ja_diz_o_que_muda_nele_depois_de_instalado()
    {
        _sunshine.IsInstalled = false;
        _sunshine.HasViGEmBus = false;

        await _assistant.LookAsync(Token);

        _assistant.State.Plan!.Sunshine.Changes.Select(change => (change.Name, change.Before, change.After))
            .ShouldBe([("gamepad", null, "x360"), ("gamepad_driver", null, "vigembus"), ("min_log_level", null, "1")]);
    }

    // The app does not install a driver over one it cannot read, so it does not count on it either.
    [Fact]
    public async Task So_conta_com_o_que_vai_instalar()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent(ApprovedComponents.Of(ComponentId.Sunshine).Version);
        _installed[ComponentId.ViGEmBus] = new InstalledComponent(null);
        _sunshine.Files = new SunshineFiles(string.Empty, null);
        _sunshine.HasViGEmBus = false;

        await _assistant.LookAsync(Token);

        _assistant.State.Plan!.Sunshine.Changes.ShouldHaveSingleItem().Name.ShouldBe("min_log_level");
    }

    // P1, P13.
    [Fact]
    public async Task Com_transmissao_nada_e_lido_e_ele_nao_avanca()
    {
        _streamOn = true;

        await _assistant.LookAsync(Token);

        _assistant.State.ShouldSatisfyAllConditions(
            state => state.IsWaiting.ShouldBeTrue(), state => state.Plan.ShouldBeNull(), state => state.CanGoOn.ShouldBeFalse());
        _components.All.ShouldBeEmpty();

        _streamOn = false;
        await _assistant.LookAsync(Token);
        _assistant.State.CanGoOn.ShouldBeTrue();
    }

    [Fact]
    public async Task Vai_e_volta_pelos_passos_e_guarda_a_escolha()
    {
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Detect, "nothing was read yet");
        await _assistant.LookAsync(Token);
        _assistant.GoBack();
        _assistant.State.Step.ShouldBe(SetupStep.Detect);

        _assistant.GoOn();
        _assistant.Choose(choice => choice with { Pieces = choice.Pieces & ~SetupPieces.Rtss });
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Propose);
        _assistant.Choose(choice => choice with { Settings = SetupSettings.None });
        _assistant.GoBack();
        _assistant.State.Step.ShouldBe(SetupStep.Components);

        _assistant.State.Work!.Pieces.ShouldNotContain(piece => piece.Id == SetupPieces.Rtss);
        _assistant.State.Work.Settings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Espera_o_cartao_Programas_terminar()
    {
        _downloads.Hold = new TaskCompletionSource();
        _components.Look();
        var download = _components.DownloadAsync(ComponentId.Rtss, Token);

        var look = _assistant.LookAsync(Token);
        look.IsCompleted.ShouldBeFalse();
        await _assistant.LookAsync(Token); // asked again meanwhile: nothing

        _downloads.Hold.SetResult();
        await download;
        while (!look.IsCompleted)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Yield();
        }

        _assistant.State.Plan.ShouldNotBeNull();
    }
}
