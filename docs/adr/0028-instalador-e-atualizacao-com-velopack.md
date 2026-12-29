# 0028. Instalador e atualização com Velopack

- Status: aceita (pelo autor, ao mesclar o S5: opção A)
- Data: 2026-12-28
- Marco: 0.3 (E4, T8, SS2)
- Pilares: P2, P3, P4, P8, P11
- Relacionados: 0027 (smart wizard), 0041 (critério de "fork que virou a linha principal"), 0047 (assinatura), 0051, 0061 (Trigger e auxiliar)

## Contexto

Hoje o app é distribuído em zip. Para outras pessoas instalarem, precisa de instalador e de atualização automática.

- O **Velopack** (MIT) passa no critério do ADR 0041. Ele não mostra telas: o assistente (ADR 0027) abre logo após instalar.
- O runtime do .NET 10 vai dentro do instalador (ADR 0051).
- O estudo S5 (`docs/plano/s5-resultado.md`) provou que o Velopack manda na pasta dele: ao instalar, apaga o que havia; ao atualizar, encerra à força todo
  programa que rode ali; ao desinstalar, apaga tudo.
- Três coisas nossas não podem passar por isso: os **dados** do usuário, o **Trigger** (sem ele o Sunshine não abre a transmissão) e o **porteiro** (se ele
  acaba, a transmissão acaba).
- O plano citava um "Trigger protegido em `Program Files`", que não existe: lá só fica o auxiliar de administrador (ADR 0061).

## Decisão

### 1. Três pastas, cada uma com um dono

| Pasta | O que tem | Quem mexe |
|---|---|---|
| `%LOCALAPPDATA%\GameStreamingHelperApp` | O app instalado | Só o Velopack |
| `%LOCALAPPDATA%\GameStreamingHelper` | Dados, como hoje | Só o app |
| `%LOCALAPPDATA%\GameStreamingHelper\bin` | Trigger e porteiro, para onde o Sunshine aponta | Só o app |

- O nome do pacote (`packId`) é `GameStreamingHelperApp` e **nunca** pode ser igual ao da pasta de dados: um teste na CI confere. Depois da primeira
  versão publicada ele não muda.
- O título que o usuário vê continua "Game Streaming Helper". O auxiliar de administrador continua em `Program Files`, sem mudança.

### 2. O app cuida da pasta fixa
- Ao abrir, sem transmissão no ar, compara os dois programas com os que vieram na versão e troca os diferentes, com nova tentativa se falhar.
- O porteiro em uso não é trocado por cima: fica para a próxima vez.
- Trigger antigo com app novo tem que funcionar. A mensagem entre eles leva a versão (ADR 0002), mas hoje o app recusa qualquer versão diferente da dele:
  quem subir esse número faz o app aceitar também a anterior, no mesmo PR.
- **Sem administrador nesses comandos:** a pasta é do usuário, então os comandos do Sunshine que apontam para ela ficam com "Run as elevated" desmarcado.
  O assistente grava assim, e o painel de saúde avisa quando encontrar marcado.

### 3. Atualizar só com o PC parado
- A atualização automática do Velopack ao abrir o app fica **desligada** (`SetAutoApplyOnStartup(false)`).
- Baixar pode ser em segundo plano, nunca durante a transmissão. Aplicar exige tudo isto: nenhuma transmissão, nenhum snapshot pendente, nenhum porteiro
  rodando.
- Se outro programa prender a pasta, a versão antiga continua e o app diz isso ao usuário.

### 4. Desinstalar não quebra o Sunshine
- O Velopack não deixa perguntar nada ao desinstalar. A pasta fixa e os dados ficam: a transmissão continua abrindo, porque o Trigger sai 0 sem o app.
- Antes de sair, o app devolve o PC se houver snapshot pendente e tira a entrada de iniciar com o Windows.
- Tirar os comandos do Sunshine (que pede administrador) é o Desfazer do assistente, oferecido no app antes de desinstalar (ADR 0027).

### 5. Pacote e canais
- Instalador por usuário (`Setup.exe`), sem administrador. O app segue publicado em arquivo único: a atualização medida tem 0,5 MB.
- Canais `preview` e `stable`, lidos dos Releases do GitHub. O app só consulta o endereço público e não envia dado nenhum do usuário (P11).
- O zip continua até a primeira estável com instalador.

### Divisão do E4 (um PR por parte)
1. **E4a:** pasta fixa do Trigger e do porteiro, ainda com o zip. Interruptor desligado na primeira preview.
2. **E4b:** Velopack no começo do programa e `Setup.exe` montado na CI, sem atualizar sozinho.
3. **E4c:** procurar, baixar e aplicar, com as travas da seção 3. O T8 (canal de preview) vem junto ou logo depois.
4. **E4d:** assinatura (SS2), quando a SignPath aprovar (SS0).

## Alternativas consideradas

- **B: Trigger e porteiro em `Program Files`.** Nenhum programa comum mexe neles, mas pede administrador a cada versão que mude um dos dois, aumenta o
  código elevado (que passaria a copiar arquivos de uma pasta do usuário) e repete o padrão que o Defender acusou (ADR 0061). O ganho é pequeno: sem "Run as
  elevated", esses programas rodam com a permissão comum do usuário.
- **Sunshine apontando para a pasta do Velopack:** uma atualização derruba a transmissão, e desinstalar o app impede o Sunshine de transmitir.
- **Velopack em `Program Files` (`.msi` para o PC inteiro):** administrador a cada atualização.
- **Mudar a pasta de dados e usar o nome dela no pacote:** migração de todos os usuários e da extensão do Playnite, sem ganho.
- **Só o zip:** sem atualização automática; quem não é técnico não instala.

## Consequências

- Atualizar o app não pede administrador nem toca no Sunshine.
- Um programa malicioso na conta do usuário poderia trocar o Trigger, como já pode com a pasta do zip. Sem "Run as elevated", ele não ganha nada que já não
  tenha. Por isso a regra da seção 2.
- Quem usa o zip precisa trocar o caminho no Sunshine uma vez; o assistente mostra o antes e depois (E52).
- `Setup.exe` sem assinatura mostra o aviso do SmartScreen até o SS2.
- Fica para provar: PC limpo (T-PCL), atualização pelo GitHub e assinatura.
