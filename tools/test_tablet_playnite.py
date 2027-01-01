# -*- coding: utf-8 -*-
"""O teste no tablet com um Playnite falso: abrir só o jogo certo (D-E2E-JOGO-ERRADO) e a vista da lista (D-E2E-VISTA-GRADE)."""
import json, tempfile, unittest

from tablet_ps import SHELL, rodar


ABRIR = r"""
Get-ToolFunction 'Get-LastGameStart', 'Test-LastStart', 'Get-SelectedGame', 'Test-Selected', 'Select-Game', 'Find-Game', 'Open-Game', 'Wait-PlayniteUpdateWindow', 'Invoke-FindBlock' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$list = LIST; $jrMap = 'MAP' | ConvertFrom-Json; $stateDir = 'none'
# A list that starts over for each try. $Slow: the presses, from the first to the last, that arrive only $Lag seconds later.
function New-List([int[]]$Logos = @(), [int[]]$Slow = @(0, 0), [double]$Lag = 0, [bool]$Late = $false, [string]$Other = '') {
    $script:logos = $Logos; $script:slow = $Slow; $script:lag = $Lag; $script:late = $Late; $script:other = $Other
    $script:now = [datetime]::Today.AddHours(12); $script:last = $script:now; $script:way = New-Object System.Collections.Queue
    $script:at = 0; $script:log = "STALE`n"; $script:unread = ''; $script:presses = 0; $script:page = 0
    $script:said = @(); $script:checks = @(); $script:ended = 0
}
# Playnite writes one line for each game it selects, unless the game has a logo; $Late: it is read only after the next one.
function Show {
    if ($script:logos -contains $script:at) { return }
    $line = "$($script:now.ToString('dd-MM HH:mm:ss.fff'))|WARN |Probe:Image not found: C:\ExtraMetadata\Games\$($list[$script:at])\Logo.png`n"
    if ($script:late) { $script:log += $script:unread; $script:unread = $line } else { $script:log += $line }
}
function Receive([string]$Button) {
    $to = $script:at + $(switch ($Button) { 'right' { 1 } 'left' { -1 } default { 0 } })
    if ($to -ne $script:at -and $to -ge 0 -and $to -lt $list.Count) { $script:at = $to; Show }
    if ($Button -eq 'a' -and ++$script:page % 2 -eq 0) {   # the first A only opens the game's page
        $game = if ($script:other) { $script:other } else { $list[$script:at] }
        $script:said += $game; $script:log += "x|INFO |GamesEditor:Starting Probe, $game, ActivityId`n"
    }
}
# The clock of the test: presses on their way arrive in order, each at its time.
function Step-Clock([double]$Seconds) {
    $until = $script:now.AddSeconds($Seconds)
    while ($script:way.Count -and $script:way.Peek().At -le $until) { $next = $script:way.Dequeue(); $script:now = $next.At; Receive $next.Button }
    $script:now = $until
}
function Get-Date { $script:now }
function Start-Sleep([double]$Seconds) { Step-Clock $Seconds }
function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
    foreach ($i in 0..($Seconds * 2)) { if (& $Condition) { return $true }; Step-Clock 0.5 }
    return $false
}
function Press([string]$Buttons, [int]$Times = 1) {
    foreach ($i in 1..$Times) {
        $script:presses++
        $lag = if ($script:presses -ge $script:slow[0] -and $script:presses -le $script:slow[1]) { $script:lag } else { 0.05 }
        $at = $script:now.AddSeconds($lag)
        if ($at -lt $script:last) { $at = $script:last }
        $script:last = $at; $script:way.Enqueue(@{ At = $at; Button = $Buttons })
        Step-Clock 0.3
    }
}
function Get-PlayniteLog { $script:log }
function Check([string]$Name, [bool]$Ok, [string]$Detail = '') { $script:checks += "$Ok $Name" }
function Reset-PlayniteList { $script:at = 0; Show }
function Test-Case([string]$Id, [string]$Title, [scriptblock]$Body) { & $Body }
function Start-Stream { }
function Stop-Session { $script:ended++ }
function Get-LogMark { 0 }
function Get-LogSince { '' }
function Get-ForegroundName { 'probe' }
NEWLIST
try { $ok = ACTION } catch { $ok = $_.Exception.Message }
ConvertTo-Json @{ ok = $ok; opened = @($script:said); checks = $script:checks; ended = $script:ended }
"""


