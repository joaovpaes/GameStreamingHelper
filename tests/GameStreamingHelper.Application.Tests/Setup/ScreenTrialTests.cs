using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Tests.Channel;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5g (ADR 0027, decision of E5): the main screen changes for a moment and always comes back (P2), and never gets in the way of a
/// stream (P1, P3).</summary>
public sealed class ScreenTrialTests : IDisposable
{
    private readonly FakeEnvironmentModule _display = new("display", 2);
    private readonly FakeSessionSnapshotStore _file = new();
    private readonly FakeSessionSnapshotStore _streamFile = new();
    private readonly TimerClock _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly TriggerChannelHandler _handler;
    private readonly ScreenTrial _trial;
    private readonly List<int> _left = [];
    private Resolution? _current = new(2560, 1440);
    private Resolution[] _sizes = [new(2560, 1440), new(1920, 1080), new(1280, 720)];

    public ScreenTrialTests()
    {
        var profile = TestProfiles.FollowClient();
        var settings = new AppSettings { SchemaVersion = SettingsSchema.CurrentVersion, DefaultProfileId = profile.Id, Profiles = [profile] };
        _handler = new TriggerChannelHandler(
            new SessionOrchestrator([_display], _streamFile, new FakeBootIdentityProvider(), _time), new FakeCurrentSettingsProvider(settings));
        _trial = NewTrial();
        _handler.SessionStarting = _trial.GiveWayAsync;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _handler.Dispose();

    [Fact]
    public async Task A_tela_muda_por_10_segundos_e_volta_sozinha()
    {
        var run = _trial.RunAsync(_left.Add, Token);
        _display.Value.ShouldBe(FakeEnvironmentModule.Applied);
        _display.LastDesired!.ShouldSatisfyAllConditions(
            to => to.Resolution.ShouldBe(new Resolution(1280, 720)), to => to.Hdr.ShouldBeNull(), to => to.FpsLimit.ShouldBeNull());
        _file.Content.ShouldNotBeNull("what the screen was is on the disk while it is changed");
        _streamFile.Content.ShouldBeNull("nothing may take it for a stream");

        _time.Advance(TimeSpan.FromSeconds(9.9));
        _display.Value.ShouldBe(FakeEnvironmentModule.Applied);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        (await run).ShouldBe(ScreenTrialEnd.Back);
        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _file.Content.ShouldBeNull();
        _left.ShouldBe([10, 9, 8, 7, 6, 5, 4, 3, 2, 1]);
        _log.Lines.ShouldBe(["the main screen went to 1280x720 for 10 s", "the main screen is back"]);
    }

    [Theory]
    [InlineData(1280, 720, 1920, 1080)]
    [InlineData(1366, 768, null, null)]
    public void Escolhe_um_tamanho_que_a_tela_aceita_e_que_nao_e_o_de_hoje(int width, int height, int? toWidth, int? toHeight)
    {
        _current = new Resolution(width, height);
        _sizes = toWidth is null ? [_current] : _sizes;

        _trial.Choose().ShouldBe(toWidth is null ? null : new Resolution(toWidth.Value, toHeight!.Value));
    }

    [Fact]
    public void Sem_a_lista_de_tamanhos_tenta_o_que_toda_tela_tem()
    {
        _sizes = [];
        _trial.Choose().ShouldBe(new Resolution(1280, 720));
    }

    [Fact]
    public async Task Sem_outro_tamanho_nada_muda()
    {
        _current = null;

        (await _trial.RunAsync(_left.Add, Token)).ShouldBe(ScreenTrialEnd.NoOtherSize);

        _file.WriteCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_pessoa_pode_voltar_antes()
    {
        await _trial.StopAsync(); // nothing to stop yet
        var run = _trial.RunAsync(_left.Add, Token);
        _time.Advance(TimeSpan.FromSeconds(2));

        await _trial.StopAsync();

        (await run).ShouldBe(ScreenTrialEnd.Back);
        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _left.ShouldBe([10, 9, 8]);
    }

    // P2: the end of the app does not wait for the count.
    [Fact]
    public async Task Fechar_o_app_devolve_a_tela()
    {
        await _trial.FinishAsync();
        using var app = new CancellationTokenSource();
        var run = _trial.RunAsync(_left.Add, app.Token);

        await app.CancelAsync();
        await _trial.FinishAsync();

        run.IsCompletedSuccessfully.ShouldBeTrue();
        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
    }

    // P2: the app died with the screen changed.
    [Fact]
    public async Task Se_o_app_cair_a_proxima_abertura_devolve()
    {
        _ = _trial.RunAsync(_left.Add, Token);
        _display.Value.ShouldBe(FakeEnvironmentModule.Applied);

        await NewScreen().RestoreAsync(Token);

        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _file.Content.ShouldBeNull();
    }

    // P1, P2: otherwise the size of the trial would be written down as the person's own.
    [Theory]
    [InlineData(null)]
    [InlineData(SessionStartReason.Resume)]
    public async Task Uma_transmissao_no_meio_devolve_a_tela_antes_de_comecar(string? reason)
    {
        var run = _trial.RunAsync(_left.Add, Token);
        _display.ApplyValue = "stream";

        var answer = await _handler.HandleAsync(
            new TriggerRequest { Op = TriggerOp.SessionStart, Reason = reason, Client = new ClientInfo { Name = "Tablet", Width = 1920, Height = 1080 } }, Token);

        answer.State.ShouldBe(ChannelState.Applied);
        (await run).ShouldBe(ScreenTrialEnd.StreamOn);
        _display.Value.ShouldBe("stream", "the trial does not touch the screen of the stream");
        _file.Content.ShouldBeNull();

        await _handler.HandleAsync(new TriggerRequest { Op = TriggerOp.SessionEnd, Reason = SessionEndReason.Cancel }, Token);
        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
    }

    [Fact]
    public async Task Com_transmissao_nada_muda()
    {
        _streamFile.Content = "{}";

        (await _trial.RunAsync(_left.Add, Token)).ShouldBe(ScreenTrialEnd.StreamOn);

        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _file.WriteCount.ShouldBe(0);
    }

    [Fact]
    public async Task O_Windows_recusar_nao_deixa_nada_para_tras()
    {
        _display.ApplyFails = "bad mode";
        _display.ApplyFailsHalfway = true;

        (await _trial.RunAsync(_left.Add, Token)).ShouldBe(ScreenTrialEnd.Refused);

        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _file.Content.ShouldBeNull();
        _left.ShouldBeEmpty();
        _log.Lines[0].ShouldContain("bad mode");
    }

    // The file stays, so the app tries again when it opens, and another trial does not write over it.
    [Fact]
    public async Task Se_a_tela_nao_volta_o_registro_fica()
    {
        var run = _trial.RunAsync(_left.Add, Token);
        _display.RevertFails = "driver";
        await _trial.StopAsync();

        (await run).ShouldBe(ScreenTrialEnd.NotBack);
        _file.Content.ShouldNotBeNull();
        (await _trial.RunAsync(_left.Add, Token)).ShouldBe(ScreenTrialEnd.NotBack);

        _display.RevertFails = null;
        (await _trial.RunAsync(_left.Add, Token)).ShouldBe(ScreenTrialEnd.Refused, "it only puts the screen back");
        _display.Value.ShouldBe(FakeEnvironmentModule.Original);
        _file.Content.ShouldBeNull();
    }

    private SessionOrchestrator NewScreen() => new([_display], _file, new FakeBootIdentityProvider(), _time);

    private ScreenTrial NewTrial() =>
        new(NewScreen(), _handler.RunInTurnAsync, () => _current, () => _sizes, _streamFile.Exists, _time, _log);
}
