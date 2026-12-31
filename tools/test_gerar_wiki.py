import os, shutil, subprocess, tempfile, unittest

import gerar_wiki as g

PARES = (("Home", "Comece-aqui"), ("Install", "Instalar"))
GUIAS = (("docs/guia.md", "Guide", "Guia"),)


class Pasta(unittest.TestCase):
    def setUp(self):
        self.raiz = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.raiz, True)
        self.escrever("docs/wiki/Home.md", "# Start\n\nSee [install](Install.md#the-steps).\n")
        self.escrever("docs/wiki/Comece-aqui.md", "# Comece aqui\n\nVeja [instalar](Instalar.md#os-passos).\n")
        self.escrever("docs/wiki/Install.md", "# Install\n\n## The steps\n\nText.\n")
        self.escrever("docs/wiki/Instalar.md", "# Instalar\n\n## Os passos\n\nTexto.\n")
        self.escrever("docs/guia.md", "# Guia\n\n## Passo é um\n\nOi.\n\n---\n\n# Guide\n\n## Step one\n\nHi.\n")
        self.escrever("README.md", "# App\n\n## Limits\n")

    def escrever(self, caminho, texto):
        destino = os.path.join(self.raiz, caminho)
        os.makedirs(os.path.dirname(destino), exist_ok=True)
        with open(destino, "w", encoding="utf-8", newline="\n") as f:
            f.write(texto)

    def wiki(self):
        return g.Wiki(self.raiz, PARES, GUIAS)

    def erros(self):
        return self.wiki().erros()

    def paginas(self):
        return self.wiki().paginas()


