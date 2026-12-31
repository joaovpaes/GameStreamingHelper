# -*- coding: utf-8 -*-
"""A lista de apps do PC no Moonlight (Open-AppList) e o fim da sessão (Invoke-Quit), com um Moonlight falso. Enquanto ele ainda procura o
PC, um toque abre o menu de um PC desligado, por cima da lista, em vez dos apps: uma rodada acabou aí em 2026-12-23."""
import json, unittest

from tablet_ps import SHELL, rodar

# O Moonlight falso: abre os apps a partir do toque de número "found" (0: nunca); até lá, abre o menu ou nada ("menu").
FALSO = r"""
Get-ToolFunction 'Open-AppList' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$fake = 'APP' | ConvertFrom-Json
$script:screen = $fake.screen; $script:over = $false; $script:taps = 0; $script:backs = 0; $said = 'opened'
function Get-MoonlightScreen { $script:screen }
function Wait-MoonlightScreen([string]$Pattern) { $script:screen -match $Pattern }
function Invoke-Shell([string]$Command) {
    if ($Command -like 'monkey*') { $script:screen = 'PcView' }
    if ($Command -like '*KEYCODE_BACK') { $script:backs++; if ($script:over) { $script:over = $false } else { $script:screen = '' } }
}
function Find-UiNode([string]$Pattern) {
    $node = @{ PcView = "$env:COMPUTERNAME|com.limelight:id/grid_text"; AppView = '|com.limelight:id/grid_image' }[$script:screen]
    if (-not $script:over -and $node -match $Pattern) { @{ Text = $node } }
}
function Invoke-TapNode($Node) {
    $script:taps++
    if ($fake.found -and $script:taps -ge $fake.found) { $script:screen = 'AppView' } else { $script:over = $fake.menu }
}
function Start-Sleep { }
$moonlight = 'com.limelight'
try { Open-AppList } catch { $said = $_.Exception.Message }
ConvertTo-Json @{ said = $said; taps = $script:taps; backs = $script:backs; screen = $script:screen; menu = [bool]$script:over }
"""


def abrir(**muda):
    fake = {"screen": "", "found": 1, "menu": True, **muda}
    return json.loads(rodar(FALSO.replace("APP", json.dumps(fake))))


@unittest.skipUnless(SHELL, "sem PowerShell")
class ListaDeApps(unittest.TestCase):
    def test_pc_ja_achado_abre_com_um_toque(self):
        self.assertEqual(abrir(), {"said": "opened", "taps": 1, "backs": 0, "screen": "AppView", "menu": False})

    def test_pc_ainda_procurado_fecha_o_menu_e_toca_de_novo(self):
        d = abrir(found=2)
        self.assertEqual((d["said"], d["taps"], d["backs"]), ("opened", 2, 1))

    def test_toque_perdido_sem_menu_nao_aperta_voltar(self):
        """Sem menu, o Voltar sairia do Moonlight."""
        d = abrir(found=3, menu=False)
        self.assertEqual((d["said"], d["taps"], d["backs"]), ("opened", 3, 0))

    def test_pc_que_nunca_responde_reprova_e_nao_deixa_menu_aberto(self):
        d = abrir(found=0)
        self.assertIn("did not open the PC's app list", d["said"])
        self.assertEqual((d["taps"], d["screen"], d["menu"]), (3, "PcView", False))

    def test_lista_ja_aberta_nao_toca_em_nada(self):
        self.assertEqual(abrir(screen="AppView")["taps"], 0)

    def test_com_a_transmissao_na_tela_nao_mexe(self):
        self.assertIn("pause it first", abrir(screen="Game")["said"])


