# -*- coding: utf-8 -*-
"""Conferência semanal: o interruptor de lançamento que passou do prazo, e o que não tem prazo que se possa conferir (E56)."""
import unittest

import checar_semanal

CABECALHO = "| chave | tipo | o que liga | criada em | remover até | estado |\n|---|---|---|---|---|---|\n"


def linha(prazo, estado="ligada por padrão (PV0, 2026-12-25)", tipo="lançamento"):
    return f"| `area.chave` | {tipo} | o que faz | 0.2.0-preview | {prazo} | {estado} |\n"


class InterruptoresVencidos(unittest.TestCase):
    def vencidos(self, texto, etiquetas=("v0.1.0", "v0.2.0", "v0.3.0-preview.1")):
        return checar_semanal.vencidos(CABECALHO + texto, etiquetas)

    def test_versao_estavel_ja_publicada_vence(self):
        self.assertEqual(self.vencidos(linha("v0.2.0")), ["`area.chave`: remover até v0.2.0 (estável atual 0.2.0)"])

    def test_versao_que_ainda_nao_saiu_ou_so_saiu_como_preview_nao_vence(self):
        self.assertEqual(self.vencidos(linha("v0.3.0") + linha("v0.2.1")), [])

    def test_prazo_so_em_texto_e_avisado(self):
        """Foi assim que os 5 do CE passaram da v0.2.0 sem aviso."""
        self.assertEqual(self.vencidos(linha("primeira versão estável seguinte à preview que a ligar")),
                         ["`area.chave`: sem versão em \"remover até\" (escreva vX.Y.Z)"])

    def test_removida_e_permanente_nao_contam(self):
        self.assertEqual(self.vencidos(linha("primeira versão estável", "removida (E56, 2027-01-01: sempre ligado)") + linha("— (PV0b)", tipo="permanente")), [])

    def test_sem_versao_estavel_nada_vence(self):
        self.assertEqual(self.vencidos(linha("v0.1.0"), ("v0.1.0-preview.1",)), [])

    def test_o_registro_do_repositorio_tem_prazo_em_todas(self):
        self.assertEqual([l for l in checar_semanal.vencidos(etiquetas=()) if "sem versão" in l], [])


if __name__ == "__main__":
    unittest.main()
