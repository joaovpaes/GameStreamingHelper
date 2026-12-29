# S5 · instalador: Velopack × Trigger, e o `.msi` do Sunshine (2026-12-28)

Spike descartável no PC do autor. Decisão que saiu daqui: ADR 0028. Nenhum código do app mudou.

**Como foi medido:** Velopack 1.2.161 (estável) com um programa de mentira (`GshSpikeS5`), instalado, atualizado e desinstalado neste PC; o código do
Velopack e do Sunshine lido na mesma versão; o `.msi` do Sunshine 2026.914 aberto só para leitura. Cada caso rodou **uma vez**, salvo quando dito.
Scripts e saídas: `briefings/provas-s5-2026-12-28` (fora do git).

## Velopack: o que ele faz com a pasta dele

Ele instala em `%LOCALAPPDATA%\<nome do pacote>`: o programa fica em `current\`, trocada inteira a cada atualização.

| Caso | Resultado |
|---|---|
| Instalar numa pasta que já tem arquivos (modo silencioso) | **Apagou tudo**, `settings.json` e registros, sem avisar |
| Atualizar com um programa rodando em `current\` | **Encerrado à força** |
| Atualizar com um programa rodando em outra subpasta da mesma raiz | **Encerrado à força** |
| Atualizar com um programa rodando em pasta de fora | Continuou vivo; o arquivo nunca sumiu |
| Arquivo em `current\` durante a troca | Sumiu 1 vez, por 0,8 ms; atualização inteira em 0,8 s |
| Só abrir o app com uma atualização já baixada (ajuste de fábrica) | **Atualizou sozinho** e encerrou o que rodava em `current\` |
| Outro programa com `current\` como pasta de trabalho | Desistiu em 10 s e a versão antiga ficou inteira |
| Desinstalar | Apagou a raiz inteira, com o `settings.json` posto nela; a pasta de fora ficou |

**O que isso quer dizer para nós**
- A pasta de dados é `%LOCALAPPDATA%\GameStreamingHelper`. Um pacote com esse nome apagaria os perfis de quem usa a `v0.2.0` em zip, já na instalação.
- O porteiro (`LaunchWait`) roda durante a transmissão inteira, e o Sunshine a encerra quando ele acaba. Dentro da raiz do Velopack, uma atualização
  derrubaria a transmissão.
- Se o Trigger falta, o Sunshine não abre a transmissão (`process.cpp`, retorno -1). Apontar para `current\` deixaria o Sunshine quebrado depois de desinstalar.
- O guia sugere, como opcional, um comando do Sunshine que abre o app no começo da transmissão. Com o ajuste de fábrica, a atualização entraria nessa hora.

## O "Trigger protegido" não existia

O plano (E4, D6) supunha o Trigger em `Program Files`. Hoje só o auxiliar de administrador fica lá (ADR 0061); o Sunshine aponta para a pasta do zip.
Trocar o arquivo numa pasta fixa do usuário:

| Caso | Resultado |
|---|---|
| Trocar o programa parado, 200 vezes | O arquivo nunca sumiu; 20 trocas falharam na primeira tentativa (causa não investigada): precisa tentar de novo |
| Trocar por cima do programa rodando | Recusado pelo Windows (erro 5) |
| Renomear o que está rodando e pôr o novo no lugar | Funciona; o que rodava continua; o nome sumiu por 2,2 ms |

## Tamanho (só o app, sem Trigger, porteiro, auxiliar e extensão)

| Publicação | Pacote inteiro | Atualização `v0.2.0` → `main` bd033a8f | Instalador |
|---|---|---|---|
| Arquivo único (a de hoje) | 75,3 MB | **0,48 MB** | 82,8 MB |
| Arquivos soltos | 79,3 MB | 0,55 MB | 86,8 MB |

O arquivo único fica. O zip inteiro da `v0.2.0` tem 75,6 MB. Uma versão nova do .NET deve pesar mais que isso na atualização (não medido).

O empacotador recusa um app que não chame a biblioteca dele no começo do programa: trava útil para a CI.

## Sunshine: o `.msi` e o winget

| Pergunta | Resposta |
|---|---|
| O ID do winget mudou? | Não: `LizardByte.Sunshine`, com a estável 2026.914.233613. O repositório novo (`SunshineStream/Sunshine`) atende pelo endereço antigo |
| O arquivo é o oficial? | Sim: SHA-256 igual no winget, no GitHub e no arquivo baixado (`1d7fed8b…7e0ccf`); assinatura válida |
| Instala em silêncio? | Sim, como administrador; em silêncio não abre janela nem a página de ajuda |
| A atualização mantém a configuração? | Pela leitura, sim: `config\` não está na lista de arquivos do `.msi`, e o script só move o que falta |
| E a transmissão em curso? | **Cai:** a atualização remove a versão antiga, com parada do serviço, e instala a nova |
| Avisa se algo deu errado? | Nem sempre: a falha do script de configuração (serviço, firewall) é ignorada. É preciso conferir o serviço depois |
| Impede voltar de versão? | Não: ele aceita instalar por cima de uma mais nova. Quem compara é o assistente |
| Traz o ViGEmBus? | **Não**, desde a 2026.516. O assistente precisa instalar (CT2) |
| E quem tem o instalador antigo (`.exe`, até 2025.924)? | O `.msi` só reconhece outro `.msi`. Podem ficar duas entradas em "Aplicativos", e remover a antiga pode levar os arquivos da nova. **Provar no T-PCL** |

**winget e administrador:** o `winget.exe` fica numa pasta em que o usuário grava, então o lado elevado não deve executá-lo (P4). O caminho seguro é baixar
do release oficial, conferir o SHA-256 da lista aprovada e chamar o `msiexec` do Windows (NB9), tudo em um UAC.

## Não testado
- PC limpo: este não tem o Windows Sandbox (fica no T-PCL). Aviso do SmartScreen: precisa de arquivo baixado da internet.
- Instalar ou atualizar o Sunshine de verdade: mexeria no do João.
- Instalação do Velopack em `Program Files`: só lida no código (pede administrador a cada atualização).
- Atualizar pelo GitHub: o teste usou uma pasta local.
- Assinatura (SS2): depende da inscrição na SignPath (SS0).
- Antivírus: nenhum alerta 1116 ou 1117 neste PC durante os testes, com programas de mentira. Não vale como prova para o app.
