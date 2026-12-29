# 0027. Instalação completa e smart wizard (dependências, apps do Sunshine, Playnite, modo resgate)

- Status: planejada; a parte do E21 (programas de terceiros) decidida em 2026-12-29
- Data: 2026-12-29 (E21)
- Marco: 0.3 (E21, E22, E13)
- Relacionados: 0028 (Velopack), 0041 (dependências), 0024 (RTSS), 0042 (ViGEmBus), 0058 (monitor virtual), P4, P8

## Contexto (seção 11 do plano da adaptação)

A instalação mais o smart wizard devem formar uma solução **completa**: o usuário não configura praticamente nada.

- **Onde acontece:** o Velopack não mostra telas, então o assistente abre logo após instalar. Passos: Detectar →
  **Componentes** → Propor → Aplicar → Verificar → Conclusão.
- **Dependências:** winget com ID exato e modo silencioso; sem winget, download oficial com SHA-256 fixado numa lista
  de versões aprovadas.

| Componente | Nível | winget / origem | Licença |
|---|---|---|---|
| Sunshine (oficial, só estável) | obrigatório | `LizardByte.Sunshine` (`.msi`, conferido no S5; repositório `SunshineStream/Sunshine`) | GPL-3.0 |
| Playnite | obrigatório | `Playnite.Playnite` | MIT |
| ViGEmBus (o overlay depende dele) | obrigatório | `ViGEm.ViGEmBus` | BSD-3 (projeto encerrado) |
| Extensão SunshineHelper para o Playnite | obrigatório | pacote do app | MIT |
| RTSS | recomendado (marcado) | `Guru3D.RTSS` | freeware fechado (ADR 0024) |
| Tema Solaris (tela cheia do Playnite) | recomendado (marcado) | release de And360red/Solaris | MIT |
| Monitor virtual | opcional (desmarcado) | driver existente escolhido no S9 (ADR 0058), versão estável com SHA-256 fixado; sem aprovação do S9, o item não aparece | conforme o driver aprovado |
| Jogos do Playnite no Moonlight | opcional | criado pela extensão | — |

- **Um único UAC:** Sunshine, ViGEmBus e RTSS no setup elevado temporário; o Playnite instala por usuário.
- **Apps do Sunshine** (`apps.json` com cópia de segurança, sem apagar os do usuário e sem duplicar): Playnite (tela
  cheia, `Playnite.FullscreenApp.exe --hidesplashscreen`), SunshineHelper Resgate (`SunshineHelper.exe --rescue`),
  Desktop mantido e, opcional, um app por jogo via `playnite://playnite/start/<id>`. Os Prep Commands do Trigger
  continuam globais.
- **Playnite na instalação (permanente):** extensão instalada, tela cheia preparada para o controle e Solaris aplicado se
  escolhido (com outro tema em uso, o assistente pergunta antes). Guia de melhor experiência na conclusão, só com o que
  o app não faz sozinho (conectar bibliotecas, baixar capas e metadados).
- **Modo resgate (E13):** encerra só o processo travado do app e assume; retoma o que estiver congelado; restaura o
  snapshot e os monitores; fecha o jogo travado, se o usuário pedir; reabre o Playnite e o RTSS; mostra uma tela
  navegável pelo controle com o estado de cada passo e "Gerar relatório". Nenhum privilégio novo.
- **Critério de saída do 0.3:** um PC sem Playnite, sem ViGEmBus e sem configuração fica pronto em menos de 15 min, sem
  editar arquivos, com Playnite e Resgate no Moonlight e todas as telas no Sunrise DS.

## Decisão

A registrar no marco 0.3 (E21, E5 e E22). Até lá, o contexto acima é o plano, com o que o S5 mudou (abaixo).

**O que o S5 mostrou (2026-12-28, `docs/plano/s5-resultado.md`), a levar para o E21 e o E5:**
- **Caminho principal: download oficial com SHA-256 da lista aprovada e `msiexec`**, em um UAC. O lado elevado não executa o winget, que fica numa pasta em que
  o usuário grava (P4). O winget serve para conferir ID e versão.
- **Sunshine:** nunca instalar nem atualizar com transmissão no ar (o serviço para); comparar versões antes, porque o `.msi` aceita voltar para uma mais
  antiga; conferir o serviço depois, porque o `.msi` não acusa essa falha.
- **ViGEmBus:** o Sunshine não o instala mais; é sempre do assistente (CT2).
- **Sunshine do instalador antigo (`.exe`):** detectar e provar a troca no T-PCL antes de oferecer.
- **Atualizar dependências (João, 2026-12-28):** o app avisa sem transmissão no ar, baixa depois da autorização e instala no clique; só versão estável da lista
  aprovada (ADR 0028, seção 3).
- **Comandos do Trigger:** pasta fixa e "Run as elevated" desmarcado (ADR 0028).

## Decisão do E21 (2026-12-29, decisões técnicas do Claude, com a autonomia dada pelo autor para o E21)

As provas estão em `docs/plano/e21-resultado.md` (instaladores oficiais, em máquinas limpas do GitHub).

1. **A lista aprovada mora no código** (`ApprovedComponents`): uma versão por programa, com endereço, tamanho e SHA-256. É a mesma lista no app e no
   auxiliar de administrador. Num arquivo solto, quem o trocasse escolheria o que instalar como administrador.
