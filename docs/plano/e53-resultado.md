# E53 · formatos do Apollo e do Vibepollo (2026-12-31)

Estudo sem código, base da E54 (importar a configuração de quem vem de um derivado do Sunshine). Regras de origem: ADR 0027, adendo de 2026-12-08.

**Como foi medido:** leitura do código, em versões fixas: Apollo `v0.4.8` (a última), Vibepollo `2.18.9` (estável de 2026-11-19) e Sunshine
`v2026.914.233613` (a versão que o app aprova). Nenhum dos dois derivados foi instalado. Um script lista as opções que cada programa lê e falha se
alguma opção em comum ficar sem destino: `briefings/provas-e53-2026-12-31` (fora do git).

## Resposta curta
- **Dá para importar, e um tradutor só serve para os dois.** O Vibepollo lê quase tudo o que o Apollo lê, com os mesmos nomes de arquivo e de opção.
- **Copiar os arquivos não serve.** Há valores que o Sunshine entende ao contrário, apps que abririam só a Área de Trabalho e opções que impedem a transmissão.
- **Lista do que entra, nunca do que sai.** O Vibepollo ganhou 33 opções entre a `1.18.4` e a `2.18.9`. O que não está na lista é ignorado e aparece no relatório.

## Onde ficam

| | Apollo | Vibepollo (Windows) |
|---|---|---|
| Pasta de fábrica | `Program Files\Apollo` | a mesma: `Program Files\Apollo` |
| Serviço do Windows | `ApolloService` | o mesmo: `ApolloService` |
| Arquivos | `config\sunshine.conf` e `config\apps.json` | os mesmos |
| Depois de desinstalar | o serviço some; a pasta só é apagada se a pessoa disser sim | não conferido |

- Pasta e serviço não dizem qual dos dois é. `tools\sunshine_display_helper.exe` só existe no Vibepollo. Vale também para o aviso do NB2.
- O serviço pode não existir mais, e os arquivos continuarem lá: procurar pela pasta também.
- Pela leitura dos instaladores, a pasta herda a permissão de `Program Files`: qualquer usuário lê, só administrador grava.

## `sunshine.conf`

O texto é lido do mesmo jeito nos três: `nome = valor`, `#` para comentário, lista entre colchetes e, em nome repetido, vale o primeiro. O
`SunshineOptions` do app já serve. O Vibepollo só tira caracteres estranhos do começo do nome.

O Sunshine lê 97 opções. Em comum: 85 com o Apollo e 91 com o Vibepollo. Só do derivado: 19 no Apollo e pelo menos 104 no Vibepollo.
**Opção que o Sunshine não conhece só gera um aviso.** O perigo está nas opções que ele conhece.

### Destino das 91 opções em comum

| Destino | Opções |
|---|---|
| **Importar** (29) | `qp`, `hevc_mode`, `av1_mode`, `min_threads`, `sw_preset`, `sw_tune`; `nvenc_` + `preset`, `twopass`, `spatial_aq`, `vbv_increase`, `h264_cavlc`, `realtime_hags`, `latency_over_power`, `opengl_vulkan_on_dxgi`; `qsv_` + `preset`, `coder`, `slow_hevc`; `amd_` + `usage`, `enforce_hrd`, `preanalysis`, `coder`; `max_bitrate`, `minimum_fps_target`, `fec_percentage`, `address_family`, `lan_encryption_mode`, `wan_encryption_mode`, `ping_timeout`, `packetsize` |
| **Importar traduzindo** (5) | `encoder`, `amd_rc`, `amd_vbaq`, `amd_quality`, `nvenc_split_encode` (tabela abaixo) |
| **Revisar:** só se a pessoa marcar (9) | `capture`, `adapter_name`, `port`, `upnp`, `origin_web_ui_allowed`, `external_ip`, `bind_address`, `csrf_allowed_origins`, `global_prep_cmd` |
| **Nunca: segredo ou caminho** (7) | `pkey`, `cert`, `file_state`, `credentials_file`, `log_path`, `file_apps`, `flags` |
| **Nunca: tela** (11) | `output_name` e as 10 `dd_*` |
| **O app já cuida** (2) | `gamepad`, `min_log_level` |
| **Fora do pedido** (22): listar e não importar | som: `audio_sink`, `virtual_sink`, `stream_audio`, `install_steam_audio_drivers`; controle, teclado e mouse: `controller`, `keyboard`, `mouse`, `keybindings`, `key_rightalt_to_key_win`, `key_repeat_delay`, `key_repeat_frequency`, `back_button_timeout`, `always_send_scancodes`, `high_resolution_scrolling`, `native_pen_touch`, `ds4_back_as_touchpad_click`, `motion_as_ds4`, `touchpad_as_ds4`; gerais: `sunshine_name`, `locale`, `system_tray`, `notify_pre_releases` |
| **Não é do Windows** (6) | `vaapi_strict_rc_buffer`, `vk_tune`, `vk_rc_mode`, `vt_coder`, `vt_software`, `vt_realtime` |