TOQUES = r"""& {
    $count = @{ few = @{ right = 0; none = 0; wrong = 0 }; all = @{ right = 0; none = 0; wrong = 0 } }
    foreach ($lag in 0.7, 1.4, 1.9) { foreach ($logos in @(), @(2), @(4)) { foreach ($first in 1..9) { foreach ($many in 1, 2, 99) {
        New-List -Logos $logos -Slow $first, ($first + $many - 1) -Lag $lag
        try { [void](Open-Game 'JR2' 3 @('probe')) } catch { }   # another game started: counted below
        $what = if (-not $script:said) { 'none' } elseif ($script:said[0] -eq $list[3]) { 'right' } else { 'wrong' }
        $count[$(if ($many -gt 2) { 'all' } else { 'few' })][$what]++
    } } } }
    $count
}"""


@unittest.skipUnless(SHELL, "sem PowerShell")
class JogoCerto(unittest.TestCase):
    """D-E2E-JOGO-ERRADO: o roteiro só abre o jogo que o jr-map.json diz; na dúvida, não abre nada."""

    IDS = [f"{i:08x}-0000-0000-0000-000000000000" for i in range(20)]

    def rodar(self, acao, mapa, antiga="", lista=""):
        linha = f"01-01 00:00:00.000|WARN |Probe:C:\\ExtraMetadata\\Games\\{antiga}\\Logo.png" if antiga else ""
        codigo = ABRIR
        for de, para in (("LIST;", "@('" + "','".join(self.IDS) + "');"), ("MAP", json.dumps(mapa)),
                         ("STALE", linha), ("NEWLIST", f"New-List {lista}"), ("ACTION", acao)):
            codigo = codigo.replace(de, para)
        return json.loads(rodar(codigo))

    def abrir(self, posicao, jogo, mapa_com_id=True, **como):
        mapa = {"JR2": {"right": posicao, **({"id": jogo} if mapa_com_id else {})}}
        return self.rodar(f"Open-Game 'JR2' {posicao} @('probe')", mapa, **como)

    def test_na_posicao_do_mapa(self):
        d = self.abrir(3, self.IDS[3])
        self.assertEqual((d["ok"], d["opened"]), (True, [self.IDS[3]]))

    def test_longe_na_lista(self):
        self.assertEqual(self.abrir(15, self.IDS[15])["opened"], [self.IDS[15]])

    def test_primeiro_da_lista(self):
        self.assertEqual(self.abrir(0, self.IDS[0])["opened"], [self.IDS[0]])

    def test_jogo_novo_empurrou_a_lista_procura_adiante(self):
        self.assertEqual(self.abrir(3, self.IDS[5])["opened"], [self.IDS[5]])

    def test_jogo_nao_achado_nao_abre_nada(self):
        d = self.abrir(5, self.IDS[2])
        self.assertEqual((d["ok"], d["opened"]), (False, []))
        self.assertTrue(d["checks"][0].startswith("False"))

    def test_mapa_sem_o_jogo_nao_abre_nada(self):
        self.assertEqual(self.abrir(3, self.IDS[3], mapa_com_id=False)["opened"], [])

    def test_linha_antiga_do_jogo_nao_conta(self):
        """O jogo jogado por último aparece no log antes da busca, e o primeiro da lista, com logo, não aparece."""
        self.assertEqual(self.abrir(3, self.IDS[3], antiga=self.IDS[3], lista="-Logos 0")["opened"], [self.IDS[3]])

    def test_linha_lida_com_atraso_nao_abre_o_vizinho(self):
        self.assertEqual(self.abrir(3, self.IDS[3], lista="-Late $true")["opened"], [])

    def test_vizinhos_com_logo_nao_atrapalham(self):
        self.assertEqual(self.abrir(5, self.IDS[5], lista="-Logos 4, 6")["opened"], [self.IDS[5]])

    def test_toques_atrasados_nunca_abrem_outro_jogo(self):
        """243 situações: toques que chegam até 2 s depois, com e sem vizinho que não aparece no log."""
        d = self.rodar(TOQUES, {"JR2": {"right": 3, "id": self.IDS[3]}})["ok"]
        self.assertEqual(d["few"], {"right": 162, "none": 0, "wrong": 0}, "um ou dois atrasados: sempre acha o certo")
        self.assertEqual(d["all"]["wrong"], 0, "todos atrasados: pode desistir, nunca errar")

    def test_playnite_iniciou_outro_jogo_o_teste_inteiro_para(self):
        d = self.abrir(3, self.IDS[3], lista=f"-Other '{self.IDS[9]}'")
        self.assertEqual(d["ok"], "CANCELLED")
        self.assertTrue(d["checks"][-1].startswith("False"))

    def test_antes_de_tudo_acha_todos_os_jogos_sem_abrir_nenhum(self):
        mapa = {"JR1": {"right": 3, "id": self.IDS[3]}, "JR2": {"right": 9, "id": self.IDS[9]}}
        d = self.rodar("Invoke-FindBlock @('JR1', 'JR2')", mapa)
        self.assertNotEqual(d["ok"], "CANCELLED")
        self.assertEqual((d["opened"], d["ended"]), ([], 1))
        self.assertEqual([x[:4] for x in d["checks"]], ["True", "True"])

    def test_faltou_um_jogo_o_teste_para_antes_de_abrir_qualquer_um(self):
        mapa = {"JR1": {"right": 9, "id": self.IDS[2]}, "JR2": {"right": 9, "id": self.IDS[9]}}
        d = self.rodar("Invoke-FindBlock @('JR1', 'JR2')", mapa)
        self.assertEqual((d["ok"], d["opened"], d["ended"]), ("CANCELLED", [], 1))


