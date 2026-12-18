# ART BIBLE — PRIMORDIA: Macro-Genesis

## 1. Tono y Dirección Artística
- **Identidad visual:** Ciencia ficción biológica atmosférica, orgánica y bioluminiscente.
- **Referencias directas:** Fotografía macro científica de laboratorio, bioluminiscencia abisal submarina y progresión escalar tipo *Powers of Ten*.
- **Prohibiciones absolutas:**
  - **NUNCA** usar estética caricaturesca, juvenil o *"cozy"* infantil.
  - **NUNCA** dibujar anillos vectoriales rígidos tipo "radar 2D" para separar zonas ni un aro geométrico duro para el área de recolección.
  - **NUNCA** quemar superficies ni centros luminosos a **blanco puro sólido**.
  - **NUNCA** renderizar partículas con bordes cuadrados duros; toda partícula debe usar caída radial gaussiana suave.

---

## 2. Estándar de Zonas Orgánicas, Paralaje y Evolución Visual

1. **Zonas Orgánicas por Ruido FBM y Cáusticas (Sin Anillos Duros):**
   - **Zona 1 — Central Segura (ATP):** Cáusticas líquidas en cian/turquesa (`#19F5D8` / `#1CA8B8`) sobre fondo abisal (`#081014`). Nodos **Tier 1 (ATP)** esféricos con doble halo respiratorio suave.
   - **Zona 2 — Media Densa (ARN):** Transición orgánica ondulante hacia esmeralda profunda (`#042E25`–`#14483A`). Nodos **Tier 2 (Cadenas de ARN)** en doble hélice móvil luminosa (`#4DFF88`).
   - **Zona 3 — Periferia Tóxica Difuminada (Plásmidos):** En **I. Era Procariota**, mancha corrosiva ámbar/ácida borboteante (`#9E8A2E`, `#C45C26`). En **II. Era Metazoa**, **derrame oleoso/químico iridiscente ámbar-cobre-violeta** sobre agua azul-petróleo con ondas concéntricas de gotas del techo. Genera **Tier 3 (Plásmidos Mutagénicos)** poliédricos dorados/violeta (`#FFD166`, `#A855F7`) con motas orbitales.
2. **Diorama Escala 2 (Charco en Ruinas) y Transformación Viva por Maestría (`0/6` $\rightarrow$ `6/6`):**
   - **Orilla irregular de hormigón húmedo (`360°`):** rompe la silueta de plato circular con entrantes/salientes naturales y textura agrietada visible (`#829098` / `#788892`), acompañada por losas arquitectónicas alargadas con varillas expuestas, tuberías oxidadas con bridas y la **Placa de Petri partida en 3 arcos cristalinos (`PetriGlassLandmark.shader`)** en el centro.
   - El plano líquido es translúcido (`Queue = Transparent-100`, `ZWrite Off`) revelando un lecho profundo sumergido (`Y = -2.5` a `-6.5`). Al subir la Maestría, el agua se vuelve turquesa cristalino, el musgo en grietas se ilumina y brotan micro-colonias y frondas algales.
