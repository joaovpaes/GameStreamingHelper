using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Session;

/// <summary>D-HDR-RES (F-3): after an HDR switch, Windows can put the display's saved mode
/// back a moment after the app set the streaming resolution.</summary>
public class DisplayModeRecoveryTests
{
    private static readonly Resolution _native = new(2560, 1440);
    private static readonly Resolution _stream = new(3840, 2160);

    [Fact]
    public void Releitura_tardia_reaplica_quando_a_tela_voltou_sozinha_ao_modo_anterior()
    {
        DisplayModeRecovery.DecideLateCheck(_stream, previous: _native, now: _native, stillApplied: true, alreadyReapplied: false)
            .ShouldBe(LateModeAction.Reapply);
    }

    [Fact]
    public void Releitura_tardia_mantem_quando_o_modo_continua_o_da_transmissao()
    {
        DisplayModeRecovery.DecideLateCheck(_stream, previous: _native, now: _stream, stillApplied: true, alreadyReapplied: false)
            .ShouldBe(LateModeAction.Keep);
    }

    [Fact]
    public void Releitura_tardia_nao_mexe_se_a_sessao_ja_foi_revertida()
    {
        DisplayModeRecovery.DecideLateCheck(_stream, previous: _native, now: _native, stillApplied: false, alreadyReapplied: false)
            .ShouldBe(LateModeAction.LeaveAlone);
    }

    [Fact]
    public void Releitura_tardia_reaplica_no_maximo_uma_vez()
    {
        DisplayModeRecovery.DecideLateCheck(_stream, previous: _native, now: _native, stillApplied: true, alreadyReapplied: true)
            .ShouldBe(LateModeAction.LeaveAlone);
    }

    [Fact]
    public void Releitura_tardia_nao_briga_com_outro_modo_escolhido_por_outra_pessoa()
    {
        DisplayModeRecovery.DecideLateCheck(_stream, previous: _native, now: new Resolution(1920, 1080), stillApplied: true, alreadyReapplied: false)
            .ShouldBe(LateModeAction.LeaveAlone);
    }

    // D-TELA-VOLTA-APOS-JOGO: a game in exclusive full screen leaves, and Windows puts back the mode it has saved.
    [Fact]
    public void Jogo_fechado_com_a_tela_no_modo_gravado_pede_de_novo_a_resolucao_da_transmissao()
    {
        DisplayModeRecovery.DecideAfterGame(_stream, saved: _native, now: _native, sameRefreshRate: true).ShouldBe(LateModeAction.Reapply);
    }

    [Fact]
    public void Jogo_fechado_com_a_tela_ainda_na_resolucao_da_transmissao_nao_muda_nada()
    {
        DisplayModeRecovery.DecideAfterGame(_stream, saved: _native, now: _stream, sameRefreshRate: true).ShouldBe(LateModeAction.Keep);
        DisplayModeRecovery.DecideAfterGame(_native, saved: _native, now: _native, sameRefreshRate: true).ShouldBe(LateModeAction.Keep);
    }

    // A game that asks Windows for 60 Hz and closes without undoing it.
    [Fact]
    public void Jogo_fechado_que_deixou_outros_hz_recebe_de_novo_o_modo_da_transmissao()
    {
        DisplayModeRecovery.DecideAfterGame(_stream, saved: _native, now: _stream, sameRefreshRate: false).ShouldBe(LateModeAction.Reapply);
        DisplayModeRecovery.DecideAfterGame(_native, saved: _native, now: _native, sameRefreshRate: false).ShouldBe(LateModeAction.Reapply);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jogo_fechado_com_outro_modo_escolhido_por_outra_pessoa_nao_briga_com_ele(bool sameRefreshRate)
    {
        DisplayModeRecovery.DecideAfterGame(_stream, saved: _native, now: new Resolution(1920, 1080), sameRefreshRate).ShouldBe(LateModeAction.LeaveAlone);
    }

    [Theory]
    [InlineData(0, 300)]
    [InlineData(58, 242)]
    [InlineData(150, 150)]
    [InlineData(300, 0)]
    [InlineData(1200, 0)]
    public void Depois_de_trocar_o_hdr_espera_a_tela_assentar(int elapsedMs, int expectedRemainingMs)
    {
        DisplayModeRecovery.RemainingSettle(TimeSpan.FromMilliseconds(elapsedMs))
            .ShouldBe(TimeSpan.FromMilliseconds(expectedRemainingMs));
    }
}