# Uma sessão de verdade do tablet_e2e.ps1 (Start-Stream e Stop-Session) com um Playnite falso: na lista, o B troca a fileira
# pela grade; com algo aberto por cima, só fecha. A vista vai para o arquivo dele quando ele fecha. Depois de um jogo, a lista fica
# nele ("game"), e a tela não se parece com a do começo em nenhuma das duas vistas.
VISTA = r"""
Get-ToolFunction 'Test-RowView', 'Open-PlayniteList', 'Wait-PlayniteUpdateWindow', 'Reset-PlayniteList', 'Restore-ListView', 'Start-Stream', 'Stop-Session', 'Test-BackdropGone', 'Restore-PersonView', 'Compare-ScreenPrint', 'Read-Shared' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$stateDir = 'PASTA'; $listSettings = 'PASTA/fullscreenConfig.json'; $DesktopFirst = $false; $script:seen = @()
$jrMap = '{"listReset":{"press":["ls","a"]}}' | ConvertFrom-Json
function Save-Playnite { [IO.File]::WriteAllText($listSettings, "{`"HorizontalLayout`":$("$script:row".ToLower())}") }
function Get-ScreenPrint { , [int[]](@($(if ($script:row) { 10 } else { 200 }) + $(if ($script:game) { 50 } else { 0 })) * 40) }
function Press([string]$Buttons, [int]$Times = 1) {
    foreach ($i in 1..$Times) { if ($Buttons -eq 'b') { if ($script:above) { $script:above = $false } else { $script:row = -not $script:row } } }
}
function Invoke-Stream { $script:above = $false; $script:game = $false; $script:streams++ }
function Invoke-Cleanup { Save-Playnite }
function Get-Process { }
function Invoke-Quit { Save-Playnite }
function Test-PcSession { $false }
function Get-PlayniteLog { '' }
function Get-LogMark { 0 }
function Get-LogSince { "op 'session-start', ok True backdrop: shown curtain#1: left backdrop: taken down" }
function Wait-Until([scriptblock]$Condition) { [bool](& $Condition) }
function Get-Session { $true }
function Test-StreamShown { $true }
function Get-ForegroundName { 'Playnite.FullscreenApp' }
foreach ($name in 'Check', 'Note', 'Start-Sleep', 'Test-Applied', 'Test-Restored') { Set-Item "function:$name" { } }
$script:row = $VIEW; Save-Playnite; $personRow = $script:row
foreach ($state in STATES) {
    Start-Stream; $script:seen += $script:row
    $script:above = $state -eq 'above'; $script:game = $state -eq 'game'; Stop-Session 'here'; $script:seen += $script:row
}
$before = $script:streams; Restore-PersonView
ConvertTo-Json @{ seen = $script:seen; end = Test-RowView; extra = $script:streams - $before }
"""


