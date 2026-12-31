# Estado do projeto
Última atualização: 2026-12-31 · estável `v0.2.0` · nenhuma candidata aberta

## Agora
- **Próximo: 3 problemas do teste no Xbox**, um PR por vez, antes da E53: D-JOGO-ERRADO-NA-ABERTURA (feito, falta testar),
  D-OVERLAY-ATALHOS-SEM-ROLAGEM, D-CORTINA-AVISO-CEDO-NA-CONEXAO. Briefing: `PR_TESTE-XBOX-2026-12-31.md`
- **E7, E20 e E26 prontas** (ADR 0023); E26 desligada, testada
- **E13 pronto** (modo resgate, ADR 0027): pelo Moonlight (com capas à escolha) e pelo menu do Playnite; `app.rescue` desligado de fábrica. **Testado** em 2026-12-30
- **E5 (E5a a E5g, ADR 0027):** tela Saúde (o que falta, com botão) e assistente que instala, configura, testa a tela e conclui,
  com 1 UAC (ADR 0017, seção 13); `app.setupAssistant` desligado de fábrica. **Testado** em 2026-12-29: ok
- **Instalar e atualizar (E4, T8, E21, E52):** cartões na tela Geral, cada um com interruptor desligado de fábrica: `app.updates`,
  `app.components` e `app.sunshineSetup`; a pasta fixa (`programs.fixedFolder`) vale sempre no app instalado (ADRs 0017, 0027 e 0028)
- **Entrada lenta do overlay em jogo a 60: limitação conhecida** (João, 2026-12-28; ADR 0029, adendo 6). O conserto do #663 não funcionou no AP4 e saiu
- **D-OVERLAY-TRANCO-PLAYNITE em observação:** relógio novo medido no AP4 (80 aberturas, pior 47 ms).
  Fechar após 2 testes completos sem a parada rara
- **Tela que caía ao fechar o jogo: corrigida (PR #656) e provada pelo João** no notebook. Piscadas com o jogo aberto não
  serão tratadas (decisão dele, ADR 0010). As correções saem na próxima versão
- **`v0.2.0` publicada em 2026-12-28**. NB1 decidido: ouvir 5 pessoas (opção A)
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`GameStreamingHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: a `main` 4b38e516 (PR #716, E7), com todos os interruptores ligados, em `C:\Projetos\GameStreamingHelper-App`, dados em
  `%LOCALAPPDATA%\GameStreamingHelper`, extensão 1.7.0; para voltar: `C:\Projetos\Histórico\app-antes-da-E7-2026-12-31`
- Bloqueios: nenhum. Problemas em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-28 · **teste do João no notebook (AP3)** com a `main` 8017647b (1 jogo da loja da Microsoft,
  tela cheia exclusiva e janela sem borda): nas 2 vezes em que o jogo fechou, o app devolveu a tela em 0,2 s; 13 de 13 módulos desfeitos
- 2026-12-28 · **portão da rc.2**, 2 testes completos no AP4: overlay 74 e 75 ms na 1ª abertura, p95 até 105 ms (números no histórico)

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2 e RV5 · recomendações da revisão 40 · DECISÃO · não bloqueia
- ADR 0050 e limpeza pós-0.1 · proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-28.md` tem o texto inteiro até esta data (não ler na rotina)
