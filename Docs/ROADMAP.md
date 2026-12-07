# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas con **profundidad subacuática en paralaje**, cáusticas animadas y **transiciones orgánicas por ruido FBM** (sin anillos radar vectoriales duros):
- **Zona Central Segura (Tier 1 — Moléculas de ATP):** Doble halo respiratorio cian sobre cáusticas cristalinas.
- **Zona Media Densa (Tier 2 — Cadenas de ARN / Fosfolípidos):** Hélices dobles esmeralda rotando sobre corrientes ricas.
- **Periferia Tóxica Difuminada (Tier 3 — Plásmidos Mutagénicos):** Cristales poliédricos dorado/violeta con motas orbitales en zonas corrosivas ámbar.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, 16:9.
- **Ritmo calibrado (~50–60 minutos por Era, Nivel Evolutivo `1 → 45`):** Progresión estilo *Vampire Survivors* donde toda Biomasa (ATP, ARN, Plásmidos, Eventos, Orbes y Caza) suma **XP de Era**. Al subir de nivel se pausa brevemente la acción para abrir un **selector modal de 3 cartas pasivas aleatorias sin duplicados** (`[1]/[2]/[3]` o clic) más una **franja opcional separada** para invertir 1 Punto de Habilidad en **Impulso Flagelar (`1..10`)** o **Vórtice (`1..10` en Era II)**. Formas Taxonómicas por nivel (`1`, `10`, `21`, `34`), **4 Hitos Evolutivos Pasivos** (`12`, `23`, `34`, `45`), y **Ascensión a Era II en Nivel 45** sin exigir maximizar las 6 ramas. En combate, el daño solo resta un porcentaje acotado de la XP del nivel actual (nunca baja de nivel). Atajos de depuración: `F9` (`+1` nivel / abre modal) y `F10` (`+10` niveles).
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) compatible entre versiones (`v2`–`v5` $\rightarrow$ `v6`).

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
  - **Progresión XP estilo *Vampire Survivors* (`saveVersion = 6`, Niveles `1 → 45` en ~55.8 min/Era):** Panel derecho lateral fijo eliminado para despejar toda la vista derecha; HUD superior izquierdo renovado con barra de XP, nivel `X / 45` y objetivo de Ascensión en Nivel `45`. Modal de 3 cartas pasivas sin duplicados al subir de nivel + franja inferior opcional para habilidades activas (`1..10`).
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
