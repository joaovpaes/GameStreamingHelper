# 0029. Overlay congela antes de aparecer; pausa obrigatória; alvo pela extensão

- Status: aceita
- Data: 2026-12-06 (proposta escrita no PR A6, 2026-12-05; aceita pelo autor)
- Marco: 0.1
- Relacionados: 0015 (overlay), 0016 (fechar jogo), 0017 (tarefa elevada), 0019 (pausar o jogo), 0022 e 0035
  (extensão do Playnite), 0030, pilares P1 e P2

## Contexto

Hoje o overlay pode aparecer antes de o jogo estar pausado, a pausa é opcional e o alvo é escolhido pela janela da
frente, o que falha quando o jogo não está à frente ou começou antes da sessão. O diagnóstico Q0 (uma linha por
abertura do overlay) mede o problema no ciclo C1.

## Decisão (proposta)

- **Pausa obrigatória na sessão**, com lista de exceções por jogo.
- **Congelar antes de mostrar**, com espera de até **300 ms** (pausa direta) ou **1,5 s** (pela tarefa elevada); se
  falhar, o overlay abre **com aviso na tela**.
- **Ordem do alvo:** PID informado pela extensão → árvore de processos → janela da frente.
- **Aceitar jogo anterior à sessão** quando veio do Playnite.
- **Nunca congelar** Windows, Sunshine, o próprio app ou anticheat conhecido.
- **Entrada aceita e jogo retomado só com todos os botões soltos.**

## Alternativas consideradas

- **Manter a pausa opcional:** o jogo continua rodando atrás do overlay e recebe os botões.
- **Mostrar primeiro e congelar depois:** é o comportamento atual; o Q0 mede o quanto falha.
- **Alvo só pela janela da frente:** falha com launcher à frente e jogo de administrador.

## Consequências

- Itens Q1 a Q5 do 0.1 seguem esta proposta depois de aceita; mudança de comportamento atrás de interruptor (PC3).
- O congelamento entra no snapshot (P2) e é desfeito na recuperação.
- Aceita, o ADR 0019 recebe a nota "pausa opcional substituída por 0029".

### 1. Adendo (2026-12-06, Q2c, aceito pelo autor): exceções só no `settings.json` por enquanto

Com `overlay.freezeFirst` ligada, a opção "Pausar o jogo enquanto o overlay está aberto" deixa de valer: o jogo sempre
pausa, menos os da lista `controller.overlay.pauseExceptions` (nomes de processo, sem `.exe`, vazia por padrão).
Desligada, a opção decide como antes e a lista é ignorada. As exceções são editadas no `settings.json` agora, com o
passo no guia (`docs/preview-como-usar.md`); a tela para editá-las entra no E20 (0.3), porque o 0.1 não muda visual.
Descartada a alternativa de reaproveitar a lista de proteção do fechar-jogo (`protectedNames`): ela também bloqueia
fechar o jogo. O campo novo subiu o `schemaVersion` para 2 (migração `AddPauseExceptionsMigration`). As proteções
(Windows, Sunshine, o app, lista do usuário, anticheat) continuam valendo e nunca relaxam.

### 2. Adendo (2026-12-20, D-OVERLAY-PRIMEIRA-ABERTURA, opção A do autor): tecla neutra antes de congelar

Medido no AP4 (`overlay#2007`): no Beast of Reincarnation, 627 dos 737 ms da primeira abertura são o `SendInput` da tecla
neutra, chamado com o jogo já congelado. Explicação provável, não provada: o jogo tem um gancho de teclado e, congelado,
não responde; o Windows espera o limite dele para apertar e para soltar.

Com `overlay.unlockBeforeFreeze` ligada (ligada por padrão desde 2026-12-20, decisão do autor, opção A), a tecla sai antes da pausa, quando o overlay vai tirar o
foco e o jogo não é de administrador. Se o Windows ainda recusar a frente, valem as tentativas de antes. Custo: a tecla
passa a ser enviada em toda abertura, com o jogo rodando, e um jogo pode trocar os botões do controle por teclas na tela.

### 3. Adendo (2026-12-20, D-OVERLAY-PRIMEIRA-ABERTURA, opção A do autor): janela preparada no começo da transmissão