# Uma transmissão aberta no PC. O Moonlight falso só marca o jogo aberto depois que o PC responde, "late" segundos após sair da
# transmissão (0: nunca), e um toque no jogo marcado abre o menu dele, não a transmissão. Cada olhada na tela do tablet leva 1 s.
# "blinks": em quantas aberturas o tablet não alcança o PC, e o Moonlight desiste com um aviso que o Voltar não fecha; "refused": o PC foi
# alcançado e recusou. "lost": em quantos "Sair do Jogo" o tablet não alcança o PC; "stuck": o PC recebe o pedido e não encerra.
SESSAO = r"""
Get-ToolFunction 'Open-AppList', 'Find-UiNode', 'Test-StreamShown', 'Wait-MoonlightScreen', 'Invoke-Pause', 'Invoke-Quit', 'Test-QuitLost', 'Invoke-Resume', 'Invoke-Stream', 'Start-Stream', 'Test-PcSession', 'Find-RunningApp', 'Open-StreamScreen', 'Test-PcReached' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$fake = 'APP' | ConvertFrom-Json
$script:now = [datetime]'2026-12-27T02:25:15'; $begun = $script:now; $script:quits = 0; $script:streams = 0; $script:notes = @(); $said = ''; $script:opens = 0; $script:blinks = $fake.blinks; $script:lost = $fake.lost; $script:lines = @(); $App = 'Playnite'
$script:screen = $fake.screen; $script:open = $fake.open; $script:over = ''; $script:told = if ($fake.late) { $begun.AddSeconds($fake.late) } else { [datetime]::MaxValue }
function Get-Date { $script:now }
function Start-Sleep([double]$Seconds, [int]$Milliseconds) { $script:now = $script:now.AddSeconds($Seconds + $Milliseconds / 1000) }
function Get-MoonlightScreen { $script:screen }
function New-Node([string]$Text, [string]$Id) { [pscustomobject]@{ Text = $Text; Id = $Id; X = 1; Y = 1 } }
function Get-UiNodes {
    Start-Sleep 1
    if ($script:over -eq 'menu') { New-Node 'Retornar ao Jogo' 'android:id/title'; New-Node 'Sair do Jogo' 'android:id/title' }
    elseif ($script:over -eq 'sure') { New-Node 'Sim' 'android:id/button1' }
    elseif ($script:over -eq 'message') { New-Node 'OK' 'android:id/button1' }
    else { New-Node '' 'com.limelight:id/grid_image'; if ($script:open -and $script:now -ge $script:told) { New-Node '' 'com.limelight:id/grid_overlay' } }
}
function Write-Tablet([double]$After, [string]$Line) { $script:lines += [pscustomobject]@{ At = $script:now.AddSeconds($After); Line = $Line } }
function Open-Game([string]$Told) {
    $script:opens++; $script:screen = 'Game'
    if ($script:blinks -gt 0) {
        $script:blinks--; $script:over = 'message'
        Write-Tablet 5 'W/System.err: java.net.SocketTimeoutException: failed to connect to /pc (port 47984) from /tablet (port 1) after 5000ms'
        Write-Tablet 6 'E/com.limelight.LimeLog: Playnite failed: 0'
    } elseif ($fake.refused) { $script:over = 'message'; Write-Tablet 1 'E/com.limelight.LimeLog: Playnite failed: 503' }
    else { if (-not $script:open) { $script:open = $true; $script:streams++ }; Write-Tablet 1 "I/com.limelight.LimeLog: $Told" }
}
function Invoke-TapNode($Node, [int]$Hold = 0) {
    if ($script:over -eq 'message') { $script:over = ''; $script:screen = 'AppView'; return }
    switch -Regex ("$($Node.Text)|$($Node.Id)") {
        'Retornar' { $script:over = ''; Open-Game 'Resumed existing game session' }
        'Sair do Jogo' { $script:over = 'sure' }
        'button1' {
            $script:over = ''; $script:quits++
            if ($script:lost -gt 0) {
                $script:lost--
                Write-Tablet 5 'W/System.err: java.net.SocketTimeoutException: failed to connect to /pc (port 47984) from /tablet (port 1) after 5000ms'
                Write-Tablet 5 'W/System.err: 	at com.limelight.nvstream.http.NvHTTP.quitApp(r8-map-id-0:11)'
            } elseif ($fake.stuck) {   # a procura do PC em segundo plano também pode falhar: não é o pedido de sair
                Write-Tablet 5 'W/System.err: java.net.SocketTimeoutException: failed to connect to /pc (port 47989) from /tablet (port 1) after 5000ms'
            } else { $script:open = $false }
        }
        'grid_' { if ($script:open) { $script:over = 'menu' } else { Open-Game 'Launched new game session' } }
    }
}
function Get-TabletClock { $script:now.ToString('MM-dd HH:mm:ss.fff') }
function Invoke-Shell([string]$Command) {
    if ($Command -match "^logcat .*-t '([^']+)'") {
        $from = $Matches[1]
        return @($script:lines | Where-Object { $_.At -le $script:now -and $_.At.ToString('MM-dd HH:mm:ss.fff') -ge $from } | ForEach-Object Line) -join "`n"
    }
    if ($Command -like '*KEYCODE_BACK' -and $script:screen -eq 'Game' -and $script:over -ne 'message') { $script:screen = 'AppView' }
}
function Find-AppTile { New-Node '' 'com.limelight:id/grid_image' }
function Save-SessionMark { }
function Get-Process([string]$Name) { if ($Name -eq 'GameStreamingHelper.LaunchWait' -and $script:open -and $fake.gate) { 'the gate' } }
function Wait-StreamShown { if (-not (Wait-MoonlightScreen '^Game$' 30)) { throw 'stream: not on screen after 30 s (is Sunshine running?).' } }
function Note([string]$Text) { $script:notes += $Text }
function Hide-Private([string]$Text) { $Text }
function Check([string]$Name, [bool]$Ok, [string]$Detail) { if (-not $Ok) { $script:notes += "FAIL $Name $Detail" } }
function Wait-Until { $true }
function Get-LogMark { 0 }
foreach ($name in 'Invoke-Unlock', 'Wait-PadReady', 'Test-Applied', 'Open-PlayniteList') { Set-Item "function:$name" { } }
try { $said = (DO 6>&1 | Out-String).Trim() } catch { $said = $_.Exception.Message }
ConvertTo-Json @{ said = $said; open = [bool]$script:open; screen = $script:screen; quits = $script:quits; streams = $script:streams
    notes = @($script:notes); seconds = [int]($script:now - $begun).TotalSeconds; opens = $script:opens; message = $script:over -eq 'message' }
"""


