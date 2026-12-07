# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas con **profundidad subacuática en paralaje**, cáusticas animadas y **transiciones orgánicas por ruido FBM** (sin anillos radar vectoriales duros):
- **Zona Central Segura (Tier 1):** Esporas cian con halo suave sobre cáusticas cristalinas.
- **Zona Media Densa (Tier 2):** Lípidos/algas móviles esmeralda sobre corrientes ricas.
- **Periferia Tóxica Difuminada (Tier 3):** Mancha corrosiva ámbar/ácida borboteante que ralentiza sin resistencia, pero genera Catalizadores poliédricos de alto valor.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, 16:9.
- **Ritmo calibrado (~45–60 minutos por escala):** 6 ramas de mejora únicas por escala (`maxLevel = 14`), **Flujo Metabólico** (racha de recolección continua de `x1.0` a `x2.5` con modo de sobrealimentación visual al superar `x2.0`), **Impulso Hidrodinámico (`Shift`)**, **4 Hitos Evolutivos Pasivos** (25%, 50%, 75% y 100% de Maestría), **2 Micro-Eventos dinámicos** cada 55–85s (*Quiste Nutritivo / Nódulo Algal* y *Corriente de Esporas* con brújula direccional fuera de cámara), y evolución mediante **Maestría Total (6/6 ramas) + Biomasa de Ascensión**. Economía inicial de Escala 2 recalibrada (`baseYield = 3.5`, costos base `180..880`) para evitar saltos prematuros en los primeros segundos.
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) compatible entre versiones (`v2` $\rightarrow$ `v3`).

---

## Los 5 Actos Espaciales (*Powers of Ten*)

| Acto | Escala Espacial | Unidad de Referencia | Arena Navegable y Evolución Ambiental |
| :--- | :--- | :--- | :--- |
| **Acto 1** | **Escala Microscópica** | Micras ($\mu\text{m}$) | Medio gelatinoso translúcido sobre placa de Petri biselada con micro-gotas, fibras/sedimento en paralaje sumergido (`Y = -2.5..-6.0`) y micro-colonias periféricas que brotan según Maestría. Avatar evolutivo (4 pares de flagelos largos, 6 orgánulos orbitales, cutícula Fresnel, filamentos de succión, Impulso `Shift` y Flujo `x2.0+`). |
| **Acto 2** | **Charco / Estanque** | Centímetros ($\text{cm}$) | Charco en laboratorio en ruinas rodeado por **orilla irregular de hormigón agrietado y húmedo en 360°** (rompiendo la silueta circular), 4 losas arquitectónicas alargadas con varillas expuestas, musgo húmedo luminiscente, 6 tuberías oxidadas con bridas, ondas de gotas cayendo del techo, derrame oleoso iridiscente y **Placa de Petri fracturada en 3 arcos especulares** en el centro. |
| **Acto 3** | **Bosque Muerto** | Metros / Kilómetros | *(Pendiente)* Terreno calcinado navegable con esporas fúngicas y redes de micelio luminoso. |
| **Acto 4** | **Continente** | Cientos de Kilómetros | *(Pendiente)* Relieve continental, llenado de cuencas fluviales y propagación de biomas. |
| **Acto 5** | **Planetaria (Escala Orbital)** | Miles de Kilómetros | *(Pendiente)* Globo orbital 3D, auroras biológicas y Extinción Controlada (**ADN Ancestral**). |

---

## Registro de Estado Actual e Hitos

### Completado
- [x] **Cierre de Calidad Comercial Escala 1 y Escala 2:**
  - Shaders orgánicos con ruido FBM y cáusticas animadas (`ZoneArenaFloor`, `PuddleWater`, `OrganicAura`, `PetriGlassLandmark`), cero anillos geométricos duros, Bloom contenido (`threshold = 1.25`, `clamp = 3.2`) y 100% partículas gaussianas suaves (`SoftParticle` + `Tex_SoftGlowCircle`).
  - **Diorama Escala 2 diferenciado:** orilla perimetral irregular de hormigón agrietado y húmedo, 4 losas arquitectónicas fracturadas con varillas expuestas y musgo reactivo, 6 tuberías con bridas, agua azul-petróleo con ondas concéntricas de gotas del techo, derrame químico iridiscente ámbar-cobre y monumento central de Placa de Petri partida en 3 arcos cristalinos.
  - **Transformación viva por Maestría (`0/6` $\rightarrow$ `6/6`):** en Escala 1 aumenta la claridad, partículas bokeh profundas y micro-colonias periféricas; en Escala 2 el agua pasa a turquesa cristalino, el musgo brilla y florecen 24 frondas algales.
  - **Avatar y Game Feel:** crecimiento de volumen (`1.0–1.58x`), 6 orgánulos luminosos orbitales, 4 pares de flagelos largos / 8 aletas coloniales, cutícula Fresnel reforzada, modo sobrealimentación (`x2.0+`), **filamentos luminosos de succión**, popups con contorno oscuro y color por Tier (`#24FFF0` / `#56FF9F` / `#FFD166`) e **Impulso Hidrodinámico (`Shift`)**.
  - **Brújula e Hitos de 60 minutos:** indicador pulsante fuera de cámara con flecha direccional + etiqueta y distancia (`QUISTE/NÓDULO/ESPORAS · XXm`), pulso en el borde del HUD, **4 Hitos Evolutivos Pasivos** (*Ósmosis Acelerada*, *Catálisis en Cadena*, *Vórtice de Flujo*, *Resonancia Primordial*) y economía de Escala 2 recalibrada.
  - Autoguardado local JSON con migración compatible (`saveVersion = 3`).

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto)**
- [ ] **Fase 5 — Acto 4 (Continente)**
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige ADN Ancestral)**
