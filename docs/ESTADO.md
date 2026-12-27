# Estado do projeto
Última atualização: 2026-12-27 · estável `v0.1.0` · candidata `v0.2.0-rc.1` (teste: #642)

## Agora
- **Próximo: trocar o nome para Game Streaming Helper (GSH) antes da `v0.2.0`** (decisão do João, 2026-12-27; ADR 0071 e
  `docs/plano/plano-troca-de-nome.md`): aceite do alcance, mesclar o PR de `docs/rc1-records`, depois NM1
- **A `rc.1` não vira estável:** a próxima candidata é a `v0.2.0-rc.2`. Rascunho das notas: `notas-v0.2.0-rascunho.md` (briefings)
- **`rc.1` da página aprovada no AP4 (2026-12-27, #642 completa):** 29 de 31 e, repetindo JR2 e JR4, 21 de 21
- **Aceito pelo João (2026-12-27):** o uso livre no Xbox vale pelo teste de 15 min, só nesta versão; D-TELA-VOLTA-APOS-JOGO está nas notas e é a 1ª correção depois da `v0.2.0`
- **`rc.1` publicada em 2026-12-27** (`main` 7b4fdd55, #641)
- **Portão da `v0.2.0-rc.1` (#637), refeito com o #638 e o #639:** dois testes completos seguidos, 72 e 70 de 72 casos; os 2 que faltaram pararam por
  fora do app (Wi-Fi do tablet, D-E2E-WIFI-PISCA; Playnite, D-PLAYNITE-SURDO-DESBLOQUEIO) e passaram ao repetir. Exceção aceita pelo João
  (2026-12-26): a parada rara do overlay sobre o Playnite (até 378 ms; limite 250; no uso de 27/12 chegou a 442)
- **Adiados para depois da `v0.2.0` (João), avisados nas notas:** D-MODO-JANELA-NAO-VOLTA-NO-SAIR e D-OVERLAY-TRANCO-PLAYNITE
- **E6 feita:** `checar_publicacao.py` diz se o auxiliar de administrador precisa de nova prova e se o Defender alertou; o pacote confere a assinatura.
  Na `rc.1` o auxiliar mudou (ADR 0017, seção 9): provado em 2026-12-27, sem alerta
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`SunshineHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: `v0.2.0-rc.1` da página desde 2026-12-27, extensão 1.6.0; para voltar: `C:\Projetos\volta-825266fd`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Toda sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-27 · **portão da rc.1**, dois testes completos seguidos no AP4 (`main` 825266fd), 1h27 cada: nenhuma falha do app. Overlay em jogo comum: 1ª
  abertura 71 ms nos dois, seguintes 68 e 60 ms (medianas), p95 até 101 ms. Provas em `portao-rc1-teste-3-2026-12-27`, `-4-` e `-5-` (briefings)
- 2026-12-27 · **uso livre do João no Xbox com a `rc.1`** (1h45, 18 jogos, 20 aberturas): nada incomodou, 0 ERROR, PC devolvido sempre; o log
  mostrou D-TELA-VOLTA-APOS-JOGO e D-PAUSA-PROGRAMA-DE-LOJA

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- NM4 · ícone do app, hoje um sol · DECISÃO · antes do NM4
- RV1, RV2, RV3, RV5 e NB1 · recomendações da revisão 40 e validação · DECISÃO · NB1 antes da `v0.2.0`
- SS0, ADR 0050 e limpeza pós-0.1 · assinatura, proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-23.md` tem o texto inteiro até esta data (não ler na rotina)
