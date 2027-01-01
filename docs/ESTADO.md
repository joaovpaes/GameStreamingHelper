# Estado do projeto
Última atualização: 2027-01-01 · estável `v0.2.0` · preview `v0.3.0-preview.1` **aprovada**

## Agora
- **Próximo: ajustes antes do teste**, E56 e depois E57, um PR por vez (`docs/plano/briefings/PR_ANTES-DO-TESTE.md`).
  Depois, em outro chat: problemas abertos (`briefings/PR_PROBLEMAS-ABERTOS.md`). Por fim: 2º teste completo no AP4 (cartão de fechar, 10d e 18),
  E55 (teste do monitor), preview.2, rc e estável. **E54 saiu da 0.3** (só com pedido de usuário)
- **E7, E20, E26, E36 e E53 prontas** (ADRs 0023 e 0036; `docs/plano/e53-resultado.md`); E26 desligada, testada.
  Wiki no ar
- **E13 pronto** (modo resgate, ADR 0027): pelo Moonlight (com capas à escolha) e pelo menu do Playnite; `app.rescue` desligado de fábrica. Testado em 2026-12-30
- **E5 (E5a a E5g, ADR 0027):** tela Saúde (o que falta, com botão) e assistente que instala, configura, testa a tela e conclui,
  com 1 UAC (ADR 0017, seção 13); `app.setupAssistant` desligado de fábrica. **Testado** em 2026-12-29
- **Instalar e atualizar (E4, T8, E21, E52):** cartões na tela Geral, cada um com interruptor desligado de fábrica: `app.updates`,
  `app.components` e `app.sunshineSetup`; a pasta fixa (`programs.fixedFolder`) vale sempre no app instalado (ADRs 0017, 0027 e 0028)
- **Entrada lenta do overlay em jogo a 60: limitação conhecida** (João, 2026-12-28; ADR 0029, adendo 6).
- **D-OVERLAY-TRANCO-PLAYNITE em observação:** relógio novo medido no AP4.
  Fechar após 2 testes completos sem a parada rara (1 feito)
- **Tela que caía ao fechar o jogo: corrigida (PR #656) e provada pelo João** no notebook. Piscadas com o jogo
  aberto não serão tratadas (ADR 0010)
- **Controle do estado fechado (CE1 a CE5):** provado no AP4 em 2026-12-25, com os 5 interruptores **ligados** de fábrica e fora da tela Geral (PV0):
  `closeGame.endStuck` (ADR 0016), `transitions.curtainExit` (0034), `closeGame.endLeftovers` (0068), `overlay.endOpenedBefore` (0021) e
  `overlay.desktopMode` (0070)
- **O app publicado são dois arquivos** (`GameStreamingHelper.exe` e `PresentationFramework.dll`): sem a DLL ao lado, ele não abre (FL1)
- **Com o João transmitindo:** não compilar, não dar push nem usar o tablet
- App de uso do João: a `v0.3.0-preview.1` do zip, com todos os interruptores ligados, em `C:\Projetos\GameStreamingHelper-App`, dados em
  `%LOCALAPPDATA%\GameStreamingHelper`; para voltar: `C:\Projetos\Histórico\app-antes-da-v0.3.0-preview.1-2026-12-31`
- Bloqueios: nenhum. Em aberto: `docs/progresso/ABERTOS.md` (gerado)
- Sexta, antes das 17h: resumo da semana (`docs/regras/ciclo-e-cota.md`)

## Último teste no PC
- 2026-12-31 · **1º teste completo da `v0.3.0-preview.1`** no AP4: 83 de 85 casos; as 2 falhas eram do roteiro. Jogo com programa próprio (JR7):
  alvo certo nas 7 aberturas. Overlay: 77 ms na 1ª abertura, p95 até 101 ms
- 2027-01-01 · **teste livre do João no celular** (issue #727): tudo ok; só o cartão de fechar (ADR 0016, adendo 17)

## Aguardando o João (máx. 5 linhas: ID · o quê · tipo · bloqueia?)
- RV1, RV2 e RV5 · recomendações da revisão 40 · DECISÃO · não bloqueia
- ADR 0050 e limpeza pós-0.1 · proposta a revisar e restos · DECISÃO · não bloqueia
- D-MUSICA-TELA e ISSUE-4432 · licença para escrever ao Playnite · DECISÃO · não bloqueia

## Ajustes de processo pendentes (máx. 5 linhas; levar no próximo PR de trabalho)
- nenhum

## Histórico
`docs/historico/ESTADO-ate-2026-12-28.md` tem o texto inteiro até esta data (não ler na rotina)
