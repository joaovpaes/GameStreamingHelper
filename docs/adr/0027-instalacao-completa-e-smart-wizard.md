# 0027. Instalação completa e smart wizard (dependências, apps do Sunshine, Playnite, modo resgate)

- Status: planejada; as partes do E21 (programas de terceiros), do E52 (mudar o Sunshine), do E5 (assistente) e do E22 (apps no Sunshine) decididas em 2026-12-29; a do E13 (modo resgate), em 2026-12-30
- Data: 2026-12-29 (E21, E52, E5 e E22) e 2026-12-30 (E13)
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
13. **Site fora do ar (2026-12-29):** quando o endereço existe e ninguém responde, ou responde com erro, o app diz que o problema é do site, e não da internet da
    pessoa. Aconteceu com o servidor do RTSS, o único que tem o arquivo. O resto é instalado; sem o RTSS, o app funciona e só não limita o FPS.
14. **Sunshine instalado agora:** falta criar o usuário e a senha na página dele. O app diz isso e abre a página; não escolhe nem guarda a senha (P5, P11).

**Divisão do E21 (um PR por parte):**
- **E21a:** lista, detecção, licenças (NB9) e aviso semanal. Só lê.
- **E21b:** baixar com conferência e instalar o Playnite, que não pede administrador.
- **E21c:** instalar Sunshine, ViGEmBus e RTSS pelo auxiliar de administrador, em um UAC (adendo do ADR 0017).
- **E21d:** a tela e o aviso de atualização.

## Decisão do E52 (2026-12-29, decisões técnicas do Claude, com a autonomia dada pelo autor): mudar o Sunshine

Cumpre os quatro princípios do adendo de 2026-12-08. Conferido no código do Sunshine v2026.914 (`config.cpp`, `process.cpp`, `confighttp.cpp`).

1. **Uma regra só** (`SunshineSetup`) calcula a mudança a partir dos dois arquivos. O app a usa para mostrar o antes e depois, e o auxiliar de administrador, para
   gravar: o que a pessoa viu é o que é feito.
2. **O que pode mudar, e nada mais:**
   - `dd_configuration_option` vira `disabled` se estava ligada. Só ela: com ela desligada, o Sunshine ignora as outras `dd_*`, que ficam como estavam.
   - O app que abre o Playnite em tela cheia ganha os comandos do Trigger, se não os tem.
   - Trigger e porteiro de outra pasta, ou com o nome antigo, passam para a pasta fixa (ADR 0028), e o Trigger deixa de rodar como administrador.
3. **Os comandos vão só no app do Playnite**, não em todos (João, 2026-12-22, D-CORTINA-OUTRO-APP). Isto corrige o "continuam globais" do Contexto. Se o Trigger já
   está nos comandos de todos os apps, só a pasta é corrigida, e ele não é repetido no app.
4. **Troca valor por valor:** o resto do arquivo fica igual, até nos espaços. Arquivo que não se entende não é mudado.
5. **Nada que rode como administrador passa a apontar para a pasta fixa**, porque qualquer programa da pessoa escreve nela. Um comando de
   administrador com outra coisa junto fica como está.
6. **Desfazer tira só o que foi posto** e ainda está igual. O que a pessoa mudou depois fica. Um comando cujo programa de antes sumiu
   também fica: o Sunshine não abre a transmissão quando um comando falha (P3). O Trigger não volta a rodar como administrador, porque
   qualquer programa da pessoa pode ter posto outro arquivo no lugar dele (revisão de segurança do E52b).
7. **A tela (E52c):** o cartão **Configuração do Sunshine**, na tela Geral, abaixo de Programas. Uma chave por parte (tela, comandos), o valor de antes e o de depois,
   **Aplicar** e **Desfazer**. O passo 3 do assistente (E5) pode usar as mesmas linhas. O interruptor do cartão também mantém a pasta fixa. Os comandos só aparecem
   quando os dois programas já estão nela. Sem um aplicativo que abra o Playnite, o cartão diz que falta criá-lo, em vez de "Tudo certo".
8. **Ao desinstalar**, nada é perguntado (ADR 0028, seção 4): o guia manda clicar em **Desfazer** antes.
9. **Fora do E52:** criar o app do Playnite (E22), controle virtual (CT2, no E5) e nível de log (E5). Entram na mesma regra.

