# Problemas em aberto

Gerado do `problemas.log` por `python tools/gerar_indices.py`: não edite à mão. Aqui vai só o último registro de
cada ID; a história inteira está no log.

**Em aberto: 10**

| ID | Aberto desde | Último registro | Registros | Resumo | Evidência |
|---|---|---|---|---|---|
| CI-UITEST-TEMPO-ABERTURA | 2026-12-20 | 2027-01-01 | 9 | Causa provada: congelar o jogo leva ate 1 ms; o tempo vai quase todo para gravar o paused.json e esperar o disco fisico confirmar. Com a maquina livre, 7 ms (mediana) e 13 (p90); com o disco ocupado,… | ramo ci/instalador-pasta-debug, run 53201652899, 428 congelamentos medidos passo a passo |
| D-E2E-ACORDAR-PLAYNITE | 2026-12-23 | 2026-12-23 | 1 | O teste do tablet segue sem guarda para o D-JOGO-ABRE-SOZINHO (corrigido no PR 585 e provado no uso). O caso acordava o Playnite atras do jogo com mensagens do Windows e conferia se ele ouvia o contr… | contraprova-20261223-140148 e e2e-20261223-143941 (19-JR2 e 03-JR2; playnite.log sem linhas de 14:4… |
| D-OVERLAY-TRANCO-PLAYNITE | 2026-12-25 | 2027-01-01 | 8 | 2o teste completo sem parada acima de 100 ms em 56000 quadros fora da troca de resolucao ou HDR, mas 1 quadro de 69 ms sobre o JR1 (o criterio escrito era 67, o maior do 1o teste; a parada do defeito… | e2e-20270101-210125 (briefings/teste-2-v0.3.0-preview.1-2027-01-01), caso 12-JR1, app.log 21:33:53.… |
| D-TELEMETRIA-SOME-TROCA-JOGO | 2026-12-26 | 2026-12-27 | 2 | Menor. Visto uma vez pelo João no Xbox (2026-12-26): estatísticas do RTSS ligadas em um jogo sumiram em outro aberto depois, com o overlay dizendo que estavam ligadas; desligar e ligar trouxe de volt… | app.log 2026-12-26 02:58:23.169 e 03:01:28.088; 2026-12-27 14:43:29.207 e 14:43:29.737 |
| D-AJUSTE-VALOR-A-MAIS | 2026-12-27 | 2026-12-27 | 2 | Menor. Teste do tablet com a rc.1 da página: na tela Ajustes, de 30 para 60 FPS, o overlay andou um valor a mais e aplicou 90. 1 de 54 trocas; 0 de 480 nos quatro testes completos de 25 e 27/12. A pe… | caso 08-JR4 de e2e-20261227-155802; app.log 16:28:38.572 (fps limit 90, pedido 60) e overlay#2011 1… |
| D-E2E-WIFI-PISCA | 2026-12-27 | 2027-01-01 | 4 | Nao voltou no 2o teste completo (5 de 5 voltas do caso 18 passaram), entao a segunda tentativa do roteiro continua sem prova no aparelho. Fechar quando a nota aparecer num relatorio | e2e-20270101-210125 (briefings/teste-2-v0.3.0-preview.1-2027-01-01), casos 18-JR7-01 a 05 |
| CI-INSTALADOR-PASTA | 2026-12-29 | 2027-01-01 | 2 | Sem prova ainda: nao voltou em 216 desinstalacoes seguidas na maquina da CI, mesmo com o provjobd (programa do proprio GitHub, que examina programa recem-aberto) usando o app em parte delas. A prova… | ramo ci/instalador-pasta-debug, runs 53192224481 e 53193790559 |
| CI-RTSS-SERVIDOR-FORA | 2026-12-29 | 2027-01-01 | 3 | Voltou no PR #731: download do RTSS passou do tempo; unica falha da prova components | CI 53185625534 |
| D-TESTE-RESULTADO-PERDIDO | 2026-12-29 | 2026-12-29 | 1 | Menor, so da conferencia no PC. Voltou 1 vez, agora nos testes da Infrastructure: 501 de 501, mas um nome sumiu (WindowsElevatedCloseSetupTests.Remover_sem_o_auxiliar_falha_sem_pedir_UAC). Sozinho el… | conferencia local do ramo feat/e40-new-device, 2026-12-29 |
| D-CORTINA-AVISO-TARDIO | 2027-01-01 | 2027-01-01 | 1 | Menor, 1 vez. Ao fechar o JR5, a cortina saiu no limite de 8 s (StoppedNotice, ADR 0034) e o Playnite so avisou que o jogo parou 1,9 s depois: 9,3 s desde que a janela sumiu (1,7 s no 1o teste; o mai… | e2e-20270101-210125 (briefings/teste-2-v0.3.0-preview.1-2027-01-01), caso 09-JR5, app.log 22:18:52.… |
