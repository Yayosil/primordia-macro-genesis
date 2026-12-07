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
   - **Zona 1 — Central Segura:** Cáusticas líquidas sutiles en cian/turquesa (`#19F5D8` / `#1CA8B8`) sobre fondo abisal (`#081014`). Nodos **Tier 1** esféricos con halo circular suave.
   - **Zona 2 — Media Densa:** Transición orgánica ondulante por ruido FBM hacia esmeralda profunda (`#042E25`–`#14483A`). Nodos **Tier 2** elongados móviles con oscilación orgánica (`#4DFF88`).
   - **Zona 3 — Periferia Tóxica Difuminada:** En Escala 1, mancha corrosiva ámbar/ácida borboteante (`#9E8A2E`, `#C45C26`). En Escala 2, **derrame oleoso/químico iridiscente ámbar-cobre-violeta** sobre agua azul-petróleo con ondas concéntricas periódicas de gotas cayendo del techo del laboratorio. Genera **Catalizadores Tier 3** poliédricos dorados/violeta (`#F59E0B`, `#A855F7`).
2. **Diorama Escala 2 (Charco en Ruinas) y Transformación Viva por Maestría (`0/6` $\rightarrow$ `6/6`):**
   - **Orilla irregular de hormigón húmedo (`360°`):** rompe la silueta de plato circular con entrantes/salientes naturales y textura agrietada visible (`#829098` / `#788892`), acompañada por losas arquitectónicas alargadas con varillas expuestas, tuberías oxidadas con bridas y la **Placa de Petri partida en 3 arcos cristalinos (`PetriGlassLandmark.shader`)** en el centro.
   - El plano líquido es translúcido (`Queue = Transparent-100`, `ZWrite Off`) revelando un lecho profundo sumergido (`Y = -2.5` a `-6.5`). Al subir la Maestría, el agua se vuelve turquesa cristalino, el musgo en grietas se ilumina y brotan micro-colonias y frondas algales.
3. **Evolución Morfológica del Avatar, Filamentos, Impulso (`Shift`) y Aura Orgánica (`OrganicAura.shader`):**
   - El organismo crece notoriamente (`1.0–1.58x`), despliega hasta 4 pares de flagelos largos / 8 aletas nadadoras, **6 orgánulos luminosos orbitales**, cutícula Fresnel reforzada y estela líquida densa con partículas suaves de sobrealimentación al superar **Flujo `x2.0+`** o activar el **Impulso Hidrodinámico (`Shift`)**.
   - Los nodos atraídos dibujan **filamentos/zarcillos luminosos de succión** hacia el jugador y muestran popups de biomasa con contorno oscuro y código de color por Tier (`#24FFF0` Tier 1, `#56FF9F` Tier 2, `#FFD166` Tier 3).
4. **Flujo Metabólico, Hitos Evolutivos y Brújula de Micro-Eventos:**
   - **4 Hitos Evolutivos Pasivos** por escala (`25%` *Ósmosis Acelerada*, `50%` *Catálisis en Cadena*, `75%` *Vórtice de Flujo*, `100%` *Resonancia Primordial*).
   - **Quiste Nutritivo / Nódulo Algal** y **Corriente de Esporas:** acompañados por pulso de borde en HUD y **brújula direccional pulsante fuera de cámara** (`QUISTE/NÓDULO/ESPORAS · XXm`) proyectada en zona despejada de HUD.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

- **Bloom Contenido (`SampleSceneProfile` + `VolumeAtmosphereController`):** `ACES` Tonemapping, `Bloom.threshold = 1.25`, `Bloom.intensity = 0.35–0.52`, `Bloom.clamp = 3.2`, y tope RGB explícito en shaders (`BioDroplet`, `PuddleWater`, `ZoneArenaFloor`, `OrganicAura`, `PetriGlassLandmark`, `MicrobeOrganism`, `SoftParticle`).
- **Partículas Suaves (`SoftParticle.shader` + `Tex_SoftGlowCircle`):** Textura procedural gaussiana hacia alfa `0` + máscara analítica en shader; prohibidos quads duros.
- **Shaders y UI (16:9 PC):** Shaders HLSL puros en código (prohibido editar `.shadergraph`). Paneles HUD `#0B1218` al 80% con acentos por escala/rama y centro de pantalla despejado.
