# Problemas e perguntas

Ache à esquerda o que você está vendo e comece pelo primeiro item à direita.

| O que você vê | Vá para |
|---|---|
| A tela não muda quando a transmissão começa | [A transmissão começa sem perfil](#a-transmissão-começa-sem-perfil) |
| L3 + R3 não faz nada | [O overlay não abre](#o-overlay-não-abre) |
| O jogo ou o Playnite travou e você está longe do PC | [Algo travou](#algo-travou-durante-a-transmissão) |
| O jogo roda, mas fica escondido atrás da tela de espera | [O jogo ficou escondido](#o-jogo-ficou-escondido-atrás-da-tela-de-espera) |
| A resolução, o HDR ou o limite de FPS não é o que você escolheu | [Parte do perfil não foi aplicada](#parte-do-perfil-não-foi-aplicada) |
| O jogo cai ou fecha quando o overlay abre | [O jogo não aceita ser congelado](#o-jogo-não-aceita-ser-congelado) |
| Imagem borrada, travadinhas ou cores erradas | [Ajuste por jogo](../ajuste-por-jogo.md#se-algo-não-ficar-bom) |
| O PC não voltou ao normal | [Se o PC desligar](Se-o-PC-desligar.md#algo-não-voltou) |

## Resolver um problema

### O app não abre

- **Nada acontece:** o `PresentationFramework.dll` precisa estar na mesma pasta do `GameStreamingHelper.exe`. Descompacte o arquivo inteiro de novo.
- **"O Windows protegeu o computador":** o app ainda não é assinado. Clique em **Mais informações** e **Executar assim mesmo**, se você confia na origem.
- **Ele diz que o SunshineHelper está aberto:** é o nome antigo deste app. Saia dele pelo ícone perto do relógio e tente de novo.

### A transmissão começa sem perfil

1. O app estava aberto antes da transmissão? Precisa estar. Ligue **Iniciar com o Windows** na tela **Geral**.
2. No Sunshine, o aplicativo que você escolheu no Moonlight tem os dois comandos do
   [passo 3 da instalação](Instalar-e-primeiros-passos.md#passo-3-configure-o-sunshine)? Sem eles, o app não sabe que a transmissão começou.
3. Abra a tela **Dispositivos**. Se o aparelho está lá com outro nome, ponha esse nome no perfil, ou crie um **Perfil padrão**.
4. **"O Trigger sumiu" no Painel:** o antivírus pode ter tirado o arquivo que o Sunshine abre. Se você confia no lugar de onde baixou o app, restaure-o pelo histórico do antivírus.

### O overlay não abre

1. É preciso haver uma transmissão no ar: fora dela, os botões não fazem nada.
2. Olhe o **Painel**. No Sunshine, em **Configuration** › **Input**, o controle tem de ser **Xbox 360** e o driver, **ViGEmBus**.
3. Segure os 3 segundos inteiros, com só esses dois botões apertados.
4. O jogo está em tela cheia exclusiva? O Windows pode esconder o overlay atrás dele. Mude o jogo para janela sem borda.
5. Sobre um jogo que roda como administrador, permita antes: veja
   [Jogos que rodam como administrador](Perfis-e-overlay.md#jogos-que-rodam-como-administrador).

### Algo travou durante a transmissão

Tente nesta ordem. Cada um é mais forte que o anterior:

1. Overlay › **Início** › **Fechar o jogo**. Se ele não fechar, escolha de novo em até 15 segundos.
2. Overlay › **Janelas**: aperte **Y** no programa travado para finalizá-lo.
3. Overlay › **Problema** › **Modo desktop**: mostra o Windows, para você responder a uma mensagem ou a um login. Não abra jogos por ali.
4. Overlay › **Problema** › **Restaurar agora**: devolve a resolução, o HDR e o limite de FPS sem encerrar a transmissão.
5. **A partir da 0.3, o modo resgate:** encerre a transmissão no Moonlight e abra **Resgate (Rescue)**, ao lado do Playnite. Funciona até com este app
   travado. Ponha-o no Moonlight antes de precisar: na tela **Geral**, no cartão **Configuração do Sunshine**, clique em **Aplicar**.

### O jogo ficou escondido atrás da tela de espera

Alguns jogos abrem por um programinha próprio, e o app acha que ele é o jogo. Outro sinal é o overlay não congelar o jogo. Diga ao Playnite qual é o jogo
de verdade:

1. No Playnite, no PC, clique com o botão direito no jogo › **Editar…** › **Ações**.
2. Na ação que abre o jogo, ponha **Modo de monitoramento** em **Nome do processo**.
3. Em **Localizando caminho**, escreva o nome do programa do jogo como no Gerenciador de Tarefas, sem `.exe`. Maiúsculas e minúsculas fazem diferença.
4. Salve e abra o jogo de novo.

Se a lista de ações está vazia, quem abre o jogo é a loja: conte para nós numa
[issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose).

### Parte do perfil não foi aplicada

O overlay e o **Painel** dizem qual parte foi e por quê.

- **Resolução:** o driver da placa de vídeo não a oferece. Escolha outra, ou veja
  [Resolução maior que a do monitor](Perfis-e-overlay.md#resolução-maior-que-a-do-monitor).
- **HDR:** o monitor do PC precisa ter. Se não tem, escolha **Não mexer** no perfil.
- **Limite de FPS:** o RTSS precisa estar aberto. Se a tela **Perfis** mostra **Reparar**, clique e aceite o aviso do Windows.

### O jogo não aceita ser congelado

Jogos online podem perder a conexão, e alguns com anticheat não deixam. Para deixar um jogo de fora:

1. Saia do app pelo ícone perto do relógio e abra `%LOCALAPPDATA%\GameStreamingHelper\settings.json` no Bloco de Notas.
2. Dentro de `"controller"` › `"overlay"`, escreva o nome do programa do jogo, sem `.exe`: `"pauseExceptions": ["MeuJogo"]`.
3. Salve e abra o app. Deu certo se a tela **Controle** mostra "1 jogo" em **Exceções**.

Um jogo que não é congelado pode continuar recebendo os botões com o overlay aberto.

## Relatar um problema

1. Na tela **Log**, clique em **Gerar relatório**. Do sofá: overlay › **Problema** › **Gerar relatório**.
2. Abra o arquivo e **leia antes de enviar**. O app oculta chaves, senhas, endereços e o seu nome de usuário do Windows, mas não os nomes de aparelhos,
   jogos e programas. Nada é enviado sozinho.
3. Abra uma [issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose), conte o que você fez e o que aconteceu, e anexe o arquivo.

## Perguntas frequentes

### Ele substitui o Sunshine ou o Moonlight?

Não. Quem transmite continua sendo o Sunshine, e quem recebe, o Moonlight. O app só cuida do PC em volta deles.

### Funciona com o Apollo, o Vibepollo ou outras versões do Sunshine?

Ele é feito e testado só com o Sunshine oficial.

### Preciso usar o Playnite?

Sim, para ter tudo. É o único launcher com que o app trabalha. Os jogos da Steam, do Xbox e de outras lojas aparecem dentro dele.

### Com que aparelhos funciona?

Com qualquer um que rode o Moonlight. O overlay precisa de um controle ligado ao aparelho.

### Ele configura os meus jogos?

Não. Isso é com você, e a página [Ajuste por jogo](../ajuste-por-jogo.md) ajuda.

### Posso usar mais de um monitor?

Pode ter, mas o app só cuida do principal.

### Ele envia meus dados para algum lugar?

Não. Não há telemetria. O app instalado pelo `Setup.exe` consulta a página do projeto no GitHub uma vez por dia, só para saber se
saiu uma versão nova, sem mandar nada sobre você ou o PC. Fora isso, ele só usa a internet quando você pede para baixar um programa.

### Por que o Windows avisa sobre o app?

Porque ele ainda não é assinado. O código é aberto, e você pode
[conferir o que baixou](Baixar-atualizar-e-testar.md#conferir-o-que-baixou-opcional).