def sessao(faz, **muda):
    fake = {"screen": "Game", "open": True, "late": 1, "gate": True, "blinks": 0, "refused": False, "lost": 0, "stuck": False, **muda}
    return json.loads(rodar(SESSAO.replace("APP", json.dumps(fake)).replace("DO 6>&1", faz + " 6>&1")))


@unittest.skipUnless(SHELL, "sem PowerShell")
class FimDaSessao(unittest.TestCase):
    """D-E2E-SESSAO-ESQUECIDA (2026-12-27): o tablet levou 4 s para saber da sessão, o roteiro leu "nenhuma" e a deixou aberta. Dali em
    diante, todo toque no Playnite abriu o menu dela, e 57 casos não rodaram."""

    def test_espera_o_tablet_saber_da_sessao(self):
        for late in 1, 4, 9:
            with self.subTest(late=late):
                d = sessao("Invoke-Quit", late=late)
                self.assertIn("session ended on the PC", d["said"])
                self.assertEqual((d["open"], d["quits"]), (False, 1))

    def test_sem_o_porteiro_tambem_espera_depois_de_uma_transmissao(self):
        """Outro app do Sunshine, como a área de trabalho, não passa pelo porteiro."""
        self.assertEqual(sessao("Invoke-Quit", late=6, gate=False)["quits"], 1)

    def test_sessao_que_o_tablet_nunca_mostra_reprova_em_vez_de_passar_calada(self):
        d = sessao("Invoke-Quit", late=0)
        self.assertIn("still open on the PC", d["said"])
        self.assertLess(d["seconds"], 25)

    def test_sem_sessao_nenhuma_acaba_logo(self):
        d = sessao("Invoke-Quit", screen="AppView", open=False)
        self.assertIn("no session running", d["said"])
        self.assertLess(d["seconds"], 8)

    def test_retomar_tambem_espera(self):
        d = sessao("Invoke-Resume", screen="AppView", late=8)
        self.assertEqual((d["screen"], d["open"], d["quits"]), ("Game", True, 0), d)

    def test_sessao_esquecida_acaba_antes_da_transmissao_seguinte(self):
        d = sessao("Start-Stream", screen="AppView")
        self.assertEqual((d["screen"], d["quits"], d["streams"]), ("Game", 1, 1), d)
        self.assertEqual(len(d["notes"]), 1, d)

    def test_transmissao_comum_nao_encerra_nada(self):
        d = sessao("Start-Stream", screen="AppView", open=False)
        self.assertEqual((d["screen"], d["quits"], d["streams"], d["notes"]), ("Game", 0, 1, []), d)


