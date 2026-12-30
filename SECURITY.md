# Security Policy / Política de segurança

🇧🇷 **[Leia em português](#português)**

## Supported versions

Only the latest stable release is supported (currently `v0.1.0`).

## Reporting a vulnerability

**Please do not open a public issue for a security problem.**

Use GitHub's private reporting instead: open the **Security** tab of this repository, choose
**Report a vulnerability**, and describe what you found. Only the maintainer can see the report.

Please include what you did, what you expected and what happened, the app version, and your Windows version.
Do **not** attach raw Sunshine logs (see below); the app's *diagnostic report* already redacts them.

This is a hobby project maintained by one person, so there is no guaranteed response time. Reports are read
and answered as soon as possible, and a confirmed problem is fixed in a pull request before it is disclosed.

## What is in scope

Game Streaming Helper runs on your PC with your user's rights and changes system settings, so these are the areas
where a vulnerability matters most:

- **The local channel** (named pipe `GameStreamingHelper.v1`) that the Sunshine Prep Command uses to start and end
  a session. Its access is limited to the interactive user, `SYSTEM` and Administrators, and messages are
  size-limited. Anything that lets another account send commands through it, or crash the app, is in scope.
- **Closing processes** (the launcher module). The app only closes process names the user wrote in the
  settings, and only ones that were opened during the session. Anything that makes it close something else
  is in scope.
- **Files the app writes**: the session snapshot and `settings.json` in `%LOCALAPPDATA%\GameStreamingHelper`.
  Anything that lets one user tamper with another's, or that makes a restore apply attacker-chosen values,
  is in scope.
- **The RTSS profile permission** (ADR 0012). To set an FPS cap without running as administrator, the app
  can ask Windows (UAC, once) to run `icacls` and give your account read and write on RTSS's
  `Profiles\Global` file only. Anything that makes that grant reach another file or folder, or run
  something else elevated, is in scope. Known and accepted: any program running as you can then edit
  RTSS's global profile.
- **Opening RTSS from the overlay** (ADR 0015, addendum E27). The app only runs the scheduled task RTSS
  itself registers with "Start with Windows", without arguments, and only when its program is the installed
  `RTSS.exe`. The app creates and changes no task.
- **Closing games that run as administrator** (ADR 0017). The app reads the task's program before using it and never starts a task that does not run the current protected copy; allowing or removing also deletes what the app left under its old name, by fixed names only: the task "SunshineHelper Close Elevated Game" and the app's own files in `%ProgramFiles%\SunshineHelper`, after locking that folder to administrators, never through a link, and none of those files when the app itself was unzipped there (section 10). Off until the user clicks "Allow" on the General
  screen (UAC, once): the auxiliary `GameStreamingHelper.Elevated.exe` (a program apart from the one Sunshine runs, ADR 0061; `SunshineHelper.Elevated.exe` up to `v0.2.0-rc.1`) is copied to `%ProgramFiles%\GameStreamingHelper`
  and a scheduled task "GameStreamingHelper Close Elevated Game" runs it with the user's highest privileges, on
  demand only. In that elevated mode it closes, ends, pauses or unpauses one process, and only one that is
  elevated, belongs to the same user and session, has a visible window and descends from a `sunshine.exe`
  running as `SYSTEM` or elevated. A program in between may have ended already, as when Playnite opens itself
  again after its automatic backup: it counts only while Windows still tells who started it and when. Its one other operation, `focus`, brings the app's own overlay to the
  front when an elevated game keeps the app from doing it: the target must be a process whose file is named
  `GameStreamingHelper` or `SunshineHelper` (the app's old name), not elevated and not critical, of the same user and session, with exactly one visible,
  enabled, always-on-top window, and the only input it sends is one press of an unassigned key (`0xE8`) to
  whatever window is in front. `suspend-focus` is those two in one run: it pauses the game under the rules
  above and then does `focus` on the app, after checking both; it reaches nothing more. It writes nothing and
  reads no settings. Anything that makes it act on another process or window, send other input, run other
  code elevated, or that lets the installed copy be replaced without administrator, is in scope. Known and
  accepted: any program running as you can start the task and close or pause such a game, and can keep that
  possible for longer by holding open a program in between that ended; it can also take
  one of those two names (any folder) and use `focus` to take the keyboard focus away from the window in
  front, even an elevated one (an administrator console, Task Manager, a game), so that it reads what you
  type next; and it can change the
  auxiliary next to the app before you click "Allow" or "Update" (as with any program you approve in UAC;
  code signing is on the backlog).
- **Installing Sunshine, ViGEmBus and RTSS** (ADR 0017, section 11). Only when the user clicks, and through UAC: the auxiliary
  `GameStreamingHelper.Elevated.exe`, in its mode `install-programs`, receives only fixed names, never a path. The one version, size and
  SHA-256 of each file are part of the auxiliary. The downloaded file is in the user's own folder, so it is copied to a folder only
  administrators can write in, and the copy is what is checked and run, with a clean environment and temporary folder. The scheduled task
  above cannot reach this mode. Anything that makes it run another file, or run it without UAC, is in scope. Known and accepted: any
  program running as you can show you that same UAC prompt, and the worst it gets is an approved version installed, even over a newer one.
- **Changing the configuration of Sunshine** (ADR 0017, section 12). Only when the user clicks, and through UAC: the auxiliary, in its modes
  `set-up-sunshine` and `undo-sunshine`, receives fixed names and a fingerprint of the two files the user saw, never a path, a value or a
  command. It finds Sunshine by its Windows service, only inside Program Files, works out the change by itself, and writes only that:
  Sunshine's screen options off, the commands of the Trigger and of the gate, never as administrator, one application named Playnite that opens
  the gate, when there is none, one with a fixed name that opens the rescue mode by the same gate, and a few options with fixed values
  (video of an AMD card, virtual controller, level of the log). It may also give those two applications a picture, chosen by a fixed name; the
  auxiliary works out the path, always inside the app's own folder. The list used to undo is in a folder
  only administrators can write in. The scheduled task above cannot reach these modes. Anything that makes it write something else, elsewhere,
  or a command that runs as administrator, is in scope, also when undoing: a Trigger that once ran as administrator does not go back to it.
  Known and accepted: any program running as you can show you that same UAC prompt. Also accepted: Sunshine, running as `SYSTEM`, reads those
  pictures from a folder you can write in and sends them to paired devices, so a program that can already create symbolic links could make it send
  another file, only to a device you have paired.
- **Both at once, for the setup assistant** (ADR 0017, section 13). The mode `set-up-pc` of the auxiliary does the two items above, one after the
  other, with a single UAC prompt: the same fixed names, the same refusals. On a PC without Sunshine there are no files to have seen, and it says so;
  the auxiliary then only changes the Sunshine it has just installed itself, never one that was there before. The scheduled task cannot reach it.
- **The diagnostic report**, which must never leak IPs, MAC addresses, Sunshine keys or the Windows user name.

Out of scope: vulnerabilities in Sunshine, Moonlight, RTSS or Windows themselves (report those to their own
projects), and anything that needs an attacker who already has administrator rights on the PC.

## Sunshine logs contain secrets

Sunshine logs include `rikey`, `uniqueid`, IP addresses and MAC addresses. Never paste them raw into an issue,
a pull request or a test fixture. Replace those values with markers first (`<REDACTED>`, `192.0.2.x`), or use
the app's diagnostic report, which does it for you. Still read the file before sharing it.

---

## Português

### Versões com suporte

Só a versão estável mais recente tem suporte (hoje, a `v0.1.0`).

### Como relatar uma vulnerabilidade

**Não abra uma issue pública para um problema de segurança.**

Use o relato privado do GitHub: na aba **Security** deste repositório, escolha **Report a vulnerability** e
descreva o que encontrou. Só o mantenedor vê o relato.

Informe o que você fez, o que esperava e o que aconteceu, a versão do app e a versão do Windows. **Não anexe**
logs do Sunshine sem tratar (veja abaixo); o *relatório de diagnóstico* do app já os redige.

É um projeto pessoal mantido por uma pessoa, então não há prazo garantido. Os relatos são lidos e respondidos
o quanto antes, e um problema confirmado é corrigido em um pull request antes de ser divulgado.

### O que está no escopo

O Game Streaming Helper roda no seu PC, com os direitos do seu usuário, e muda configurações do sistema. Por isso
importam principalmente:

- **O canal local** (named pipe `GameStreamingHelper.v1`) que o Prep Command do Sunshine usa para iniciar e
  encerrar a sessão. O acesso é limitado ao usuário interativo, a `SYSTEM` e a Administradores, e as mensagens
  têm tamanho máximo. Qualquer forma de outra conta mandar comandos por ele, ou derrubar o app, está no escopo.
- **Fechamento de processos** (módulo do launcher). O app só fecha nomes que o usuário escreveu nas
  configurações, e só processos que abriram durante a sessão. Qualquer forma de fechar outra coisa está no
  escopo.
- **Arquivos que o app grava**: o snapshot da sessão e o `settings.json` em
  `%LOCALAPPDATA%\GameStreamingHelper`. Qualquer forma de um usuário alterar os de outro, ou de fazer a restauração
  aplicar valores escolhidos por um atacante, está no escopo.
- **A permissão no perfil do RTSS** (ADR 0012). Para limitar o FPS sem rodar como administrador, o app
  pode pedir ao Windows (UAC, uma vez) que rode o `icacls` e dê à sua conta leitura e escrita **só** no
  arquivo `Profiles\Global` do RTSS. Qualquer forma de essa permissão chegar a outro arquivo ou pasta,
  ou de rodar outra coisa como administrador, está no escopo. Conhecido e aceito: qualquer programa
  rodando como você passa a poder alterar o perfil global do RTSS.
- **Abrir o RTSS pelo overlay** (ADR 0015, adendo E27). O app só executa a tarefa agendada que o próprio RTSS
  cria com "Start with Windows", sem argumentos, e só quando o programa dela é o `RTSS.exe` instalado. O app
  não cria nem muda tarefa.
- **Fechar jogos que rodam como administrador** (ADR 0017). O app lê qual programa a tarefa roda antes de usá-la e nunca dispara uma que não aponte para a cópia protegida atual; permitir ou remover também apaga o que o app deixou com o nome antigo, só por nomes fixos: a tarefa "SunshineHelper Close Elevated Game" e os arquivos do próprio app em `%ProgramFiles%\SunshineHelper`, depois de trancar essa pasta para administradores, nunca através de um link, e nenhum deles se o próprio app foi descompactado ali (seção 10). Desligado até o usuário clicar em "Permitir" na
  tela Geral (UAC, uma vez): o auxiliar `GameStreamingHelper.Elevated.exe` (um programa separado do que o Sunshine executa, ADR 0061; `SunshineHelper.Elevated.exe` até a `v0.2.0-rc.1`) é copiado para
  `%ProgramFiles%\GameStreamingHelper` e uma tarefa agendada "GameStreamingHelper Close Elevated Game" o roda com os
  privilégios mais altos do usuário, só sob demanda. Nesse modo elevado ele fecha, encerra, pausa ou solta um
  processo, e só um que esteja elevado, seja do mesmo usuário e sessão, tenha janela visível e descenda de um
  `sunshine.exe` rodando como `SYSTEM` ou elevado. Um programa do meio do caminho pode já ter saído, como quando o
  Playnite se abre de novo depois da cópia de segurança automática dele: só vale enquanto o Windows ainda diz quem o
  abriu e quando. A única outra operação, `focus`, traz o overlay do próprio
  app para a frente quando um jogo elevado impede o app de fazer isso: o alvo tem de ser um processo cujo
  arquivo se chama `GameStreamingHelper` ou `SunshineHelper` (o nome antigo do app), sem administrador e não crítico, do mesmo usuário e sessão, com
  exatamente uma janela visível, habilitada e "sempre por cima", e a única entrada que ele envia é um toque
  numa tecla sem uso (`0xE8`) para a janela que estiver na frente. `suspend-focus` são as duas numa rodada só:
  pausa o jogo pelas regras acima e depois faz o `focus` no app, após conferir os dois; não alcança nada a mais.
  Não grava nada nem lê configurações. Qualquer forma de fazê-lo agir em outro processo ou janela, enviar outra entrada, rodar
  outro código como administrador, ou de trocar a cópia instalada sem administrador, está no escopo.
  Conhecido e aceito: qualquer programa rodando como você pode disparar a tarefa e fechar ou pausar um jogo
  assim, e pode fazer isso valer por mais tempo mantendo aberto um programa do meio do caminho que já saiu;
  pode também usar um desses dois nomes (em qualquer pasta) e usar `focus` para tirar o foco do
  teclado da janela da frente, mesmo de uma elevada (um console de administrador, o Gerenciador de Tarefas, um
  jogo), e assim ler o que você digitar em seguida; e pode trocar o auxiliar ao lado do app antes de você clicar em "Permitir" ou
  "Atualizar" (como qualquer programa que você aprova no UAC; a assinatura de código está no backlog).
- **Instalar Sunshine, ViGEmBus e RTSS** (ADR 0017, seção 11). Só quando o usuário clica, e pelo UAC: o auxiliar
  `GameStreamingHelper.Elevated.exe`, no modo `install-programs`, recebe só nomes fixos, nunca um caminho. A única versão, o tamanho e o
  SHA-256 de cada arquivo fazem parte do auxiliar. O arquivo baixado está na pasta do próprio usuário; por isso ele é copiado para uma
  pasta onde só administradores gravam, e é a cópia que é conferida e roda, com variáveis e pasta temporária limpas. A tarefa agendada
  acima não alcança este modo. Qualquer forma de fazê-lo rodar outro arquivo, ou rodar sem o UAC, está no escopo. Conhecido e aceito:
  qualquer programa rodando como você pode mostrar esse mesmo aviso do UAC, e o pior que consegue é instalar uma versão aprovada, até
  por cima de uma mais nova.
- **Mudar a configuração do Sunshine** (ADR 0017, seção 12). Só quando o usuário clica, e pelo UAC: o auxiliar, nos modos `set-up-sunshine` e
  `undo-sunshine`, recebe nomes fixos e a impressão dos dois arquivos que o usuário viu, nunca um caminho, um valor ou um comando. Ele acha o
  Sunshine pelo serviço do Windows, só dentro de Program Files, calcula a mudança sozinho e grava só ela: as opções de tela do Sunshine
  desligadas, os comandos do Trigger e do porteiro, nunca como administrador, um aplicativo chamado Playnite que abre o porteiro, quando não há nenhum, e algumas
  opções com valores fixos (vídeo de placa AMD, controle virtual, nível do log). Também pode dar uma imagem a esses aplicativos, escolhida por um nome
  fixo; o caminho quem calcula é o auxiliar, sempre dentro da pasta do app. A lista usada para desfazer fica numa pasta onde só administradores gravam. A tarefa agendada acima não alcança estes modos. Qualquer forma de fazê-lo gravar outra coisa, em outro lugar, ou um
  comando que rode como administrador, está no escopo, também ao desfazer: um Trigger que rodava como administrador não volta a rodar assim.
  Conhecido e aceito: qualquer programa rodando como você pode mostrar esse mesmo aviso do UAC. Também aceito: o Sunshine, que roda como `SYSTEM`,
  lê essas imagens de uma pasta onde você grava e as envia aos aparelhos pareados; um programa que já consiga criar links simbólicos poderia fazê-lo
  enviar outro arquivo, só para um aparelho que você pareou.
- **Os dois de uma vez, para o assistente** (ADR 0017, seção 13). O modo `set-up-pc` do auxiliar faz os dois itens acima, um depois do outro, com um
  aviso só do UAC: os mesmos nomes fixos, as mesmas recusas. Num PC sem Sunshine não há arquivos que você pudesse ter visto, e o pedido diz isso; o
  auxiliar então só muda o Sunshine que ele mesmo acabou de instalar, nunca um que já estava lá. A tarefa agendada não alcança este modo.
- **O relatório de diagnóstico**, que nunca pode vazar IPs, MACs, chaves do Sunshine nem o nome de usuário do
  Windows.

Fora do escopo: vulnerabilidades do Sunshine, do Moonlight, do RTSS ou do próprio Windows (relate aos
respectivos projetos) e qualquer coisa que exija um atacante que já tenha direitos de administrador no PC.

### Logs do Sunshine têm segredos

Os logs do Sunshine incluem `rikey`, `uniqueid`, endereços IP e MAC. Nunca cole esses logs crus em issue, pull
request ou fixture de teste. Troque esses valores por marcadores antes (`<REDACTED>`, `192.0.2.x`) ou use o
relatório de diagnóstico do app, que faz isso. Mesmo assim, leia o arquivo antes de compartilhar.
