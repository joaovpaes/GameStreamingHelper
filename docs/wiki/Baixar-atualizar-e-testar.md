# Baixar, atualizar e testar

Que versão escolher, como trocar de versão e como ajudar a testar a próxima.

## Que versão escolher

| Versão | Nome no GitHub, por exemplo | Para quem |
|---|---|---|
| **Estável** | `v0.2.0`, marcada como **Latest** | Todo mundo. Ela passou nos testes |
| **Candidata** | `v0.2.0-rc.2`, marcada como **Pre-release** | Quem quer ajudar: ela vira a estável se nada quebrar |
| **Preview** (prévia) | `v0.2.0-preview.8`, marcada como **Pre-release** | Quem quer a novidade e aceita que algo falhe |

Todas ficam na [página Releases](https://github.com/joaovpaes/GameStreamingHelper/releases). As notas de cada versão dizem o que mudou e o que ainda não
funciona.

## Conferir o que baixou (opcional)

Cada versão vem com um arquivo `SHA256SUMS.txt`, com um código para cada download. No PowerShell, rode `Get-FileHash` seguido do caminho do arquivo. O
código tem de ser igual ao da lista.

## Atualizar

Faça sem transmissão no ar. Suas configurações e seus perfis ficam.

**Com o zip:**

1. Clique com o botão direito no ícone perto do relógio e escolha **Sair**.
2. Descompacte a versão nova por cima da pasta do app, substituindo tudo, e abra o `GameStreamingHelper.exe`.
3. Na tela **Geral**, se aparecer **Atualizar** ou **Reinstalar**, clique. Depois de atualizar a extensão do Playnite, reinicie o Playnite.

**Com o instalador (a partir da 0.3):** baixe e abra o `Setup.exe` da versão nova. Para ser avisado quando sair uma versão estável, ligue **Avisar quando
sair uma versão nova do app** na tela **Geral**, em **Recursos em teste**. O app só baixa e instala quando você clica.

### Vindo do nome antigo, SunshineHelper

SunshineHelper é o nome antigo deste app, usado até a `v0.2.0-rc.1`. Vir dele pede alguns passos a mais, uma vez só: eles estão nas
[notas da `v0.2.0`](../releases/v0.2.0.md#como-atualizar).

## Voltar à versão anterior

1. Feche o app: ícone perto do relógio, **Sair**.
2. Descompacte a versão antiga por cima da pasta do app e abra-a.
3. Na tela **Geral**, clique em **Atualizar** ou **Reinstalar**, se aparecerem.

Antes de atualizar, guarde uma cópia da pasta `%LOCALAPPDATA%\GameStreamingHelper`: uma versão mais antiga pode não ler as configurações salvas por uma
mais nova.

## Recursos em teste

Na tela **Geral**, **Recursos em teste** mostra o que é novo e ainda não terminou os testes. Cada um fica desligado até você ligar, e pode ser desligado
quando você quiser. Se a sua versão não tem nada em teste, o cartão não aparece.

## Ajudar a testar

Não é preciso saber programar. Jogue como sempre e conte o que aconteceu, de bom ou de ruim, numa
[issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose). O relato de um aparelho que o autor não tem vale muito. Os já testados estão
na [matriz de aparelhos](../matriz-dispositivos.md).