@unittest.skipUnless(SHELL, "sem PowerShell")
class WifiDoTablet(unittest.TestCase):
    """D-E2E-WIFI-PISCA (2026-12-27): ao abrir a transmissão, o Wi-Fi do tablet sumiu por mais de 5 s. O Moonlight desistiu sem o PC saber."""

    def test_uma_vez_fecha_o_aviso_tenta_de_novo_e_conta_no_relatorio(self):
        d = sessao("Start-Stream", screen="AppView", open=False, blinks=1)
        self.assertEqual((d["screen"], d["message"], d["opens"], d["streams"]), ("Game", False, 2, 1), d)
        self.assertEqual(len(d["notes"]), 1, d)
        self.assertIn("did not reach the PC", d["notes"][0])

    def test_ao_retomar_tambem(self):
        d = sessao("Invoke-Resume", screen="AppView", blinks=1)
        self.assertEqual((d["screen"], d["message"], d["opens"], d["quits"]), ("Game", False, 2, 0), d)

    def test_duas_vezes_reprova_e_diz_que_foi_a_rede(self):
        d = sessao("Start-Stream", screen="AppView", open=False, blinks=9)
        self.assertEqual((d["said"], d["opens"], d["streams"]), ("BLOCK", 2, 0), d)
        self.assertIn("FAIL the stream opened on the tablet stream: the tablet did not reach the PC, twice", d["notes"][-1])

    def test_pc_que_recusa_nao_ganha_segunda_tentativa(self):
        """Se o pedido chegou ao PC, a falha pode ser do app: esconder seria pior."""
        self.assertEqual(sessao("Start-Stream", screen="AppView", open=False, refused=True)["opens"], 1)

    def test_ao_sair_o_pedido_perdido_e_mandado_de_novo_e_contado(self):
        """2026-12-31, caso 18-JR7-01: o Moonlight desistiu do "Sair do Jogo" depois de 5 s, e o PC nunca recebeu o pedido."""
        d = sessao("Invoke-Quit", lost=1)
        self.assertEqual((d["open"], d["quits"], len(d["notes"])), (False, 2, 1), d)
        self.assertIn("did not reach the PC", d["notes"][0])

    def test_ao_sair_duas_vezes_perdido_reprova_e_diz_que_foi_a_rede(self):
        d = sessao("Invoke-Quit", lost=9)
        self.assertEqual((d["open"], d["quits"]), (True, 2), d)
        self.assertIn("did not reach the PC, twice", d["said"])

    def test_ao_sair_pc_que_recebeu_e_nao_encerrou_reprova_sem_segunda_tentativa(self):
        d = sessao("Invoke-Quit", stuck=True)
        self.assertEqual((d["quits"], d["notes"]), (1, []), d)
        self.assertIn("still shows as running", d["said"])

    def test_transmissao_boa_nao_perde_tempo(self):
        d = sessao("Start-Stream", screen="AppView", open=False)
        self.assertEqual((d["opens"], d["notes"]), (1, []), d)
        self.assertLess(d["seconds"], 8, d)


if __name__ == "__main__":
    unittest.main()
