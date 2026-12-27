# 0071. O app passa a se chamar Game Streaming Helper (GSH)

- Status: aceita (2026-12-27, pelo autor: troca completa, com logo e favicon novos)
- Data: 2026-12-27
- Pilares: P2 (estado anterior), P3 (nunca segurar a transmissão), P4 (privilégio mínimo), P5 (orquestrador), P9 (comunidade)
- Plano: NM1 a NM7 (`docs/plano/plano-troca-de-nome.md`); responde ao NB4
- Relacionados: 0002 (canal), 0017 e 0061 (administrador), 0022 (extensão), 0040 (degraus), 0047 (assinatura), 0060 (ícone), 0062 (porteiro)

## Contexto

O nome atual carrega o do Sunshine, que é de outro projeto (LizardByte). Não se achou regra publicada sobre o uso do nome (2026-12-27), e a lista oficial
de ferramentas aceita projetos de terceiros com ele. O autor decidiu trocar mesmo assim: quer o projeto livre para, no futuro, usar outra solução de
transmissão ou ganhar outras frentes.

**O que se conferiu antes (2026-12-27):**
- **Quase ninguém precisa migrar:** 1 estrela, nenhum fork, 2 ou 3 downloads por versão, nenhuma issue de fora. A inscrição na SignPath não foi enviada.
- **O nome não é só texto.** Ele está nos quatro programas, na pasta de dados, na tarefa agendada e na pasta de Arquivos de Programas, na entrada de
  iniciar com o Windows, na extensão do Playnite, no canal entre o Trigger e o app e nos três comandos que a pessoa colou no Sunshine.
- **A marca é um sol nascente** (ADR 0060): também lembra o Sunshine.
- **O nome está quase livre.** Nada com ele nas lojas de apps, no winget nem no NuGet. No GitHub há um projeto pessoal `game-streaming-helper`, sem estrelas,
  sem versão publicada e parado desde abril de 2025. A sigla é de outro programa: `gsh`, um terminal de linha de comando, com cerca de 400 estrelas.
- **Trocar só os arquivos falha em silêncio:** com o Trigger antigo ainda na pasta, o Sunshine o chama, ele não acha o app novo e a transmissão começa sem perfil.
  Se o Trigger antigo for apagado, o Sunshine não acha o comando de preparação e a transmissão pode nem abrir.

## Decisão

1. **Nomes.** Por extenso: **Game Streaming Helper**. Curto, onde não cabe: **GSH**. Em arquivos, pastas e código: `GameStreamingHelper`
   (`GameStreamingHelper.exe`, `.Trigger.exe`, `.Elevated.exe`, `.LaunchWait.exe`). A sigla só aparece na tela: nunca é nome de programa nem de
   comando, por causa do `gsh`. "Sunshine" continua no texto quando se fala do programa Sunshine.
2. **Troca completa, antes da `v0.2.0`.** Tudo o que a pessoa vê, tudo o que fica no PC, o código e o repositório. A `v0.2.0-rc.1` não vira estável; a
   próxima candidata é a `v0.2.0-rc.2`. É uma exceção à regra "na candidata só entram correções" (ADR 0040), e por isso o portão é refeito inteiro.
3. **Dados.** Na primeira abertura, antes de ler qualquer coisa, o app **copia** configurações, aparelhos, cópias de segurança e estado da pasta antiga para a
   nova. Só copia se a nova ainda não tem configurações. A pasta antiga fica, para dar para voltar à versão anterior.
   **Exceção (P2):** uma sessão pendente é **movida**, nunca copiada, para o PC ser devolvido uma vez só.
4. **Os dois nunca rodam juntos.** Com o app antigo aberto, o novo avisa para sair dele e não segue.
5. **Iniciar com o Windows:** a entrada antiga é trocada pela nova só se existir. Se a pessoa a desligou no Gerenciador de Tarefas, continua desligada.
6. **Administrador (adendo do ADR 0017 no NM3):** a permissão nova apaga, no mesmo aviso do Windows, a tarefa e a pasta antigas, por nomes fixos no
   programa. Elas nunca são lidas nem executadas. As listas protegidas passam a ter os nomes novos **e** os antigos.
7. **Extensão do Playnite:** Id novo. Instalar a nova remove a pasta da antiga, só se o `extension.yaml` dela tiver o Id antigo: as duas juntas avisariam
   cada jogo duas vezes.
8. **Sunshine:** o app não muda o Sunshine sozinho (P5). O Painel avisa quando os comandos ainda têm o nome antigo e mostra os três textos prontos para copiar.
9. **O passado não se reescreve:** notas publicadas, `docs/historico/`, registros e ADRs antigos ficam com o nome da época.
10. **Logo e favicon novos** (adendo do ADR 0060 no NM4): sai o sol, fica o bloco verde. O desenho novo vale para o programa, os quatro estados da bandeja,
    a barra lateral, a cortina, o README e um favicon (SVG e ICO) para a página do projeto.
11. **Outra solução de transmissão não entra aqui.** O Sunshine continua o único host; mudar isso pede ADR próprio (ADR 0041 e ADR 0065).

## Adendo (2026-12-27, NM4): como ficou na tela

- **Item 4:** com o app antigo aberto, o novo mostra uma notificação por 10 s, dizendo como sair do antigo, e fecha sem ler nem abrir nada.
- **Item 8:** o aviso cobre os quatro lugares do Sunshine que chamam comandos (preparações gerais, preparações, comando e comandos separados de cada
  aplicativo) e os três programas: Trigger, LaunchWait e o próprio app, que o guia ensina a abrir por um comando opcional. A lista mostra onde colar e o
  texto novo, com a pasta deste app. A bandeja avisa uma vez e fica no estado de atenção até a troca. O Trigger antigo que sumiu não vira aviso de antivírus.
- **Item 7:** a extensão antiga aparece como "Atualizar". Ela sai **antes** de a nova entrar; com o Playnite aberto, nada muda.
- **Nome no Windows:** notificações e Gerenciador de Tarefas mostram "Game Streaming Helper", com espaços.

## Alternativas consideradas

- **Manter o nome, com a frase "projeto independente":** a recomendação anterior; recusada pelo autor.
- **Publicar a `v0.2.0` com o nome antigo e trocar na 0.3:** adianta a estável, mas cria mais gente para migrar e faz a página nascer com o nome velho.
- **Trocar só o que aparece na tela:** barato, mas a pasta, os programas e a tarefa continuariam com o nome antigo; o vínculo não acaba.
- **Aceitar os dois nomes no canal por uma versão:** quem não trocasse os comandos do Sunshine não notaria nada. São dois caminhos para manter e testar, para
  quase ninguém; o aviso no Painel cobre.
- **Mover a pasta de dados inteira:** impede voltar à versão anterior.

## Consequências

- Todos os testes completos do portão são refeitos no AP4. O auxiliar muda, então pede nova prova e revisão de segurança.
- Os programas com nome novo são desconhecidos para o Windows: o SmartScreen avisa, e o Defender pode estranhar. Confere-se com os arquivos da CI antes de publicar.
- Quem atualiza tem três passos a mais, uma vez: comandos do Sunshine, extensão e permissão de administrador.
- O GitHub redireciona o endereço antigo do repositório enquanto ninguém criar outro com aquele nome na mesma conta.
- O nome é descritivo: não dá para impedir que outros usem um parecido.