**Divisão (um PR por parte):**
- **E52a:** a regra. Não grava nada.
- **E52b:** gravar e desfazer pelo auxiliar, com cópia de segurança e reinício do Sunshine (adendo do ADR 0017).
- **E52c:** a tela com o antes e depois, **Aplicar** e **Desfazer**.

## Adendo (2026-12-29, decisão do autor): ajuste de vídeo por marca da placa (S-VALOR-AMD)

O valor que faltava foi achado no `sunshine.conf` do autor: `amd_max_au_size = 6400000`. **Decisão dele:** recomendar aos usuários de placa AMD exatamente o que ele
usa; em NVIDIA e Intel, deixar o Sunshine no padrão. É a única exceção ao princípio 2 ("encoder fica como o usuário deixou").

| Placa | O que o app recomenda | Base |
|---|---|---|
| AMD | `amd_max_au_size = 6400000` e `av1_mode = 1` | Em uso pelo autor (RX 9070 XT). É também o valor de exemplo da documentação do Sunshine |
| NVIDIA | nada | O autor testou a instalação padrão em outro PC. Nenhuma fonte recomenda mudar para todos |
| Intel | nada | Sem teste do autor. Nenhuma fonte recomenda mudar |

`gamepad`, `gamepad_driver` e `min_log_level`, os outros três ajustes dele, não são da marca: valem para todos e já estavam no E5.

**Para que servem os dois:** o Sunshine protege cada quadro contra perda na rede, mas só até um tamanho. Placas AMD às vezes geram um quadro maior, que vai sem
proteção (`Skipping FEC for abnormally large encoded frame`). O primeiro valor limita o quadro. Ele não funciona em AV1, por isso o AV1 fica desligado.

**O que a conferência mostrou (Sunshine v2026.914):**
- **O limite não segura sempre.** No registro do autor, com o valor ligado, uma transmissão em 4K a 60 com 80 Mbps teve 15 avisos em 10 minutos, com quadros de mais de
  9,6 Mbit para um limite de 6,4 Mbit. As outras 144 transmissões do mesmo registro, em resolução menor, não tiveram nenhum. Falta comparar com o valor desligado.
- A documentação o chama de último recurso: baixo demais, piora a imagem. Este valor tem folga e nenhum dano foi relatado.
- Quem tem AV1 na placa deixa de usá-lo. Nenhuma fonte diz que o AV1 é pior em AMD; ele sai só porque o limite não vale nele.
- Há relato de `amd_rc = cbr` com `amd_enforce_hrd` resolver onde o padrão falhava, e relato de não resolver. **Não entra** sem teste no PC do autor.
- **NVIDIA, só com sintoma:** imagem congelada com o som seguindo. A causa conhecida é o driver com o agendamento de GPU do Windows (HAGS) e a memória de vídeo quase cheia.
  Quem mantém o Sunshine prefere desligar o HAGS. `nvenc_realtime_hags = disabled` também evita, mas um relato mediu queda para 20 quadros por segundo com a placa a 100%.
- **Intel, só com sintoma:** um driver de 2023 quebrou o H.264 e o Sunshine passou a usar o processador. HEVC e AV1 seguiam funcionando.

**Como entra no cartão (decisões técnicas, valem na implementação):**
1. Terceira parte do cartão Configuração do Sunshine, com chave própria, antes e depois e Desfazer. Só aparece se o Sunshine diz que usa o codificador da AMD
   (`amdvce`), porque um PC pode ter duas placas.
2. Só acrescenta o que **falta**. Valor que a pessoa já escolheu fica como está.
3. Sintoma de NVIDIA e Intel vai no guia, não no app.
4. Quem diz a placa é o log do Sunshine (`Found H.264 encoder: … [amdvce]`), na pasta dele ou onde a opção `log_path` mandar. Sem essa linha, nada aparece.
5. É recomendação, não requisito: só com ela por aplicar, o cartão diz que o Sunshine já trabalha com o app. A chave vem ligada e pode ser desligada antes de Aplicar.
6. **Desfazer** tira as duas linhas que o app pôs, se ainda estiverem iguais.

Fontes: documentação do Sunshine v2026.914 (`configuration.md`), LizardByte/Sunshine #4926, #1281, #5956 e #1614, AlkaidLab/foundation-sunshine #1098.

## Decisão do E5 (2026-12-29, decisões técnicas do Claude, com a autonomia dada pelo autor): o assistente e a tela Saúde