3. **Evolución Taxonómica Radical (8 Especies de Alto Contraste), Habilidades por Era y Depredadores:**
   - **I. Era Procariota:** *Coacervado* (`#E8FFFF` perlado + núcleo turquesa) $\rightarrow$ *Arquea Flagelada* (`#1FFFD5` + `#A3FF3C` lima, 6 látigos) $\rightarrow$ *Eucariota Endosimbiótico* (`#6B6BFF` índigo + 5 mitocondrias `#FFD24C` doradas) $\rightarrow$ *Diatomea Cristalina* (`DiatomCrystal.shader`, núcleo nacarado aguamarina + iridiscencia magenta/oro + centro dorado).
   - **II. Era Metazoa:** *Colonia Volvox* (`#4DFFF0` + sub-esferas `#2CFF9E`/`#FFD84F`) $\rightarrow$ *Medusa Cnidaria* (`#FF4AD8` magenta + `#FFA8F2`/`#52FFFF` en 8 tentáculos) $\rightarrow$ *Nudibranquio Abisal* (`#36D1FF` azul eléctrico + 10 cerata `#FF6E4A`/`#FF59B4`/`#FFCA3A`) $\rightarrow$ *Anomalocaris Primordial* (`#9E4DFF` púrpura real + 10 lóbulos dorado/magenta + ojos `#3CFFFF`).
   - **`PlayerBaseHalo` + `OrganicAura.shader`:** halo blando teñido por especie que recorta la silueta sobre el lecho oscuro y opacidad interior reducida del aura sensorial.
   - **Vórtice de Absorción (`VortexSwirl.shader`, solo Era II) vs Impulso Flagelar (`Shift`, Era I y II), habilidades diegéticas y zoom evolutivo:** El Vórtice permanece 100% oculto en Era I tanto en mecánicas como en UI/VFX; en Era II usa mezcla alfa translúcida (`Blend SrcAlpha OneMinusSrcAlpha`), núcleo hueco nítido (`smoothstep(0.14, 0.34, dist)`) y doble espiral bioluminiscente para evitar manchas blancas en Release. En mundo se renderizan **arcos crecientes diegéticos (`DiegeticAbilityArc.shader` con AA `fwidth`)** alineados a cámara alrededor del jugador (`222°` para `Shift`, `318°` + 3 motas orbitales para `Espacio` solo en Era II) con destello de recarga lista y reposo translúcido (`0.48`), eliminando barras inferiores fijas. Cámara con zoom-out progresivo (`+16.5%` de Forma 1 a Forma 4).
   - **Frontera Exterior Letal Sin Muros Rígidos y Entorno Extendido:** Suelos y orillas expandidos (`64m` en Era I; `118m` agua / `210m` orilla / `220m` lecho húmedo exterior en Era II para cero cortes negros) sin paredes invisibles duras ni vacío de skybox; en Era I el borde del caldo usa un **menisco líquido translúcido bajo (`0.22m`, `Mat_EvaporationMeniscus`)** integrado al plano evitando atravesar aros altos al cruzar hacia **Desecación UV** (`ZoneArenaFloor.shader`) o **Corrosión Anóxica** (`PuddleWater.shader`).
   - **Depredadores, Leviatanes 2x Dañables, Núcleo Mutagénico, Frenesí (`x5`) y Simbiontes:** *Bacteriófago* (`#FF2B4D`) + *Ameba Fagocítica* (`#FF5E2B`) en Era I; *Quetognato* (`#FF6A1A`) + *Hidra Cazadora* (`#FF2E63`) en Era II. **Leviatanes 2x** (*Coloso Metazoo* y *Coloso Eurípterido*) con cadenas amortiguadas sin jitter, hitboxes multi-segmento al `88%` de silueta, descarga orgánica Voronoi alineada (`0.82 * areaRadius`), aceleración `2.0x` con estela dorada hacia el **Núcleo Mutagénico** dorado-magenta (`#FFD166` / `#FF4AD8`) y barra de vida diegética en mundo para el *Coloso Eurípterido* al ser dañado desde formas avanzadas de Era II (`Shift`, `Espacio` o simbiontes). Al maximizar activas, el Núcleo activa **Frenesí Mutagénico** (`60s` / `x5` Biomasa) con banner dorado-magenta. Simbiontes naturales (*Micro-Flagelado*, *Tardígrado*, *Micro-Plancton*, *Micro-Medusa* y *Mantarrayas Abisales* con `Mat_AbyssalManta` `_TintStrength = 0.18`, `_MaxHdr = 1.05`) progresan con la Era.
   - **Bichopedia Visual Interactiva (`52` fichas totales / `39` retratos + `GUÍA Y HABILIDADES` + `MI ORGANISMO` 3D en Vivo):** 7 pestañas categorizadas (incluyendo **`MI ORGANISMO`** con visor 3D ortográfico en tiempo real mediante `RenderTexture` en Layer `30` con arrastre interactivo y animación viva PBR, mapa radial de 6 ramas `X/5` y habilidades activas, más `RectMask2D` sin recortes en las fichas), **39 retratos 3D ortográficos horneados** (`PrimordiaCodexIconBaker`, cubriendo fauna, recursos, eventos y activos PBR de Era III), **14 fichas de `GUÍA Y HABILIDADES`** y copy limpio sin jerga innecesaria.
   - **Eventos Dobles, Siluetas 3D Únicas de Eventos/Pickups y Duelo Territorial Orgánico (`v0.3.1`):**
     - *Núcleo Mutagénico*: octaedro facetado dorado (`#FFD166`, `Mesh_MutagenicOctahedron`) rodeado por 2 anillos toroidales inclinados contrarrotantes (`#FF4AD8`, `Mesh_EnergyTorusRing`), sin esferas.
     - *Enzima Catalítica*: doble hélice vertical con peldaños (`#34F5B2`, `Mesh_VerticalDoubleHelix`) rotando suavemente sobre `Y` con destellos ascendentes (sin esferas ni prismas).
     - *Quiste Nutritivo / Nódulo Algal*: cúmulo celular multi-lobulado (`Mesh_MultiLobedCyst`, 6 lóbulos) con poros luminosos pulsantes.
     - *Corriente de Esporas*: 3 cintas fluidas animadas (`LineRenderer`) trazando la curva Bézier cuadrática + esporas cometa hidrodinámicas (`Mesh_CometSpore`) alineadas al vector de flujo.
     - *Caída de Detrito*: fragmento irregular angular fibroso (`Mesh_JaggedDetritusChunk`) sobre cráter sedimentario ámbar oscuro y partículas orgánicas ascendentes.
     - Brújulas direccionales independientes anti-solapamiento (`Evento 1`, `Evento 2`, `Núcleo Mutagénico`, `Duelo/Cadáver`), **Duelo Territorial 3D** con fase previa `Converging` desde posiciones reales, lluvia moderada de escombros telegrafiados durante el combate, hostilidad carmesí-violeta en Leviatanes provocados en Era II y cadáver 3D disolviéndose durante `28s`.
   - Popups biológicos legibles (`+ATP`, `+ARN`, `+PLÁSMIDO`) con contorno oscuro SDF, **filamentos luminosos de succión** y **flora bentónica/micro-plancton reactivos** en toda la arena.
   - **UI de Vidrio Orgánico Sin Marcos, Cola de Avisos y Cierre `FIN DE LA DEMO`:**
   - **HUD Superior Izquierdo y Modales de Vidrio Orgánico:** Eliminados los marcos rectangulares rígidos de 1px en toda la interfaz (`_glassPanelSprite` redondeado translúcido con filamento luminoso superior/lateral suave). Emblema Vivo de Especie con halo de **Flujo Metabólico**, contador `NVL X` sin spoilers, `PRÓXIMA EVOLUCIÓN: ???`, **4 orbes misteriosos** y píldora `+N PTOS · ELEGIR [TAB]` con `DECIDIR LUEGO [TAB]` centrado bajo las 3 cartas pasivas. Carriles verticales exclusivos + cola secuencial para evitar todo solapamiento de avisos superiores; atajos dev encapsulados en `#if UNITY_EDITOR || DEVELOPMENT_BUILD` tras **`F12`**; y modal celebratorio **`FIN DE LA DEMO`** al completar **Era III** (`SEGUIR EXPLORANDO`, `REINICIAR DEMO`, `SALIR DEL JUEGO`, anunciando **IV. Era Silvestre**).
   - **Quiste Nutritivo / Nódulo Algal** y **Corriente de Esporas:** acompañados por pulso de borde en HUD y **brújula direccional pulsante fuera de cámara** (`QUISTE/NÓDULO/ESPORAS · XXm`) con ancho derecho libre.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

