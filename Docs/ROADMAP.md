# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental / Idle de Simulación Evolutiva 3D para PC (Unity URP)** con narrativa ambiental emergente y un sistema continuo de zoom out volumétrico al estilo *Powers of Ten*.

El jugador comienza observando una sola gota contaminada bajo condiciones microscópicas en una placa de Petri rota. Mediante estímulos químicos/térmicos directos en el espacio 3D y la evolución gradual de mutaciones biológicas, la biomasa proliferante purifica su entorno, transforma la química y luminiscencia del medio y habilita la expansión continua hacia escalas espaciales cada vez mayores — culminando en la restauración de un planeta entero.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, relación de aspecto panorámica 16:9.
- **Tono e identidad:** Ciencia ficción biológica atmosférica, orgánica y bioluminiscente. Fotografía macro científica + bioluminiscencia abisal + escala cosmológica. Sin estéticas infantiles, mascotas caricaturescas, anuncios ni dependencias móviles/nube.

---

## Los 5 Actos Espaciales (*Powers of Ten*)

| Acto | Escala Espacial | Unidad de Referencia | Escenario y Evolución Ambiental |
| :--- | :--- | :--- | :--- |
| **Acto 1** | **Escala Microscópica** | Micras ($\mu\text{m}$) | Gota translúcida contaminada sobre el cristal rayado de una placa de Petri fracturada. Bacterias extremófilas nadan entre toxinas ámbar; la evolución aclara el medio líquido hacia cian/esmeralda y desata mitosis y bioluminiscencia macro. |
| **Acto 2** | **Charco / Estanque** | Centímetros ($\text{cm}$) | Diorama oscuro de laboratorio en ruinas: hormigón húmedo agrietado, tubería/metal oxidado y la placa de Petri rota en el epicentro del charco. El agua tóxica opaca transiciona a turquesa cristalina con colonias de algas volumétricas bioluminiscentes. |
| **Acto 3** | **Bosque Muerto** | Metros / Kilómetros | Terreno calcinado cubierto de ceniza volcánica y niebla densa gris-verdosa. Las redes subterráneas de micelio violeta y cian conectan tocones y raíces, dando paso a brotes procedurales de flora restaurada. |
| **Acto 4** | **Continente** | Cientos de Kilómetros | Relieve continental ocre y árido donde la proliferación biológica excava y llena cuencas hídricas azules, propagando manchas de bioma esmeralda y corrientes atmosféricas sobre la corteza. |
| **Acto 5** | **Planetaria (Escala Orbital)** | Miles de Kilómetros | Globo 3D completo en el espacio profundo, con corteza restaurada, nubosidad dinámica, dispersión atmosférica azul-cian y auroras biológicas. Incluye el **Evento de Extinción Controlada** (Sistema de Prestige $\rightarrow$ **ADN Ancestral** para ciclos evolutivos posteriores). |

---

## Registro de Estado Actual e Hitos

### Completado
- [x] **Fase 1 — Limpieza y Reorientación 100% PC:**
  - Eliminación total de referencias móviles, controles táctiles (`OnScreenStick` / `OnScreenButton`), configuraciones de orientación portátil/horizontal móvil, textos `"TAP OR PRESS ANY KEY"` y dependencias visibles de Cloud Leaderboards, anuncios o IAP.
  - Retiro de la escena piloto previa (*MicroPlanet*: personaje naranja, disco verde y primitivas genéricas).
  - Regla de compilación estricta: validación por consola en 0 errores y pruebas directas en **Play Mode** sin generar `.exe` automáticos.
- [x] **Fase 2 — Documentación Maestra y Gobernanza:**
  - Creación de `/Docs/ROADMAP.md`, `/Docs/ART_BIBLE.md` y `/Docs/ARCHITECTURE.md`.
  - Actualización prioritaria de `AGENTS.md` exigiendo lectura previa de `/Docs/` antes de modificar código o escenas.
- [x] **Fase 3 — Vertical Slice Jugable (Escala 1 + Transición Real a Escala 2):**
  - `EconomyManager` basado en `double` + formateador de magnitudes (`K`, `M`, `B`, `T`, `Qa`...) y curvas exponenciales por `ScriptableObject`.
  - Bucle incremental con estímulo activo 3D (Pulso Químico/Térmico con onda luminosa, partículas e impulso físico por raycast) y 4 mutaciones con impacto 3D real (*Mitosis Extremófila*, *Flagelos Propulsores*, *Enzimas Purificadoras*, *Simbiosis Bioluminiscente*).
  - Shaders HLSL URP dedicados (`BioDroplet`, `MicrobeOrganism`, `PuddleWater`) y mallas/texturas procedurales orgánicas.
  - Cámara orbital Cinemachine 3 100% PC (clic derecho arrastrar, rueda para zoom, respiración sutil, ajuste dinámico de FOV y Depth of Field macro).
  - Motor `ScaleSpaceManager` con patrón *Scale-Space Swapping* conectando Escala 1 y Escala 2 mediante zoom out volumétrico continuo, puente de niebla exponencial e inspección `[1]`/`[2]`.
  - HUD minimalista sci-fi en español (16:9) + síntesis de audio subacuático/atmosférico procedural.

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto):** Shader de propagación de micelio sobre terreno calcinado, red de raíces luminosas y crecimiento procedural de brotes.
- [ ] **Fase 5 — Acto 4 (Continente):** Generación de relieve continental por altura, simulación visual de llenado de cuencas fluviales/oceánicas y frentes de biomasa.
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige):** Globo orbital 3D con atmósfera volumétrica, auroras boreales biológicas y sistema **ADN Ancestral** (Extinción Controlada).
- [ ] **Fase 7 — Persistencia Local y Pulido Final:** Árbol extendido de mutaciones por acto, narrativa ambiental emergente (registros de laboratorio / lecturas de escáner por hito) y guardado local completo para versión de distribución PC.
