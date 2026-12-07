# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas con **profundidad subacuática en paralaje**, cáusticas animadas y **transiciones orgánicas por ruido FBM** (sin anillos radar vectoriales duros):
- **Zona Central Segura (Tier 1):** Esporas cian con halo suave sobre cáusticas cristalinas.
- **Zona Media Densa (Tier 2):** Lípidos/algas móviles esmeralda sobre corrientes ricas.
- **Periferia Tóxica Difuminada (Tier 3):** Mancha corrosiva ámbar/ácida borboteante que ralentiza sin resistencia, pero genera Catalizadores poliédricos de alto valor.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, 16:9.
- **Ritmo calibrado (~45–60 minutos por escala):** 6 ramas de mejora únicas por escala (`maxLevel = 14`), **Flujo Metabólico** (racha de recolección continua de `x1.0` a `x2.5`), **2 Micro-Eventos dinámicos** cada 55–85s (*Quiste Nutritivo / Nódulo Algal* y *Corriente de Esporas*), y evolución mediante **Maestría Total (6/6 ramas) + Biomasa de Ascensión**.
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) compatible entre versiones (`v2` $\rightarrow$ `v3`).

---

## Los 5 Actos Espaciales (*Powers of Ten*)

| Acto | Escala Espacial | Unidad de Referencia | Arena Navegable y Evolución Ambiental |
| :--- | :--- | :--- | :--- |
| **Acto 1** | **Escala Microscópica** | Micras ($\mu\text{m}$) | Medio gelatinoso translúcido sobre placa de Petri biselada con micro-gotas en el vidrio, fibras y sedimento en paralaje sumergido (`Y = -2.5..-6.0`). Avatar evolutivo (4 pares de flagelos progresivos, orgánulos internos, cutícula Fresnel, aura orgánica y *squash & stretch*) y ramas celulares dedicadas. |
| **Acto 2** | **Charco / Estanque** | Centímetros ($\text{cm}$) | Charco amplio en laboratorio en ruinas entre losas biseladas con musgo bioluminiscente húmedo, tuberías con bridas/remaches, lecho sumergido con burbujas ascendentes y la Placa de Petri fracturada del Acto 1 en el centro. Avatar Núcleo Simbiótico con estela acuática y ramas coloniales únicas (*Nado Hidrodinámico*, *Red de Absorción*, *Digestión Simbiótica*, *Cutícula Anticorrosiva*, *Floración Algal*, *Enjambre Colonial*). |
| **Acto 3** | **Bosque Muerto** | Metros / Kilómetros | *(Pendiente)* Terreno calcinado navegable con esporas fúngicas y redes de micelio luminoso. |
| **Acto 4** | **Continente** | Cientos de Kilómetros | *(Pendiente)* Relieve continental, llenado de cuencas fluviales y propagación de biomas. |
| **Acto 5** | **Planetaria (Escala Orbital)** | Miles de Kilómetros | *(Pendiente)* Globo orbital 3D, auroras biológicas y Extinción Controlada (**ADN Ancestral**). |

---

## Registro de Estado Actual e Hitos

### Completado
- [x] **Vertical Slice Comercial Escala 1 y Escala 2:**
  - Shaders orgánicos con ruido FBM y cáusticas animadas (`ZoneArenaFloor`, `PuddleWater`, `OrganicAura`), cero anillos geométricos duros, Bloom contenido (`threshold = 1.25`, `clamp = 3.2`) y 100% partículas gaussianas suaves (`SoftParticle` + `Tex_SoftGlowCircle`).
  - Capas de profundidad paralaje 3D sumergidas (`Y = -2.5..-6.0`), gotículas en cristal de Petri, losas biseladas con musgo, tuberías con bridas y monumento central de Placa de Petri rota en Escala 2.
  - Evolución física progresiva del jugador (pares de flagelos en hitos 1/4/8/12, aura orgánica con motas sensoriales, orgánulos internos, cutícula Fresnel, estelas líquidas y *squash & stretch*).
  - Identidad propia de las **6 ramas de mejora** al pasar de Escala 1 a Escala 2.
  - Mayor densidad inicial de nodos (+40% base, siluetas 3-tier claras), sistema de racha **Flujo Metabólico (`x1.0–x2.5`)** y **2 Micro-Eventos dinámicos** (*Quiste Nutritivo / Nódulo Algal* y *Corriente de Esporas*) con indicador fuera de cámara.
  - Autoguardado local JSON con migración compatible (`saveVersion = 3`).

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto)**
- [ ] **Fase 5 — Acto 4 (Continente)**
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige ADN Ancestral)**
