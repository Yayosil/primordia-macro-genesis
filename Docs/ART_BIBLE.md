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
   - **Vórtice de Absorción (`VortexSwirl.shader`, solo Era II) vs Impulso Flagelar (`Shift`, Era I y II), habilidades diegéticas y zoom evolutivo:** El Vórtice permanece 100% oculto en Era I tanto en mecánicas como en UI/VFX; en mundo se renderizan **arcos crecientes diegéticos (`DiegeticAbilityArc.shader` con AA `fwidth`)** alineados a cámara alrededor del jugador (`222°` para `Shift`, `318°` + 3 motas orbitales para `Espacio` solo en Era II) con destello de recarga lista y reposo translúcido (`0.48`), eliminando barras inferiores fijas. Cámara con zoom-out progresivo (`+16.5%` de Forma 1 a Forma 4).
   - **Frontera Exterior Letal Sin Muros Rígidos y Entorno Extendido:** Suelos y orillas expandidos (`64m` en Era I; `118m` agua / `210m` orilla / `220m` lecho húmedo exterior en Era II para cero cortes negros) sin paredes invisibles duras ni vacío de skybox; en Era I el borde del caldo usa un **menisco líquido translúcido bajo (`0.22m`, `Mat_EvaporationMeniscus`)** integrado al plano evitando atravesar aros altos al cruzar hacia **Desecación UV** (`ZoneArenaFloor.shader`) o **Corrosión Anóxica** (`PuddleWater.shader`).
   - **Depredadores, Leviatanes 2x, Núcleo Mutagénico y Simbiontes Bioluminiscentes:** *Bacteriófago* (`#FF2B4D`) + *Ameba Fagocítica* (`#FF5E2B`) en Era I; *Quetognato* (`#FF6A1A`) + *Hidra Cazadora* (`#FF2E63`) en Era II. **Leviatanes 2x** (*Coloso Metazoo* y *Coloso Eurípterido*) con cadenas amortiguadas sin jitter, hitboxes multi-segmento al `88%` de silueta, descarga orgánica Voronoi alineada (`0.82 * areaRadius`) y desvío territorial hacia el **Núcleo Mutagénico** dorado-magenta (`#FFD166` / `#FF4AD8`) con brújula dedicada. En Era II, **Mantarrayas Abisales** (`Mat_AbyssalManta`) con tinte cian-turquesa calibrado (`_TintStrength = 0.18`, `_MaxHdr = 1.05`) y extremos violeta-aguamarina (`_WingTipColor`) sin quemarse a blanco.
   - **Bichopedia Interactiva (`25` fichas + `GUÍA Y HABILIDADES`):** 6 pestañas categorizadas con `RectMask2D` sin recortes, emblemas cromáticos y etiquetas inmediatas (`COMIDA · NUTRIENTE`, `INOFENSIVO · ALIADO`, `TU ORGANISMO`, `AMENAZA / PRESA COMESTIBLE`, `AMENAZA COLOSAL`, `GUÍA · MECÁNICA`).
   - Popups biológicos legibles (`+ATP`, `+ARN`, `+PLÁSMIDO`) con contorno oscuro SDF, **filamentos luminosos de succión** y **flora bentónica/micro-plancton reactivos** en toda la arena.
4. **UI de Vidrio Orgánico Sin Marcos, Cola de Avisos y Cierre `FIN DE LA DEMO`:**
   - **HUD Superior Izquierdo y Modales de Vidrio Orgánico:** Eliminados los marcos rectangulares rígidos de 1px en toda la interfaz (`_glassPanelSprite` redondeado translúcido con filamento luminoso superior/lateral suave). Emblema Vivo de Especie con halo de **Flujo Metabólico**, contador `NVL X` sin spoilers, `PRÓXIMA EVOLUCIÓN: ???`, **4 orbes misteriosos** y píldora `+N PTOS · ELEGIR [TAB]` con `DECIDIR LUEGO [TAB]` centrado bajo las 3 cartas pasivas. Carriles verticales exclusivos + cola secuencial para evitar todo solapamiento de avisos superiores; atajos dev encapsulados en `#if UNITY_EDITOR || DEVELOPMENT_BUILD` tras **`F12`**; y modal celebratorio **`FIN DE LA DEMO`** al completar Era II (`SEGUIR EXPLORANDO`, `REINICIAR DEMO`, `SALIR DEL JUEGO`).
   - **Quiste Nutritivo / Nódulo Algal** y **Corriente de Esporas:** acompañados por pulso de borde en HUD y **brújula direccional pulsante fuera de cámara** (`QUISTE/NÓDULO/ESPORAS · XXm`) con ancho derecho libre.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

- **Bloom Contenido (`SampleSceneProfile` + `VolumeAtmosphereController`):** `ACES` Tonemapping, `Bloom.threshold = 1.25`, `Bloom.intensity = 0.35–0.52`, `Bloom.clamp = 3.2`, y tope RGB explícito en shaders (`BioDroplet`, `PuddleWater`, `ZoneArenaFloor`, `OrganicAura`, `PetriGlassLandmark`, `DiatomCrystal`, `ShockwavePulse`, `VortexSwirl`, `LeviathanOrganicArea`, `DiegeticAbilityArc`, `MicrobeOrganism`, `SoftParticle`).
- **Partículas Suaves y Texturas (`SoftParticle.shader` + `ProceduralTextureFactory`):** Texturas procedurales con filtrado **Trilinear**, **mipmaps activados**, `anisoLevel = 4..8` en suelos/hormigón y dither anti-banding sobre caída quíntica/gaussiana suavizada con `fwidth` en shader; prohibidos bordes cuadrados o duros.
- **Shaders y UI (16:9 PC):** Shaders HLSL puros en código (prohibido editar `.shadergraph`). HUD principal sin cajas ni pies de controles rígidos; modales secundarios con contraste `#0B1218` translúcido y centro de pantalla despejado.
