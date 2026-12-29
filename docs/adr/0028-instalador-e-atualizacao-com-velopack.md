# 0028. Instalador e atualização com Velopack

- Status: aceita (pelo autor, 2026-12-28)
- Data: 2026-12-28
- Marco: 0.3 (E4, T8)
- Pilares: P2, P3, P4, P8, P11
- Relacionados: 0027 (smart wizard), 0041 (critério de "fork que virou a linha principal"), 0047 (assinatura), 0051, 0061 (Trigger e auxiliar)

## Contexto

Hoje o app é distribuído em zip. Para outras pessoas instalarem, precisa de instalador e de atualização automática.

- O **Velopack** (MIT) passa no critério do ADR 0041. Ele não mostra telas: o assistente (ADR 0027) abre logo após instalar.
- O runtime do .NET 10 vai dentro do instalador (ADR 0051).
- O estudo S5 (`docs/plano/s5-resultado.md`) provou que o Velopack manda na pasta dele: ao instalar, apaga o que havia; ao atualizar, encerra à força todo
  programa que rode ali; ao desinstalar, apaga tudo.
- Três coisas nossas não podem passar por isso: os **dados** do usuário, o **Trigger** (sem ele o Sunshine não abre a transmissão) e o **porteiro** (se ele
  acaba, a transmissão acaba).
- O plano citava um "Trigger protegido em `Program Files`", que não existe: lá só fica o auxiliar de administrador (ADR 0061).

## Decisão

### 1. Três pastas, cada uma com um dono

| Pasta | O que tem | Quem mexe |
|---|---|---|
| `%LOCALAPPDATA%\GameStreamingHelperApp` | O app instalado | Só o Velopack |
| `%LOCALAPPDATA%\GameStreamingHelper` | Dados, como hoje | Só o app |
| `%LOCALAPPDATA%\GameStreamingHelper\bin` | Trigger e porteiro, para onde o Sunshine aponta | Só o app |

- O nome do pacote (`packId`) é `GameStreamingHelperApp` e **nunca** pode ser igual ao da pasta de dados: um teste na CI confere. Depois da primeira
  versão publicada ele não muda.
- O título que o usuário vê continua "Game Streaming Helper". O auxiliar de administrador continua em `Program Files`, sem mudança.

### 2. O app cuida da pasta fixa
- Ao abrir, sem transmissão no ar, compara os dois programas com os que vieram na versão e troca os diferentes, com nova tentativa se falhar.
- O porteiro em uso não é trocado por cima: fica para a próxima vez.
- Trigger antigo com app novo tem que funcionar. A mensagem entre eles leva a versão (ADR 0002), mas hoje o app recusa qualquer versão diferente da dele:
  quem subir esse número faz o app aceitar também a anterior, no mesmo PR.
- **Sem administrador nesses comandos:** a pasta é do usuário, então os comandos do Sunshine que apontam para ela ficam com "Run as elevated" desmarcado.
  O assistente grava assim, e o painel de saúde avisa quando encontrar marcado.

### 3. Atualizar: o app avisa, o usuário decide (João, 2026-12-28)
1. **Avisar:** o app procura versão nova sozinho e avisa, só com o PC sem transmissão.
2. **Baixar:** só depois que o usuário autoriza.
3. **Instalar:** só quando ele clica em **Atualizar agora**.

- **Só versão estável.** Quem usa uma preview ou candidata também só recebe aviso de estável, e só se ela for mais nova que a versão instalada. Preview nova
  se baixa à mão.
- **Travas:** baixar nunca durante a transmissão. Instalar exige tudo isto: nenhuma transmissão, nenhum snapshot pendente, nenhum porteiro rodando. Se a
  transmissão começar no meio, o app espera e pergunta de novo depois.
- A instalação automática do Velopack ao abrir o app fica **desligada** (`SetAutoApplyOnStartup(false)`): ela instalaria sem o clique.
- Se outro programa prender a pasta, a versão antiga continua e o app diz isso ao usuário.
- **Dependências** (Sunshine, Playnite, RTSS, ViGEmBus): mesma regra de avisar, autorizar e clicar, só com versão estável da lista aprovada (ADR 0041).
  O como fica no E21 (ADR 0027).