@unittest.skipUnless(SHELL, "sem PowerShell")
class FundoPreto(unittest.TestCase):
    """O que o app.log diz do fundo preto, do começo da transmissão até o fim (Test-BackdropGone)."""

    MOSTROU = "backdrop#6503: backdrop: shown for the session\n"
    TIROU = "backdrop#6503: backdrop: taken down\n"
    DESFEZ = "orchestrator: revert module 'session-backdrop': ok\n"
    RESGATE = "app#9040: leaving: the rescue mode asked\n"

    def saiu(self, *linhas):
        log = "".join(linhas).replace("'", "''")
        return rodar("Get-ToolFunction 'Test-BackdropGone' | ForEach-Object { . ([scriptblock]::Create($_)) }\n"
                     f"Test-BackdropGone '{log}'") == "True"

    def test_fim_comum(self):
        self.assertTrue(self.saiu(self.MOSTROU, self.TIROU, self.DESFEZ))

    def test_modo_resgate_leva_a_janela_junto_com_o_app(self):
        """2026-12-31, caso 10d: com o modo resgate ligado, só o módulo desfeito fica no registro."""
        self.assertTrue(self.saiu(self.MOSTROU, self.RESGATE, self.DESFEZ))

    def test_resgate_que_nao_desfez_reprova(self):
        self.assertFalse(self.saiu(self.MOSTROU, self.RESGATE))

    def test_sem_resgate_so_o_modulo_desfeito_nao_basta(self):
        """Com o mesmo app aberto, a janela pode ter ficado: quem diz que ela saiu é a linha dela."""
        self.assertFalse(self.saiu(self.MOSTROU, self.DESFEZ))

    def test_que_volta_depois_reprova(self):
        self.assertFalse(self.saiu(self.MOSTROU, self.TIROU, self.DESFEZ, self.MOSTROU))
        self.assertFalse(self.saiu(self.MOSTROU, self.RESGATE, self.DESFEZ, self.MOSTROU))

    def test_registro_sem_nada_reprova(self):
        self.assertFalse(self.saiu("nada"))


@unittest.skipUnless(SHELL, "sem PowerShell")
class VistaDaLista(unittest.TestCase):
    """D-E2E-VISTA-GRADE: "direita N vezes" só vale na fileira; na grade, não passa do fim da linha."""

    def sessoes(self, fileira, *estados):
        with tempfile.TemporaryDirectory() as pasta:
            codigo = VISTA
            for de, para in (("PASTA", pasta), ("VIEW", str(fileira).lower()),
                             ("STATES", "@('" + "', '".join(estados) + "')")):
                codigo = codigo.replace(de, para)
            d = json.loads(rodar(codigo))
        self.assertEqual(d["seen"][::2], [True] * len(estados), "ao procurar um jogo, sempre a fileira")
        self.assertEqual(d["end"], fileira, "no fim do teste, a vista da pessoa")
        return d["seen"][1::2], d["extra"]   # a vista ao encerrar cada uma; transmissões a mais para devolvê-la

    def test_sessao_sem_jogo_nao_troca_a_vista(self):
        self.assertEqual(self.sessoes(True, "list", "list", "list"), ([True] * 3, 0))

    def test_com_algo_aberto_por_cima_da_lista_tambem_nao(self):
        self.assertEqual(self.sessoes(True, "above", "list", "above"), ([True] * 3, 0))

    def test_quem_usa_a_grade_a_tem_de_volta(self):
        self.assertEqual(self.sessoes(False, "list", "above", "list"), ([False] * 3, 0))

    def test_depois_de_um_jogo_a_tela_nao_diz_a_vista_e_uma_transmissao_curta_a_devolve(self):
        for fileira in True, False:
            self.assertEqual(self.sessoes(fileira, "list", "game")[1], 1)