Na primeira abertura depois de abrir o app, mostrar a janela custa 55 a 87 ms; nas seguintes, 25 a 35 ms (AP4). Medido no
PC com um programa separado, publicado como o app (criar + mostrar + desenhar, 4 rodadas por variante):

| Preparo | 1ª abertura | Memória no fim, com 3 aberturas |
|---|---|---|
| nenhum | 188 a 198 ms (seguintes: ~58) | 229 a 250 MB |
| montar sem mostrar | 79 a 82 ms | 215 a 242 MB |
| mostrar com opacidade zero | 75 a 77 ms | 207 a 238 MB |
| mostrar fora da tela | 61 a 68 ms | 218 a 249 MB |

Com `overlay.warmUpWindow` ligada (ligada por padrão desde 2026-12-20, decisão do autor, opção A), na primeira transmissão desde que o app abriu a janela é mostrada
uma vez fora de todos os monitores, sem foco, e fechada após 100 ms (`overlay#2008`). Custo: ~200 ms da linha da interface
nesse momento, e a memória da janela passa a ser gasta também quando o overlay não é aberto na transmissão. O autor
decidiu rever a memória à parte (ADR 0043). A 1ª pausa do jogo (~27 ms a mais) fica fora.

**Medido no AP4 (2026-12-20, jogo JR1, 4 rodadas com o app recém-aberto, alternando a opção):**

| Opção | 1ª abertura (`open-ms`) | Mostrar (`show-ms`) | Aberturas seguintes | Memória na transmissão, antes de abrir | Depois de 3 aberturas |
|---|---|---|---|---|---|
| desligada | 211 e 193 ms | 89 e 69 ms | 103 a 114 ms | 196 e 198 MB | 281 e 279 MB |
| ligada | 163 e 165 ms | 56 e 57 ms | 100 a 106 ms | 248 e 248 MB | 281 e 279 MB |

O ganho no aparelho é de ~38 ms na 1ª abertura, menor que o do programa separado, e ela continua acima da meta de 150 ms: a
pausa (~87 ms) é a maior parte. O preparo levou 69 e 71 ms. A cortina não mostrou parada maior com a opção ligada. Sem
explicação: nas duas rodadas ligadas o programa que fotografava a tela leu ~30% menos quadros depois do preparo.

