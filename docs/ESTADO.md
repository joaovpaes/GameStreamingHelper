# Estado do projeto
Última atualização: 2026-12-28 · estável `v0.1.0` · candidata `v0.2.0-rc.1` (teste: #642)

## Agora
- **Próximo: NM7, publicar a `v0.2.0-rc.2`** (nome novo; ADR 0071 e `docs/plano/plano-troca-de-nome.md`): notas prontas; faltam a issue e o
  "pode promover". Depois: instalar o arquivo publicado no PC do João e provar o auxiliar (JR2)
- **Portão da `rc.2` (`main` be610f19, #652):** dois testes completos seguidos, 72 de 72 nos dois; a tela de espera do JR6 foi corrigida.
  Uma parada do overlay de 318 ms **sobre jogo** (limite 250), fora da exceção abaixo: o João decide ao mesclar o #651
- **A `rc.1` não vira estável.** Rascunho das notas da estável: `notas-v0.2.0-rascunho.md` (briefings)
- **`rc.1` (`main` 7b4fdd55, #641) aprovada no AP4 em 2026-12-27 (#642 completa):** 29 de 31 e, repetindo JR2 e JR4, 21 de 21
- **Aceito pelo João (2026-12-27):** o uso livre no Xbox vale pelo teste de 15 min, só na `rc.1`; D-TELA-VOLTA-APOS-JOGO é
  a 1ª correção depois da `v0.2.0`
- **Exceção aceita pelo João (2026-12-26):** a parada rara do overlay sobre o Playnite (até 378 ms; limite 250; em 27/12 chegou a 442)
- **Adiados para depois da `v0.2.0` (João), avisados nas notas:** D-MODO-JANELA-NAO-VOLTA-NO-SAIR e D-OVERLAY-TRANCO-PLAYNITE
- **E6 feita:** `checar_publicacao.py` diz se o auxiliar de administrador precisa de nova prova e se o Defender alertou
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`GameStreamingHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: build local da `rc.2` (`main` be610f19) em `C:\Projetos\GameStreamingHelper-App`, dados em
  `%LOCALAPPDATA%\GameStreamingHelper`, extensão 1.7.0; para voltar: `C:\Projetos\backup-antes-do-GSH-2026-12-27.zip`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-28 · **portão da rc.2**, dois testes completos no AP4 (`main` be610f19), 1h29 cada. Overlay em jogo comum: 1ª abertura 74 e
  75 ms, seguintes 61 e 62 ms (medianas), p95 até 105 ms. Provas em `portao-rc2-teste-3-2026-12-28` e `-4-2026-12-28` (briefings)
- 2026-12-27 · **uso livre do João no Xbox com a `rc.1`** (1h45, 18 jogos, 20 aberturas): nada incomodou, 0 ERROR, PC devolvido sempre; o log
  mostrou D-TELA-VOLTA-APOS-JOGO e D-PAUSA-PROGRAMA-DE-LOJA

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2, RV3, RV5 e NB1 · recomendações da revisão 40 e validação · DECISÃO · NB1 antes da `v0.2.0`
- SS0, ADR 0050 e limpeza pós-0.1 · assinatura, proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-23.md` tem o texto inteiro até esta data (não ler na rotina)
