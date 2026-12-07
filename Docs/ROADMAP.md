# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas con **profundidad subacuática en paralaje**, cáusticas animadas y **transiciones orgánicas por ruido FBM** (sin anillos radar vectoriales duros):
- **Zona Central Segura (Tier 1 — Moléculas de ATP):** Doble halo respiratorio cian sobre cáusticas cristalinas.
- **Zona Media Densa (Tier 2 — Cadenas de ARN / Fosfolípidos):** Hélices dobles esmeralda rotando sobre corrientes ricas.
- **Periferia Tóxica Difuminada (Tier 3 — Plásmidos Mutagénicos):** Cristales poliédricos dorado/violeta con motas orbitales en zonas corrosivas ámbar.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, 16:9.
- **Ritmo calibrado (~50–60 minutos por Era, progresión abierta de Niveles Evolutivos):** Progresión estilo *Vampire Survivors* donde toda Biomasa (ATP, ARN, Plásmidos, Eventos, Orbes y Caza) suma **XP de Era** con **curva temprana afinada** (`Nvl 1 → 2` en ~15–20s, `Nvl 1 → 10` en **~5.1 min** y `Nvl 1 → 45` en **~56.3 min** en ambas Eras). Al subir de nivel se abre el **selector modal secuencial de 3 cartas sin duplicados** (`[1]/[2]/[3]` o clic) con botón **`DECIDIR LUEGO [TAB]`** que guarda los puntos en una píldora (`+N PTOS · ELEGIR [TAB]`) manteniendo bloqueada la terna sorteada (cero *reroll* gratis), más **franja opcional** para **Impulso (`1..10`)** o **Vórtice (`1..10` en Era II)**. Si las 6 ramas pasivas se saturan, emergen cartas repetibles de sobrecarga. Un **Director Adaptativo** discreto (`1.15x..1.35x` sin penalizar nunca al jugador rápido) acelera suavemente el sustrato y micro-eventos si el ritmo real cae bajo lo esperado. En combate o zona letal exterior nunca se pierde nivel ni XP; atajos dev alternables con **`F12`** (`[1]/[2]`, `F5..F10`).
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) compatible entre versiones (`v2`–`v7` $\rightarrow$ `v8`) con estados extensibles por Era (`EraRuntimeState`).

---

## Los 5 Actos Espaciales (*Powers of Ten*)

| Acto | Escala Espacial | Unidad de Referencia | Arena Navegable y Evolución Ambiental |
| :--- | :--- | :--- | :--- |
| **Acto 1 — I. Era Procariota · Abiogénesis** | **Placa de Petri — Caldo Primordial** | Micras ($\mu\text{m}$) | Medio gelatinoso translúcido con fibras/sedimento en paralaje, micro-colonias vivas, flora bentónica y micro-plancton reactivo. **4 Formas Taxonómicas:** *Coacervado* (`0%`) $\rightarrow$ *Arquea Flagelada* (`20%`) $\rightarrow$ *Eucariota Endosimbiótico* (`45%`) $\rightarrow$ *Diatomea Cristalina* (`75%`), más aliados hasta *Tardígrados Bioluminiscentes*. |
| **Acto 2 — II. Era Metazoa · Simbiogénesis** | **Charco de Laboratorio — Ecosistema Colonial** | Centímetros ($\text{cm}$) | Orilla irregular de hormigón húmedo en 360°, losas con varillas, tuberías con bridas, gotas del techo, derrame iridiscente, Placa de Petri fracturada en 3 arcos cristalinos, flora/anémonas reactivas y cardúmenes de plancton. **4 Formas Taxonómicas:** *Colonia Volvox* (`0%`) $\rightarrow$ *Medusa Cnidaria* (`20%`) $\rightarrow$ *Nudibranquio Abisal* (`45%`) $\rightarrow$ *Anomalocaris Primordial* (`75%`), más aliados hasta *Mantarrayas Abisales*. |
| **Acto 3** | **Bosque Muerto** | Metros / Kilómetros | *(Pendiente)* Terreno calcinado navegable con esporas fúngicas y redes de micelio luminoso. |
| **Acto 4** | **Continente** | Cientos de Kilómetros | *(Pendiente)* Relieve continental, llenado de cuencas fluviales y propagación de biomas. |
| **Acto 5** | **Planetaria (Escala Orbital)** | Miles de Kilómetros | *(Pendiente)* Globo orbital 3D, auroras biológicas y Extinción Controlada (**ADN Ancestral**). |

