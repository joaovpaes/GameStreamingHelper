# Perfis e overlay

Um **perfil** diz como o PC deve ficar enquanto um aparelho está conectado. O **overlay** é o menu que você abre pelo controle, sem sair do sofá.

## Perfis

O app compara o nome do aparelho que conectou com os nomes de cada perfil. Nenhum bate? Vale o **Perfil padrão**.

| Campo | O que muda no PC |
|---|---|
| **Resolução** | A resolução do monitor principal |
| **HDR** | O HDR do Windows, ligado ou desligado |
| **Limite de FPS** | O limite de quadros por segundo, pelo RTSS |

Cada um tem as mesmas três escolhas: **Seguir o cliente** (o que o Moonlight pediu), um valor seu (**Fixar**; no HDR, **Ligar** ou **Desligar**) ou
**Não mexer**.

Para começar, use **Seguir o cliente** na resolução e um limite de FPS igual à frequência da tela do aparelho: 60 para uma TV de 60 Hz. O app nunca
muda a frequência do seu monitor.

Embaixo do limite de FPS, o app mostra quais limites ficam regulares no monitor do PC: os que dividem a frequência dele. Em um monitor de 180 Hz, são
45, 60, 90 e 180. Um limite de 120 pode tremer se o FreeSync ou o G-Sync estiver desligado no PC. É só uma dica: o app não muda o limite sozinho e
não sabe se o FreeSync ou o G-Sync está ligado. Mesmo com ele ligado, alguns jogos podem tremer.

### Resolução maior que a do monitor

O app só pede a resolução ao Windows: quem precisa oferecê-la é o driver da placa de vídeo. Na AMD, ligue o **Virtual Super Resolution** no AMD
Software. Na NVIDIA, escolha os fatores do **DSR** no Painel de Controle da NVIDIA. Se o driver recusar, a transmissão segue na resolução que estava.

### Quando o aparelho desconecta

De fábrica, o PC fica pronto e espera o aparelho voltar, com o mesmo perfil. Para ele voltar ao normal na hora, ligue **Restaurar o PC ao
desconectar** no perfil.

## Abrir o overlay

Durante a transmissão, segure **L3 + R3** (aperte os dois analógicos) por 3 segundos. O jogo fica congelado, imagem e som, enquanto o overlay está
aberto, por até 10 minutos.

| Botão | O que faz |
|---|---|
| Direcional | Move |
| **A** | Escolhe |
| **B** | Volta ou fecha |
| **LB** e **RB** | Trocam de aba |

Ele só lê o controle de Xbox 360 que o Sunshine cria com o ViGEmBus. Se o overlay não abre, olhe o **Painel**: ele diz o que falta.

## O que tem em cada aba

| Aba | Para quê |
|---|---|
| **Início** | **Voltar ao Playnite**, **Fechar o jogo** e **Encerrar sessão** |
| **Perfis** | Trocar de perfil na hora ou criar um para este aparelho |
| **Ajustes e recursos** | Resolução, HDR, limite de FPS, números do RTSS e o mouse |
| **Janelas** | Trazer uma janela à frente, fechá-la ou finalizar o programa |
| **Atalhos** | Enviar teclas ao jogo, como Alt + Tab |
| **Controle** | Mudar os botões que abrem o overlay e fecham o jogo |
| **Problema** | **Restaurar agora**, **Modo desktop** e **Gerar relatório** |

### Mudar algo só por agora

Em **Ajustes e recursos**, esquerda e direita mudam o valor e **A** aplica. Para guardar para as próximas transmissões, aperte **X** e confirme: só o
que você mudou vai para o perfil. Seja o que for que você mude aqui, no fim o PC volta a ser como era antes da transmissão.

### Encerrar a sessão

**Encerrar sessão** fecha o jogo e o Playnite e termina a transmissão, sem o menu do Moonlight. Salve o jogo antes. Se o jogo não fechar em
15 segundos, uma tela pergunta se é para encerrá-lo ou vê-lo.

## Fechar o jogo com um combo de botões

Vem desligado. Na tela **Geral**, ligue **Fechar o jogo com o controle**. Durante a transmissão, segure **View + Y** por 5 segundos: o app pede para o
jogo fechar, como clicar no X dele. Se ele não fechar, segure de novo em até 15 segundos para encerrá-lo. O que não foi salvo se perde.

Nunca são fechados assim: o Windows, o Sunshine, este app, o Playnite e tudo o que já estava aberto antes da transmissão.

### Jogos que rodam como administrador

O Windows não deixa um app comum fechá-los nem congelá-los. Na tela **Geral**, em **Jogos que rodam como administrador**, clique em **Permitir fechar
jogos de administrador** e aceite o aviso do Windows. É uma vez só, e **Remover** desfaz.

## Mudar os botões

- **Para todos os aparelhos:** no app, abra a tela **Controle** e clique em **Gravar**.
- **Para um aparelho:** na tela **Perfis**, clique em **Editar perfil** e abra **Controle**. Ajuda quando o controle do próprio aparelho já usa esses
  botões.
- **Do sofá:** use a aba **Controle** do overlay.

Os botões do combo também chegam ao jogo quando você os aperta. Se isso atrapalhar, experimente **LT + RT + View**.