- **Bloom Contenido (`SampleSceneProfile` + `VolumeAtmosphereController`):** `ACES` Tonemapping, `Bloom.threshold = 1.25`, `Bloom.intensity = 0.35–0.52`, `Bloom.clamp = 3.2`, y tope RGB explícito en shaders (`BioDroplet`, `PuddleWater`, `ZoneArenaFloor`, `OrganicAura`, `PetriGlassLandmark`, `DiatomCrystal`, `ShockwavePulse`, `VortexSwirl`, `LeviathanOrganicArea`, `DiegeticAbilityArc`, `MicrobeOrganism`, `SoftParticle`).
- **Partículas Suaves, Texturas y Seguridad en Build Release:** Texturas procedurales con filtrado **Trilinear**, **mipmaps activados**, `anisoLevel = 4..8` en suelos/hormigón y dither anti-banding sobre caída quíntica/gaussiana suavizada con `fwidth` en shader; prohibidos bordes cuadrados o duros. Todo shader VFX (`Assets/Primordia/Shaders/*.shader`) debe permanecer en `m_AlwaysIncludedShaders` y sus materiales/mallas serializados en escena para impedir reemplazos blancos por *shader stripping* en `.exe`.
- **Shaders y UI (16:9 PC):** Shaders HLSL puros en código (prohibido editar `.shadergraph`). HUD principal sin cajas ni pies de controles rígidos; modales secundarios con contraste `#0B1218` translúcido y centro de pantalla despejado.

