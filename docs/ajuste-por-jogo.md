# Ajuste fino por jogo e por aparelho

> O Game Streaming Helper cuida do PC e da sessão de transmissão. **Ele não configura os seus jogos.** Cada jogo, cada PC,
> cada aparelho e cada configuração do Moonlight e do Sunshine são diferentes: espere configurar e testar cada
> combinação. Isso é uma decisão do projeto (ADR 0052), não um defeito a corrigir.

## Por que não é automático

O PC é muito configurável: cada jogo tem as suas opções (resolução, qualidade, geração de quadros, HDR, áudio) e cada
aparelho tem tela, rede e áudio diferentes. Automatizar o melhor ajuste por jogo e por aparelho exigiria um esforço de
engenharia que o projeto não vai assumir. Em vez disso, o Game Streaming Helper entrega os controles e este guia.

## O que o Game Streaming Helper faz por você

- Aplica o **perfil do aparelho** ao começar a transmissão (resolução, HDR e limite de FPS pelo RTSS) e
  **desfaz tudo no fim**.
- Deixa você **mudar ao vivo pelo controle** (overlay › Ajustes) e **salvar no perfil** (botão X).
- Congela o jogo, esconde o Windows nas transições e restaura o PC se algo falhar.

## O que fica com você

| Onde | O que ajustar |
|---|---|
| **No jogo** | Resolução, qualidade gráfica, geração de quadros e upscaler, HDR do jogo, dispositivo e canais de áudio |
| **No cliente (Moonlight)** | Resolução, taxa de quadros, taxa de transmissão (bitrate), codec de vídeo, HDR, som surround; as opções variam por cliente |
| **No Game Streaming Helper** | O perfil do aparelho: resolução, HDR, limite de FPS |
| **No Sunshine** | Só se a imagem ou o som não ficarem bons; veja a documentação oficial do Sunshine |

## Recomendado: prepare o jogo antes de transmitir

São boas práticas, não exigências: a transmissão funciona sem elas. Elas ajudam você a ver só o jogo, sem janelas do
Windows no meio. Faça uma vez por jogo, no PC, **antes** de transmitir:

1. **Instale o jogo direto na loja dele** (Steam, app Xbox e outras). Pelo Playnite também dá, mas ele costuma abrir a loja, e a
   instalação continua na janela dela.
2. **Abra o jogo pelo menos uma vez.** É na primeira vez que costumam aparecer login, termos de uso, instalação de componentes e pedidos
   de permissão do Windows.
3. **Ajuste o vídeo do jogo** nessa mesma hora: janela sem borda (abaixo). É o que dá a melhor experiência.
4. **Feche o jogo no PC** e abra-o de novo pelo Playnite, já na transmissão.

De vez em quando, confira também se as **lojas estão com a conta conectada** e os **jogos, atualizados**: uma loja que pede senha ou
atualiza na hora pode aparecer por cima.

