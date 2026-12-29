# E21 · os instaladores oficiais numa máquina limpa (2026-12-29)

Base das decisões do E21 no ADR 0027. Cada caso rodou **uma vez**, numa máquina Windows Server 2025 limpa do GitHub, em silêncio, como administrador (o
Playnite também), com as variáveis do Windows só as de fábrica e a pasta temporária trocada por uma protegida. Nada foi instalado no PC do autor.
Ramo temporário `ci/e21-installers`, execuções 52554822952, 52555835904, 52557204043 e 52558355923.

## Arquivos aprovados

O SHA-256 dos quatro bate com o publicado no winget; o do Sunshine e o do Playnite, também com o do GitHub.

| Programa | Versão | Assinatura do arquivo |
|---|---|---|
| Sunshine | 2026.914.233613 | Válida (David Lane, o mantenedor) |
| Playnite | 10.68 | O instalador não é assinado: só o SHA-256 garante |
| ViGEmBus | 1.22.0 | Válida (Nefarius Software Solutions) |
| RTSS | 7.3.7 | Válida no programa dentro do zip (Micro-Star International) |

## O que cada um fez

| Caso | Comando | Resultado |
|---|---|---|
| ViGEmBus | `/exenoui /qn /norestart` | 7 s, driver rodando, sem reiniciar. De novo por cima: 1 s, igual |
| Sunshine | `msiexec /i … /qn /norestart` | 13 s, serviço rodando, regras de firewall criadas, nenhuma janela. De novo: nada muda |
| Sunshine 2026.906 → 2026.914 | o mesmo | 19 s; o `sunshine.conf` ficou; o serviço voltou |
| Sunshine do `.exe` antigo (2025.924) → `.msi` | o mesmo | Funciona, mas ficam **duas entradas** em "Aplicativos"; remover a antiga **para o serviço da nova** |
| Playnite | `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL` | 19 s; no fim o **Playnite abre sozinho**; atalho na área de trabalho |
| Playnite 10.67 → 10.68 com ele aberto | o mesmo | Recusa na hora (código 1) e **nada muda** |
| RTSS | `/S` | 96 s (instala junto componentes da Microsoft); **não abre** no fim; a pasta `Profiles` só nasce na primeira abertura |
| RTSS 7.3.6 → 7.3.7, e 7.3.7 por cima dela mesma, sem nada em uso | `/S` | 4 s, nenhuma janela |
| RTSS 7.3.6 → 7.3.7 com algum arquivo dele em uso | `/S` | **Para numa pergunta, mesmo em silêncio**: *"Some RivaTuner Statistics Server files are currently in use and cannot be updated right now, reboot is required to finish the installation and update these files. Do you want to reboot now?"* Com **No**, termina com código 0; a versão antiga fica até o Windows reiniciar, embora a lista do Windows já diga 7.3.7 |

## Como cada um aparece no Windows

- Sunshine: entrada com código de produto e nome "Sunshine"; a do instalador antigo se chama só `Sunshine`.
- Playnite: `Playnite_is1`, na conta do usuário.
- ViGEmBus: "ViGEm Bus Driver" e o serviço `ViGEmBus`.
- RTSS: `RTSS`, na lista de 32 bits. O `RTSS.exe` da 7.3.7 diz 7.3.5: vale a versão da lista.

## Quando os arquivos do RTSS ficam em uso

- Com o RTSS aberto, 8 arquivos ficam presos. Pedir para fechar a janela (`taskkill` sem `/F`) não o fecha.
- Encerrado à força, ainda sobram o `EncoderServer.exe`, que segue aberto, e o `RTSSHooks64.dll`: a pergunta aparece do mesmo jeito.
- Por isso não basta ver se o `RTSS.exe` está aberto. Antes do instalador, o app precisa conferir se algum `.exe` ou `.dll` da pasta está preso.

## Limites destas provas

- O `.exe` antigo do Sunshine terminou com erro nessa máquina (código -1073740940), embora tenha deixado a entrada e os arquivos. As duas entradas e a parada do
  serviço foram vistas mesmo assim.
- Windows Server, sem placa de vídeo nem transmissão: prova a instalação, não o uso.
- Ligar a opção de extrair do ViGEmBus (`/extract`) não funcionou nessa máquina e não é usada.