---

## Registro de Estado Actual e Hitos

### Completado — Eras I y II en Pulido Comercial (Release Candidate)
- [x] **Pulido Final Comercial de Eras I y II (Balance Temprano, `DECIDIR LUEGO` Anti-Reroll, Director Adaptativo, Animaciones/Colisiones, Texturas Suaves y Prep Era III):**
  - **Curva temprana afinada (`saveVersion = 8`):** Piso XP calibrado (`Nvl 1 → 10` en ~5.1 min, `Nvl 1 → 45` en ~56.3 min en Eras I y II); botón **`DECIDIR LUEGO [TAB]`** con píldora `+N PTOS · ELEGIR [TAB]` y bloqueo estricto anti-reroll de las 3 cartas; **Director Adaptativo (`1.15x..1.35x`)** en nodos y eventos.
  - **Animaciones, cámara evolutiva y colisiones justas:** Inclinación orgánica (*banking/roll* y *pitch*) + respiración *idle* e interpolación suave en las 8 formas del jugador; cadenas amortiguadas sin jitter en *Quetognatos*, *Eurípteridos* y aliados desfasados (*Mantarrayas* cian-violeta, *Micro-Medusas*, *Tardígrados*); zoom evolutivo progresivo (`+16.5%` de Forma 1 a 4 en `OrbitalCameraRig`). Hitboxes multi-segmento reales (`~88%` de silueta en Leviatanes, daño de área alineado al borde Voronoi `0.82 * areaRadius`), prioridad frontal + `0.10s` de gracia en Dash Knockback (`Nvl 7+`) y separación amortiguada entre depredadores.
  - **Acabado visual y UI comercial:** Texturas procedurales Trilinear con mipmaps, `anisoLevel = 8`, dither anti-banding y AA por `fwidth` en shaders; menisco líquido translúcido bajo (`0.22m`) en Era I sin muro sólido; *Mantarrayas Abisales* bioluminiscentes; cartas con deltas legibles (`0.00` decimales); controles dev `[1]/[2]` ocultos por defecto tras `F12`; y arquitectura extensible (`EraRuntimeState`, `ScaleSpaceManager`, `EraPredatorProfile`, `BiologicalCodex`) lista para Era III.
