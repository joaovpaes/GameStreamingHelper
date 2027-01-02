# 0024. RTSS como único limitador de FPS (exceção consciente ao código aberto)

- Status: aceita (decisão do autor, 2026-12-01)
- Data: 2026-12-01
- Marco: 0.1
- Relacionados: 0012 (permissão do perfil global do RTSS), 0041 (dependências), pilares P5, P6 e P7

## Contexto

O limite de FPS por aparelho é parte do perfil (P7: "RTSS o único limitador"). O RivaTuner Statistics Server (RTSS) é
o limitador que o projeto já usa (ADR 0012), mas é **freeware de código fechado**. O pilar P6 pede bundleware de código
aberto, com exceções só em ADR.

## Decisão

- O RTSS é o **único** limitador de FPS do SunshineHelper. Não há segundo limitador nem limitador próprio.
- É uma **exceção consciente ao P6**: freeware fechado, instalado à parte (componente "recomendado", marcado, no
  assistente do 0.3) e configurado só pelos meios oficiais (perfil global, ADR 0012; P5).
- O app nunca redistribui nem altera binários do RTSS.

## Riscos aceitos

- Código fechado: não dá para auditar nem corrigir; uma mudança no formato do perfil pode quebrar o módulo.
- Distribuição e licença dependem de terceiros (Guru3D); o download pode mudar de lugar ou deixar de ser gratuito.

## Saída futura

- O limite de FPS fica isolado no módulo do RTSS (contrato `IEnvironmentModule`): trocar de limitador é trocar o módulo.
- Gatilhos de revisão: RTSS deixar de ser gratuito, mudar a licença de uso, parar de receber versões ou quebrar o
  formato do perfil. Nesses casos, um ADR novo avalia uma alternativa de código aberto; até lá, nenhuma é adotada.

## Alternativas consideradas

- **Limitador de código aberto:** nenhum cobre jogos DirectX, Vulkan e OpenGL com a mesma estabilidade sem injeção
  própria; ficaria como dependência nova sem teste.
- **Limite do driver de vídeo:** varia por fabricante e exige ferramentas diferentes; contraria "um único limitador".
- **Sem limitador:** perde o limite por aparelho, parte central do perfil.

## Consequências

- O `CLAUDE.md` (P6) cita esta exceção; o ADR 0041 lista o RTSS entre as exceções.
- Notas de versão e README listam o RTSS como dependência recomendada, com a versão aprovada.

## Adendo (2026-12-08, só registro): RTSS e a frequência do monitor

- **Decisão mantida:** monitor ligado, **sem mudar a frequência**, RTSS como limitador (60, 90 e 120 fps). Nos testes do
  João, fluidez e frame pacing foram melhores assim.
- **Pendente de teste do João:** monitor de 180 Hz com FreeSync; 120 não divide 180. Teste: FreeSync ligado × desligado
  em 60, 90 e 120. **Hipótese:** só o 120 piora sem VRR.
- Possível recurso (a validar após o teste, no ROADMAP): detectar a frequência e o VRR do monitor e recomendar limites de FPS que dividam a frequência quando não houver VRR. **Não implementar** antes disso.

## Adendo (2027-01-01, só registro): o teste do monitor confirmou a hipótese

Roteiro `docs/testes/e55-monitor-180hz.md`: monitor de 180 Hz, transmissão para o AP2 em 1920x1080, JR6 (DirectX 12), limite do RTSS trocado pelo
overlay. Uma transmissão com o FreeSync ligado e outra com ele desligado (estado informado pelo João). O intervalo entre os quadros foi lido pela
cópia de tela do Windows (Desktop Duplication), só nos trechos de jogo com o overlay fechado, de 16 a 38 s cada.

| Limite | FreeSync ligado | FreeSync desligado |
|---|---|---|
| 60 | mediana 16,7 ms; 1,6% fora do ritmo | mediana 16,7 ms; 0% |
| 90 | mediana 11,1 ms; 2,3% | mediana 11,1 ms; 0% e 1,9% (2 trechos) |
| 120 | **mediana 8,3 ms; 0,6%; desvio 0,9 ms** | **alterna entre 5,5 e 11 ms; 100%; desvio 2,9 ms** (no outro trecho, 99,8% e 4,8 ms) |

"Fora do ritmo" é o intervalo que passa de 25% de diferença do ideal (1000 dividido pelo limite).