O desenho é o das páginas 7 e 18 a 25 do protótipo do autor. O que ele mostra e que é de outro marco fica fora (item 9).

1. **Duas partes novas na mudança do Sunshine (E5a)**, na mesma regra do E52, com antes e depois e Desfazer:
   - **Controle** (CT2, ADR 0042): `gamepad = x360` e `gamepad_driver = vigembus`. Outro valor é trocado, ao contrário do vídeo, porque com ele o overlay fica sem
     controle. **Só aparece com o ViGEmBus no PC:** sem ele, o Sunshine não criaria controle nenhum, e o cartão diz o que falta.
   - **Registro** (`min_log_level = 1`): o app lê nele quando o aparelho sai e volta (ADR 0004). Quem já tem 0 ou 1 fica como está. O texto avisa que o arquivo
     cresce e guarda dados da rede.
2. **Tela Saúde (E5b, E5c):** uma linha por item, com o que foi achado e um botão quando há o que fazer. Uma regra só decide; ela não mexe em nada (P8). O que não deu
   para ler aparece como "não deu para conferir", nunca como problema.
3. **O que ela confere:** Sunshine (versão, serviço, pré-versão ou fork, D17), registro do Sunshine, comandos, controle virtual (com o ViGEmBus antigo, CT3), app do
   Playnite no Sunshine, Playnite e extensão, RTSS, permissões, Windows (ADR 0051) e HDR (MK2, só informa). Cada pré-requisito diz qual programa o exige (P14).
4. **Quando ela confere:** ao abrir o app, o que cobre as atualizações dele; ao abrir a tela; depois de cada conserto; e no fim de cada transmissão, para a próxima.
   Durante a transmissão, nada (P1, P13).
5. **Assistente (E5d, E5f, E5g):** janela própria, com os passos Detectar, Componentes, Propor, Aplicar e Verificar, e a conclusão. Nada muda antes de **Aplicar**. Fechar no
   meio não estraga nada, e ele pode ser aberto de novo pela tela Saúde.
   - O que falta e o app precisa (Playnite, Sunshine, ViGEmBus, extensão) não pode ser desmarcado; o RTSS e qualquer atualização, sim.
   - Quem usa o Playnite portátil é avisado de informar a pasta antes, para o app não instalar outro.
   - O botão que a abre fica na tela Saúde, e só apareceu com o E5f, quando **Aplicar** passou a existir.
   - **Aplicar (E5f)** faz só o que falta, nesta ordem: programas com o ajuste do Sunshine junto (item 6), extensão do Playnite, registro do Sunshine e abrir com o
     Windows. O que falha não impede o resto: a linha diz o motivo e, ao aplicar de novo, só o que falta é feito. Com transmissão, nada começa.
   - A extensão entra também no Playnite recém-instalado que ainda não foi aberto: a pasta de dados dele é criada só com ela, e o Playnite faz o resto ao abrir.
   - **Verificar (E5g)** é opcional. Troca só a resolução da tela principal, por 10 segundos, e a devolve. O valor de antes vai para um arquivo próprio
     (`state\screen-trial.json`), e não para o da sessão, para nada no app achar que há uma transmissão. Se o app cair no meio, a próxima abertura devolve a tela. Uma
     transmissão que comece no meio devolve a tela primeiro, antes de guardar o estado do PC. Quem já usa 1280 × 720 testa com outro tamanho.
   - **A conclusão** confere o PC de novo e só diz "Tudo pronto" quando nada depende da pessoa. Criar o usuário do Sunshine e o aplicativo do Playnite continua com ela.
   - **Abrir sozinho** acontece uma vez, quando a janela principal aparece com o interruptor ligado e sem transmissão; abrir pelo botão também conta.
6. **Um aviso do Windows só (E5e):** um modo novo do auxiliar instala os programas escolhidos e ajusta o Sunshine em seguida (adendo do ADR 0017).
7. **Desfazer:** o do Sunshine é o do E52. Programas instalados ficam (decisão do E21, item 8). O que o app ajusta em si mesmo volta pela tela Geral.
8. **Interruptor:** `app.setupAssistant`, desligado de fábrica na primeira prévia. Ligado, abre sozinho uma vez, em quem nunca o abriu.
9. **Fora do E5:** passo Monitores (0.4, ADR 0050), criar os apps no Sunshine, tema e bibliotecas do Playnite (E22), monitor virtual (E11).

