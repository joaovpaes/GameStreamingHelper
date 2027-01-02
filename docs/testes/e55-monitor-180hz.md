# Monitor de 180 Hz: FreeSync ligado e desligado em 60, 90 e 120 quadros

- ID ou PR: E55
- Versão: v0.3.0-preview.1 (`main` de 2027-01-01)
- Situação: testado no PC
- Último resultado: 2027-01-01, AP2, JR6: 60 e 90 regulares nos dois casos; 120 regular só com o FreeSync ligado (ADR 0024, adendo)
- Voltas: FreeSync ligado · 60, FreeSync ligado · 90, FreeSync ligado · 120, FreeSync desligado · 120, FreeSync desligado · 90, FreeSync desligado · 60 x 1 (passos 1 a 4)
- O que pode falhar: trancos leves | trancos fortes | o jogo não chegou ao limite | outra coisa

**Antes:** uns 20 minutos, no PC e no celular (AP2), com o Moonlight em 120 quadros. Este tablet só mostra o roteiro.

**O jogo:** um que passe de 120 quadros com folga, sempre o mesmo e no mesmo lugar do mapa. O Claude mede o ritmo no PC enquanto você joga.

1. [ ] **Dado** o nome desta volta, **quando** o FreeSync do PC estiver diferente dele, **então** feche o jogo, encerre a transmissão e
   troque no PC: abra o AMD Software, procure por "FreeSync" e mude a opção. Só muda na primeira volta e na quarta.
2. [ ] **Dado** o jogo aberto pelo celular, **quando** você abrir o overlay, for em **Ajustes e recursos**, pôr o **Limite de FPS** no número
   desta volta e apertar **A**, **então** a Telemetria do RTSS mostra esse número, ou 1 a menos. No log: `fps limit 60`, `90` ou `120`.
3. [ ] **Dado** o overlay fechado, **quando** você andar e girar a câmera devagar por 40 segundos, **então** a imagem desliza no
   celular, sem trancos.
4. [ ] **Dado** o fim dos 40 segundos, **quando** você marcar esta volta, **então** marque logo, sem abrir o overlay antes: a medida usa os
   segundos anteriores à marca.

**No fim:** deixe o FreeSync como estava antes do teste e encerre a transmissão.

**Hipótese (ADR 0024):** 60 e 90 dividem 180 e ficam regulares nos dois casos; só o 120 piora com o FreeSync desligado. Confirmada em
2027-01-01 pela medida no PC. As seis marcas do tablet caíram em 4 segundos, depois do fim da transmissão, e não contam; o que o João
sentiu no celular não foi registrado.
