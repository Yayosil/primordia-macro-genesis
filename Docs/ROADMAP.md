# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas con **profundidad subacuática en paralaje**, cáusticas animadas y **transiciones orgánicas por ruido FBM** (sin anillos radar vectoriales duros):
- **Zona Central Segura (Tier 1 — Moléculas de ATP):** Doble halo respiratorio cian sobre cáusticas cristalinas.
- **Zona Media Densa (Tier 2 — Cadenas de ARN / Fosfolípidos):** Hélices dobles esmeralda rotando sobre corrientes ricas.
- **Periferia Tóxica Difuminada (Tier 3 — Plásmidos Mutagénicos):** Cristales poliédricos dorado/violeta con motas orbitales en zonas corrosivas ámbar.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, 16:9.
- **Ritmo calibrado (~45–60 minutos por escala):** 6 ramas de mejora únicas por escala (`maxLevel = 14`), **Flujo Metabólico** (racha de recolección continua de `x1.0` a `x2.5` con modo de sobrealimentación visual al superar `x2.0`), **Impulso Hidrodinámico (`Shift`)**, **4 Hitos Evolutivos Pasivos** (25%, 50%, 75% y 100% de Maestría), **2 Micro-Eventos dinámicos** cada 55–85s (*Quiste Nutritivo / Nódulo Algal* y *Corriente de Esporas* con brújula direccional fuera de cámara), y evolución mediante **Maestría Total (6/6 ramas) + Biomasa de Ascensión**. Economía inicial de Escala 2 recalibrada (`baseYield = 3.5`, costos base `180..880`) para evitar saltos prematuros en los primeros segundos.
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) compatible entre versiones (`v2` $\rightarrow$ `v3`).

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

### Completado
- [x] **Identidad Biológica, 8 Formas Evolutivas (`???`), Audio de Dopamina y Vida Ambiental (Eras I y II):**
  - Onda del Pulso `[Espacio]` etérea y translúcida (`ShockwavePulse.shader` + anillo de 20 micro-partículas) y brújula de eventos con margen derecho seguro respecto al panel de mejoras.
  - Renombrado oficial en HUD y Bichopedia: **I. Era Procariota · Abiogénesis** y **II. Era Metazoa · Simbiogénesis**; recursos biológicos (*Moléculas de ATP*, *Cadenas de ARN*, *Plásmidos Mutagénicos*).
  - **8 Formas Taxonómicas radialmente distintas con paletas de alto contraste y `PlayerBaseHalo` (`0%`, `20%`, `45%`, `75%`):** Coacervado perlado, Arquea turquesa/lima, Eucariota índigo/oro, Diatomea nacarada (`DiatomCrystal.shader`), Volvox esmeralda/oro, Medusa magenta/rosa, Nudibranquio azul/coral/fucsia y Anomalocaris púrpura/oro/cian.
  - **Habilidades activas mejorables (`1..10`) e independientes de Maestría `6/6`:**
    - **Impulso Flagelar `[Shift]`** (Era I+, base `45`, escala `1.72x`) con *squash & stretch* de 3 fases, pliegue hidrodinámico de extremidades, anillos de cavitación perpendiculares, espiral de micro-burbujas y estela doble cromática.
    - **Vórtice de Absorción `[Espacio]`** (Era II+, base `420`, escala `1.75x`, radio `5.5u → 18u`, `3 → 7` brazos) con onda prismática + implosión en espiral que vuelve vulnerables a los depredadores regulares.
    - Notificaciones celebratorias de adquisición en Era I y Era II más botón compacto **`MEJORAR [NVL X/10]`** junto a cada barra inferior.
  - **Depredadores articulados (`PredatorManager`):** Daño real por contacto físico contra 4 especies multi-animadas (**Era I:** *Bacteriófago* + *Ameba Fagocítica*; **Era II:** *Quetognato* + *Hidra Cazadora*) que escalan progresivamente por tiempo en la Era (tope `4` en Era I, `5` en Era II).
  - **Sistema estándar de Leviatán de siguiente Era (`LeviathanProfile`):** Entra a los `180s` (máx. `2` a los `420s`, o `F5` debug) sin perseguir al jugador, no devorable, con sombra proyectada, estela y flexión bentónica (**Era I:** *Coloso Metazoo* con 7 tentáculos de 4 segmentos; **Era II:** *Coloso Eurípterido* pre-terrestre de 8 placas articuladas y 12 remos metacrónicos).
  - **Bichopedia Interactiva (`saveVersion = 5`):** Botón discreto inferior izquierdo **`BICHOPEDIA [B]`** con insignia `+N` de novedad, pausa automática (`Time.timeScale = 0f`), **24 entradas en 5 categorías** (*Tus Evoluciones*, *Comida y Nutrientes*, *Simbiontes*, *Depredadores*, *Leviatanes*) con etiqueta de Amenaza / Comida / Aliado.
  - **Audio subacuático orgánico:** Pentatónica cálida en octava `C4..E5` (marimba/gota), anti-spam grave/suave en aliados (`<= 22%`), whoosh hidrodinámico con cuerpo en el Dash, canto abisal de Leviatán y timbre cristalino de Bichopedia.
  - **Vida ambiental reactiva (`AmbientEcosystemController`):** 42 grupos de flora bentónica con física elástica y 60 micro-plancton GPU-instanciados que se apartan y dispersan al paso del jugador.

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto)**
- [ ] **Fase 5 — Acto 4 (Continente)**
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige ADN Ancestral)**
