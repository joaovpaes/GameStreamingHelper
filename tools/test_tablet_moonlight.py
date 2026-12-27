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
SESSAO = r"""
Get-ToolFunction 'Open-AppList', 'Find-UiNode', 'Test-StreamShown', 'Wait-MoonlightScreen', 'Invoke-Pause', 'Invoke-Quit', 'Invoke-Resume', 'Start-Stream', 'Test-PcSession', 'Find-RunningApp' |
    ForEach-Object { . ([scriptblock]::Create($_)) }
$fake = 'APP' | ConvertFrom-Json
$script:now = [datetime]'2026-12-27T02:25:15'; $begun = $script:now; $script:quits = 0; $script:streams = 0; $script:notes = @(); $said = ''
$script:screen = $fake.screen; $script:open = $fake.open; $script:over = ''; $script:told = if ($fake.late) { $begun.AddSeconds($fake.late) } else { [datetime]::MaxValue }
function Get-Date { $script:now }
function Start-Sleep([double]$Seconds, [int]$Milliseconds) { $script:now = $script:now.AddSeconds($Seconds + $Milliseconds / 1000) }
function Get-MoonlightScreen { $script:screen }
function New-Node([string]$Text, [string]$Id) { [pscustomobject]@{ Text = $Text; Id = $Id; X = 1; Y = 1 } }
function Get-UiNodes {
    Start-Sleep 1
    if ($script:over -eq 'menu') { New-Node 'Retornar ao Jogo' 'android:id/title'; New-Node 'Sair do Jogo' 'android:id/title' }
    elseif ($script:over -eq 'sure') { New-Node 'Sim' 'android:id/button1' }
    else { New-Node '' 'com.limelight:id/grid_image'; if ($script:open -and $script:now -ge $script:told) { New-Node '' 'com.limelight:id/grid_overlay' } }
}
function Invoke-TapNode($Node, [int]$Hold = 0) {
    switch -Regex ("$($Node.Text)|$($Node.Id)") {
        'Retornar' { $script:over = ''; $script:screen = 'Game' }
        'Sair do Jogo' { $script:over = 'sure' }
        'button1' { $script:over = ''; $script:open = $false; $script:quits++ }
        'grid_' { if ($script:open) { $script:over = 'menu' } else { $script:open = $true; $script:screen = 'Game'; $script:streams++ } }
    }
}
function Invoke-Shell([string]$Command) { if ($Command -like '*KEYCODE_BACK' -and $script:screen -eq 'Game') { $script:screen = 'AppView' } }
function Get-Process([string]$Name) { if ($Name -eq 'SunshineHelper.LaunchWait' -and $script:open -and $fake.gate) { 'the gate' } }
function Invoke-Stream {
    Open-AppList; Invoke-TapNode (New-Node '' 'com.limelight:id/grid_image')
    if (-not (Wait-MoonlightScreen '^Game$' 30)) { throw 'stream: not on screen after 30 s (is Sunshine running?).' }
}
function Wait-StreamShown { if ($script:screen -ne 'Game') { throw 'no stream' } }
function Note([string]$Text) { $script:notes += $Text }
function Check([string]$Name, [bool]$Ok, [string]$Detail) { if (-not $Ok) { $script:notes += "FAIL $Name $Detail" } }
function Wait-Until { $true }
function Get-LogMark { 0 }
foreach ($name in 'Invoke-Unlock', 'Wait-PadReady', 'Test-Applied', 'Open-PlayniteList') { Set-Item "function:$name" { } }
try { $said = (DO 6>&1 | Out-String).Trim() } catch { $said = $_.Exception.Message }
ConvertTo-Json @{ said = $said; open = [bool]$script:open; screen = $script:screen; quits = $script:quits; streams = $script:streams
    notes = @($script:notes); seconds = [int]($script:now - $begun).TotalSeconds }
"""


def sessao(faz, **muda):
    fake = {"screen": "Game", "open": True, "late": 1, "gate": True, **muda}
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


if __name__ == "__main__":
    unittest.main()