**Divisão (um PR por parte):**
- **E5a:** controle virtual e registro no cartão do Sunshine.
- **E5b:** a regra da saúde e quem lê o PC, também no pacote de diagnóstico.
- **E5c:** a tela Saúde.
- **E5d:** a janela do assistente, com Detectar, Componentes e Propor.
- **E5e:** o modo do auxiliar que instala e ajusta com um aviso só.
- **E5f:** o passo Aplicar.
- **E5g:** o passo Verificar, a conclusão e a abertura na primeira vez.

## Decisão do E22 (2026-12-29, decisões técnicas do Claude, com a autonomia dada pelo autor para o E22): o Playnite no Sunshine

Conferido no código do Sunshine v2026.914 (`process.cpp`) e no do Playnite (`CmdLineOptions.cs`, `PlayniteUriHandler.cs`).

1. **Uma parte nova na mudança do Sunshine**, na mesma regra do E52, com antes e depois e Desfazer: **o aplicativo que abre o Playnite**.
   - **Criar:** só quando nenhum aplicativo abre o Playnite nem chama o Trigger, e nenhum já se chama `Playnite`. Os da pessoa ficam como estão.
   - **O comando** é o porteiro com `--playnite` (ADR 0062, adendo 16). Assim o auxiliar de administrador não recebe nem procura caminho nenhum, e o aplicativo serve
     também para o Playnite portátil.
   - **Passar pelo porteiro:** o aplicativo que abre a tela cheia do Playnite direto ganha o porteiro na frente, com o mesmo caminho. Sem ele, com o Playnite já
     aberto, a transmissão não acaba quando o Playnite fecha (ADR 0062). Comando de administrador, comando com variável e o modo janela com `--startfullscreen` ficam
     como estão.
   - O aplicativo novo já nasce com os comandos do Trigger. As duas coisas são uma escolha só: sem eles, nenhum perfil seria aplicado.
   - **Quando não dá para criar**, o cartão diz por quê: falta o Playnite, ou o nome já é de um aplicativo que abre outra coisa.
2. **`--hidesplashscreen` fica de fora:** a cortina já cobre a abertura, e esse caminho nunca foi testado com ela.
3. **Desfazer** tira o aplicativo criado só se ele ainda abre o Playnite do mesmo jeito e não tem comando da pessoa. O porteiro só sai da frente de um Playnite que
   ainda existe: sem ele, o Sunshine não abriria a transmissão (P3).
4. **Só com o Playnite no PC** ou marcado para instalar. Se a instalação dele falhar, o aplicativo não é criado.
5. **O Resgate não é criado no E22.** Ele abriria `--rescue`, que só passa a existir no E13. Um item no Moonlight que não faz nada seria um defeito. O E13 o acrescenta
   por este mesmo caminho.
6. **Tela cheia do Playnite:** o app confere se a primeira configuração do Playnite foi feita (sem ela, o Playnite mostra uma mensagem no PC e abre o modo janela) e se
   o controle está ligado na tela cheia. Ele só avisa e abre o Playnite: as opções dele são da pessoa.
7. **Tema Solaris:** só uma sugestão na conclusão, pelo endereço oficial de complementos do Playnite, que pergunta antes de instalar. O app não baixa nem troca
   tema (P5, ADR 0067). Isto corrige o "recomendado (marcado)" do Contexto.
8. **Interruptores:** nenhum novo. Tudo fica dentro de `app.sunshineSetup` e `app.setupAssistant`, desligados de fábrica.

**Divisão (um PR por parte):**
- **E22a:** o porteiro acha o Playnite sozinho.
- **E22b:** criar o aplicativo e passar os que existem pelo porteiro, no cartão do Sunshine.
- **E22c:** o mesmo no assistente e na tela Saúde, com a conferência da tela cheia do Playnite.
- **E22d:** a conclusão, com o guia do Playnite e o Solaris opcional.

## Decisão do E13 (2026-12-30, decisões técnicas do Claude, com a autonomia dada pelo autor para o E13): o modo resgate

Conferido no código do Sunshine v2026.914 (`process.cpp`) e no do app.

1. **O resgate é o próprio app aberto com `--rescue`,** num processo separado e pequeno: não abre o canal do Trigger, nem o overlay, nem a bandeja. Por isso
   funciona com o app travado, ou quando ele não consegue abrir.