### Mesma opção, outro valor (só no Vibepollo)

| Opção | Valor no Vibepollo | O que o Sunshine faria | Tradução |
|---|---|---|---|
| `encoder` | `amdvce_experimental`, `amdvce_ffmpeg`, `amdvce_legacy` | não acha, registra erro e escolhe sozinho | `amdvce` |
| `encoder` | `nvenc_experimental`, `nvenc_legacy` | o mesmo | `nvenc` |
| `amd_vbaq` | `auto` | lê como **desligado** (de fábrica é ligado) | não importar |
| `amd_rc` | `qvbr`, `hqvbr`, `hqcbr` | ignora | sem equivalente: listar |
| `amd_quality` | `auto` | ignora | não importar |
| `nvenc_split_encode` | `auto` | avisa no log e usa `driver_decides` | `driver_decides` |

### Opções que param a transmissão
- **`capture = wgc`:** a documentação do Sunshine diz que não funciona com ele como serviço, que é como ele roda no PC. O Vibepollo tem um programa próprio
  para isso. Não importar `wgc`.
- **`adapter_name`:** se nenhuma placa tem exatamente aquele nome, o Sunshine não acha tela para capturar. Só importar se a placa existe agora.
- **`port`:** com o derivado ainda instalado, os dois disputam a mesma porta. A diferença de porta também muda o endereço no Moonlight.
- **`global_prep_cmd`:** comando que não roda, ou que termina com erro, impede a transmissão (P3).

### Opção ausente também diz algo
As páginas do Sunshine e do Apollo tiram do arquivo o que está no padrão (a do Vibepollo não foi conferida). No Apollo, os padrões das opções em comum são os do Sunshine. No Vibepollo, quatro são
outros: `minimum_fps_target` (20, e não 0), `amd_quality` (`speed`, e não `balanced`), `notify_pre_releases` e `dd_configuration_option`. O relatório pode dizer isso; importar
um padrão que a pessoa não escolheu, não.

## `apps.json`

O Sunshine lê 12 campos por app, e os três usam os mesmos nomes: `name`, `cmd`, `detached`, `prep-cmd`, `exclude-global-prep-cmd`, `working-dir`,
`image-path`, `output`, `elevated`, `auto-detach`, `wait-all`, `exit-timeout`. Campo a mais é ignorado.

| Só do derivado | Campos |
|---|---|
| Apollo (e Vibepollo) | `uuid`, `state-cmd`, `exclude-global-state-cmd`, `virtual-display`, `scale-factor`, `use-app-identity`, `per-client-app-identity`, `allow-client-commands`, `terminate-on-pause`, `gamepad`; no topo do arquivo, `version` (2) |
| Vibepollo | `playnite-*`, `steam-*`, `lossless-scaling-*`, `frame-generation-*`, `virtual-display-*`, `config-overrides`, `remote-monitor-profile` e outros |

**Armadilhas**
- **O arquivo inteiro cai por um erro.** Sem `env` no topo, ou com um app sem `name`, o Sunshine não carrega app nenhum; o Apollo aceita os dois casos.
  A importação acrescenta apps ao arquivo do Sunshine; nunca troca o arquivo.
- **App do Playnite criado pelo Vibepollo não tem comando:** só `playnite-id` (ou `playnite-fullscreen`). No Sunshine abriria a Área de Trabalho. Não
  importar; o app já cria o do Playnite (E22).
