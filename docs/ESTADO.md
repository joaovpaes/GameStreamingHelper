# Estado do projeto
Última atualização: 2026-12-28 · estável `v0.2.0` · nenhuma candidata aberta

## Agora
- **Próximo: mesclar o PR do D-TELA-VOLTA-APOS-JOGO** (ramo `fix/d-tela-volta-apos-jogo`): causa provada com programa de teste em
  tela cheia exclusiva; quando o jogo fecha, o app pede de novo a resolução do perfil e os Hz do PC (adendo do ADR 0010). Falta ver no AP4 com um jogo
  da loja da Microsoft
- **Depois:** escolher entre D-MODO-JANELA-NAO-VOLTA-NO-SAIR, D-OVERLAY-TRANCO-PLAYNITE, D-JANELAS-FECHAR-JOGO e D-TELA-CAI-DENTRO-DO-JOGO
- **`v0.2.0` publicada em 2026-12-28**, do mesmo commit da `rc.2` (`main` a0a121aa). NB1 decidido: ouvir 5 pessoas (opção A)
- **Versões e etiquetas anteriores apagadas do GitHub** (João, 2026-12-28). Cópia das 6 versões e o commit das 11 etiquetas em
  `C:\Projetos\backup-versoes-anteriores-a-v0.2.0`; os números já usados estão em `docs/releases/`
- **Provado na `rc.2`:** dois testes completos seguidos (72 de 72 nos dois) e, com o arquivo publicado, o JR2 (12 de 12), com o auxiliar
  renovado e sem alerta do Defender
- **Exceções aceitas pelo João, só na `v0.2.0`:** a parada rara do overlay (limite 250 ms) sobre o Playnite (até 442 ms) e sobre jogo (318 ms);
  uso livre no celular (AP2) no lugar dos 15 min no AP4
- **E6 feita:** `checar_publicacao.py` diz se o auxiliar de administrador precisa de nova prova e se o Defender alertou
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`GameStreamingHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: `v0.2.0` publicada (instalada em 2026-12-28), em `C:\Projetos\GameStreamingHelper-App`, dados em
  `%LOCALAPPDATA%\GameStreamingHelper`, extensão 1.7.0; para voltar: `C:\Projetos\backup-antes-do-GSH-2026-12-27.zip`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-28 · **portão da rc.2**, dois testes completos no AP4 (`main` be610f19, o mesmo código do app), 1h29 cada. Overlay em jogo comum: 1ª abertura 74 e
  75 ms, seguintes 61 e 62 ms (medianas), p95 até 105 ms. Provas em `portao-rc2-teste-3-2026-12-28` e `-4-2026-12-28` (briefings)
- 2026-12-28 · **uso livre do João no celular (AP2) com a `rc.2`** (32 min, 13 jogos, 14 aberturas): "muito boa", 0 ERROR, PC devolvido;
  achou D-JANELAS-FECHAR-JOGO; um jogo fechou sozinho 6 s depois de abrir, sem ação do app, e abriu na segunda vez

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2 e RV5 · recomendações da revisão 40 · DECISÃO · não bloqueia
- SS0, ADR 0050 e limpeza pós-0.1 · assinatura, proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-23.md` tem o texto inteiro até esta data (não ler na rotina)