- [x] **Identidad Biológica, 8 Formas Evolutivas (`???`), Audio de Dopamina y Vida Ambiental (Eras I y II):**
  - Onda del Pulso `[Espacio]` etérea y translúcida (`ShockwavePulse.shader` + anillo de 20 micro-partículas) y brújula de eventos con margen derecho seguro respecto al panel de mejoras.
  - Renombrado oficial en HUD y Bichopedia: **I. Era Procariota · Abiogénesis** y **II. Era Metazoa · Simbiogénesis**; recursos biológicos (*Moléculas de ATP*, *Cadenas de ARN*, *Plásmidos Mutagénicos*).
  - **Progresión XP estilo *Vampire Survivors* (`saveVersion = 7`, ~55.8 min/Era) y Cola Secuencial (`F10`):** Panel derecho fijo y cajas inferiores eliminados; HUD superior izquierdo orgánico sin bordes ni spoilers de nivel (`OrganicStatusVeil`, Emblema Vivo de Especie con halo de Flujo Metabólico y pulso cardiaco, `NVL X` sin tope visible, barra de XP elástica, `PRÓXIMA EVOLUCIÓN: ???` sin número objetivo y **4 orbes misteriosos de hito**). Selector secuencial de 3 cartas con contador `PUNTOS POR ELEGIR: N`, transición fluida (`0.14s`) entre elecciones múltiples (`F10` otorga +10 puntos reales sin auto-gasto) y cartas repetibles de sobrecarga al maximizar ramas.
  - **Indicadores Diegéticos de Habilidades y Frontera Exterior Letal Orgánica:** Arcos crecientes mundo-espacio alineados a cámara (`DiegeticAbilityArc.shader`) alrededor del jugador (`Shift` abajo-izquierda siempre visible; `Espacio` + 3 nodos orbitales abajo-derecha **100% ocultos en Era I**). Arena extendida sin muros rígidos hacia zona letal orgánica (**Desecación UV** en Era I / **Corrosión Anóxica** en Era II) con vignette rojo/violeta, chispas, alerta auditiva y respawn suave al centro `(0,0)` con burbujas de lisis y preservación del `100%` de nivel y XP.
  - **8 Formas Taxonómicas por Nivel (`1`, `10`, `21`, `34`) con paletas de alto contraste y `PlayerBaseHalo`:** Coacervado perlado, Arquea turquesa/lima, Eucariota índigo/oro, Diatomea nacarada (`DiatomCrystal.shader`), Volvox esmeralda/oro, Medusa magenta/rosa, Nudibranquio azul/coral/fucsia y Anomalocaris púrpura/oro/cian.
  - **Impulso Flagelar `[Shift]` con Proa Frontal y Empuje (`7..10`) + Vórtice 100% oculto en Era I:** Impulso centrado en Era I sin barra/aviso de Vórtice; animación de carga/estiramiento cranial con proa hidrodinámica luminosa (`Mesh_DashProwArc`) y chispas laterales; desde **Nivel 7** arrolla y empuja depredadores regulares sin recibir daño con aturdimiento (`0.75s`) e impacto sonoro. Al ascender a **Era II** aparece el **Vórtice de Absorción `[Espacio]`** (`5.5u → 18u`, `3 → 7` brazos).
  - **Depredadores articulados (`PredatorManager`):** Daño acotado a la XP del nivel actual sin pérdida de nivel contra 4 especies multi-animadas (**Era I:** *Bacteriófago* + *Ameba Fagocítica*; **Era II:** *Quetognato* + *Hidra Cazadora*).
  - **Leviatanes 2x más tempranos (`80s` / `240s`, o `F5`) con Habilidad de Área 100% Orgánica:** Escala duplicada (`7.8x` Era I, `8.4x` Era II) y descarga periódica (`18–22s`) renderizada mediante **`LeviathanOrganicArea.shader`** (turbulencia animada fBm/Voronoi + 6 zarcillos bioeléctricos `LineRenderer` + lluvia de esporas incandescentes + flexión de flora bentónica — **cero círculos ni aros geométricos**).
  - **Bichopedia Interactiva (`24/24` corregida):** Trigger ampliado de cardúmenes para *Micro-Plancton Ambiental* (`<= 6.0f`), pausa automática (`Time.timeScale = 0f`) e insignia `+N`.
  - **Audio subacuático orgánico:** Pentatónica cálida en octava `C4..E5` (marimba/gota), anti-spam grave/suave en aliados (`<= 22%`), whoosh hidrodinámico con cuerpo en el Dash, canto abisal de Leviatán y timbre cristalino de Bichopedia.
  - **Vida ambiental reactiva (`AmbientEcosystemController`):** 42 grupos de flora bentónica con física elástica y 60 micro-plancton GPU-instanciados que se apartan y dispersan al paso del jugador.

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto)**
- [ ] **Fase 5 — Acto 4 (Continente)**
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige ADN Ancestral)**