- **App da Steam criado pelo Vibepollo** tem comando normal (`steam://rungameid/N`) e funciona. São tantos quantos os jogos: vir desmarcado.
- **Valores em texto:** arquivos antigos do Apollo guardam `"true"`, `"on"` ou `["on"]` onde hoje há verdadeiro ou falso. Aceitar os dois; o resto, listar.
- **Capas:** o caminho enviado pela página é completo e aponta para `Apollo\config\covers`, que some com a pasta. `virtual_desktop.png`,
  `input_only.png`, `terminate.png` e `playnite_boxart.png` não existem no Sunshine. Nos dois casos, importar sem capa e avisar.
- **`env` do arquivo:** um comando pode usar `$(NOME)` definido ali. Se usa, o app vai para revisão.
- **Repetidos:** mesmo nome ou mesmo comando de um app que já está no Sunshine: não criar, e dizer. `Desktop` e `Steam Big Picture` vêm de fábrica nos três.

### Comandos: quando marcar para revisão
`prep-cmd` e `global_prep_cmd` nunca entram sozinhos. O relatório mostra o motivo:
1. chama um programa de dentro da pasta do derivado;
2. usa uma variável `APOLLO_*`, que o Sunshine não cria;
3. chama um programa que não está no PC;
4. pede administrador (`elevated`), no comando ou no app;
5. usa `SUNSHINE_CLIENT_FPS`: no derivado vale `60.000`; no Sunshine, `60`.

`state-cmd`, `global_state_cmd` (ao pausar e retomar) e `server_cmd` (menu do cliente) não têm equivalente: listar e ignorar.

## O que a importação nunca abre
- `sunshine_state.json` (e o `.bak`), `vibeshine_state.json` e a pasta `credentials\`: senha da página, chaves e aparelhos pareados. No Vibepollo, também
  os acessos por programa (`api_tokens`). Pela leitura, o primeiro pode ser lido por qualquer usuário do PC: o cuidado é nosso.
- O caminho que está em `file_state`, `credentials_file`, `pkey` ou `cert`, onde quer que aponte.
- `external_ip` e `bind_address` são endereços: aparecem na tela, nunca no log nem no diagnóstico (P11).

## Para a E54

**Já dá para afirmar**
- **O auxiliar de administrador lê os arquivos do derivado ele mesmo**, só de dentro de `Program Files`, como já faz com o Sunshine (E52). O app manda só
  as escolhas, nunca o texto de um comando. Senão, qualquer programa sem administrador poria um comando elevado no Sunshine (P4).
- **Por isso, arquivo de outra pasta (cópia de segurança, pasta escolhida) não entra na primeira versão.**
- **A lista vale para a versão aprovada do Sunshine.** Nome igual não garante sentido igual: `update_check_interval` é em segundos no Vibepollo (14400), e no
  Sunshine em desenvolvimento só vai de 0 a 8760. Aprovar versão nova do Sunshine inclui rever a lista.
- **Importar antes do ajuste de vídeo da AMD** (S-VALOR-AMD). Ele não troca o que já está escrito: um `av1_mode` importado anularia parte do ajuste, e a
  tela precisa dizer isso.
- **Desfazer** usa o registro do E52: são as mesmas mudanças de opção e de aplicativo.

**A decidir pelo João, só quando a E54 for aprovada**
1. Som, controles e teclado (22 opções, com os mesmos valores nos três) entram? Recomendação: não na primeira versão; só listar.
2. Apps da Steam criados pelo Vibepollo: desmarcados ou escondidos? Recomendação: desmarcados.

**Arquivos de exemplo a criar:** Apollo de fábrica; Apollo com ajustes e `prep-cmd`; Apollo antigo com `"true"`; Vibepollo com AMD e valores traduzidos;
Vibepollo com Playnite e Steam; sem `env`; app sem `name`; caminhos de segredo apontando para fora; arquivo cortado no meio.

**Tamanho estimado:** 3 PRs: tradução e testes; auxiliar e registro para desfazer; cartão com o relatório.

## Não testado
- Nada foi instalado nem rodado: tudo acima vem do código. Permissões da pasta e o que sobra ao desinstalar precisam de uma máquina limpa.
- Instalar o Sunshine com o derivado no PC: não estudado.
- Arquivos de pessoas reais: nenhum visto. Pedir a quem testar a E54 é melhor que supor, e sempre sem os arquivos de segredo.
- Vibepollo fora da versão `2.18.9`. A de desenvolvimento, no dia do estudo, lia as mesmas opções.
