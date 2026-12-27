# Estado do projeto
Última atualização: 2026-12-27 · estável `v0.1.0` · candidata `v0.2.0-rc.1` (teste: #642)

## Agora
- **Próximo: testar a `v0.2.0-rc.1` da página (issue #642):** instalar no PC do João, com o OK dele; provar o auxiliar (Remover e Permitir, JR2);
  15 min livres no AP4; matriz (`gerar_matriz.py colher` e `anotar`). Depois: `v0.2.0` estável
- **Publicada em 2026-12-27** (`main` 7b4fdd55, #641): lista de publicação toda verde. #575 (preview.8) fechada a pedido do João
- **Portão da `v0.2.0-rc.1` (#637), refeito com o #638 e o #639:** dois testes completos seguidos, 72 e 70 de 72 casos; os 2 que faltaram pararam por
  fora do app (Wi-Fi do tablet, D-E2E-WIFI-PISCA; Playnite, D-PLAYNITE-SURDO-DESBLOQUEIO) e passaram ao repetir. Exceção aceita pelo João
  (2026-12-26): a parada rara do overlay sobre o Playnite (até 378 ms; limite 250)
- **Jogo de administrador depois da cópia do Playnite: provado no AP4** (2026-12-27, caso 25-JR2), com o auxiliar novo
- **Adiados para depois da `v0.2.0` (João), avisados nas notas e no guia:** D-MODO-JANELA-NAO-VOLTA-NO-SAIR e D-OVERLAY-TRANCO-PLAYNITE
- **E6 feita:** `checar_publicacao.py` diz se o auxiliar de administrador precisa de nova prova e se o Defender alertou; o pacote confere a assinatura.
  Para a `rc.1`: o auxiliar **mudou** (ADR 0017, seção 9), então a issue leva a caixa da prova nova; nenhum alerta
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070). No Xbox, só sentir o "Enter Mouse Mode" do modo desktop
- **Plano até a `rc.1`, aceito pelo João em 2026-12-23:** `docs/plano/plano-2026-12-23.md` (causa, prova, código e decisões de cada etapa)
- **O app publicado são dois arquivos** (`SunshineHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: `main` 825266fd (com #638 e #639), extensão 1.6.0; para voltar: `C:\Projetos\volta-fab77642`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Toda sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-27 · **portão da rc.1**, dois testes completos seguidos no AP4 (`main` 825266fd), 1h27 cada: nenhuma falha do app. Overlay em jogo comum: 1ª
  abertura 71 ms nos dois, seguintes 68 e 60 ms (medianas), p95 até 101 ms. Provas em `portao-rc1-teste-3-2026-12-27`, `-4-` e `-5-` (briefings)
- 2026-12-26 · **teste livre do João no Xbox** (27 min, `main` fab77642): fluidez ótima, funções ok, 0 ERROR; 3 problemas registrados
- 2026-12-25 · os mesmos dois testes no código anterior (`main` fab77642): 72 de 72 casos nos dois

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2, RV3, RV5, NB1 e NB4 · recomendações da revisão 40, validação e nome · DECISÃO · NB1 e NB4 antes da `v0.2.0`
- SS0, ADR 0050 e limpeza pós-0.1 · assinatura, proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-23.md` tem o texto inteiro até esta data (não ler na rotina)