### 4. Desinstalar não quebra o Sunshine
- O Velopack não deixa perguntar nada ao desinstalar. A pasta fixa e os dados ficam: a transmissão continua abrindo, porque o Trigger sai 0 sem o app.
- Antes de sair, o app devolve o PC se houver snapshot pendente e tira a entrada de iniciar com o Windows.
- Tirar os comandos do Sunshine (que pede administrador) é o Desfazer do assistente, oferecido no app antes de desinstalar (ADR 0027).

### 5. Pacote e canais
- Instalador por usuário (`Setup.exe`), sem administrador. O app segue publicado em arquivo único: a atualização medida tem 0,5 MB.
- Canais `preview` (previews e candidatas) e `stable`, nos Releases do GitHub. Toda versão do app procura só no `stable`. A consulta é a um endereço público e
  não leva dado nenhum do usuário (P11).
- O zip continua até a primeira estável com instalador.

### Divisão do E4 (um PR por parte)
1. **E4a:** pasta fixa do Trigger e do porteiro, ainda com o zip. Interruptor desligado na primeira preview.
2. **E4b:** Velopack no começo do programa e `Setup.exe` montado na CI, sem atualizar sozinho.
3. **E4c:** avisar, baixar e instalar, com as regras e as travas da seção 3. O T8 (quem usa preview só recebe estável) vem junto.
4. **E4d:** assinatura. Saiu do E4 em 2026-12-29 (decisão do autor): é o item SS1, no fim do projeto (ADR 0047, adendo).

## Adendo (2026-12-28, aceito pelo autor): a pasta fixa e o antivírus (E4a)

- **Problema:** pela seção 2, o app põe na pasta fixa o que estiver faltando. Se quem tirou o arquivo foi o antivírus, isso seria repor sozinho, o que
  o ADR 0061 (seção 3) proíbe.
- **Decisão:** o app anota o conteúdo que pôs (`bin\<programa>.sha256`). Se o programa sumiu e o que veio no app é **igual** ao anotado, ele não o põe de
  volta: registra `programs#7020`, e o aviso de Trigger sumido (ADR 0061) segue valendo. Uma versão nova do programa é outro arquivo e entra normalmente.
- **Como a pessoa recupera:** resolve no antivírus, fecha o app, apaga a pasta `bin` e abre o app de novo.
- **Quando confere:** ao abrir e a cada 30 s, só até os dois ficarem certos; depois olha só o interruptor (P13). Nunca com sessão a desfazer nem com o
  porteiro rodando. Depois de 5 voltas com falha, ou de uma recusa do antivírus, para até o app abrir de novo.
- **Interruptor:** `programs.fixedFolder`, desligado na primeira preview. Com ele ligado e os dois programas no lugar, os comandos prontos para colar (ADR
  0071, item 8) já trazem a pasta fixa.
- **Risco aceito:** se o porteiro sumir, só o log diz; o aviso do Painel olha apenas o Trigger.

## Adendo (2026-12-29, aceito pelo autor): a pasta fixa e a despedida na cópia instalada (E4b)

- **Problema:** o interruptor `programs.fixedFolder` nasceu desligado. Com o app instalado e ele desligado, os comandos prontos para colar no Sunshine
  apontariam para a pasta do Velopack: atualizar derrubaria a transmissão, e desinstalar deixaria o Sunshine sem o Trigger.
- **Decisão:** na cópia instalada a pasta fixa vale sempre, e o interruptor não manda. No zip nada muda.
- **Desinstalar:** o Velopack encerra o app à força e só depois o chama. O app então devolve o PC pelo que está gravado no disco, como depois de uma
  queda, em até 20 s; se outra cópia está aberta (a do zip), a sessão é dela e fica como está. A entrada de iniciar com o Windows só sai se for desta cópia.
- **No zip o Velopack não é chamado:** ele gravaria um registro próprio, com pastas do usuário, a cada abertura (P11).
- **Pacote:** só o atalho do Menu Iniciar; Windows 11 como mínimo (P14). Os arquivos de atualização só vão para os Releases no E4c, com o código que os lê.
- **Limite:** o comando opcional do Sunshine que abre o app aponta para a pasta do Velopack e pode falhar depois de desinstalar. O guia passou a dar a
  forma que só abre se o programa existir.