2. **Assumir o lugar do app** é sempre o primeiro passo, e do mesmo jeito: ele **pede** ao app aberto que saia (um aviso do Windows só daquele processo) e espera até
   10 s. O app saudável solta o jogo e sai como no Sair da bandeja. O que não ouve ou não sai é encerrado sozinho, **nunca** os programas que ele abriu
   (Playnite, lojas). Vale também para o app do nome antigo e para um resgate anterior que travou.
   - Enquanto o resgate trabalha, nenhuma outra cópia do app abre.
   - Se o app antigo não puder ser encerrado, o resgate para ali e avisa: dois mexendo na tela ao mesmo tempo seria pior (P2).
3. **Ordem:** solta o jogo congelado; devolve o PC (tela, HDR, FPS, som, barra de tarefas) pelo que está no disco, como em toda abertura (ADR 0045); abre o RTSS;
   abre o app de novo na bandeja. Soltar o jogo **antes** de devolver a tela passa a valer em toda abertura do app: uma janela congelada pode segurar a troca de
   resolução.
   - O que falha não impede o resto. Cada passo tem no máximo 60 s; um driver que nunca responde não prende a pessoa.
   - **RTSS** só é aberto se der para abrir sem administrador (ADR 0015, adendo E27). Fechado ou não instalado é informação, não erro.
   - **Restaurar monitores** é do E39 (0.4).
4. **A tela** mostra cada passo e o resultado, pelo controle, com "Gerar relatório" (ADR 0038). O **jogo travado** e o **Playnite travado** só são fechados se a
   pessoa pedir e confirmar, com o nome do programa na pergunta. Valem as proteções do fechar jogo (ADR 0016).
5. **Pelo Moonlight:** o aplicativo do Sunshine chama o porteiro com `--rescue`, pelo mesmo motivo do `--playnite` (decisão do E22, item 1): o auxiliar de administrador
   não recebe caminho nenhum. O porteiro acha o app, abre o resgate **fora do grupo da transmissão** (senão o Sunshine encerraria o resgate no meio do trabalho
   quando a transmissão caísse), espera ele terminar e sempre sai com 0 (P3).
   - Este aplicativo **não** aplica perfil ao entrar: o app travado pode ser justamente quem faria isso. Ao sair, chama o fim do Trigger, que não faz mal sem sessão.
   - Se a pessoa pedir o Playnite na tela do resgate, a transmissão segue nele, com o perfil do aparelho.
6. **"Restaurar o PC" no menu do Playnite** passa a abrir o resgate (ADR 0035, E12d), sem fechar o Playnite.
7. **Privilégio:** nenhum novo (P4). **Interruptor** `app.rescue`, desligado de fábrica: libera o aplicativo no Sunshine e o menu do Playnite. O `--rescue` funciona sempre.

**Divisão (um PR por parte):**
- **E13a:** o motor: assumir o lugar do app, soltar, devolver e reabrir, ainda sem tela.
- **E13b:** a tela, pelo controle. Tela cheia, com o que foi feito à esquerda e o que fazer agora à direita (opção A, escolha do autor em 2026-12-30).
- **E13c:** fechar o que travou e gerar o relatório. Aparecem o jogo que estava congelado, o que não responde e o que a transmissão abriu,
  com as regras da tela Janelas do overlay (ADR 0021); a pessoa escolhe pelo nome e confirma. O que responde recebe um pedido e 5 s; o que
  não responde é encerrado. O Playnite só entra travado e pelo Moonlight, e encerra sozinho, sem o que ele abriu.
- **E13d:** o porteiro com `--rescue`.
- **E13e:** o aplicativo Resgate no Sunshine (cartão, assistente, Saúde) e o interruptor. O aplicativo se chama **"Resgate (Rescue)"** nos dois idiomas (ADR 0017,
  seção 12). É uma sugestão, nunca um defeito: sem ele, o cartão continua dizendo que está tudo certo para transmitir, e a tela Saúde só informa.
- **E13f:** o menu "Restaurar o PC" do Playnite abre o resgate, com `--from-playnite`: os módulos do Playnite e das lojas não são desfeitos, como numa desconexão.

## Decisão do E13g (2026-12-30, desenhos e escolha aprovados pelo autor): as capas no Moonlight

Sem uma imagem própria, o Moonlight mostra a mesma capa padrão do Sunshine em tudo o que o app cria. Conferido no código do Sunshine: a opção é `image-path`, em
PNG de 600 x 800, e a capa nova aparece no Moonlight depois que o Sunshine reinicia, o que o Aplicar já faz.

