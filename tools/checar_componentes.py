#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Confere a lista aprovada de componentes (E21, ADR 0027) contra o que os projetos publicam hoje.

Uso (na raiz do repositório; o fluxo semanal roda sozinho):
    python tools/checar_componentes.py
Para cada componente de ApprovedComponents.cs: saiu versão estável mais nova? O endereço ainda entrega um arquivo do mesmo tamanho?
Aprovar uma versão nova é trabalho de um PR (baixar, conferir a assinatura e o SHA-256, provar na CI). Só avisa: código de saída sempre 0.
"""
import json, os, re, sys, urllib.error, urllib.request

RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
LISTA = os.path.join(RAIZ, "src", "GameStreamingHelper.Protocol", "ApprovedComponents.cs")
WINGET = {"Rtss": "g/Guru3D/RTSS"}
AGENTE = {"User-Agent": "approved-components-check"}
ARQUIVO = re.compile(r"ApprovedFile\s*(?:_(\w+)\s*=\s*new)?\(\s*\"([^\"]+)\",\s*([\d_]+),\s*\"([0-9a-f]{64})\"\)")
COMPONENTE = re.compile(r"ComponentId\.(\w+),\s*\"([^\"]+)\",\s*new Uri\(\"([^\"]+)\"\),\s*(?:new ApprovedFile\(\s*\"[^\"]+\",\s*([\d_]+)|_(\w+))")


def ler_lista(codigo):
    """[(nome, versão, endereço, tamanho)] na ordem do arquivo."""
    tamanhos = {m[0]: int(m[2].replace("_", "")) for m in ARQUIVO.findall(codigo) if m[0]}
    return [(nome, versao, endereco, int(direto.replace("_", "")) if direto else tamanhos[campo])
            for nome, versao, endereco, direto, campo in COMPONENTE.findall(codigo)]


def numeros(versao):
    m = re.match(r"v?(\d+(?:\.\d+)*)", versao)
    partes = [int(p) for p in m.group(1).split(".")] if m else []
    while partes and partes[-1] == 0:
        partes.pop()
    return partes


def pedir(endereco, metodo="GET"):
    cabecalhos = dict(AGENTE)
    if endereco.startswith("https://api.github.com/") and os.environ.get("GH_TOKEN"):
        cabecalhos["Authorization"] = "Bearer " + os.environ["GH_TOKEN"]
    return urllib.request.urlopen(urllib.request.Request(endereco, headers=cabecalhos, method=metodo), timeout=30)


def mais_nova(nome, endereco):
    """A última estável: a do GitHub, ou a do winget para quem não publica lá."""
    if nome in WINGET:
        with pedir(f"https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/{WINGET[nome]}") as r:
            return max((item["name"] for item in json.load(r) if item["type"] == "dir" and numeros(item["name"])), key=numeros)
    dono, projeto = endereco.split("/")[3:5]
    with pedir(f"https://api.github.com/repos/{dono}/{projeto}/releases/latest") as r:
        return json.load(r)["tag_name"]


def tamanho_publicado(endereco):
    with pedir(endereco, "HEAD") as r:
        return int(r.headers.get("Content-Length") or 0)


def conferir(lista, mais_nova=mais_nova, tamanho=tamanho_publicado):
    avisos = []
    for nome, versao, endereco, bytes_ in lista:
        try:
            nova = mais_nova(nome, endereco)
            if numeros(nova) > numeros(versao):
                avisos.append(f"{nome}: saiu a {nova.lstrip('v')}; aprovada a {versao}")
            achado = tamanho(endereco)
            if achado != bytes_:
                avisos.append(f"{nome}: o endereço entrega {achado} bytes, e a lista espera {bytes_}")
        except (OSError, ValueError, KeyError) as erro:
            codigo = f" {erro.code}" if isinstance(erro, urllib.error.HTTPError) else ""
            avisos.append(f"{nome}: não deu para conferir ({type(erro).__name__}{codigo})")
    return avisos


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    with open(LISTA, encoding="utf-8") as f:
        lista = ler_lista(f.read())
    avisos = conferir(lista)
    print(f"## Componentes aprovados: {len(lista)} conferidos, {len(avisos) or 'nenhum'} aviso(s)")
    for a in avisos:
        print(f"- {a}")
        if os.environ.get("GITHUB_ACTIONS"):
            print(f"::warning::{a}", file=sys.stderr)