# Um Playnite que termina de atualizar a biblioteca aos 10 s: 1 s depois abre uma janela dele, por 0,07 s. O roteiro chega na lista em
# "start", e o toque leva 0,4 s até o PC. Uma olhada no log leva 0,1 s.
DESBLOQUEIO = r"""
Get-ToolFunction 'Open-PlayniteList', 'Wait-PlayniteUpdateWindow' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$script:listView = 'known'
function Test-RowView { $true }
function Start-Sleep { }
function Get-PlayniteLog {
    $script:now += 0.1
    $lines = @('OLD')
    if ($script:now -ge 10) { $lines += 'x|INFO |MainViewModelBase:Finished Library Install Size scan' }
    if ($script:now -ge 11) { $lines += 'x|DEBUG|WindowFactory:Show dialog window Playnite.Windows.ProgressWindowFactory: 1' }
    if ($script:now -ge 11.07) { $lines += 'x|DEBUG|WindowFactory:Closing window Playnite.Windows.ProgressWindowFactory: 1, True' }
    $lines -join "`n"
}
function Wait-Until([scriptblock]$Condition, [int]$TimeoutSeconds = 15) {
    $until = $script:now + $TimeoutSeconds
    do { if (& $Condition) { return $true }; $script:now += 0.25 } while ($script:now -lt $until)
    return $false
}
function Press { if (-not $script:arrived) { $script:arrived = $script:now + 0.4 } }
$deaf = 0; $wait = 0
foreach ($step in 0..100) {
    $start = 8 + $step * 0.05; $script:now = $start; $script:arrived = 0
    Open-PlayniteList
    if ($script:arrived -ge 11 -and $script:arrived -lt 11.07) { $deaf++ }
    $wait = [Math]::Max($wait, $script:arrived - $start)
}
ConvertTo-Json @{ deaf = $deaf; wait = [Math]::Round($wait, 1) }
"""


@unittest.skipUnless(SHELL, "sem PowerShell")
class Desbloqueio(unittest.TestCase):
    def test_o_a_nunca_cai_na_janela_que_o_playnite_abre_depois_da_atualizacao(self):
        """Caiu em 2026-12-27: a lista desbloqueou, e o Playnite não ouviu mais o controle até fechar (D-PLAYNITE-SURDO-DESBLOQUEIO)."""
        d = json.loads(rodar(DESBLOQUEIO))
        self.assertEqual(d["deaf"], 0, "101 chegadas, de 2 s antes a 2 s depois do fim da atualização")
        self.assertLess(d["wait"], 2.5, "só espera essa janela, não a atualização inteira")

    def test_os_dois_toques_que_abrem_o_jogo_tambem_nao(self):
        """Caiu em 2026-12-27 na página do jogo: "Jogar" ficou marcado, e o jogo não abriu (02-JR2)."""
        codigo = DESBLOQUEIO.replace("'Open-PlayniteList', ", "'Open-Game', ").replace("function Start-Sleep { }", ABRIR_JOGO)
        codigo = codigo.replace("function Press { if (-not $script:arrived) { $script:arrived = $script:now + 0.4 } }", "").replace(
            "    Open-PlayniteList\n    if ($script:arrived -ge 11 -and $script:arrived -lt 11.07) { $deaf++ }",
            "    $script:hit = $false; Open-Game 'JR1' 0 'jogo' | Out-Null; if ($script:hit) { $deaf++ }")
        d = json.loads(rodar(codigo))
        self.assertEqual(d["deaf"], 0, "101 aberturas em volta do fim da atualização")
        self.assertLess(d["wait"], 7, "só espera essa janela, não a atualização inteira")


