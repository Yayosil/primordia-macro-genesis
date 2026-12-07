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
   - **Zona 3 — Periferia Tóxica Difuminada:** Mancha corrosiva ámbar/ácida borboteante (`#9E8A2E`, `#C45C26`) con bordes irregulares naturales. Genera **Catalizadores Tier 3** poliédricos dorados/violeta (`#F59E0B`, `#A855F7`).
2. **Profundidad 3D en Paralaje Sumergido (`Y = -2.5` a `-6.5`):**
   - El plano de juego líquido es translúcido (`Queue = Transparent-100`, `ZWrite Off`) para revelar un lecho profundo oscuro con fibras/sedimentos (Escala 1) o rocas y burbujas ascendentes (Escala 2).
3. **Evolución Física del Avatar y Aura Orgánica (`OrganicAura.shader`):**
   - El organismo suma físicamente pares adicionales de flagelos/aletas (hitos Nvl 1, 4, 8, 12), orgánulos luminosos internos (Metabolismo), cutícula Fresnel externa (Resistencia), estela líquida fluida y elasticidad *squash & stretch* al recolectar.
   - El campo de absorción se representa mediante un **aura orgánica ondulante** con pequeños filamentos sensoriales periféricos, tornándose ámbar pulsante únicamente dentro de zona tóxica.
4. **Flujo Metabólico y Micro-Eventos:**
   - A partir de **Flujo Metabólico `x2.0+`**, la estela del jugador y su aura ganan brillo esmeralda contenido (`max HDR 1.35`) junto con armónicos sutiles de recolección.
   - **Quiste Nutritivo / Nódulo Algal:** Masa orgánica gigante pulsante rodeada por aura de drenaje radial.
   - **Corriente de Esporas:** Flujo curvo de esporas luminosas con indicador direccional discreto en el borde del HUD cuando ocurre fuera de pantalla.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

- **Bloom Contenido (`SampleSceneProfile` + `VolumeAtmosphereController`):** `ACES` Tonemapping, `Bloom.threshold = 1.25`, `Bloom.intensity = 0.35–0.52`, `Bloom.clamp = 3.2`, y tope RGB explícito en shaders (`BioDroplet`, `PuddleWater`, `ZoneArenaFloor`, `OrganicAura`, `MicrobeOrganism`, `SoftParticle`).
- **Partículas Suaves (`SoftParticle.shader` + `Tex_SoftGlowCircle`):** Textura procedural gaussiana hacia alfa `0` + máscara analítica en shader; prohibidos quads duros.
- **Shaders y UI (16:9 PC):** Shaders HLSL puros en código (prohibido editar `.shadergraph`). Paneles HUD `#0B1218` al 80% con acentos por escala/rama y centro de pantalla despejado.
