# 0010. HDR é aplicado antes da resolução

- Status: aceita
- Data: 2026-11-23

## Contexto

O ADR 0002 define que os módulos são aplicados em ordem e revertidos na ordem inversa, mas não
fixa a ordem entre vídeo e HDR. Até aqui era vídeo (1), HDR (2), FPS (3), launcher (4).

No teste manual de 2026-11-23 (RX 9070 XT, tela 2560x1440 a 180 Hz, Windows 11), a resolução do
perfil nunca ficava aplicada. O log do app (`app.log`, PR 12c) mostrou:

- o módulo de vídeo trocou para 1920x1080 e a leitura imediata confirmou;
- o HDR ligou 0,3 s depois;
- menos de 1 s depois o Sunshine já via 2560x1440, e a releitura do app aos 3 s também.

Com as ferramentas de `tools/manual-tests`, fora de qualquer transmissão: aplicar 1920x1080 e
depois ligar o HDR devolve a tela a 2560x1440. Ao trocar o HDR a tela se reconecta (fica preta e
volta), e o Windows reaplica o modo **salvo** da tela. A troca de resolução do app é de propósito
só da sessão (`ChangeDisplaySettingsEx` sem gravar no registro), então é desfeita.

## Decisão

Nova ordem: **HDR (1), vídeo (2), FPS (3), launcher (4)**. A reversão continua na ordem inversa:
launcher, FPS, vídeo e por último HDR.

O módulo de HDR só retorna depois de confirmar o novo estado (ele relê por até 5 s), ou seja,
depois de a tela se reconectar. Então a resolução aplicada em seguida não é mais desfeita.

## Consequências

- A resolução do perfil passa a valer junto com HDR. A releitura de 3 s do módulo de vídeo
  continua no `app.log` para confirmar isso em outros PCs e drivers.
- Na reversão, o HDR é desligado depois de a resolução voltar. A reconexão reaplica o modo salvo,
  que é o próprio modo do usuário, então o resultado é o mesmo. Exceção conhecida: se antes da
  transmissão a tela estivesse num modo temporário (não salvo, feito por outro programa), a volta
  fica no modo salvo. É raro e não piora em relação a antes.
- Um snapshot gravado por uma versão anterior guarda a ordem antiga de cada módulo e é revertido
  nessa ordem. Isso continua correto, porque a ordem gravada é a que foi usada para aplicar.
- `ModuleOrderTests` (Infrastructure.Tests) protege a ordem contra uma troca acidental.

## Adendo (2026-12-05, aceito pelo autor): esperar a tela assentar e reaplicar uma vez (F-3)

A ordem não bastou em todos os casos: em 3 de 32 sessões com HDR **e** resolução trocados, a tela voltou à resolução
nativa cerca de 3 s depois (`SOMETHING CHANGED IT`, defeito D-HDR-RES). No `app.log`, as duas falhas recentes
trocaram a resolução 58 e 67 ms depois de o HDR ligar; todas as sessões com 134 ms ou mais ficaram certas. O HDR pode
ser lido como ligado antes de a tela terminar de se reconectar.

1. **Espera mínima:** depois de trocar o HDR de fato, o módulo de HDR só retorna 300 ms depois da troca (a confirmação
   conta nesse tempo). Custa até 0,3 s no início, longe do orçamento do P3.
2. **Rede de segurança:** na releitura de 3 s, se a tela voltou **exatamente** ao modo de antes e a sessão ainda vale,
   o módulo de vídeo reaplica a resolução **uma vez** e relê de novo. Não reaplica depois da reversão (inclusive
   quando ela não precisou mandar nada ao Windows), nem quando outro programa ou o usuário escolheu outro modo.

A regra fica em `DisplayModeRecovery` (Domain), com testes; o comportamento real no Windows se prova pelo roteiro
`docs/testes/f3-hdr-e-resolucao.md`. Sem interruptor de recurso: é correção de defeito (ADR 0046).

## Adendo (2026-12-28, proposto; aceito com o "pode mesclar"): pedir de novo quando um jogo fecha (D-TELA-VOLTA-APOS-JOGO)

**Problema.** Em 2026-12-27, com jogos da loja da Microsoft, a tela da transmissão caiu de 3840x2160 para 2560x1440 ao fechar o
jogo, e ficou 18 min assim, até a transmissão seguinte. O app não pediu a troca nem a desfez: a releitura de 3 s só olha logo
depois de uma troca do próprio app.

**Causa, provada com um programa de teste (Direct3D 11) no PC do autor.** Quando um jogo em **tela cheia exclusiva** fecha ou perde
o foco, o Windows volta ao modo **gravado**, e a resolução do app é de propósito só da sessão (P2):

| Com 4K temporário no lugar | Tela depois |
|---|---|
| Sem jogo, ou jogo em janela sem borda que fecha | continua em 4K |
| Tela cheia exclusiva que fecha, normal ou à força (dois modos de troca de imagem) | modo gravado |
| Tela cheia exclusiva que perde o foco, ainda aberta | modo gravado |
| Pedir 4K de novo, com o jogo já fechado | 4K, e continua 3 s depois |

Um jogo também pode mandar o Windows trocar os Hz e fechar **sem desfazer**: a tela fica, por exemplo, em 60 Hz até a transmissão
acabar. Em tela cheia exclusiva isso não acontece, porque o Windows devolve o modo gravado inteiro.

**Decisão.** Quando um jogo acaba e a transmissão segue, o módulo de vídeo lê a tela uma vez. O modo da transmissão é pedido de novo
(temporário, como sempre) e relido 3 s depois se a tela está na resolução gravada do Windows e a sessão pede outra, ou se o jogo
deixou outros Hz. O app continua sem escolher Hz: pede os que estão gravados no Windows, que são os da pessoa.

- **Quando:** o app fechou o jogo (ainda debaixo da cortina), o Playnite avisou que ele parou, ou a janela dele sumiu e o Playnite
  não vai avisar mais nada. Sem relógio nem consulta periódica (P13).
- **Quando não:** com o jogo aberto, mesmo sem o foco (ele volta ao modo dele sozinho, e o app não briga); durante o "Encerrar
  sessão" (a tela já vai voltar); depois do fim da transmissão; e com qualquer outra resolução, que alguém escolheu.
- Roda na fila da transmissão, sem começo, troca nem fim ao lado.

**Alternativas descartadas.** Gravar a resolução no Windows durante a transmissão: contraria o P2. Reagir a toda mudança de tela:
brigaria com o jogo aberto e faria a tela piscar com o overlay por cima.

**Riscos aceitos.** Um jogo que pede uma terceira resolução ao Windows e fecha sem desfazer deixa a transmissão nela até o fim: não dá
para distinguir de uma escolha da pessoa. Hz trocados à mão, sem gravar, durante a transmissão voltam aos gravados quando um jogo fecha. Com o jogo em tela cheia exclusiva aberto e sem o foco (overlay por cima), a transmissão continua a cair para o modo
gravado até o jogo voltar à frente. Sem interruptor de recurso: é correção de defeito (ADR 0046).

**Decisão do João (2026-12-28), depois do teste no notebook.** As piscadas e a queda **com o jogo aberto** não serão tratadas: variam
de jogo a jogo, e mexer na tela com o jogo aberto brigaria com ele. O caminho é a recomendação de janela sem borda, ajustada antes de
transmitir (`docs/ajuste-por-jogo.md`). Rever se muitos usuários relatarem.
