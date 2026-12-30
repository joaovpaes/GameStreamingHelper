# Modo resgate pelo Moonlight e pelo Playnite

- ID ou PR: E13
- Versão: `main` depois do E13f
- Situação: pendente

**Antes:** app com a versão da `main`, o auxiliar de administrador também. Na tela **Geral**, em **Recursos em teste**, ligue **Ajustar o Sunshine para este app** e
**Modo resgate pelo Moonlight**. O tablet mostra o roteiro: transmita por outro aparelho (AP2).

1. [ ] **Dado** o cartão **Configuração do Sunshine**, **quando** clicar em **Aplicar** e responder **Sim** ao Windows, **então** o cartão diz "Tudo certo" e o Moonlight mostra
   **Resgate (Rescue)** ao lado do Playnite.
2. [ ] **Dado** uma transmissão do Playnite com o JR1 aberto e o overlay na tela, **quando** encerrar a transmissão no Moonlight e abrir **Resgate (Rescue)**, **então** a tela do resgate
   aparece, cada passo fica verde e o controle anda pelos botões. No log: `the rescue mode is open (Opened)`, `TakeOver: Done (Left)`.
3. [ ] **Dado** a tela do resgate, **quando** escolher **Abrir o Playnite**, **então** ele abre em tela cheia, na resolução do aparelho; ao fechá-lo, a transmissão termina e o PC volta à
   tela de antes. No log: `going on to Playnite`, `restore start:`.
4. [ ] **Dado** uma transmissão do Playnite, **quando** abrir o menu dele e escolher **Game Streaming Helper: Restaurar o PC**, **então** a tela do resgate aparece, o Playnite continua aberto e
   **Fechar** volta para ele. No log: `leaving: [launcher, silent-launchers]`.
5. [ ] **Dado** o cartão do Sunshine, **quando** clicar em **Desfazer**, **então** o Resgate some do Moonlight e o Playnite continua como era antes do passo 1.
