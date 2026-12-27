# Matriz de compatibilidade (por jogo e por aparelho)

Gerada por `python tools/gerar_matriz.py` a partir de [matriz-resultados.csv](matriz-resultados.csv): não edite à mão.
Vale a versão mais nova com registro; sem registro, "a confirmar". Jogos só por ID (JR1 a JR4) e aparelhos por AP1 a
AP6 ([matriz-dispositivos.md](../matriz-dispositivos.md)). O teste é no AP4; os outros são uso do dia a dia (ADR 0053).

**Pausa** e **frente** são medidas pelo app a cada abertura do overlay (jogo pausado; overlay na frente); **som** e
**pior problema** são o que o João relatou. Não testados: anticheat e multiplayer online (adiados, ADR 0057); GOG, EA,
Ubisoft, Epic, Battle.net, Riot, CD Projekt RED, Rockstar, Amazon, itch.io e HoYoPlay (previstos).

| aparelho | jogo | privilégio | pausa | frente | som | pior problema | versão | data |
|---|---|---|---|---|---|---|---|---|
| AP4 | JR1 | normal | 55 de 55 | 55 de 55 | a confirmar | a confirmar | v0.2.0-preview.8 | 2026-12-27 |
| AP4 | JR2 | administrador | 63 de 63 | 63 de 63 | a confirmar | a confirmar | v0.2.0-preview.8 | 2026-12-27 |
| AP4 | JR3 | normal | 54 de 54 | 54 de 54 | a confirmar | a confirmar | v0.2.0-preview.8 | 2026-12-27 |
| AP4 | JR4 | normal | 48 de 48 | 48 de 48 | a confirmar | a confirmar | v0.2.0-preview.8 | 2026-12-27 |
| AP1 (uso do dia a dia) | JR1 | normal | 5 de 5 | 5 de 5 | a confirmar | a confirmar | v0.2.0-rc.1 | 2026-12-27 |
| AP1 (uso do dia a dia) | JR2 | administrador | 2 de 2 | 2 de 2 | a confirmar | a confirmar | v0.2.0-rc.1 | 2026-12-27 |
| AP2 (uso do dia a dia) | JR1 | normal | a confirmar | a confirmar | falhou | a confirmar | v0.1.0-preview.21 | 2026-12-05 |
