using System.Collections.Concurrent;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Display;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Display;

/// <summary>
/// The late readback a few seconds after a resolution change (D-HDR-RES, F-3), against a fake
/// display. D-TELA-CONFERENCIA-ANTIGA: the readback of an older change must never undo a newer
/// request that found the display already in the right mode. D-TELA-VOLTA-APOS-JOGO: a game in exclusive full screen that
/// closed left the display in the mode Windows has saved.
/// </summary>
public class DisplayLateCheckTests
{
    private static readonly TimeSpan _shortDelay = TimeSpan.FromMilliseconds(50);
    private static readonly DisplayMode _native = new(2560, 1440, 180);

    [Fact]
    public async Task Conferencia_tardia_reaplica_quando_o_windows_volta_sozinho_ao_modo_anterior()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);

        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);
        display.Current = _native; // Windows puts the saved mode back after the HDR re-train

        await log.WaitForLateChecksAsync(2);

        display.Changes.ShouldBe(["3840x2160", "3840x2160"]);
        display.Current.Width.ShouldBe(3840);
    }

    [Fact]
    public async Task Conferencia_antiga_nao_desfaz_um_pedido_novo_que_achou_a_tela_no_modo_certo()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;

        // Xbox profile: 3840x2160, checked again a moment later.
        await module.ApplyAsync(Wants(3840, 2160), ct);

        // Before that check, the Tablet profile: turning HDR off already put the display back
        // to 2560x1440, so the request finds nothing to send.
        display.Current = _native;
        await module.ApplyAsync(Wants(2560, 1440), ct);

        await log.WaitForLateChecksAsync(1);

        display.Changes.ShouldBe(["3840x2160"]);
        display.Current.ShouldBe(_native);
        log.Lines.ShouldNotContain(line => line.Contains("SOMETHING CHANGED IT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Conferencia_antiga_nao_age_quando_o_hdr_de_uma_troca_nova_ja_mudou_a_tela()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var turns = new DisplayChangeTurns();
        var module = new PrimaryDisplayModule(log, display, _shortDelay, turns);

        // Xbox profile: 3840x2160, checked again a moment later.
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);

        // The Tablet profile starts: HDR goes off (the display falls back to its saved mode)
        // and the resolution request is still waiting for the screen to settle when the
        // check wakes up.
        turns.Next();
        display.Current = _native;

        await log.WaitForLateChecksAsync(1);

        display.Changes.ShouldBe(["3840x2160"]);
        display.Current.ShouldBe(_native);
    }

    [Fact]
    public async Task Pedido_novo_da_mesma_resolucao_mantem_a_conferencia_contra_o_windows_desfazer()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;

        await module.ApplyAsync(Wants(3840, 2160), ct);
        await module.ApplyAsync(Wants(3840, 2160), ct); // only the FPS cap changed
        display.Current = _native; // then Windows puts the saved mode back

        await log.WaitForLateChecksAsync(2);

        display.Changes.ShouldBe(["3840x2160", "3840x2160"]);
        display.Current.Width.ShouldBe(3840);
    }

    [Fact]
    public async Task Conferencia_tardia_nao_mexe_depois_que_a_sessao_devolveu_a_tela()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;
        var before = await module.CaptureAsync(ct);

        await module.ApplyAsync(Wants(3840, 2160), ct);
        await module.RevertAsync(before, ct);

        await log.WaitForLateChecksAsync(1);

        display.Changes.ShouldBe(["3840x2160", "2560x1440"]);
        display.Current.ShouldBe(_native);
    }

    [Fact]
    public async Task Jogo_fechado_com_a_tela_no_modo_gravado_recebe_de_novo_a_resolucao_da_transmissao()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);
        await log.WaitForLateChecksAsync(1);

        display.Current = _native; // the game left exclusive full screen
        module.CheckAfterGame();

        display.Current.ShouldBe(new DisplayMode(3840, 2160, 180));
        log.Lines.ShouldContain("a game closed and left 2560x1440 at 180 Hz: set 3840x2160 at 180 Hz again: Changed");

        // Once more, if the last program of the game leaves later.
        display.Current = _native;
        await log.WaitForLateChecksAsync(3);
        display.Changes.ShouldBe(["3840x2160", "3840x2160", "3840x2160"]);
        display.Current.Width.ShouldBe(3840);
    }

    // The mode of the profile before does not count: Windows only puts back the one it has saved.
    [Fact]
    public async Task Jogo_fechado_depois_de_trocar_de_perfil_volta_para_a_resolucao_do_perfil_novo()
    {
        var display = new FakeDisplay(_native);
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;
        await module.ApplyAsync(Wants(1920, 1080), ct);
        await module.ApplyAsync(Wants(3840, 2160), ct);

        display.Current = _native;
        module.CheckAfterGame();

        display.Changes.ShouldBe(["1920x1080", "3840x2160", "3840x2160"]);
    }

    [Theory]
    [InlineData(3840, 2160)] // still there: a game in a borderless window
    [InlineData(1920, 1080)] // someone else chose it
    public async Task Jogo_fechado_sem_a_tela_no_modo_gravado_nao_manda_nada_ao_windows(int width, int height)
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);

        display.Current = new DisplayMode(width, height, 180);
        module.CheckAfterGame();

        display.Changes.ShouldBe(["3840x2160"]);
        log.Lines.ShouldContain($"a game closed: {width}x{height} at 180 Hz (the stream has 3840x2160 at 180 Hz), nothing sent to Windows");
    }

    // The game asked Windows for 60 Hz and closed without undoing it: the stream would stay at 60 Hz until its end.
    [Theory]
    [InlineData(3840, 2160, 3840, 2160)]
    [InlineData(3840, 2160, 2560, 1440)]
    [InlineData(2560, 1440, 2560, 1440)] // the profile asks for the PC's own resolution: nothing was sent at the start
    public async Task Jogo_que_fecha_deixando_60_hz_devolve_os_hz_da_transmissao(int width, int height, int leftWidth, int leftHeight)
    {
        var display = new FakeDisplay(_native);
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        await module.ApplyAsync(Wants(width, height), TestContext.Current.CancellationToken);

        display.Current = new DisplayMode(leftWidth, leftHeight, 60);
        module.CheckAfterGame();

        display.Current.ShouldBe(new DisplayMode(width, height, 180));
    }

    // The profile changed with the game open, at the rate the game had forced: the one from the start of the stream counts.
    [Theory]
    [InlineData(3840, 2160)]
    [InlineData(1920, 1080)] // only the FPS cap changed
    public async Task Perfil_trocado_com_o_jogo_a_60_hz_ainda_devolve_os_hz_do_comeco(int width, int height)
    {
        var display = new FakeDisplay(_native);
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;
        await module.ApplyAsync(Wants(1920, 1080), ct);
        display.Current = new DisplayMode(1920, 1080, 60);
        await module.ApplyAsync(Wants(width, height), ct);

        module.CheckAfterGame();

        display.Current.ShouldBe(new DisplayMode(width, height, 180));
    }

    // The stream came back to a game already at 60 Hz: that rate is the game's, and the person's own is the one Windows has saved.
    [Fact]
    public async Task Transmissao_retomada_com_o_jogo_a_60_hz_nao_guarda_os_hz_do_jogo()
    {
        var display = new FakeDisplay(_native) { Current = new DisplayMode(2560, 1440, 60) };
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);

        display.Current = _native; // the game left exclusive full screen
        module.CheckAfterGame();

        display.Current.ShouldBe(new DisplayMode(3840, 2160, 180));
    }

    // Windows can round a rate (60 asked, 59 told): what it told right after the change is what counts, or every game would blink.
    [Fact]
    public async Task Hz_arredondados_pelo_windows_nao_fazem_a_tela_piscar_a_cada_jogo()
    {
        var display = new FakeDisplay(new DisplayMode(2560, 1440, 60)) { Told = 59 };
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);

        module.CheckAfterGame();

        display.Changes.ShouldBe(["3840x2160"]);
    }

    // P2: once the end of the stream put the PC back, a game that closes late changes nothing.
    [Fact]
    public async Task Jogo_fechado_depois_do_fim_da_transmissao_nao_muda_a_tela()
    {
        var display = new FakeDisplay(_native);
        var module = new PrimaryDisplayModule(new ListLog(), display, _shortDelay);
        var ct = TestContext.Current.CancellationToken;
        var before = await module.CaptureAsync(ct);
        module.CheckAfterGame(); // before anything was applied
        await module.ApplyAsync(Wants(3840, 2160), ct);
        await module.RevertAsync(before, ct);

        module.CheckAfterGame();

        display.Changes.ShouldBe(["3840x2160", "2560x1440"]);
        display.Current.ShouldBe(_native);
    }

    [Fact]
    public async Task Tela_que_nao_pode_ser_lida_depois_do_jogo_so_deixa_uma_linha_no_log()
    {
        var display = new FakeDisplay(_native);
        var log = new ListLog();
        var module = new PrimaryDisplayModule(log, display, _shortDelay);
        await module.ApplyAsync(Wants(3840, 2160), TestContext.Current.CancellationToken);

        display.SavedCannotBeRead = true;
        module.CheckAfterGame();

        log.Lines.ShouldContain("check after a game failed: no saved mode");
        display.Changes.ShouldBe(["3840x2160"]);
    }

    private static DesiredEnvironment Wants(int width, int height) => new() { Resolution = new Resolution(width, height) };

    private sealed class FakeDisplay(DisplayMode initial) : IDisplayModeAccess
    {
        private readonly Lock _gate = new();
        private DisplayMode _current = initial;

        public ConcurrentQueue<string> Changes { get; } = new();

        public DisplayMode Current
        {
            get { lock (_gate) { return _current; } }
            set { lock (_gate) { _current = value; } }
        }

        /// <summary>The mode Windows has saved: the one before the stream, never changed by the app.</summary>
        private readonly DisplayMode _saved = initial;

        public bool SavedCannotBeRead { get; set; }

        /// <summary>The rate Windows tells after a change, when it is not the one asked for.</summary>
        public int? Told { get; init; }

        public DisplayMode ReadCurrent() => Current;

        public DisplayMode ReadSaved() => SavedCannotBeRead ? throw new InvalidOperationException("no saved mode") : _saved;

        public ApplyOutcome Change(int width, int height, int refreshRateHz)
        {
            Changes.Enqueue($"{width}x{height}");
            Current = new DisplayMode(width, height, Told ?? refreshRateHz);
            return ApplyOutcome.Changed();
        }
    }

    private sealed class ListLog : IDiagnosticLog
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public void Write(DiagnosticLevel level, string area, string message) => Lines.Enqueue(message);

        /// <summary>Waits until this many late readbacks were logged, then a little longer
        /// so a wrongly scheduled one would have shown up too.</summary>
        public async Task WaitForLateChecksAsync(int count)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Lines.Count(line => line.Contains("after the change", StringComparison.Ordinal)) < count)
            {
                DateTime.UtcNow.ShouldBeLessThan(deadline, "the late readback never ran");
                await Task.Delay(10);
            }

            await Task.Delay(_shortDelay * 3);
        }
    }
}
