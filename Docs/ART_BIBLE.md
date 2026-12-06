# ART BIBLE — PRIMORDIA: Macro-Genesis

## 1. Tono y Dirección Artística
- **Identidad visual:** Ciencia ficción biológica atmosférica, orgánica y bioluminiscente.
- **Referencias directas:** Fotografía macro científica de laboratorio, bioluminiscencia abisal submarina y progresión escalar tipo *Powers of Ten*.
- **Prohibiciones absolutas:**
  - **NUNCA** usar estética caricaturesca, juvenil o *"cozy"* infantil.
  - **NUNCA** quemar superficies ni centros luminosos a **blanco puro sólido**.
  - **NUNCA** renderizar partículas con bordes cuadrados duros; toda partícula debe usar caída radial gaussiana suave.

---

## 2. Paletas de Color Oficiales por Escala y Zonas (HEX Exactos)

### Zonas Radiales de Recolección (Escalas 1 y 2)
- **Zona 1 — Central Segura:** Nodos **Tier 1** en cian biológico suave (`#19F5D8`), fondo abisal despejado (`#081014` a `#12232B`).
- **Zona 2 — Media Densa:** Nodos **Tier 2** móviles en esmeralda brillante (`#4DFF88`), corrientes orgánicas más ricas.
- **Zona 3 — Periferia Tóxica:** Neblina y tintado ámbar/corrosivo (`#9E8A2E`, `#C45C26`) que ralentiza el desplazamiento sin Resistencia Extremófila, generando **Catalizadores Tier 3** dorado/violeta bioluminiscente (`#F59E0B`, `#A855F7`).

### Escala 1 — Microscópica ($\mu\text{m}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Fondo / Cristal Oscuro** | Fondo abisal y cristal rayado de placa de Petri | `#081014` $\rightarrow$ `#12232B` |
| **Toxina Ámbar / Corrosiva** | Perímetro tóxico Zona 3 | `#9E8A2E` / `#C45C26` |
| **Bioluminiscencia Tier 1** | Cian suave / Núcleo del organismo | `#19F5D8` |
| **Bioluminiscencia Tier 2** | Esmeralda orgánica / Lípidos móviles | `#4DFF88` |
| **Catalizador Tier 3** | Dorado / Violeta abisal de alto valor | `#F59E0B` / `#A855F7` |

### Escala 2 — Charco / Estanque ($\text{cm}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Hormigón Húmedo** | Losas fracturadas de laboratorio en ruinas | `#2C3135` |
| **Metal Oxidado** | Tuberías y escombros corrosivos navegables | `#5E3A28` |
| **Agua Tóxica / Cristalina** | Centro turquesa limpio $\rightarrow$ borde ácido ámbar | `#1CA8B8` / `#3A4D2D` |
| **Algas Bioluminiscentes** | Colonias volumétricas contenidas en agua | `#56FF9F` |

### Escalas 3–5 (Referencia Oficial)
- **Escala 3 (Bosque Muerto):** Ceniza `#1D1E22`, Niebla `#2A3634`, Micelio `#8B5CF6` / `#22D3EE`, Flora `#2ECC71`.
- **Escala 4 (Continente):** Roca `#4A423B`, Cuencas `#1E6091`, Bioma `#2D936C`.
- **Escala 5 (Planetaria):** Espacio `#04070D`, Atmósfera `#38BDF8`, Auroras `#34D399`.

---

## 3. Reglas Estrictas de Bloom, Iluminación y Partículas (PC URP)

1. **Bloom Contenido Obligatorio (`SampleSceneProfile` + `VolumeAtmosphereController`):**
   - **Tonemapping:** `ACES` obligatorio.
   - **Bloom.threshold:** Entre `1.15` y `1.35` (**valor estándar: `1.25`**) para filtrar reflejos especulares y superficies opacas.
   - **Bloom.intensity:** Entre `0.35` y `0.55` (**valor estándar: `0.42`** en Escala 1, `0.38` en Escala 2).
   - **Bloom.clamp:** Activado entre `3.0` y `4.0` (**valor estándar: `3.2`**) para evitar saturación aditiva a blanco puro cuando coinciden ondas de pulso, organismos y agua.
   - **Límite HDR en Shaders:** Todos los shaders bioluminiscentes (`BioDroplet`, `PuddleWater`, `MicrobeOrganism`, `SoftParticle`) acotan su salida final RGB con `min(color, ...)` para conservar matices cian/esmeralda/ámbar vivos sin perder detalle.
2. **Partículas Suaves Obligatorias (`SoftParticle.shader` + `Tex_SoftGlowCircle`):**
   - Todos los `ParticleSystem` y efectos de recolección/pulso deben asignar la textura procedural `Tex_SoftGlowCircle` (caída gaussiana suave hacia alfa `0` antes de los bordes del quad) y el shader `Primordia/SoftParticle`.
   - Está estrictamente prohibido usar shaders opacos o quads cuadrados sin máscara radial.
3. **Depth of Field y Cámara de Seguimiento:**
   - Enfoque Bokeh acoplado a la distancia entre cámara y el jugador (`aperture = 5.4`, `focalLength = 52` en Escala 1; `aperture = 8.0`, `focalLength = 42` en Escala 2), manteniendo nitidez total en el jugador, su anillo de absorción y los nodos cercanos.

---

## 4. Reglas de Shaders y UI (16:9 PC)
- **Shaders:** Escritos exclusivamente en código HLSL limpio dentro de `Assets/Primordia/Shaders/`. **Prohibido** editar archivos `.shadergraph` manualmente por texto.
- **HUD 16:9 PC:** Paneles `#0B1218` al 80% con borde fino 1px cian (`#19F5D8` al 45%), tipografía limpia TMP en español, centro de pantalla despejado para navegación activa, indicador de Maestría (`X/6`), cooldown del Pulso de Absorción y popups numéricos discretos sin saturar la vista.
