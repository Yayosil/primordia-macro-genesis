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
   - **Vórtice de Absorción (`VortexSwirl.shader`, solo Era II) vs Impulso Flagelar (`Shift`, Era I y II), habilidades diegéticas:** El Vórtice permanece 100% oculto en Era I tanto en mecánicas como en UI/VFX; en mundo se renderizan **arcos crecientes diegéticos (`DiegeticAbilityArc.shader`)** alineados a cámara alrededor del jugador (`222°` para `Shift`, `318°` + 3 motas orbitales para `Espacio` solo en Era II) con destello de recarga lista y reposo translúcido (`0.32`), eliminando barras inferiores fijas. Impulso con proa parabólica (`Mesh_DashProwArc`), estela, anillos de cavitación y empuje contra depredadores desde Nvl 7. Vórtice escalado de `5.5u` (`3` brazos) a `18u` (`7` brazos).
   - **Frontera Exterior Letal Sin Muros Rígidos:** Suelos y orillas expandidos (`64m` en Era I, `76m` agua / `108m` orilla en Era II) sin paredes invisibles duras ni vacío de skybox; al cruzar el radio habitable emerge progresivamente **Desecación UV** (`ZoneArenaFloor.shader`) o **Corrosión Anóxica** (`PuddleWater.shader`) con partículas periféricas, vignette pulsante y regeneración centrada en `(0,0)`.
   - **Depredadores y Leviatanes 2x con Área 100% Orgánica (`PredatorManager` + `LeviathanOrganicArea.shader`):** *Bacteriófago* (`#FF2B4D`) + *Ameba Fagocítica* (`#FF5E2B`) en Era I; *Quetognato* (`#FF6A1A`) + *Hidra Cazadora* (`#FF2E63`) en Era II. **Leviatanes 2x** (*Coloso Metazoo* `7.8x` `#38F5E8`/`#FF4AD8` y *Coloso Eurípterido* `8.4x` `#8C3BFF`/`#2CFF9E`/`#FFAE33`) con sombra submarina, estela pesada y **descarga bioeléctrica territorial orgánica** (`fBm` + red Voronoi animada + 6 zarcillos `LineRenderer` + esporas circulares — **prohibidos círculos/aros geométricos**).
   - **Bichopedia Interactiva:** 5 pestañas categorizadas con emblemas cromáticos y etiquetas de color inmediato (`COMIDA · NUTRIENTE` `#38F59C`, `INOFENSIVO · ALIADO` `#24E5D8`, `TU ORGANISMO` `#7C9BFF`, `AMENAZA / PRESA COMESTIBLE` `#FF5A36` / `#4CFFFC`, `AMENAZA COLOSAL` `#FF2B4D`).
   - Popups biológicos legibles (`+ATP`, `+ARN`, `+PLÁSMIDO`) con contorno oscuro SDF, **filamentos luminosos de succión** y **flora bentónica/micro-plancton reactivos** en toda la arena.
4. **HUD Orgánico Dinámico Sin Spoilers, Flujo Metabólico y Brújula de Micro-Eventos:**
   - **HUD Superior Izquierdo Orgánico:** Velo translúcido difuminado sin marco rectangular rígido; **Emblema Vivo de Especie** que late y proyecta un halo de **Flujo Metabólico**, contador `NVL X` sin spoilers de tope, barra de XP líquida elástica, `PRÓXIMA EVOLUCIÓN: ???` sin nivel objetivo y **4 orbes bioluminiscentes misteriosos** de hitos evolutivos sin texto numérico. El botón `ASCENDER A II. ERA METAZOA` solo se revela al alcanzar el umbral interno.
   - **Quiste Nutritivo / Nódulo Algal** y **Corriente de Esporas:** acompañados por pulso de borde en HUD y **brújula direccional pulsante fuera de cámara** (`QUISTE/NÓDULO/ESPORAS · XXm`) con ancho derecho libre.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

- **Bloom Contenido (`SampleSceneProfile` + `VolumeAtmosphereController`):** `ACES` Tonemapping, `Bloom.threshold = 1.25`, `Bloom.intensity = 0.35–0.52`, `Bloom.clamp = 3.2`, y tope RGB explícito en shaders (`BioDroplet`, `PuddleWater`, `ZoneArenaFloor`, `OrganicAura`, `PetriGlassLandmark`, `DiatomCrystal`, `ShockwavePulse`, `VortexSwirl`, `LeviathanOrganicArea`, `DiegeticAbilityArc`, `MicrobeOrganism`, `SoftParticle`).
- **Partículas Suaves (`SoftParticle.shader` + `Tex_SoftGlowCircle`):** Textura procedural gaussiana hacia alfa `0` + máscara analítica en shader; prohibidos quads duros.
- **Shaders y UI (16:9 PC):** Shaders HLSL puros en código (prohibido editar `.shadergraph`). HUD principal sin cajas ni pies de controles rígidos; modales secundarios con contraste `#0B1218` translúcido y centro de pantalla despejado.
