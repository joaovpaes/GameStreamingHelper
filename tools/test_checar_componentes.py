# -*- coding: utf-8 -*-
"""Testes da conferência da lista aprovada de componentes (E21)."""
import unittest
import urllib.error

import checar_componentes as c

with open(c.LISTA, encoding="utf-8") as f:
    LISTA = c.ler_lista(f.read())


class Leitura(unittest.TestCase):
    def test_acha_os_quatro_da_lista_de_verdade(self):
        self.assertEqual([nome for nome, *_ in LISTA], ["Sunshine", "Playnite", "ViGEmBus", "Rtss"])
        for _, versao, endereco, tamanho in LISTA:
            self.assertTrue(c.numeros(versao))
            self.assertTrue(endereco.startswith("https://"))
            self.assertGreater(tamanho, 1_000_000)

    def test_o_do_zip_usa_o_tamanho_do_zip(self):
        self.assertEqual(LISTA[-1][3], 17_998_383)


class Versoes(unittest.TestCase):
    def test_compara_numero_a_numero(self):
        self.assertGreater(c.numeros("10.68"), c.numeros("10.9"))
        self.assertEqual(c.numeros("v1.22"), c.numeros("1.22.0"))
        self.assertEqual(c.numeros("latest"), [])


class Conferencia(unittest.TestCase):
    ITEM = [("X", "1.2", "https://github.com/a/b/x", 10)]

    def test_tudo_igual_nao_avisa(self):
        self.assertEqual(c.conferir(self.ITEM, lambda *_: "v1.2", lambda _: 10), [])

    def test_versao_mais_velha_no_projeto_nao_avisa(self):
        self.assertEqual(c.conferir(self.ITEM, lambda *_: "v1.1.9", lambda _: 10), [])

    def test_avisa_versao_nova_e_arquivo_trocado(self):
        avisos = c.conferir(self.ITEM, lambda *_: "v1.10", lambda _: 11)
        self.assertEqual(len(avisos), 2)
        self.assertIn("1.10", avisos[0])
        self.assertIn("11 bytes", avisos[1])

    def test_sem_resposta_vira_aviso_e_nao_erro(self):
        def fora(*_):
            raise urllib.error.HTTPError("https://x", 404, "Not Found", None, None)

        self.assertEqual(c.conferir(self.ITEM, fora, lambda _: 10), ["X: não deu para conferir (HTTPError 404)"])


if __name__ == "__main__":
    unittest.main()
