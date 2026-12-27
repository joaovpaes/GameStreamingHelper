"""Testes de tools/gerar_icones.py: python tools/test_gerar_icones.py (não abre o Edge: confere os ícones que estão no repositório)."""
import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gerar_icones as g  # noqa: E402


def tamanhos(ico):
    """[(lado na ficha, lado no PNG)] de um .ico."""
    achados = []
    for i in range(struct.unpack("<HHH", ico[:6])[2]):
        lado, *_, tamanho, posicao = struct.unpack("<BBBBHHII", ico[6 + 16 * i:22 + 16 * i])
        png = ico[posicao:posicao + tamanho]
        achados.append((lado or 256, struct.unpack(">II", png[16:24])[0] if png[:4] == b"\x89PNG" else None))
    return achados


class GerarIcones(unittest.TestCase):
    def test_cada_tamanho_usa_o_desenho_feito_para_ele(self):
        self.assertEqual(
            [g.desenho(t) for t in (16, 24, 32, 48, 64, 256)],
            ["marca-16.svg", "marca-24.svg", "marca-media.svg", "marca-media.svg", "marca-grande.svg", "marca-grande.svg"])
        self.assertEqual([g.desenho(t, "erro") for t in (20, 32)], ["bandeja-erro-20.svg", "bandeja-erro-media.svg"])

    def test_todo_desenho_existe(self):
        faltam = {d for pedidos in g.icones().values() for _, d in pedidos if not (g.MARCA / d).exists()}
        self.assertEqual(faltam, set())

    def test_o_ico_montado_se_le_de_volta(self):
        png = lambda lado: b"\x89PNG\r\n\x1a\n" + b"\0\0\0\rIHDR" + struct.pack(">II", lado, lado)
        self.assertEqual(tamanhos(g.montar_ico([(16, png(16)), (256, png(256))])), [(16, 16), (256, 256)])

    def test_os_icones_do_repositorio_tem_os_tamanhos_pedidos(self):
        for destino, pedidos in g.icones().items():
            with self.subTest(destino.name):
                self.assertEqual(tamanhos(destino.read_bytes()), [(t, t) for t, _ in pedidos])

    def test_o_favicon_e_a_marca_simples(self):
        self.assertEqual((g.MARCA / "favicon.svg").read_bytes(), (g.MARCA / "marca-media.svg").read_bytes())


if __name__ == "__main__":
    unittest.main()