---

## 4. Salto Gráfico Escala III (III. Era Micorrízica — Terreno Relieve 3D, Horizonte 360° y 19 Activos PBR)

- **Regla Híbrida de Era III (Fase 0+):** El terreno, las redes miceliales luminosas, las partículas y los efectos atmosféricos permanecen en código/shaders HLSL; **todos los props mayores y las criaturas complejas ingresan como `.FBX` PBR externos (Tripo3D)** según [ASSET_CATALOG_TRIPO3D.md](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Docs/ASSET_CATALOG_TRIPO3D.md).
- **Terreno Continuo `175m`, Height-Splat Blending (`12` Texturas PBR) y Horizonte 360° (`Bloques 1B/1C`):**
  - **Sin "plato flotante" ni anillo circular rígido:** Malla extendida hasta `r = 175m` (`TerrainRelief.cs`) rodeando el claro jugable con taludes y colinas FBM orgánicas (`+2.0m..+9.5m`) y borde polar deformado por ruido. Niebla progresiva de distancia (`58m..165m`) hacia el turquesa abisal y **panorámica de 2 capas en domo `182m` (`EraBackdropSilhouette.shader`)** con *rim-light* lejano atenuado para acompañar cámara orbital y `SSAO` activo sin cortes negros (`farClip >= 320m`).
  - **44 siluetas colosales (`__Era3BackdropRing`) + franja de transición (`28` props `1.5x–2.8x`):** Bases muestreadas sobre `TerrainRelief` y hundidas `-0.8m..-2.0m` para garantizar `0` flotaciones.
  - **`MycelialTerrain.shader` (4 capas x Albedo/Normal/Roughness `1K`):** Height-based splat blending con ruido FBM rompiendo bordes; calibración de **Suelo Ácido** (Zona 3) con grietas Voronoi/FBM nítidas, costra oscura mineral, micro-relieve normal y reflejo especular húmedo contenido (`std = 0.1425`, `grad = 0.0234`).