# O que Open-Game usa além da espera: cada toque leva 0,4 s até o PC, e "hit" conta os que caem na janela.
ABRIR_JOGO = r"""
$jrMap = '{"JR1":{"id":"1"}}' | ConvertFrom-Json
function Start-Sleep([double]$Seconds) { $script:now += $Seconds }
function Press {
    $script:arrived = $script:now + 0.4; $script:now += 0.4
    if ($script:arrived -ge 11 -and $script:arrived -lt 11.07) { $script:hit = $true }
}
function Get-LogMark { 0 }
function Get-LogSince { '' }
function Find-Game { $true }
function Get-LastGameStart { [guid]::NewGuid().ToString() }
function Test-LastStart { $true }
function Get-ForegroundName { 'jogo' }
function Get-Process { }
function Check { }
"""

@unittest.skipUnless(SHELL, "sem PowerShell")
class AntesDeComecar(unittest.TestCase):
    """O que do Playnite impede o teste de começar (D-E2E-PLAYNITE-SAFEMODE): dito antes, e não por casos que falham com outro motivo."""

    def problema(self, abertos="", marca=False, modo_janela=False):
        return rodar(f"""
Get-ToolFunction 'Get-PlayniteStartProblem' | ForEach-Object {{ . ([scriptblock]::Create($_)) }}
function Get-Process {{ {abertos} }}
New-Item -ItemType Directory (Join-Path $env:APPDATA 'Playnite') | Out-Null
if ({'$true' if marca else '$false'}) {{ Set-Content (Join-Path $env:APPDATA (Join-Path 'Playnite' 'safestart.flag')) '' }}
"[$(Get-PlayniteStartProblem {'$true' if modo_janela else '$false'})]"
""")

    @staticmethod
    def aberto(programa, titulo="Playnite"):
        return f"[pscustomobject]@{{ ProcessName = 'Playnite.{programa}'; MainWindowTitle = '{titulo}' }};"

    def test_fechado_comeca(self):
        self.assertEqual(self.problema(), "[]")
        self.assertEqual(self.problema(modo_janela=True), "[]")

    def test_parado_na_pergunta_diz_isso_nos_dois_idiomas(self):
        for titulo in ("Startup Error", "Erro de inicialização"):
            for programa, modo_janela in (("FullscreenApp", False), ("DesktopApp", False), ("DesktopApp", True)):
                with self.subTest(titulo=titulo, programa=programa, modo_janela=modo_janela):
                    self.assertIn("question about safe mode", self.problema(self.aberto(programa, titulo), modo_janela=modo_janela))

    def test_aberto_pede_para_fechar_como_antes(self):
        self.assertIn("close Playnite first", self.problema(self.aberto("DesktopApp")))
        self.assertIn("close Playnite first", self.problema(self.aberto("FullscreenApp"), modo_janela=True))
        self.assertEqual(self.problema(self.aberto("DesktopApp"), modo_janela=True), "[]")

    def test_a_marca_de_quem_fechou_mal_so_importa_para_o_modo_janela(self):
        """O porteiro tira a marca antes de abrir a tela cheia; o modo janela o roteiro abre direto."""
        self.assertIn("will ask about safe mode", self.problema(marca=True, modo_janela=True))
        self.assertEqual(self.problema(marca=True), "[]")
        self.assertEqual(self.problema(self.aberto("DesktopApp"), marca=True, modo_janela=True), "[]")


if __name__ == "__main__":
    unittest.main()