1. **Três desenhos para cada aplicativo,** Playnite e Resgate: **Marca** (o padrão), **Verde** e **Tela do app**. A pessoa escolhe. Saem de `tools/gerar_capas.py`.
2. **O aplicativo que o app cria** já nasce com uma capa. **O que já existe** só muda se a pessoa escolher: a imagem dela nunca é trocada sozinha.
3. **Minha imagem,** só no Playnite: mantém a que a pessoa já usa, ou uma que ela escolher. A arte dela fica só no PC dela.
4. **Pela mudança do Sunshine de sempre:** antes e depois, um aviso do Windows, Desfazer (ADR 0017, seção 12). Os arquivos ficam em `covers`, na pasta fixa (ADR 0028).
   O app os grava sem administrador; se não conseguir, o Sunshine mostra a capa padrão, e o resto funciona.

**Divisão (um PR por parte):**
- **E13g:** as capas, a regra e o auxiliar. Só o aplicativo novo muda: nasce com a capa Marca.
- **E13h:** a escolha na tela, com Minha imagem. No cartão, para os dois aplicativos; no assistente, só para o que ele vai criar. A imagem escolhida vira um PNG de 600 x 800
  em `covers`, em um de dois lugares, sempre o que não está em uso: só um caminho novo faz o Moonlight trocar a imagem, e o Desfazer precisa da anterior inteira.
  Ao trocar a imagem que a pessoa já usa por um dos desenhos, o app guarda antes uma cópia dela, para continuar entre as opções.

## Alternativas consideradas

- **Pedir ao app aberto que faça o resgate (E13):** mais simples, mas não serve quando ele está travado, que é o caso principal. Ter os dois caminhos daria dois
  comportamentos para testar.
- **Um programa novo só para o resgate (E13):** repetiria o código que devolve o PC, e seria mais um arquivo para instalar e atualizar.
- **Gravar pela página do Sunshine (E52):** é a interface oficial dele, mas pede o usuário e a senha, que o app não guarda (P11), e regrava o arquivo inteiro.
- **Devolver a cópia de segurança inteira ao desfazer (E52):** apagaria o que a pessoa mudou no Sunshine depois.

- **Lista baixada da internet (E21):** uma correção de segurança do Sunshine chegaria sem versão nova do app, mas quem controlasse esse endereço instalaria o
  que quisesse, como administrador, em todos os PCs. Exigiria assinatura própria.
- **winget (E21):** instala sempre a versão mais nova, que pode não ter sido aprovada; pode faltar ou estar bloqueado; e não pode rodar como administrador (S5).
- **Trocar `gamepad_driver` antes de instalar o ViGEmBus (E5):** deixaria a transmissão sem controle se a instalação falhasse.
- **Dois avisos do Windows, um para instalar e outro para ajustar (E5):** já funcionava com os cartões, mas o plano pede um só, e o segundo aviso parece erro.
- **Pôr no Sunshine o caminho do Playnite que o app achou (E22):** o auxiliar de administrador teria de receber um caminho de quem não é administrador, ou ler o
  registro da pessoa. Com o porteiro procurando, ele grava sempre o mesmo comando.
- **Criar já o aplicativo do Resgate, sem função (E22):** apareceria no Moonlight e não faria nada até o E13.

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

**O que o E53 mostrou (2026-12-31, `docs/plano/e53-resultado.md`), a levar para a E54:**
- Um tradutor só serve para os dois: mesma pasta, mesmo serviço, mesmos arquivos e nomes de opção.
- **Lista do que entra**, presa à versão aprovada do Sunshine; o resto é ignorado e listado. Das 91 opções em comum, 29 entram, 5 entram traduzidas e 9 só se a
  pessoa marcar.
- **O auxiliar de administrador lê os arquivos do derivado ele mesmo**, só de dentro de `Program Files`; o app manda escolhas, nunca comandos (P4).
- Apps são acrescentados ao `apps.json` do Sunshine, nunca trocados pelo arquivo do derivado: um erro ali derruba a lista inteira.
- Comando de preparação e app que pede administrador só entram com revisão (P3, P4).

**Anotação:** o João precisou ajustar um valor do Sunshine em placa AMD e não lembra qual; vai abrir o `sunshine.conf`
para identificar. O valor **ainda não está registrado** e não deve ser inventado. *Achado em 2026-12-29: adendo "ajuste de vídeo por marca da placa".*
