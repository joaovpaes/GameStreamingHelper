# Plano: troca do nome para Game Streaming Helper (GSH)

Decisão: ADR 0071. Um PR por item, na ordem; cada um deixa a `main` funcionando. O nome só muda de verdade no NM4.

| ID | O que faz | Prova | Quem faz |
|---|---|---|---|
| NM1 | Junta o nome do app num lugar só do código, sem mudar nada visível (a busca do nome foi feita em 2026-12-27) | Teste que recusa o nome escrito solto fora desse lugar | Sonnet · médio |
| NM2 | Leva os dados da pasta antiga para a nova e troca a entrada de iniciar com o Windows (ainda sem efeito) | Pasta nova vazia, já usada, sem permissão, cópia interrompida, sessão pendente, app antigo aberto | Opus · médio |
| NM3 | Auxiliar de administrador: nome novo e retirada da tarefa e da pasta antigas | Recusas, link no lugar da pasta, programa publicado na CI; revisão de segurança. Já sai com o nome definitivo e aceita o app com os dois nomes: o NM4 não toca nele | Opus · médio |
| NM4 | Primeiro: levar também as imagens do cartão (`cartoes\`), que faltaram no NM2, e pôr `GameStreamingHelper` e o Trigger novo nas listas protegidas do app (revisão do NM3). A virada: programas, pacote, telas, textos, extensão e aviso no Painel. Logo nova: programa, quatro estados da bandeja, barra lateral, cortina e favicon; sai o `make-icon.py`, que desenha um ícone antigo | Telas nos dois temas com aprovação visual; extensão antiga e nova no mesmo Playnite; app antigo aberto | Sonnet · médio |
| NM5 | Troca o nome por dentro do código: pastas, projetos e espaços de nomes. Mecânico, sem mudar comportamento | Mesmos testes, mesma quantidade, antes e depois | Sonnet · médio |
| NM6 | README, guia, regras, skills, modelos de issue, inscrição da SignPath e o nome do repositório | `checar_docs.py`, links, um fluxo de publicação de teste | Sonnet · médio |
| NM7 | Portão da `v0.2.0-rc.2` e atualização do PC do João | Atualizar da `rc.1` para a nova sem perder nada; dois testes completos no AP4 (1h27 cada) | Sonnet · médio |

**Fora do limite de 400 linhas:** NM5 (cerca de 970 arquivos só mudam de pasta) e NM6. Nenhum dos dois mistura outra mudança.

**Nenhuma versão sai entre o NM3 e o NM6:** o guia que vai dentro do pacote (`docs/preview-como-usar.md`) ainda tem os nomes antigos até lá.

## O que é do João
- Autorizar cada PR. NM1, NM2, NM4 e NM5 podem ir por "pode mesclar a fila"; o NM3 não, porque mexe na parte de administrador (ADR 0064).
- Escolher a logo entre as propostas (antes do NM4) e aprovar as telas.
- Autorizar a troca do nome do repositório no GitHub (NM6).
- No PC, uma vez: três comandos no Sunshine, **Atualizar** na extensão e na permissão de administrador (NM7).

## Como voltar atrás
- **Até o NM3:** nada mudou para quem usa.
- **Depois:** sair do app novo (os dois não abrem juntos), abrir a versão anterior, que ainda tem a pasta de dados dela, e recolocar no Sunshine os três comandos antigos.
- **Antes do NM7:** cópia da pasta de dados, do aplicativo e da configuração do Sunshine no PC do João.

## O que fica para o fim
- Prefixo `sh-` das skills: serve para "Streaming Helper"; não muda.
- Pasta do projeto no PC do João: pedida por ele em 2026-12-28. Passa de `C:\Projetos\SunshineHelper` para `C:\Projetos\GameStreamingHelper`, por cópia;
  a memória do Claude, guardada pelo caminho, vai junto, e a pasta antiga só sai com "pode apagar".