**Apareceu uma janela do Windows ou da loja no meio da transmissão?** Não precisa ir até o PC: abra o overlay (L3 + R3) › **Problema** ›
**Modo desktop**, resolva e escolha "Voltar ao Playnite". Só não abra jogos por ali. Ele depende do porteiro
(`GameStreamingHelper.LaunchWait.exe`); veja [como usar](preview-como-usar.md#problema-consertar-sem-sair-da-transmissão).

### No jogo: janela sem borda

| Opção do jogo | Recomendado |
|---|---|
| Modo de tela | **Janela sem borda** (alguns jogos chamam de "tela cheia em janela" ou "borderless") |
| Frequência (Hz), se o jogo oferecer essa opção em janela sem borda | A **do monitor do PC**, não a do aparelho: para o aparelho, use o limite de FPS do perfil |

São ajustes comuns de otimização do próprio jogo, não uma exigência do Game Streaming Helper.

**E em tela cheia exclusiva?** O app também funciona: aplica o perfil e devolve o PC ao normal no fim. Só que, nesse modo, o
próprio jogo muda a resolução do monitor, e isso pode aparecer na transmissão:

- **Piscadas** quando a resolução muda: ao abrir ou fechar o jogo, ao sair dele por um instante ou ao mexer nas opções de vídeo.
  Varia muito de jogo para jogo.
- **Imagem na resolução do PC**, e não na do perfil, às vezes até o jogo fechar. Também pode acontecer se você trocar para janela
  sem borda no meio da transmissão. Na `v0.2.0`, a resolução do perfil só volta na transmissão seguinte; nas versões depois dela,
  volta quando o jogo fecha.
- **Overlay escondido:** o Windows pode não mostrá-lo por cima do jogo.

## Exemplo real (o setup do autor)

| | Jogando no PC | Transmitindo para a TV |
|---|---|---|
| Tela | Monitor QHD, 180 Hz, com HDR (normalmente desligado) | TV 75" 4K, 60 Hz, com VRR, Dolby Vision e Dolby Atmos; soundbar 3.1 com Dolby Atmos |
| Cliente | — | Moonlight no Xbox: resolução do cliente 4K 60 Hz, taxa de transmissão de cerca de 80 Mbps, HDR ligado (o app só suporta HDR10) e áudio surround 5.1 |
| Limite de FPS (RTSS) | 171 fps | 60 fps, aplicado pelo perfil do Game Streaming Helper |
| No jogo | Quase tudo no máximo, com geração de quadros quando existe | Resolução em 4K e geração de quadros desligada |
| Áudio | Fones de ouvido (às vezes caixas estéreo) | Soundbar, em surround 5.1 |

PC do autor: Core i5-14600KF, Radeon RX 9070 XT, 32 GB de RAM (2800 MT/s).

Por que ele faz assim:

- Limita a 60 fps pelo RTSS, em vez de trocar a frequência do monitor, para ter bom ritmo de quadros (frame pacing) na TV.
- Desliga a geração de quadros na transmissão: com o FPS limitado, o resultado fica ruim.
- A TV e a soundbar suportam mais (Dolby Vision e Atmos) do que o Moonlight no Xbox usa (HDR10 e 5.1): o limite está
  no cliente.

Isso é o que funcionou para esse conjunto. O seu pode pedir outros valores.

## Roteiro de ajuste (cerca de 10 minutos por aparelho)

1. **Anote o que o aparelho suporta:** resolução e Hz da tela, HDR (e qual), canais de áudio e rede (Wi-Fi 5 GHz ou cabo).
2. **No Game Streaming Helper**, confira o perfil do aparelho: resolução, HDR e limite de FPS. Regra prática do autor: limitar
   o FPS ao Hz da tela do aparelho.
3. **No Moonlight**, escolha resolução, taxa de quadros e taxa de transmissão que a rede aguente; ligue HDR e surround
   só se o aparelho suportar.
4. **Abra um jogo de teste.** No jogo, confira modo de tela (janela sem borda), resolução, qualidade, geração de quadros (com o FPS limitado ela costuma
   piorar: teste com ela desligada), HDR do jogo e áudio.
5. **Jogue 10 minutos** e observe imagem, fluidez, resposta dos comandos e som.
6. **Se algo ficar ruim, mude uma coisa de cada vez** e teste de novo (tabela abaixo).
7. **Anote o que deu certo** para esse aparelho e esse jogo: o Game Streaming Helper não guarda ajustes de jogo.

## Se algo não ficar bom

| Sintoma | Onde olhar primeiro |
|---|---|
| Imagem com blocos ou borrada | Taxa de transmissão e resolução no Moonlight; rede (cabo ou Wi-Fi 5 GHz) |
| Travadinhas, mesmo com FPS alto | Limite de FPS do perfil (igual ao Hz do aparelho); geração de quadros no jogo |
| Cores lavadas ou escuras | HDR do perfil e do jogo: os dois ligados ou os dois desligados |
| Sem som surround | Canais de áudio no jogo e no Moonlight |
| A imagem pisca quando o jogo abre, fecha ou muda a resolução | Modo de tela do jogo: janela sem borda, ajustada antes de transmitir |
| Aparece uma janela do Windows ou da loja | Abra o jogo uma vez fora da transmissão; na hora, overlay › Problema › Modo desktop |
| O jogo abre na tela errada | A tela principal do Windows (Configurações › Sistema › Tela): por enquanto, o app só age nela |

# Per-game and per-device tuning

> Game Streaming Helper looks after the PC and the streaming session. **It does not configure your games.** Every game, PC,
> client device, and Moonlight and Sunshine setup is different: expect to configure and test each combination. This is
> a project decision (ADR 0052), not a defect to fix.

## Why it is not automatic

A PC is highly configurable: each game has its own options (resolution, quality, frame generation, HDR, audio) and each
device has a different screen, network and audio. Automating the best settings per game and per device would take
engineering effort the project will not spend. Instead, Game Streaming Helper gives you the controls and this guide.

## What Game Streaming Helper does for you

- Applies the **device profile** when streaming starts (resolution, HDR and FPS cap through RTSS) and **undoes
  everything at the end**.
- Lets you **change settings live from the gamepad** (overlay › Settings) and **save them to the profile** (X button).
- Freezes the game, hides Windows during transitions, and restores the PC if something fails.

## What is up to you

| Where | What to adjust |
|---|---|
| **In the game** | Resolution, graphics quality, frame generation and upscaler, in-game HDR, audio device and channels |
| **In the client (Moonlight)** | Resolution, frame rate, bitrate, video codec, HDR, surround sound; options vary by client |
| **In Game Streaming Helper** | The device profile: resolution, HDR, FPS cap |
| **In Sunshine** | Only if image or sound are not good enough; see Sunshine's official documentation |

## Recommended: get the game ready before you stream

These are good practices, not requirements: streaming works without them. They help you see only the game, with no Windows
windows in between. Do this once per game, on the PC, **before** you stream:

1. **Install the game directly from its store** (Steam, Xbox app and others). You can also start from Playnite, but it usually opens
   the store, and the installation goes on in the store's window.
2. **Open the game at least once.** The first run is when sign-in, terms of use, component installs and Windows permission prompts
   usually show up.
3. **Set the game's video options** while you are there: borderless window (below). That gives the best experience.
4. **Close the game on the PC**, and open it again from Playnite once you are streaming.

From time to time, also check that the **stores are signed in** and the **games are up to date**: a store that asks for a password or
updates right then may show up on top.

**Did a window from Windows or a store show up during the stream?** No need to walk to the PC: open the overlay (L3 + R3) › **Problem** ›
**Desktop mode**, sort it out and choose "Back to Playnite". Just do not open games from there. It needs
`GameStreamingHelper.LaunchWait.exe` as the Sunshine app's command (see the [README](../README.md#setup-you-have-to-do)).

### In the game: borderless window

| Game option | Recommended |
|---|---|
| Display mode | **Borderless window** (some games call it "windowed full screen" or "borderless") |
| Refresh rate (Hz), if the game offers it in borderless window | The **PC monitor's**, not the device's: for the device, use the profile's FPS cap |

These are common optimization settings of the game itself, not something Game Streaming Helper requires.

**What about exclusive full screen?** The app works there too: it applies the profile and puts the PC back at the end. In that
mode, though, the game itself changes the monitor's resolution, and that can show on the stream:

- **Flicker** when the resolution changes: opening or closing the game, leaving it for a moment, or changing its video options.
  It varies a lot from game to game.
- **Picture at the PC's resolution** instead of the profile's, sometimes until the game closes. It can also happen if you switch
  to borderless window in the middle of a stream. In `v0.2.0`, the profile's resolution only comes back on the next stream; in
  later versions, it comes back when the game closes.
- **Hidden overlay:** Windows may not show it over the game.

## Real example (the author's setup)

| | Playing on the PC | Streaming to the TV |
|---|---|---|
| Screen | QHD monitor, 180 Hz, with HDR (usually off) | 75" 4K TV, 60 Hz, with VRR, Dolby Vision and Dolby Atmos; 3.1 soundbar with Dolby Atmos |
| Client | — | Moonlight on Xbox: client resolution 4K 60 Hz, bitrate of about 80 Mbps, HDR on (the app only supports HDR10) and 5.1 surround audio |
| FPS cap (RTSS) | 171 fps | 60 fps, applied by the Game Streaming Helper profile |
| In the game | Almost everything maxed, with frame generation when available | Resolution set to 4K and frame generation off |
| Audio | Headphones (sometimes stereo speakers) | Soundbar, 5.1 surround |

Author's PC: Core i5-14600KF, Radeon RX 9070 XT, 32 GB RAM (2800 MT/s).

Why the author does it this way:

- Caps at 60 fps through RTSS, instead of switching the monitor's refresh rate, for good frame pacing on the TV.
- Turns frame generation off while streaming: with the FPS capped, the result looks bad.
- The TV and soundbar support more (Dolby Vision and Atmos) than Moonlight on Xbox uses (HDR10 and 5.1): the limit is
  in the client.

This is what worked for that combination. Yours may need different values.

## Tuning routine (about 10 minutes per device)

1. **Write down what the device supports:** screen resolution and Hz, HDR (and which kind), audio channels and network
   (5 GHz Wi-Fi or wired).
2. **In Game Streaming Helper**, check the device profile: resolution, HDR and FPS cap. Author's rule of thumb: cap the FPS at
   the device screen's Hz.
3. **In Moonlight**, pick the resolution, frame rate and bitrate your network can handle; turn on HDR and surround only
   if the device supports them.
4. **Open a test game.** In the game, check display mode (borderless window), resolution, quality, frame generation (with a capped FPS it tends to look
   worse: try it off), in-game HDR and audio.
5. **Play for 10 minutes** and watch image, smoothness, input response and sound.
6. **If something looks bad, change one thing at a time** and test again (table below).
7. **Write down what worked** for that device and game: Game Streaming Helper does not store per-game settings.

## If something does not look right

| Symptom | Where to look first |
|---|---|
| Blocky or blurry image | Bitrate and resolution in Moonlight; network (wired or 5 GHz Wi-Fi) |
| Stutter even with high FPS | The profile's FPS cap (same as the device's Hz); frame generation in the game |
| Washed-out or dark colors | HDR in the profile and in the game: both on or both off |
| No surround sound | Audio channels in the game and in Moonlight |
| The picture flickers when the game opens, closes or changes resolution | The game's display mode: borderless window, set before streaming |
| A window from Windows or a store shows up | Open the game once outside the stream; right then, overlay › Problem › Desktop mode |
| The game opens on the wrong screen | The main display in Windows (Settings › System › Display): for now, the app only changes that one |
