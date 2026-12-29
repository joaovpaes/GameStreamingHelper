---
name: sh-revisao-elevado
description: Checklist de segurança da tarefa elevada e do setup elevado do Game Streaming Helper (modo elevated-close do auxiliar, instalar/remover pelo UAC, permissão do perfil global do RTSS). Use ao planejar, escrever ou revisar qualquer código que rode como administrador, que chame a tarefa agendada, que mude permissões de arquivo ou que decida sobre qual processo agir.
---

# Revisão de código elevado · Game Streaming Helper

Base: ADR 0012, ADR 0017 e adendos (incluindo `focus` e o `suspend`/`resume` do ADR 0019). Releia o ADR antes de mudar.
Planejar e revisar: **Opus · esforço médio**. PR que mexe aqui pede revisão de segurança antes de mesclar e, se mudar o
alcance, `SECURITY.md` e ADR (ou adendo) no mesmo PR.

**Premissa:** qualquer programa rodando como o usuário pode disparar a tarefa e controlar os argumentos. O lado elevado
não confia em nada que recebe e, na dúvida, **recusa**.

## Privilégio mínimo (P4)
- [ ] O app continua sem administrador; só ações pontuais são elevadas; no máximo um UAC por ação
- [ ] Nada novo elevado quando uma permissão estreita resolve (ADR 0012: `(R,W)` só no arquivo `Profiles\Global`, pelo
      SID, via `icacls.exe` de `System32`; nunca na pasta do RTSS)
- [ ] Linha de comando elevada só montada com caminho absoluto validado, sem aspas, e SID só com `S`, dígitos e hífens

## Lista fixa de operações
- [ ] A tarefa só alcança `elevated-close` com `close`, `kill`, `suspend`, `resume`, `focus` e `suspend-focus`, mais PID
      e horário de início (`suspend-focus`: `jogo:app` nos dois lugares); `install` e remoção só pelo UAC
- [ ] Argumentos exatos: a mais, a menos, texto ou aspas são recusados
- [ ] Não aceita caminho, nome ou comando como argumento; não inicia processos; não encerra árvores
- [ ] Operação nova exige ADR ou adendo e código de saída próprio (as listas do app e do auxiliar continuam iguais, com
      teste)

## Conferências sobre o alvo (todas; uma falha basta)
- [ ] **PID e horário de início** batem exatamente (o Windows reaproveita PIDs)
- [ ] Mesmo usuário e mesma sessão; nada de `SYSTEM`, serviços ou outro usuário
- [ ] `close`/`kill`/`suspend`/`resume`: o alvo está elevado
- [ ] **Ancestralidade:** cada pai estritamente mais antigo que o filho, até um `sunshine.exe` rodando como `SYSTEM` ou
      elevado
- [ ] Tem janela visível de primeiro nível
- [ ] **Listas protegidas** compiladas no auxiliar (Windows, Sunshine, o app, `ApplicationFrameHost`, consoles e
      instaladores) e não é processo crítico
- [ ] `focus`: só o próprio app (`GameStreamingHelper` ou o nome antigo, `SunshineHelper`), não elevado, com **uma única** janela visível, habilitada e sempre por
      cima; só a tecla `0xE8`, uma vez
- [ ] `suspend-focus` (adendo 8 do ADR 0017): todas as regras de `suspend` no jogo e as de `focus` no app (o app aberto
      sem direito de congelar) antes de congelar; só a janela do app é olhada depois, por até 0,5 s

## Ambiente do processo elevado
- [ ] Só o auxiliar **NativeAOT** roda elevado: .NET comum obedece **variáveis que carregam DLLs**
      (`DOTNET_STARTUP_HOOKS`, `CORECLR_ENABLE_PROFILING`, `CORECLR_PROFILER_PATH`, `DOTNET_GCName`); o CI prova que o
      binário publicado as ignora
- [ ] Nada de extração de DLL em pasta do usuário; DLLs do Windows só de `System32`
- [ ] Não lê configuração nem arquivo do usuário; não monta caminho com variável de ambiente
- [ ] **Não escreve em disco** (link simbólico em pasta do usuário); resultado só pelo código de saída

## UIPI (a parede do Windows entre níveis de privilégio)
- [ ] Nenhuma tentativa de contornar: o app comum não manda mensagem nem tecla a processo elevado; o que precisar disso
      passa pela lista fixa
- [ ] Entrada enviada pelo lado elevado é a mínima descrita no ADR

## Instalação e tarefa
- [ ] Cópia só em `%ProgramFiles%\GameStreamingHelper\`, recusada se for link, com gravação só de administradores
- [ ] Tarefa de mesmo nome pré-existente é apagada antes de criar; conta do usuário, sem senha guardada, sob demanda,
      limite de 30 s, sem segunda instância
- [ ] SID de quem clicou conferido (recusa se o UAC for aprovado por outra conta)
- [ ] Remover desfaz tarefa e cópia
- [ ] O que é do nome antigo só é apagado: nomes fixos, sem subpastas, nunca através de link (adendo 10 do ADR 0017)

## Instalar programas (`install-programs`, adendo 11 do ADR 0017)
- [ ] Só pelo UAC, com SID conferido e nomes fixos; a tarefa não alcança este modo
- [ ] Roda só a cópia, na pasta trancada e conferida contra `ApprovedComponents`; nunca o arquivo da pasta do usuário
- [ ] Instalador com variáveis limpas e `TEMP` na pasta trancada; nada descompactado onde o usuário escreve
- [ ] Nada com transmissão; RTSS em uso nem começa; a pasta `setup` sai no fim
- [ ] Provado numa máquina limpa (trabalho `components` do `semanal.yml`)

## Mudar o Sunshine (`set-up-sunshine` e `undo-sunshine`, adendo 12 do ADR 0017)
- [ ] Só pelo UAC, com SID conferido, partes de nome fixo e a impressão dos arquivos; nunca caminho, valor ou comando
- [ ] A mudança sai de `SunshineSetup`; nada gravado roda como administrador, nem ao desfazer
- [ ] Só o Sunshine do serviço, dentro de Program Files; link ou arquivo estranho: recusa
- [ ] Registro e cópia na pasta trancada, antes de mudar; o Desfazer só lê de lá; se a volta falhar, eles ficam
- [ ] Nada com transmissão; o Sunshine volta a rodar em todo caminho, inclusive nos de falha
- [ ] Provado numa máquina limpa (trabalho `components` do `semanal.yml`)

## Os dois num pedido só (`set-up-pc`, adendo 13 do ADR 0017)
- [ ] Só junta os dois modos acima: os mesmos nomes, o mesmo código e as mesmas recusas; nada próprio
- [ ] `new` só vale para o Sunshine que este pedido instalou, sem serviço nem configuração de antes
- [ ] O que depende de um programa que falhou não é tentado
- [ ] Provado numa máquina que nunca teve o Sunshine (trabalho `one-prompt` do `semanal.yml`)

## Fechamento
- [ ] Regras numa parte pura com testes de processos falsos, incluindo cada recusa
- [ ] Os modos `start` e `end` continuam saindo com 0 (P3)
- [ ] Riscos novos escritos no ADR e no `SECURITY.md`; log sem dado sensível