**Depois da busca do jogo numa só varredura (#514; AP4, 2026-12-20, JR1, 4 rodadas):** 1ª abertura de ~149 ms com a opção
desligada e ~133 ms com ela ligada, dentro da meta de 150 ms.

### 4. Adendo (2026-12-20, PV2 PR 2, D-OVERLAY-PRIMEIRA-ABERTURA): achar o jogo enquanto o combo é segurado

Depois dos adendos 2 e 3, achar o jogo pela pasta de instalação ainda custa ~45 a 57 ms de cada abertura (16 ms quando a
extensão informa o processo), e o combo é segurado por ~1,5 s antes de abrir. Com `overlay.prepareWhileHeld` (desligada
na primeira preview), quando o combo do overlay começa a ser segurado o app procura o jogo fora da linha do controle e
guarda a resposta. Ao abrir, ele só a usa se: tem no máximo 5 s; o registro do Playnite é o mesmo; o programa ainda existe
com o mesmo número **e** a mesma hora de início; e tem janela (ou roda como administrador). Qualquer diferença faz a busca
de antes. Recusas (ambíguo, protegido) não são guardadas: são decididas de novo ao abrir. Soltar o combo antes da hora
descarta a resposta. A resposta vale uma abertura só, e só a abertura do overlay a usa (a cortina e o "Fechar jogo"
continuam buscando). O log diz `found while the combo was held`.
- **Recusado:** guardar a resposta durante a sessão inteira (o jogo pode trocar de processo; a conferência por número
  e hora de início fica barata só com uma resposta recente).
- **Medido no AP4** (2026-12-20, JR1, uma rodada por modo, mesma versão, 0 falhas): o jogo foi achado ao segurar o
  combo em todas as aberturas.

| Opção | Pausa (`freeze-ms`): 1ª e seguintes | Abertura (`open-ms`): 3 primeiras |
|---|---|---|
| desligada | 57 e 33 a 38 ms | 168, 94 e 90 ms |
| ligada | 37 e 16 a 18 ms | 139, 56 e 51 ms |

### 5. Adendo (2026-12-28, D-PAUSA-PROGRAMA-DE-LOJA; aceito com o "pode mesclar" do PR): loja nunca é pausada

**Problema.** Com o overlay aberto enquanto uma loja abria o jogo, o app tomava a loja por jogo e a congelava. No `app.log`: `gamingservicesui`
(Xbox) em 2026-12-21, 23 e 27, e `Battle.net` em 2026-12-27. No dia 27, o jogo só veio para a frente 60 s depois, trazido pela aba Janelas; sem
overlay no meio, o mesmo jogo abriu em 14 s (que a pausa causou a demora é provável, não provado). No dia 23, a loja foi congelada e o jogo que
estava na frente continuou rodando.

**Decisão.** Os programas das lojas são os do `KnownLaunchers`, os mesmos que a cortina já não trata como jogo.
1. A pausa nunca congela um programa de loja, venha ele do registro do Playnite, dos programas que o Playnite abriu ou da janela da frente.
2. Loja e jogo com janela ao mesmo tempo: vale o jogo (antes, eram dois candidatos, e nada era pausado).
3. Só a loja, sem jogo ainda: decide a janela da frente. O iniciador sem janela que o Playnite registrou também não é congelado, porque ele está
   abrindo o jogo.
4. Fechar não muda: sem jogo, "Fechar o jogo" e o combo ainda pedem para a loja fechar (ADR 0016, adendo 16).

**Limite.** Só conta o nome que é só de loja. `Launcher`, da Rockstar, também é nome de jogo e continua podendo ser pausado.

**Descartado:** pôr as lojas na lista de protegidos (`CloseGameProtection`): tiraria também o "Fechar o jogo", que em 2026-12-21 foi a saída de uma
abertura travada na janela da Xbox.

### 6. Adendo (2026-12-28, D-OVERLAY-JOGO-SEM-FOCO): a janela abre, sem nada para ver, antes de congelar (**retirado no mesmo dia**; ver "Desfecho")

**Problema.** Mesmo com a foto do jogo (ADR 0015), a entrada do overlay ficava em ~76 quadros por segundo em alguns jogos, contra 130 a 170 nos outros;
a saída, sempre normal. No `app.log` de 27 e 28/12: 22 de 33 aberturas no `mkw`, 1 de 1 no `lasrecomp`, e um mesmo jogo com 1 de 1 no limite de 60 e
0 de 4 no de 120. No jogo de administrador, em que a janela já existe quando o jogo congela, 0 de 38.

**Causa.** Reproduzida com um programa separado (FreeSync ligado, 180 Hz, jogo de mentira em Direct3D 11, 4 aberturas por linha):

| Jogo | Ordem | Entrada (quadros por segundo) | Presas |
|---|---|---|---|
| 60 quadros por segundo | congela, depois abre a janela (antes) | 71 a 75 | 4 de 4 |
| 60 quadros por segundo | janela 1 quadro antes | 75 a 133 | 2 de 4 |
| 60 quadros por segundo | janela 50 ms antes | 118 a 160 | 0 de 4 |
| 120 quadros por segundo | congela, depois abre a janela (antes) | 163 a 168 | 0 de 4 |
| `mkw` de verdade (5 aberturas) | congela, depois abre a janela (antes) | 74 a 76, e uma de 138 | 4 de 5 |
| `mkw` de verdade (5 aberturas) | janela 50 ms antes | 118 a 136 | 0 de 5 |

Nas 10 aberturas sobre o `mkw`, a janela pegou a frente do jogo nas duas ordens.

O jogo congela com a tela ainda no ritmo dele. Explicação provável, não provada por dentro do Windows: a tela só volta ao Windows quando uma janela
aparece por cima com o jogo ainda desenhando.

**Decisão.** Com `overlay.windowBeforeFreeze` (desligada na primeira preview), a janela abre sem nada para ver e sem foco, espera 50 ms, o jogo congela,
a foto entra e o painel aparece. A pessoa continua vendo o overlay só com o jogo congelado, como manda este ADR.
1. Vale só quando o programa da frente pode ser pausado: sobre o Playnite, o Windows ou uma exceção da pessoa, nada espera.
2. Fechar o overlay durante a espera tira a janela, e o jogo nem chega a congelar.
3. Pausa que falha ou demora: a janela aparece com o aviso de antes, sem foto.
4. O jogo de administrador não muda.

**Custo.** ~50 ms a mais por abertura no programa separado (mediana de 104 para 153 ms sobre o `mkw`). No app, a mediana de hoje no jogo comum é 85 ms e o
p95, 108; a estimativa é ~135 e ~158, com a meta em 150 (ADR 0043). **Medir no aparelho antes de ligar por padrão**; se passar, encurtar a espera. O
`overlay#2007` ganha `unseen-ms`.

**Resultado no aparelho (2026-12-28, AP4, app do PR #663 com o interruptor ligado): não funcionou.** Em 8 aberturas sobre o `mkw`, 5 entradas presas
(antes, 22 de 33: a mesma proporção), e abrir levou 166 ms na mediana (antes, 93), acima da meta de 150. A espera pedida de 50 ms durou de 65 a 87. O
programa separado não tinha transmissão no ar nem era o app; qual das duas diferenças explica o resultado não está provado.

**Desfecho (2026-12-28, decisão do João).** O interruptor e o código dele saem, antes de chegar a qualquer versão. A ordem volta a ser a dos itens
anteriores deste ADR: congela, tira a foto, abre a janela. A entrada lenta fica como **limitação conhecida**: cerca de 75 quadros por segundo em parte das aberturas
sobre jogo a 60, em tela de taxa variável; a saída é normal. Mesmo funcionando, esta ordem não caberia nos 150 ms do ADR 0043. Quem reabrir o assunto
mede no app, com transmissão no ar, antes de chamar de pronto.

**Descartado:** abrir a janela enquanto o combo é segurado, sem custo de tempo (mexeria com o jogo também quando a pessoa desiste do combo); esperar só
1 quadro (não basta).

### 7. Adendo (2026-12-31, D-JOGO-ERRADO-NA-ABERTURA; aceito com o "pode mesclar" do PR): o jogo que um intermediário abriu

**Problema.** Num jogo que abre por um programa próprio, o alvo às vezes era esse programa, e não o jogo. A cortina de início não saía, o overlay congelava o
programa errado e "Fechar o jogo" não fechava. No `app.log`: 3 aberturas em 30 e 31/12, com o jogo na frente em todas.

**Causa** (gravada no PC em 2026-12-31: quem abriu quem, janelas e registro do Playnite, em 3 aberturas). O intermediário fica na pasta de instalação,
com janela, e continua aberto. O jogo roda de outra pasta, que o Playnite não conhece, e às vezes abre uma segunda cópia de si mesmo, sem janela. As 3
aberturas erradas tiveram a segunda cópia; nenhuma abertura com uma cópia só errou. A explicação que fecha com o log é o Playnite ter anotado a
cópia (o registro dessas 3 não foi guardado): ela não tem janela nem abriu nada, e a busca pela pasta só acha o intermediário.

**Decisão.** Se o programa achado, por qualquer caminho, não enche a tela, mas abriu (ele ou um filho dele) **exatamente um** programa que enche, o alvo é
esse outro. Vale para tudo que usa o alvo: cortina, pausa, "Fechar o jogo" e fim da sessão.
1. Quem enche a tela continua sendo o alvo, sem busca a mais, não importa o que tenha aberto.
2. Janela pequena aberta pelo jogo (navegador, por exemplo) não toma o lugar dele.
3. Loja, Playnite, protegidos e anti-cheat nunca tomam o lugar. Programa mais velho que o intermediário também não: o Windows reaproveita números.

**Custo.** 4 a 5 ms a mais por busca, só quando o programa achado não enche a tela.

**Limite.** Jogo em janela aberto por um intermediário de janela aberta continua como antes.

**Descartado:** seguir a janela da frente (este ADR tirou o app dessa dependência, e com o overlay ou a cortina abertos a da frente é a do app); subir da cópia
anotada até quem a abriu (a cópia sai depois de uns 40 s, e o caminho some com ela).
