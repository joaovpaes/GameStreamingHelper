# Instalar e primeiros passos

Reserve uns 15 minutos. Isto é feito uma vez só, no PC.

## Do que você precisa

- **Windows 11** (64 bits), atualizado. Windows 10 e PCs com processador Arm não são suportados.
- **[Sunshine](https://github.com/SunshineStream/Sunshine/releases)** já funcionando com o **[Moonlight](https://moonlight-stream.org)** no seu
  aparelho. Se você nunca transmitiu, comece por aí: é mais fácil achar um problema de cada vez.
- **[Playnite](https://playnite.link)**, o programa que mostra seus jogos como num console. Abra-o uma vez no PC e responda às primeiras perguntas.
- **[ViGEmBus](https://github.com/nefarius/ViGEmBus/releases)** 1.22, que cria o controle virtual.
- **[RTSS](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/)** 7.3.7 ou mais novo, só se você quiser limitar o FPS.

Valem os requisitos de hardware do próprio Sunshine, e o recomendado é cabo ou Wi-Fi de 5 GHz. A tabela completa está no
[README](../../README.md#pré-requisitos).

## Passo 1: baixe o app

1. Abra a [página Releases](https://github.com/joaovpaes/GameStreamingHelper/releases) e escolha a versão marcada como **Latest**.
2. Em **Assets**, baixe o arquivo `.zip`.
3. Descompacte **tudo** numa pasta sua, como `C:\Programas\GameStreamingHelper`, e abra o `GameStreamingHelper.exe`.

Deu certo se o ícone do app aparece perto do relógio.

**O Windows mostrou "O Windows protegeu o computador"?** O app ainda não é assinado, e por isso o Windows não o conhece. Se você confia no lugar de
onde baixou, clique em **Mais informações** e depois em **Executar assim mesmo**.

**A partir da 0.3 há também um instalador:** o arquivo que termina em `Setup.exe`. Ele não pede administrador, cria o atalho no menu Iniciar e
aparece em **Aplicativos instalados**, no Windows.

## Passo 2: configure o app

Na tela **Geral**:

1. Ligue **Iniciar com o Windows**. O app precisa estar aberto **antes** da transmissão; fechado, ela começa sem perfil.
2. Em **Arquivo de log do Sunshine**, clique em **Procurar...** e escolha o `sunshine.log`. Ele costuma ficar em
   `C:\Program Files\Sunshine\config`.
3. Em **Extensão do Playnite**, clique em **Instalar** e reinicie o Playnite. Com ela, o app sabe qual jogo está aberto.

Deu certo se o **Painel** diz **Leitor do log ativo.**

## Passo 3: configure o Sunshine

**A partir da 0.3, o assistente faz este passo por você:** vá para [O assistente](#o-assistente-a-partir-da-03). À mão, abra a página do Sunshine no
PC (`https://localhost:47990`) e:

1. Em **Configuration** › **General**, ponha o nível de log em **Debug**.
2. Em **Configuration** › **Input**, escolha o controle **Xbox 360** e o driver **ViGEmBus**. O overlay só lê esse tipo de controle. Salve e
   aplique.
3. Em **Applications**, edite o aplicativo que abre o Playnite, ou crie um. Troque `C:\Programas\GameStreamingHelper` pela sua pasta e
   `SEU_USUARIO` pelo seu nome de usuário do Windows:

| Campo | O que escrever |
|---|---|
| **Command** | `"C:\Programas\GameStreamingHelper\GameStreamingHelper.LaunchWait.exe" "C:\Users\SEU_USUARIO\AppData\Local\Playnite\Playnite.FullscreenApp.exe"` |
| **Command Preparations**, **Do** | `"C:\Programas\GameStreamingHelper\GameStreamingHelper.Trigger.exe" start` |
| **Command Preparations**, **Undo** | `"C:\Programas\GameStreamingHelper\GameStreamingHelper.Trigger.exe" end` |

Ponha esses comandos só no aplicativo que abre o Playnite. O primeiro abre o Playnite e encerra a transmissão quando você o fecha; sem ele,
**Encerrar sessão**, **Modo desktop** e esconder o mouse e a barra de tarefas não funcionam.

## Passo 4: crie o primeiro perfil

1. Na tela **Perfis**, clique em **Novo perfil** e dê um nome, como "TV".
2. Em **Aparelhos**, escreva o nome do aparelho como o Moonlight o mostra ao Sunshine. Não sabe? Deixe vazio e ligue **Perfil padrão**: ele vale
   quando nenhum nome bate.
3. Em **Resolução**, **HDR** e **Limite de FPS**, escolha o que o PC deve fazer. **Seguir o cliente** usa o que o Moonlight pede, **Fixar** é sempre o
   mesmo valor e **Não mexer** não muda nada.
4. Clique em **Salvar**.

Se aparecer um aviso sobre o RTSS, clique em **Reparar** e aceite o aviso do Windows. É uma vez só.

## Passo 5: faça a primeira transmissão

1. No aparelho, abra o Moonlight e escolha o aplicativo do Playnite.
2. Espere a tela do app sair. O Playnite deve aparecer em tela cheia, na resolução do perfil.
3. Segure **L3 + R3** (aperte os dois analógicos) por 3 segundos. O overlay abre na direita.
4. Na aba **Início**, escolha **Encerrar sessão**.

Deu certo se o PC volta à resolução que tinha antes.

Antes de jogar para valer, prepare cada jogo uma vez, no PC: veja [Ajuste por jogo](../ajuste-por-jogo.md#recomendado-prepare-o-jogo-antes-de-transmitir).

## O assistente (a partir da 0.3)

O assistente confere o PC, instala o que falta e ajusta o Sunshine, com um único pedido de administrador. Nada muda antes de você ver.

1. Na tela **Geral**, em **Recursos em teste**, ligue **Conferir se o PC está pronto para transmitir**. A tela **Saúde** aparece no menu.
2. Abra **Saúde** e clique em **Rodar o assistente**.
3. Siga os passos e clique em **Aplicar**. O Windows pede permissão uma vez: escolha **Sim**.
4. Em **Verificar**, clique em **Testar**. A tela muda por 10 segundos e volta sozinha.

Para desfazer o que mudou no Sunshine, clique em **Desfazer** na linha do Sunshine, no assistente, ou no cartão **Configuração do Sunshine**, na tela
**Geral**.

## Desinstalar

1. Na tela **Geral**, desligue **Iniciar com o Windows** e clique em **Remover** na extensão do Playnite e na permissão para jogos que rodam como
   administrador, se você as usou. Se o app ajustou o Sunshine, clique em **Desfazer** no cartão **Configuração do Sunshine**.
2. Clique com o botão direito no ícone perto do relógio e escolha **Sair**.
3. No Sunshine, tire do aplicativo o que você pôs no passo 3 e recoloque em **Command** o caminho do Playnite.
4. Apague a pasta do app. Se você usou o instalador, desinstale pelo Windows, em **Aplicativos instalados**.
5. Para apagar também as configurações e os registros, apague a pasta `%LOCALAPPDATA%\GameStreamingHelper`.