- **Red Micorrízica Orgánica Integrada (`Scale3MycorrhizalRig.cs`):** 7 enlaces entre los **`7` Nodos Madre PBR (`Prop_E3_MotherNode_01`)** mediante filamentos curvos y ramificados suavizados sobre el terreno (menor apariencia de cable neón), con brillo húmedo sobre el suelo y diferenciación controlada entre Nodos dormidos y despiertos vía MPB sin quemar `Bloom.threshold = 1.25`.
- **Bioma Fúngico PBR completo (`19/19` Tripo3D) y Cohesión Total de Jugabilidad (`Bloque 2 + Cohesión`):**
  - **Props (`9/9`):** `GiantMushroom`, `MossyRootArch`, `MushroomCluster`, `MossyLog`, `MotherNode` (`7` instancias), `StratifiedRock` (`6` rocas en arena) más los 3 props animados sobre `VisualRoot` sin colliders para eventos terrestres (`Prop_E3_MutagenicRelic_01` con 5 raíces, `Prop_E3_SporePod_01` con esporas gaussianas y `Prop_E3_AmberResin_01` con 4 raíces basales). La franja periférica de transición desatura/enfría sus tonos hacia la bruma abisal turquesa.
  - **Criaturas y Aliados (`7/7` + `AshArachnid` PBR):** Las 4 formas del jugador (*Anfípodo Saltador*, *Isópodo Acorazado*, *Salamandra Fúngica*, *Soberano Micorrízico*), *Escolopendra*, *Coloso Musgoso* y el aliado *Ácaro Simbiótico* (`Char_E3_SymbioticMite_01`) usan `.FBX` Tripo3D. En Era III los `TrailRenderer` se desactivan por completo y se reemplazan por **líneas de movimiento cinéticas** (`__Era3MotionLines`, `Stretched Billboard`, `<= 20` partículas neutras, apagadas en Showcase); la onda de impacto del *Isópodo* (`ShockwavePulseEffect`) usa polvo de humus y esporas gaussianas en lugar de aros/rayos verdes-blancos duros.
  - **Recolectables Enraizados (`3/3` `Pickup_E3_*`):** Pools instanciados sin sombras (`ShadowCastingMode.Off`) de `Pickup_E3_SporeCluster_01`, `Pickup_E3_AmberDrop_01` y `Pickup_E3_TruffleBulb_01` brotando sobre `TerrainRelief` sin giro arcade ni levitación; el evento aéreo `Corriente/Ráfaga` queda desactivado por completo en Era III.
  - **Balance de Iluminación Eras I–II:** Compresión cromática suave de altas luces en `MicrobeOrganism.shader` + ajuste de `keyLight`/ambiente en `VolumeAtmosphereController.cs` + material `URP/Lit` pizarra-petróleo en `SubmergedBedRock_*` (`Scale2PuddleRig.cs`) para leer facetas en rocas de Era II sin quemar microbios a blanco plano.
- **Bichopedia `39` retratos + `EvolutionTimelineUI`:** Retratos PBR de Era III rehorneados con luz consistente (Anfípodo, Isópodo, Salamandra, Soberano, Escolopendra, Arácnido PBR y Coloso), fichas completas de habilidades Era III, línea temporal (`0..3750 Ma`) y cierre `FIN DE LA DEMO` tras completar Era III.

---

## 5. Dirección Visual de Eras IV y V (Progresión Postapocalíptica y Escala Planetaria)

La narrativa ambiental escala de forma continua sin texto expositivo: el jugador descubre progresivamente que evoluciona sobre un mundo postapocalíptico reclamado por la bioluminiscencia.

### A. Era IV — Era Silvestre (Ruinas Industriales y Verticalidad Real)
- **Atmósfera e iluminación:** Transición de la penumbra fúngica a luz diurna filtrada con rayos volumétricos (*god-rays*) cálidos (`#E9F2C2` / `#C8D98A`) atravesando estructuras abiertas, neblina atmosférica verde-polvo y motas flotantes suaves.
- **Arquitectura reclamada:** Columnas de concreto agrietado (`#7C8278`), losas derrumbadas y vigas de acero oxidado (`#6B4736`) envueltas en lianas, musgo y helechos densos. El diseño del entorno prioriza **múltiples pisos, cornisas y desniveles** para soportar la mecánica de **planeo**.
- **Paleta y lectura de fauna:** Contraste entre el gris/óxido desaturado de las ruinas y los verdes selváticos e iridiscentes de las criaturas (*Draco Planeador* con membranas verde-esmeralda/ámbar traslúcidas, *Mantis Gigante* en verde oliva nítido y *Guiverno Ápice* en el dosel superior).