2. **Só quatro programas:** Playnite, Sunshine, ViGEmBus e RTSS. A extensão do Playnite já tem o botão dela; o tema é do E22; o monitor virtual, do E11.
   Jogos como itens no Moonlight ficaram fora (ADR 0025, adendo de 2026-12-21).
3. **O app não usa o winget**, nem para conferir. Versão nova entra por PR. O fluxo semanal avisa quando sai uma (`tools/checar_componentes.py`) e
   quando um endereço deixa de entregar o arquivo aprovado.
4. **Em que pé está cada um:** falta; antigo; antigo, mas só a pessoa atualiza; pronto; versão ilegível. O app nunca volta para uma versão mais antiga e não
   mexe no que não soube ler.
5. **Sunshine do instalador antigo (`.exe`):** o app não troca. O `.msi` instala por cima, mas ficam duas entradas em "Aplicativos", e remover a antiga
   para o serviço da nova.
6. **Playnite portátil:** conta como instalado; quem o atualiza é ele mesmo.
7. **Falta um programa:** um clique baixa e instala. **Atualizar** segue o ADR 0028, seção 3: avisar, autorizar o download e clicar para instalar.
8. **Desfazer:** o app não desinstala programas de terceiros; o caminho é a lista "Aplicativos" do Windows (o ViGEmBus pode estar em uso por outro programa,
   ADR 0042).
9. **Um aviso do Windows para os três que pedem administrador** (Sunshine, ViGEmBus e RTSS), pelo auxiliar: ADR 0017, seção 11.
10. **RTSS aberto ou com arquivo em uso:** o app pede para fechar e não abre o instalador, que perguntaria se pode reiniciar o PC.
11. **A tela (E21d):** o cartão **Programas**, na tela Geral, primeiro de "Mais opções". Uma linha por programa, com a licença e um botão com o próximo passo;
    **Instalar o que falta** aparece quando faltam dois ou mais e gasta um aviso do Windows só. O passo 2 do assistente (E5) pode usar as mesmas linhas.
12. **O aviso de versão nova** não consulta a internet: a versão aprovada vem com o app. Ele sai uma vez a cada abertura do app, fora da transmissão, e não
    sai se a pessoa já viu o cartão.
13. **Sunshine instalado agora:** falta criar o usuário e a senha na página dele. O app diz isso e abre a página; não escolhe nem guarda a senha (P5, P11).

**Divisão do E21 (um PR por parte):**
- **E21a:** lista, detecção, licenças (NB9) e aviso semanal. Só lê.
- **E21b:** baixar com conferência e instalar o Playnite, que não pede administrador.
- **E21c:** instalar Sunshine, ViGEmBus e RTSS pelo auxiliar de administrador, em um UAC (adendo do ADR 0017).
- **E21d:** a tela e o aviso de atualização.

## Alternativas consideradas

- **Lista baixada da internet (E21):** uma correção de segurança do Sunshine chegaria sem versão nova do app, mas quem controlasse esse endereço instalaria o
  que quisesse, como administrador, em todos os PCs. Exigiria assinatura própria.
- **winget (E21):** instala sempre a versão mais nova, que pode não ter sido aprovada; pode faltar ou estar bloqueado; e não pode rodar como administrador (S5).
- As do E5 e do E22: a registrar com eles.

## Consequências

Itens E21, E22 e E13 no ROADMAP (marco 0.3), dependentes do ADR 0028.

Do E21: uma versão nova de Sunshine, Playnite, ViGEmBus ou RTSS só chega a quem usa o app com uma versão nova do app.

## Adendo (2026-12-08, decisão do João): monitor virtual na tabela e princípios do assistente

**Monitor virtual na tabela de dependências:** a linha "Monitor virtual | opcional (desmarcado)" passa a ser lida como
**escolha do usuário, implantada sem prioridade**, depois da experiência sólida com monitor físico + RTSS (ADR 0026,
adendo de 2026-12-08; ADR 0058, C1 inalterada: desmarcado de fábrica).

**Princípios do assistente de configuração (marco 0.3):**
1. **Ler antes de escrever.**
2. **Mudar o mínimo:** só os `dd_*` e os comandos do Trigger; encoder, bitrate e rede ficam como o usuário deixou.
3. **Mostrar a diferença antes de aplicar.**
4. **Cópia de segurança e desfazer**, inclusive ao desinstalar.

Vale para o `sunshine.conf` e para o `apps.json`.

**Importação de configuração de derivados (Apollo, Vibepollo): a validar com usuários.** Por **tradução com relatório**:
- importar ajustes de encoder, bitrate, rede e apps (sem duplicar);
- **não** importar tela, resolução e HDR;
- listar e ignorar as chaves que só o fork tem;
- marcar para revisão os comandos de preparação que chamem ferramentas do fork;
- **nunca** importar pareamento, credenciais nem o arquivo de estado.

Só lê arquivos, então é testável com arquivos de exemplo. **Antes de qualquer código: estudo de formatos, sem código.**

**Anotação:** o João precisou ajustar um valor do Sunshine em placa AMD e não lembra qual; vai abrir o `sunshine.conf`
para identificar. O valor **ainda não está registrado** e não deve ser inventado.