- **Conclusão:** sem taxa variável, limite que não divide a frequência do monitor sai irregular, mesmo com o jogo entregando os 120 quadros que o
  RTSS mostra. Com ela, 120 em 180 Hz sai regular. O E55 (recomendar limites) pode ser planejado.
- **Limites da prova:** um jogo, um monitor e uma placa AMD, uma transmissão em cada estado; mede o que chega à tela do PC, não o que o aparelho
  mostra. O que o João sentiu no celular não foi registrado.
- **Sem explicação:** um segundo jogo (Vulkan) ficou irregular em 120 e 144 já com o FreeSync ligado, e regular em 90. Não entrou na conclusão: a
  recomendação não pode prometer ritmo regular só porque a taxa variável está ligada.

## Adendo (2026-12-23, aceito pelo autor no plano do dia): o RTSS não pode limitar o nosso overlay

**Problema (D-RTSS-FREIA-OVERLAY):** o limite do jogo vai no perfil `Global` do RTSS, que vale para todo programa em que ele se
prende, e ele se prendia ao nosso: o overlay ficava liso com o jogo em 120 quadros e picado em 60 ou 90. Nos logs de 2026-12-21 a
23, 0 de 405 animações do app instalado passaram do limite do momento.

**Causa:** o RTSS ignora programas feitos em WPF e os reconhece pelo módulo `PresentationFramework.dll` (`InjectionIgnoreTriggers`, no
modelo do perfil global). No `.exe` de um arquivo só, essa DLL ficava embutida e não aparecia entre os módulos.

**Decisão:** o pacote continua com o app num arquivo só, menos essa DLL, que vai ao lado do `.exe` (alvo `KeepWpfVisibleToRtss`, no
`SunshineHelper.App.csproj`). Nada muda no RTSS (P5). O teste de consumo da CI confere, no app publicado, que a DLL aparece.

**Consequências:**
- São dois arquivos para copiar: sem a DLL ao lado, o app não abre e o Windows não mostra aviso (testado em 2026-12-23). O tamanho
  somado não muda: 159 MB do `.exe` e 16 MB da DLL.
- Voltar a uma versão antiga por cima desta funciona: ela traz a DLL embutida e ignora a que ficou na pasta.
- Se uma versão nova do RTSS mudar essa lista, o freio volta. Para conferir: "Como medir de novo", em
  `docs/plano/plano-2026-12-23.md`.

**Recusado:** um perfil do RTSS só para o `SunshineHelper.exe`, com `EnableHooking=0`. É um caminho oficial, mas grava na pasta do RTSS,
que exige administrador, e o ADR 0012 só abre o arquivo `Global`.

## Adendo (2027-01-01, aceito pelo autor): a dica de limites regulares (E55)

**Decisão:** embaixo do limite de FPS, no overlay (Ajustes e recursos) e no editor da tela Perfis, o app diz quais limites dividem a frequência do
monitor do PC. Se o limite escolhido não divide, diz que ele pode tremer sem FreeSync ou G-Sync; se passa da frequência, diz isso. Só informa: nada é
escolhido nem mudado sozinho (P8).

- **Regra:** `FpsPaceRule`, no Domain. Mostra os 4 maiores limites que dividem a frequência, a partir de 30, e a lista do overlay passa a oferecê-los
  (72 em 144 Hz, por exemplo). O Windows corta 59,94 para 59: a regra volta ao número real.
- **Frequência que não dá para ler:** nenhuma dica, em vez de supor 60.
- **Sem interruptor de recurso:** é um texto e mais opções na lista; o limite aplicado continua sendo o que a pessoa escolheu.

**Não detecta o FreeSync nem o G-Sync.** Não achamos uma forma oficial do Windows de saber se a taxa variável está ligada em um monitor. Só as
bibliotecas da AMD (ADLX) e da NVIDIA (NVAPI) dizem, cada uma para as suas placas: seriam duas dependências, e só a da AMD poderia ser testada no PC do
autor. Além disso, o teste de 2027-01-01 teve um jogo irregular com a taxa variável ligada: saber dela não permitiria prometer nada.

**Limites:** fala da tela do PC, não da do aparelho; em "Seguir o cliente", o editor não sabe o número que o aparelho vai pedir, e o aviso sobre ele só
aparece no overlay.