### B. Era V — Era Titánica (Escala Megaplanetaria y Bifurcación)
- **Atmósfera e iluminación:** Escala monumental con contraste dramático entre cielo tormentoso gris-azulado (`#3D4E59`) con relámpagos lejanos y haces de luz solar dorada rompiendo las nubes. Niebla de distancia profunda para enfatizar la altura de cientos de metros.
- **Arquitectura reclamada:** Rascacielos colapsados e inclinados (`Prop_E5_RuinedSkyscraper_01`) con fachadas esqueletizadas y puentes rotos, abrazados por árboles colosales (`Prop_E5_WorldTree_01`) y raíces gigantes recorridas por venas bioluminiscentes cian/esmeralda (`#2BFFB4` / `#19F5D8`).
- **Paleta y bifurcación final:**
  - **Rama Terrestre (`Char_E5_AntleredGuardian_01`):** Cuadrúpedo felino-cérvido acorazado en piedra/escamas esmeralda con astas ramificadas bioluminiscentes (`#4DFF88` / `#FFD166`) y huellas que encienden flora al pisar.
  - **Rama Aérea (`Char_E5_SkySovereign_01`):** Titán alado bioluminiscente diseñado para dominar corrientes de tormenta sobre las torres.
  - **Coloso Planetario (`Char_E5_WaterfallTitan_01`):** Megacriatura de roca estratificada, musgo y **cascadas de agua vivas** cayendo desde su lomo, actuando como referente visual de escala y eje del ciclo de Prestigio.

---

## 6. Estándar de Coherencia PBR y Prompt Maestro para Tripo3D (Eras III–V)

Para garantizar que todos los modelos externos luzcan del mismo juego en **PC (Steam)** y **Móviles (Android/iOS)**:

- **Shader y mapas URP:** Todo activo usa `Universal Render Pipeline/Lit` con `BaseMap`, `NormalMap` y `MetallicGlossMap` empacados automáticamente por `PrimordiaModelPostprocessor.cs`. Si el modelo lleva bioluminiscencia (`Emission`), respetar estrictamente el límite de Bloom de la Sección 3 (`Bloom.threshold = 1.25`, prohibido quemar a blanco sólido).
- **Presupuesto de texturas:** Resolución máxima `1024x1024` (`1K`), mipmaps y streaming activos, compresión `ASTC_6x6` en Android/iOS y `CompressedHQ` en PC.
- **Pivote y orientación:** Todos los prefabs apoyan en `Y = 0` (`min.y = 0.000`). Las criaturas (`Char_*`) miran hacia `+Z` en horizontal con `CapsuleCollider` alineado a su eje mayor. Para producción y exportación de animaciones en Eras IV y V, consultar las reglas obligatorias en [ASSET_CATALOG_TRIPO3D.md (Sec. 7)](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Docs/ASSET_CATALOG_TRIPO3D.md).
- **Plantilla obligatoria para imágenes de referencia (antes de subir a Tripo3D):**
  > `Single isolated 3D game asset concept of [DESCRIPCIÓN DEL PROP O CRIATURA], dark atmospheric bioluminescent sci-fi realism, detailed organic PBR textures ([MATERIALES Y ACENTOS DE COLOR DE LA ERA]), three-quarter front view, neutral symmetrical standing pose, full body completely visible, centered on a pure solid white background, soft even studio lighting, no ground, no cast shadows, no floating particles, no text, no watermark, clean silhouette for 3D reconstruction.`