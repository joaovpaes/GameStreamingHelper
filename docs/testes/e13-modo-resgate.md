# Modo resgate pelo Moonlight e pelo Playnite

- ID ou PR: E13
- Versão: `main` depois do E13f
- Situação: testado no PC

**Antes:** app com a versão da `main`, o auxiliar de administrador também, os interruptores **Ajustar o Sunshine para este app** e **Modo resgate pelo Moonlight** ligados e
o Resgate já no Moonlight. O tablet mostra o roteiro: transmita por outro aparelho (AP2).

1. [x] **Dado** uma transmissão do **Playnite** pelo Moonlight, **quando** apertar **View** (abre o menu do Playnite), descer até **Extensões** e apertar A, descer até **Game Streaming Helper**
   e apertar A, e apertar A em **Restaurar o PC**, **então** a tela do resgate aparece com o botão **Fechar**, e ele volta para o Playnite, que continua aberto. No log: `playnite#6201`,
   `leaving: [launcher, silent-launchers]`.
2. [x] **Dado** a tela **Geral** do app no PC, sem transmissão, **quando** clicar em **Desfazer** no cartão **Configuração do Sunshine** e responder **Sim** ao Windows, **então** o Resgate some do
   Moonlight e o Playnite continua lá. No log: `programs#7022`.

## Já provado (João, 2026-12-30, celular, `main` 11877a3f)

- **Aplicar** no cartão do Sunshine criou o Resgate no Moonlight, com 1 pedido do Windows (`Sunshine: Applied (code 0)`).
- Com um jogo de administrador aberto e o overlay na tela, a transmissão foi encerrada no Moonlight e o Resgate abriu: `the rescue mode is open (Opened)`, `TakeOver: Done (Left)`, nenhum
  passo com falha, 2 vezes. **Encerrar a transmissão** fechou o resgate e o porteiro saiu.
- **Abrir o Playnite**, na tela do resgate, seguiu para ele com o perfil do celular, e o PC voltou quando ele fechou: `the person chose OpenPlaynite`, `going on to Playnite`, 13 de 13
  módulos desfeitos.
- **Pelo menu do Playnite**, na transmissão: `playnite#6201`, 13 de 13 módulos desfeitos, `Pc: Done (Restored)`; **Fechar** voltou ao Playnite, que continuou aberto.
- **Desfazer** e, 20 s depois, **Aplicar** de novo: `Sunshine: Undone (code 0)`, `Sunshine: Applied (code 0)`.
- O item do menu fica dentro de **Extensões**. O roteiro dizia que ele ficava direto no menu, e o João não o achou.
- **Capas no Moonlight** (celular, `main` 542547a9): escolhidas no cartão do Sunshine e vistas no Moonlight, `Sunshine: Applied (code 0)`.
- Falta provar no PC: o app travado de verdade (só a CI o provou).
