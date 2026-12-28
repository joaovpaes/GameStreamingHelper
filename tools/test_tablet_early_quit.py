# -*- coding: utf-8 -*-
"""O bloco `sair-cedo` do teste no tablet (D-MODO-JANELA-NAO-VOLTA-NO-SAIR) com um app de mentira: o que aceita e o que reprova."""
import unittest

from tablet_ps import SHELL, rodar


def bloco(app=""):
    return rodar(FALSO.replace("# APP", app) + "\nInvoke-EarlyQuitBlock").splitlines()


@unittest.skipUnless(SHELL, "sem PowerShell")
class SairLogoNoComeco(unittest.TestCase):
    def test_o_modo_janela_que_volta_passa_nas_tres_vezes(self):
        linhas = bloco()
        self.assertEqual([l for l in linhas if l.startswith("CASE")], ["CASE 27-1", "CASE 27-2", "CASE 27-3"])
        self.assertEqual([l for l in linhas if l.startswith(("FAIL", "NOTE"))], [], linhas)

    def test_o_defeito_de_2026_12_15_reprova(self):
        self.assertIn("FAIL window mode back after an early quit", bloco("$returns = $false"))

    def test_a_pergunta_de_modo_seguro_reprova(self):
        self.assertIn("FAIL and it does not ask about safe mode", bloco("$shownTitle = 'Startup Error'"))

    def test_sem_a_situacao_do_defeito_o_roteiro_diz_que_nada_provou(self):
        linhas = bloco("$closing = $false")
        self.assertEqual([l for l in linhas if l.startswith("FAIL")], [])
        self.assertEqual(len([l for l in linhas if l.startswith("NOTE")]), 1)

    def test_sem_o_modo_janela_aberto_antes_nada_comeca(self):
        linhas = bloco("$DesktopFirst = $false")
        self.assertIn("FAIL the test was started with -DesktopFirst", linhas)
        self.assertNotIn("STREAM", linhas)


FALSO = r"""
Get-ToolFunction 'Invoke-EarlyQuitBlock' | ForEach-Object { . ([scriptblock]::Create($_)) }
$DesktopFirst = $true; $returns = $true; $closing = $true; $shownTitle = 'Playnite'
# APP
$script:log = ''; $script:desktop = $true
function Test-Case([string]$Id, [string]$Title, [scriptblock]$Body) { Write-Host "CASE $Id"; try { & $Body } catch { if ("$_" -ne 'BLOCK') { throw }; Write-Host 'BLOCK' } }
function Check([string]$Name, [bool]$Ok, [string]$Detail = '') { Write-Host "$(if ($Ok) { 'PASS' } else { 'FAIL' }) $Name" }
function Note([string]$Text) { Write-Host "NOTE $Text" }
function Start-Sleep { }
function Wait-Until([scriptblock]$Condition, [int]$TimeoutSeconds) { [bool](& $Condition) }
function Get-LogMark { $script:log.Length }
function Get-LogSince([int]$Mark) { $script:log.Substring($Mark) }
function Test-Restored { }
function Invoke-Stream { Write-Host 'STREAM'; $script:desktop = $false; $script:log += "launchWait: started 'Playnite.FullscreenApp.exe'`n" }
function Invoke-Quit { if ($closing) { $script:log += "playnite#6205: fullscreen Playnite is still closing`n" }; $script:desktop = $returns }
function Get-Process { if ($script:desktop) { [pscustomobject]@{ MainWindowTitle = $shownTitle } } }
"""

if __name__ == "__main__":
    unittest.main()
