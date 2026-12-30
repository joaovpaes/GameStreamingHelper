"""Gera as capas que o Moonlight mostra para o Playnite e o Resgate (ADR 0027, decisão do E13g).

Uso: python tools/gerar_capas.py
Três desenhos para cada aplicativo, em 600 x 800, o tamanho das capas do Sunshine, com a marca de docs/marca/ e os ícones do app.
Desenha com o Edge em segundo plano, como o gerar_icones.py, com as fontes que já vêm no Windows.
"""
import base64
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

from gerar_icones import MARCA, RAIZ, achar_edge

DESTINO = RAIZ / "src" / "GameStreamingHelper.Infrastructure" / "Sunshine" / "Covers"
ICONES = RAIZ / "src" / "GameStreamingHelper.App" / "Themes" / "Controls.xaml"
PRODUTO = "Game Streaming Helper"

# O começo do nome do arquivo, o título, a segunda linha e o ícone. O nome é o de SunshineParts, em minúsculas.
APLICATIVOS = (("playnite", "Playnite", None, "Library"), ("rescue", "Resgate", "Rescue", "History"))

# Os valores são os do Sunrise DS (tokens.json): Bg, Text, TextDim, Accent e AccentText; o gradiente é o da marca.
FUNDO, TEXTO, TEXTO_2, VERDE, VERDE_TEXTO = "#0F0F10", "#FFFFFF", "#B4B4BA", "#107C10", "#6CCB5F"
DEFS = f"""<defs>
<linearGradient id="v" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#169416"/><stop offset="1" stop-color="#0B5E0B"/></linearGradient>
<radialGradient id="b" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="1" gradientTransform="translate(0 800) scale(446 403)">
<stop offset="0" stop-color="{VERDE}" stop-opacity=".42"/><stop offset="1" stop-color="{VERDE}" stop-opacity="0"/></radialGradient></defs>"""
ESCURO = f'<rect width="600" height="800" fill="{FUNDO}"/><rect width="600" height="800" fill="url(#b)"/>'


def marca(x, y, lado):
    svg = (MARCA / "marca-grande.svg").read_text(encoding="utf-8")
    return svg.replace("<svg ", f'<svg x="{x}" y="{y}" width="{lado}" height="{lado}" ', 1)


def icone(nome, x, y, lado, cor):
    desenho = re.search(rf'x:Key="Icon\.{nome}">\s*(?:F1 )?([^<]+)<', ICONES.read_text(encoding="utf-8"))
    return f'<svg x="{x}" y="{y}" width="{lado}" height="{lado}" viewBox="0 0 24 24"><path d="{desenho[1].strip()}" fill="{cor}"/></svg>'


def titulo(texto, x, y, tamanho, ancora="start"):
    return (f'<text x="{x}" y="{y}" font-family="Bahnschrift" font-weight="600" font-size="{tamanho}" letter-spacing="1" '
            f'text-anchor="{ancora}" fill="{TEXTO}">{texto}</text>')


def linha(texto, x, y, tamanho, cor, ancora="start", peso=400):
    return f'<text x="{x}" y="{y}" font-family="Segoe UI" font-weight="{peso}" font-size="{tamanho}" text-anchor="{ancora}" fill="{cor}">{texto}</text>'


def marca_em_destaque(nome, segunda, _):
    embaixo = linha(segunda, 300, 654, 46, TEXTO_2, "middle") if segunda else linha(PRODUTO, 300, 648, 38, TEXTO_2, "middle")
    return ESCURO + marca(164, 132, 272) + titulo(nome, 300, 570, 112, "middle") + embaixo + f'<rect y="786" width="600" height="14" fill="{VERDE}"/>'


def verde(nome, segunda, desenho):
    base = 680 if segunda else 722
    return (f'<rect width="600" height="800" fill="url(#v)"/>{linha(PRODUTO, 44, 76, 32, TEXTO, peso=600)}{icone(desenho, 130, 166, 340, TEXTO)}'
            + titulo(nome, 44, base, 112) + (linha(segunda, 48, 748, 46, TEXTO) if segunda else ""))


def tela_do_app(nome, segunda, desenho):
    base = 664 if segunda else 712
    return (f'{ESCURO}{marca(44, 44, 84)}{linha("Game Streaming", 150, 77, 34, TEXTO_2)}{linha("Helper", 150, 122, 34, TEXTO_2)}'
            f'<rect x="44" y="236" width="236" height="236" rx="8" fill="{VERDE}" fill-opacity=".34"/>{icone(desenho, 84, 276, 156, VERDE_TEXTO)}'
            + titulo(nome, 42, base, 120) + (linha(segunda, 48, 740, 46, TEXTO_2) if segunda else ""))


DESENHOS = (("brand", marca_em_destaque), ("green", verde), ("screen", tela_do_app))


def desenhar(capas):
    """{nome: PNG}, desenhados numa página só."""
    itens = [base64.b64encode(svg.encode()).decode() for svg in capas.values()]
    pagina = """<!doctype html><meta charset="utf-8"><body><script>
Promise.all(%s.map(dados => new Promise((ok, erro) => {
  const i = new Image(600, 800);
  i.onerror = erro;
  i.onload = () => { const c = document.createElement('canvas'); c.width = 600; c.height = 800; c.getContext('2d', { alpha: false }).drawImage(i, 0, 0); ok(c.toDataURL('image/png').split(',')[1]); };
  i.src = 'data:image/svg+xml;base64,' + dados;
}))).then(r => { document.body.innerHTML = '<pre>' + JSON.stringify(r) + '</pre>'; });
</script></body>""" % json.dumps(itens)
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as pasta:
        html = Path(pasta) / "capas.html"
        html.write_text(pagina, encoding="utf-8")
        saida = subprocess.run(
            [str(achar_edge()), "--headless=new", "--disable-gpu", f"--user-data-dir={pasta}/perfil",
             "--virtual-time-budget=5000", "--dump-dom", html.as_uri()],
            capture_output=True, text=True, encoding="utf-8", timeout=60, check=False).stdout
    achado = re.search(r"<pre>(\[.*?\])</pre>", saida, re.S)
    if not achado:
        sys.exit("O Edge não desenhou as capas.")
    return dict(zip(capas, map(base64.b64decode, json.loads(achado.group(1))), strict=True))


def main():
    capas = {
        f"{aplicativo}{desenho}": f'<svg xmlns="http://www.w3.org/2000/svg" width="600" height="800" viewBox="0 0 600 800">{DEFS}{corpo(nome, segunda, icone_)}</svg>'
        for aplicativo, nome, segunda, icone_ in APLICATIVOS for desenho, corpo in DESENHOS}
    DESTINO.mkdir(parents=True, exist_ok=True)
    for nome, png in desenhar(capas).items():
        (DESTINO / f"{nome}.png").write_bytes(png)
        print(f"{nome}.png: {len(png) // 1024} KB")
    return 0


if __name__ == "__main__":
    sys.exit(main())
