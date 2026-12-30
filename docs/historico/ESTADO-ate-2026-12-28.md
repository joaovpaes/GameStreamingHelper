# Estado do projeto até 2026-12-28 (cópia do ESTADO.md antes do S5; não ler na rotina)

Última atualização: 2026-12-28 · estável `v0.2.0` · nenhuma candidata aberta

## Agora
- **Próximo: S5** (estudo do instalador; abre o marco 0.3)
- **Testes do App que falhavam na CI: corrigidos** (CI-APP-ESPERA-5S)
- **Entrada lenta do overlay em jogo a 60: limitação conhecida** (João, 2026-12-28; ADR 0029, adendo 6). O conserto do #663 não funcionou no AP4 e saiu
- **Loja congelada ao abrir o overlay: corrigida (PR #661)** e provada no PC
- **Modo janela do Playnite que não voltava no "Sair do Jogo": corrigido (PR #660)** e provado com o Playnite de verdade no PC (AP4: 3 de 3)
- **D-OVERLAY-TRANCO-PLAYNITE em observação:** relógio novo medido no AP4 (80 aberturas, pior 47 ms), mas a parada rara não se repetiu.
  Fechar após 2 testes completos sem ela
- **Overlay aberto ao fechar o jogo pela aba Janelas: corrigido (PR #658) e provado no AP4**
- **Tela que caía ao fechar o jogo: corrigida (PR #656) e provada pelo João** no notebook. Piscadas com o jogo aberto não
  serão tratadas (decisão dele, ADR 0010). As correções saem na próxima versão
- **`v0.2.0` publicada em 2026-12-28**, do mesmo commit da `rc.2` (`main` a0a121aa). NB1 decidido: ouvir 5 pessoas (opção A)
- **Exceções aceitas pelo João, só na `v0.2.0`:** a parada rara do overlay (limite 250 ms) sobre o Playnite (até 442 ms) e sobre jogo (318 ms);
  uso livre no celular (AP2) no lugar dos 15 min no AP4
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`GameStreamingHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: `main` 8017647b (a tela mostra "0.2.0"; o resto é da `v0.2.0` publicada), em `C:\Projetos\GameStreamingHelper-App`, dados em
  `%LOCALAPPDATA%\GameStreamingHelper`, extensão 1.7.0; para voltar: `C:\Projetos\backup-antes-do-GSH-2026-12-27.zip`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-28 · **teste do João no notebook (AP3)** com a `main` 8017647b (4 min 31 s, 1080p, 1 jogo da loja da Microsoft,
  em tela cheia exclusiva e depois em janela sem borda): nas 2 vezes em que o jogo fechou, a tela estava em 1440p e o app a devolveu em
  0,2 s; 13 de 13 módulos desfeitos, 0 ERROR
- 2026-12-28 · **portão da rc.2**, dois testes completos no AP4 (`main` be610f19, o mesmo código do app), 1h29 cada. Overlay em jogo comum: 1ª abertura 74 e
  75 ms, seguintes 61 e 62 ms (medianas), p95 até 105 ms. Provas em `portao-rc2-teste-3-2026-12-28` e `-4-2026-12-28` (briefings)

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2 e RV5 · recomendações da revisão 40 · DECISÃO · não bloqueia
- SS0, ADR 0050 e limpeza pós-0.1 · assinatura, proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-23.md` tem o texto inteiro até esta data (não ler na rotina)

## Levado do ESTADO depois desta data
- 2026-12-28 · **E4a no AP4**, 3 conexões: os 6 programas que o Sunshine abriu vieram da pasta fixa; 0 falhas