- **Limite:** uma loja (Steam e outras) que o app abriu para a transmissão continua aberta se ele for desinstalado com ela no ar. O app só a fecha 5 minutos
  depois do fim, para o jogo salvar na nuvem (ADR 0034), e desinstalar não espera. Fechar na hora poderia cortar esse salvamento.

## Adendo (2026-12-29, decisões técnicas do Claude, com a autonomia dada pelo autor para o E4): de onde vem a versão nova (E4c)

- **Endereço:** o app lê `releases/latest/download/releases.stable.json`, na página de Releases do projeto. O pedido é igual para todos: não leva versão,
  Windows nem identificador (P11). Os dois leitores prontos do Velopack não servem: o do GitHub só olha as 10 últimas publicações, onde as previews podem
  esconder a estável, e o de página comum manda a versão do app e do Windows.
- **Só a estável publica os arquivos de atualização** (lista, pacote inteiro e pacote pequeno). Ninguém lê os de uma preview (seção 3), e cada um teria cerca de
  75 MB. Enquanto a última estável não tiver instalador, não há lista, e o app entende que não há versão nova.
- **Pacote pequeno:** traz só o que mudou desde a estável anterior, e nada nele diz isso. Sobre outra versão, poderia deixar arquivos das duas sem dar erro.
  Por isso o app só o usa se a lista citar a versão instalada; se não, baixa o pacote inteiro.
- **Instalar:** o app fecha, um programa do Velopack troca a pasta e abre o app de novo, dizendo de que versão saiu. Se a versão é a mesma, a nova não entrou, e
  o app avisa. Provado: com outro programa preso na pasta, a versão antiga ficou inteira e abriu sozinha em 11 s.
- **Durante a transmissão:** procurar também espera, além de baixar e instalar. Uma transmissão que começa no meio do download o interrompe em 1 s.
- **Avisar:** a primeira procura é 2 min depois de o app abrir; as outras, uma vez por dia (1 h depois, se falhar). Cada versão é avisada uma vez enquanto o app
  está aberto, na bandeja, e de novo quando acaba a transmissão que interrompeu o que a pessoa pediu. Interruptor `app.updates`.
- **Prova na CI:** `--update-test <endereço>` faz os três cliques sozinho e só aceita um endereço do próprio PC.
- **Correção de uma linha antiga** (uma `0.3.2` depois da `0.4.0`): publicar sem marcar "Latest", senão o app deixa de ver a `0.4.0`.

## Alternativas consideradas

- **B: Trigger e porteiro em `Program Files`.** Nenhum programa comum mexe neles, mas pede administrador a cada versão que mude um dos dois, aumenta o
  código elevado (que passaria a copiar arquivos de uma pasta do usuário) e repete o padrão que o Defender acusou (ADR 0061). O ganho é pequeno: sem "Run as
  elevated", esses programas rodam com a permissão comum do usuário.
- **Sunshine apontando para a pasta do Velopack:** uma atualização derruba a transmissão, e desinstalar o app impede o Sunshine de transmitir.
- **Velopack em `Program Files` (`.msi` para o PC inteiro):** administrador a cada atualização.
- **Mudar a pasta de dados e usar o nome dela no pacote:** migração de todos os usuários e da extensão do Playnite, sem ganho.
- **Instalar sozinho com o PC parado, ou baixar sem perguntar:** menos cliques, mas o João quer decidir os dois passos.
- **Preview que atualiza para outra preview (T8 como estava no plano):** prenderia quem só testou uma preview nas versões de teste.
- **Só o zip:** sem atualização pelo app; quem não é técnico não instala.

## Consequências

- Atualizar o app não pede administrador nem toca no Sunshine.
- Um programa malicioso na conta do usuário poderia trocar o Trigger, como já pode com a pasta do zip. Sem "Run as elevated", ele não ganha nada que já não
  tenha. Por isso a regra da seção 2.
- Quem usa o zip precisa trocar o caminho no Sunshine uma vez; o assistente mostra o antes e depois (E52).
- `Setup.exe` sem assinatura mostra o aviso do SmartScreen até o SS1 (ADR 0047).
- Da preview para a estável, o app deve baixar o pacote inteiro (cerca de 75 MB), porque a atualização pequena é feita entre versões do mesmo canal.
- Fica para provar: PC limpo (T-PCL), atualização pelo GitHub, da preview para a estável, e assinatura.
