"""Gera os ícones do app e o favicon a partir dos desenhos de docs/marca/ (ADR 0060, adendo da marca nova).

Uso: python tools/gerar_icones.py
Desenha com o Edge em segundo plano (já vem no Windows), sem nada para instalar. Cada tamanho sai do desenho feito para ele.
"""
import base64
import json
import os
import re
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
MARCA = RAIZ / "docs" / "marca"
APP = RAIZ / "src" / "GameStreamingHelper.App" / "Assets"


def desenho(tamanho, estado=None):
    """O arquivo que vale para um tamanho: até 24, ponto a ponto; de 28 a 63, simples; daí para cima, com todos os detalhes."""
    pequeno = tamanho if tamanho in (16, 20, 24) else None
    if estado:
        return f"bandeja-{estado}-{pequeno or 'media'}.svg"
    return f"marca-{pequeno or ('media' if tamanho < 64 else 'grande')}.svg"


def icones():
    lista = {APP / "app.ico": [(t, desenho(t)) for t in (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)]}
    for estado in ("normal", "transmitindo", "atencao", "erro"):
        lista[APP / "tray" / f"tray-{estado}.ico"] = [
            (t, desenho(t, None if estado == "normal" else estado)) for t in (16, 20, 24, 32)]
    lista[MARCA / "favicon.ico"] = [(t, desenho(t)) for t in (16, 32, 48)]
    return lista


def achar_edge():
    for base in (os.environ.get("ProgramFiles(x86)"), os.environ.get("ProgramFiles")):
        exe = Path(base or "C:/") / "Microsoft" / "Edge" / "Application" / "msedge.exe"
        if exe.exists():
            return exe
    sys.exit("O Microsoft Edge não foi encontrado.")


def desenhar(pedidos):
    """{(tamanho, arquivo): PNG}, desenhados numa página só."""
    itens = [[t, a, base64.b64encode((MARCA / a).read_bytes()).decode()] for t, a in pedidos]
    pagina = """<!doctype html><meta charset="utf-8"><body><script>
const itens = %s;
Promise.all(itens.map(([t, , dados]) => new Promise((ok, erro) => {
  const i = new Image(t, t);
  i.onerror = erro;
  i.onload = () => { const c = document.createElement('canvas'); c.width = c.height = t; c.getContext('2d').drawImage(i, 0, 0, t, t); ok(c.toDataURL('image/png').split(',')[1]); };
  i.src = 'data:image/svg+xml;base64,' + dados;
}))).then(r => { document.body.innerHTML = '<pre>' + JSON.stringify(r) + '</pre>'; });
</script></body>""" % json.dumps(itens)
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as pasta:
        html = Path(pasta) / "icones.html"
        html.write_text(pagina, encoding="utf-8")
        saida = subprocess.run(
            [str(achar_edge()), "--headless=new", "--disable-gpu", f"--user-data-dir={pasta}/perfil",
             "--virtual-time-budget=5000", "--dump-dom", html.as_uri()],
            capture_output=True, text=True, encoding="utf-8", timeout=60, check=False).stdout
    achado = re.search(r"<pre>(\[.*?\])</pre>", saida, re.S)
    if not achado:
        sys.exit("O Edge não desenhou os ícones.")
    return dict(zip(pedidos, map(base64.b64decode, json.loads(achado.group(1))), strict=True))


def montar_ico(imagens):
    """Um .ico com PNG dentro: o cabeçalho, uma ficha de 16 bytes por tamanho e as imagens."""
    posicao = 6 + 16 * len(imagens)
    fichas, corpo = b"", b""
    for tamanho, png in imagens:
        lado = tamanho % 256  # 256 se escreve 0.
        fichas += struct.pack("<BBBBHHII", lado, lado, 0, 0, 1, 32, len(png), posicao + len(corpo))
        corpo += png
    return struct.pack("<HHH", 0, 1, len(imagens)) + fichas + corpo


def main():
    lista = icones()
    prontos = desenhar(sorted({pedido for pedidos in lista.values() for pedido in pedidos}))
    for destino, pedidos in lista.items():
        destino.write_bytes(montar_ico([(pedido[0], prontos[pedido]) for pedido in pedidos]))
        print(f"{destino.relative_to(RAIZ).as_posix()}: {', '.join(str(t) for t, _ in pedidos)} px")
    (MARCA / "favicon.svg").write_bytes((MARCA / "marca-media.svg").read_bytes())
    return 0


if __name__ == "__main__":
    sys.exit(main())