class Conferir(Pasta):
    def test_tudo_certo(self):
        self.assertEqual(self.erros(), [])

    def test_pagina_que_nao_existe(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[x](Nothing.md)\n")
        self.assertIn("Nothing.md", "\n".join(self.erros()))

    def test_secao_que_nao_existe(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[x](Install.md#other)\n")
        self.assertIn("Install.md#other", "\n".join(self.erros()))

    def test_secao_da_propria_pagina(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[x](#nope)\n")
        self.assertIn("#nope", "\n".join(self.erros()))

    def test_endereco_completo_do_repositorio_tambem_e_conferido(self):
        self.escrever("docs/wiki/Home.md", f"# Start\n\n[x]({g.REPOSITORIO}/blob/main/docs/sumiu.md)\n")
        self.assertIn("docs/sumiu.md", "\n".join(self.erros()))

    def test_traducao_com_secao_a_menos(self):
        self.escrever("docs/wiki/Instalar.md", "# Instalar\n\n## Os passos\n\n### Mais um\n\nTexto.\n")
        self.assertIn("Install.md e Instalar.md", "\n".join(self.erros()))

    def test_traducao_que_falta(self):
        os.remove(os.path.join(self.raiz, "docs/wiki/Instalar.md"))
        self.assertIn("Instalar.md", "\n".join(self.erros()))

    def test_pagina_fora_da_lista(self):
        self.escrever("docs/wiki/Solta.md", "# Solta\n")
        self.assertIn("Solta.md", "\n".join(self.erros()))

    def test_guia_sem_as_duas_linguas(self):
        self.escrever("docs/guia.md", "# Guia\n\nOi.\n")
        self.assertIn("docs/guia.md", "\n".join(self.erros()))

    def test_link_dentro_de_codigo_nao_conta(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n`[x](Nothing.md)`\n\n```text\n[x](Nothing.md)\n```\n")
        self.assertEqual(self.erros(), [])


    def test_link_de_fora_para_pagina_da_wiki_que_nao_existe(self):
        self.escrever("README.md", f"[a]({g.REPOSITORIO}/wiki/Install#the-steps) [b]({g.REPOSITORIO}/wiki) [c]({g.REPOSITORIO}/wiki/Gone)\n")
        self.assertEqual(self.erros(), ["README.md: página da wiki que não existe: Gone"])

    def test_link_de_fora_para_secao_que_nao_existe(self):
        self.escrever(".github/ISSUE_TEMPLATE/bug.yml", f"value: {g.REPOSITORIO}/wiki/Install#gone\n")
        self.assertEqual(self.erros(), [".github/ISSUE_TEMPLATE/bug.yml: seção da wiki que não existe: Install#gone"])


    def test_pagina_que_o_app_abre_e_nao_existe(self):
        textos = '<sys:String x:Key="Guide.Tuning.Page">{}</sys:String>\n'
        self.escrever("src/GameStreamingHelper.App/Localization/Strings.en.xaml", textos.format("Guide"))
        self.escrever("src/GameStreamingHelper.App/Localization/Strings.pt-BR.xaml", textos.format("Sumiu"))
        self.assertEqual(self.erros(),
                         ["src/GameStreamingHelper.App/Localization/Strings.pt-BR.xaml: página da wiki que não existe: Sumiu"])


class Gerar(Pasta):
    def test_link_entre_paginas_perde_o_md(self):
        self.assertIn("[install](Install#the-steps)", self.paginas()["Home.md"])

    def test_link_para_o_repositorio_vira_endereco_completo(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[limits](../../README.md#limits)\n")
        self.assertIn(f"[limits]({g.REPOSITORIO}/blob/main/README.md#limits)", self.paginas()["Home.md"])

    def test_link_para_um_guia_abre_a_pagina_da_mesma_lingua(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[guide](../guia.md#step-one)\n")
        self.escrever("docs/wiki/Comece-aqui.md", "# Comece aqui\n\n[guia](../guia.md)\n")
        paginas = self.paginas()
        self.assertIn("[guide](Guide#step-one)", paginas["Home.md"])
        self.assertIn("[guia](Guia)", paginas["Comece-aqui.md"])

    def test_link_para_a_secao_da_outra_lingua_do_guia(self):
        self.escrever("docs/wiki/Home.md", "# Start\n\n[guide](../guia.md#passo-é-um)\n")
        self.assertIn("../guia.md#passo-é-um", "\n".join(self.erros()))

    def test_guia_e_dividido_por_lingua(self):
        paginas = self.paginas()
        self.assertIn("Hi.", paginas["Guide.md"])
        self.assertNotIn("Oi.", paginas["Guide.md"])
        self.assertIn("Oi.", paginas["Guia.md"])
        self.assertNotIn("---", paginas["Guia.md"])

    def test_titulo_sai_porque_a_wiki_ja_mostra_o_nome(self):
        self.assertNotIn("# Install\n", self.paginas()["Install.md"])

    def test_cada_pagina_aponta_para_a_outra_lingua(self):
        paginas = self.paginas()
        self.assertTrue(paginas["Install.md"].startswith("🇧🇷 [Leia em português](Instalar)"))
        self.assertTrue(paginas["Instalar.md"].startswith("🇺🇸 [Read in English](Install)"))

    def test_menu_e_rodape(self):
        paginas = self.paginas()
        self.assertIn("[Install](Install)", paginas["_Sidebar.md"])
        self.assertIn("[Comece aqui](Comece-aqui)", paginas["_Sidebar.md"])
        self.assertIn("docs/wiki", paginas["_Footer.md"])

    def test_gravar_limpa_o_que_sobrou(self):
        destino = os.path.join(self.raiz, "saida")
        self.escrever("saida/Velha.md", "x")
        self.wiki().gravar(destino)
        self.assertFalse(os.path.exists(os.path.join(destino, "Velha.md")))
        self.assertTrue(os.path.exists(os.path.join(destino, "Home.md")))


class Ancora(unittest.TestCase):
    def test_como_no_github(self):
        self.assertEqual(g.ancora("Foco e tela cheia"), "foco-e-tela-cheia")
        self.assertEqual(g.ancora("**Não** abriu? Veja: `app.log`"), "não-abriu-veja-applog")
        self.assertEqual(g.ancora("From 0.3 · in testing"), "from-03--in-testing")

    def test_titulos_repetidos(self):
        self.assertEqual(g.ancoras("## A\n\n## A\n"), {"a", "a-1"})


class Repositorio(unittest.TestCase):
    def test_as_paginas_de_verdade_estao_certas(self):
        """É esta a conferência da CI: link, seção, tradução ou página faltando reprova o PR."""
        self.assertEqual(g.Wiki().erros(), [])


@unittest.skipIf(os.name == "nt", "usa o bash e o git do Linux, como o fluxo wiki-sync")
class Publicar(Pasta):
    SCRIPT = os.path.join(g.RAIZ, "scripts", "ci-wiki-sync.sh")

    def git(self, *args, cwd=None):
        return subprocess.run(["git", *args], cwd=cwd or self.raiz, check=True, capture_output=True, text=True).stdout

    def publicar(self, remoto):
        return subprocess.run(["bash", self.SCRIPT, os.path.join(self.raiz, "saida"), remoto],
                              capture_output=True, text=True, env={**os.environ, "GITHUB_STEP_SUMMARY": ""})

    def setUp(self):
        super().setUp()
        self.wiki().gravar(os.path.join(self.raiz, "saida"))
        self.remoto = os.path.join(self.raiz, "wiki.git")
        self.git("init", "-q", "--bare", "-b", "master", self.remoto)

    def primeira_pagina(self):
        copia = os.path.join(self.raiz, "copia")
        self.git("clone", "-q", self.remoto, copia)
        with open(os.path.join(copia, "Antiga.md"), "w", encoding="utf-8") as f:
            f.write("x")
        self.git("add", "-A", cwd=copia)
        self.git("-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-qm", "first", cwd=copia)
        self.git("push", "-q", "origin", "HEAD", cwd=copia)

    def test_publica_e_na_segunda_vez_nao_muda_nada(self):
        self.primeira_pagina()
        r = self.publicar(self.remoto)
        self.assertEqual(r.returncode, 0, r.stderr)
        arquivos = self.git("--git-dir", self.remoto, "ls-tree", "--name-only", "master").split()
        self.assertIn("Home.md", arquivos)
        self.assertNotIn("Antiga.md", arquivos)
        r = self.publicar(self.remoto)
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertEqual(self.git("--git-dir", self.remoto, "rev-list", "--count", "master").strip(), "2")

    def test_wiki_que_ainda_nao_existe_so_avisa(self):
        r = self.publicar(os.path.join(self.raiz, "nao-existe.git"))
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertIn("::warning::", r.stdout)


if __name__ == "__main__":
    unittest.main()
