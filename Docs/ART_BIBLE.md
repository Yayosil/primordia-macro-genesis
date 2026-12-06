# ART BIBLE — PRIMORDIA: Macro-Genesis

## 1. Tono y Dirección Artística
- **Identidad visual:** Ciencia ficción biológica atmosférica, orgánica y bioluminiscente.
- **Referencias directas:** Fotografía macro científica de laboratorio, bioluminiscencia abisal submarina y progresión escalar tipo *Powers of Ten*.
- **Prohibiciones absolutas:**
  - **NUNCA** usar estética caricaturesca, juvenil o *"cozy"* infantil.
  - **NUNCA** usar colores pastel saturados de juguete, ojos saltones, mascotas antropomórficas ni primitivas crudas (cubos o cilindros sin deformación orgánica ni detalle).
  - La vida debe sentirse **microscópica, viscosa, luminosa, frágil y alienígena-científica** dentro de un entorno oscuro, húmedo y contrastado.

---

## 2. Paletas de Color Oficiales por Escala (HEX Exactos)

### Escala 1 — Microscópica ($\mu\text{m}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Fondo / Cristal Oscuro** | Fondo abisal y cristal sucio de placa de Petri | `#081014` $\rightarrow$ `#12232B` |
| **Toxina Ámbar (Inicio)** | Suspensión ácida inicial antes de purificar | `#9E8A2E` |
| **Toxina Naranja Ácida** | Residuo químico denso / contraste cálido | `#C45C26` |
| **Bioluminiscencia Primaria** | Núcleos bacterianos, pulsos químicos, cian | `#19F5D8` |
| **Bioluminiscencia Orgánica** | Colonias extremófilas, vida esmeralda | `#4DFF88` |

### Escala 2 — Charco / Estanque ($\text{cm}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Hormigón Húmedo** | Losa agrietada de laboratorio en ruinas | `#2C3135` |
| **Metal Oxidado** | Tuberías, fragmentos corrosivos y escombros | `#5E3A28` |
| **Agua Tóxica Opaca** | Estado inicial del charco contaminado | `#3A4D2D` |
| **Agua Cristalina Purificada** | Transición enzimática progresiva | `#1CA8B8` |
| **Algas Bioluminiscentes** | Colonias volumétricas emergentes en agua | `#56FF9F` |

### Escala 3 — Bosque Muerto ($\text{m} / \text{km}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Ceniza Volcánica** | Suelo calcinado y tocones inertes | `#1D1E22` |
| **Niebla Densa** | Atmósfera gris-verdosa de posdesastre | `#2A3634` |
| **Micelio Subterráneo (Acento)** | Filamentos fúngicos profundos | `#8B5CF6` |
| **Micelio Activo (Cian)** | Nodos de transferencia de nutrientes | `#22D3EE` |
| **Vegetación Emergente** | Brotes procedurales restauradores | `#2ECC71` |

### Escala 4 — Continente ($10^2\text{ km}$)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Roca Árida** | Relieve continental erosionado ocre/gris | `#4A423B` |
| **Cuencas Hídricas** | Ríos y mares interiores recuperados | `#1E6091` |
| **Bioma Esmeralda** | Expansión continental de bosques y praderas | `#2D936C` |

### Escala 5 — Planetaria (Orbital)
| Rol Visual | Descripción | Código HEX |
| :--- | :--- | :--- |
| **Espacio Profundo** | Vacío orbital | `#04070D` |
| **Atmósfera (Scattering)** | Halo de dispersión azul-cian | `#38BDF8` |
| **Auroras Biológicas** | Bandas magnéticas luminiscentes | `#34D399` |

---

## 3. Iluminación y Post-Processing URP (PC)

Todo el flujo visual depende de **Universal Render Pipeline (URP) en modo HDR** con `PC_RPAsset` activo:

1. **Global Volume Obligatorio (`SampleSceneProfile`):**
   - **Tonemapping:** `ACES` para comprimir altas luces emisivas sin lavar los negros profundos (`#04070D`–`#081014`).
   - **Bloom:** Umbral calibrado (`threshold >= 1.10`, `intensity` dinámica `0.45`–`0.95` según *Simbiosis Bioluminiscente*) para que exclusivamente los núcleos HDR, pulsos químicos, esporas y algas luminosas resplandezcan **sin quemar la UI ni superficies opacas**.
   - **Depth of Field (Bokeh):** Enfoque macro agresivo en Escala 1 (distancia focal acoplada a la distancia real de la cámara orbital al centro de la gota, `focalLength` elevado y apertura macro), suavizándose progresivamente al hacer zoom out hacia Escala 2 y escalas superiores.
   - **Vignette:** Sutil (`#050B0E`, intensidad `0.28`–`0.35`, suavidad alta) para centrar la mirada en el espécimen vivo.
   - **Color Adjustments:** Ligero aumento de contraste y saturación controlada para mantener profundidad abisal.
2. **Niebla Exponencial (`FogMode.ExponentialSquared`):**
   - Sincronizada en color y densidad por escala desde `VolumeAtmosphereController`.
   - Durante las transiciones **Scale-Space Swapping**, la densidad de niebla se eleva en una curva acampanada como puente atmosférico continuo antes de asentarse en la nueva escala.

---

## 4. Reglas de Materiales y Shaders

- Usar materiales **URP Lit / Unlit** configurados con mapas de suavidad, normal, fresnel y emisión HDR, o **shaders HLSL limpios escritos directamente en código** (`.shader` dentro de `Assets/Primordia/Shaders/`).
- **REGLA CRÍTICA:** **PROHIBIDO editar archivos `.shadergraph` manualmente por texto** para evitar corrupción irreversible de grafos/GUIDs. Toda programación de shaders hecha por agente se realiza exclusivamente en HLSL (`.shader`) o propiedades de `Material`.
- Todas las mallas de entorno deben contar con textura o variación micro-superficial procedural (cristal rayado de placa de Petri, hormigón fisurado húmedo, óxido) y siluetas orgánicas o fracturadas creíbles.

---

## 5. Reglas de UI (16:9 PC — Escritorio)

- **Estética HUD:** Paneles minimalistas de instrumentación científica oscura.
- **Paleta UI exacta:**
  - Fondo de paneles: `#0B1218` al **80% de opacidad** (`rgba(11, 18, 24, 0.80)`).
  - Bordes finos de **1 px** en cian suave (`#19F5D8` al 40%–55% de opacidad).
  - Tipografía moderna limpia con **TextMeshPro**, texto primario blanco frío `#E6F4F8` y secundario/técnico `#7DA5B5`.
  - Acentos activos y progreso en cian `#19F5D8` y verde bioluminiscente `#4DFF88`.
- **Composición espacial:**
  - El centro de la pantalla (al menos el 65% central del viewport 16:9) **siempre debe permanecer despejado** para lucir el diorama 3D y las animaciones microscópicas/macro.
  - Sin botones gigantes táctiles de móvil, sin joysticks virtuales, sin textos genéricos tipo `"TAP OR PRESS ANY KEY"`.
  - Todo texto visible en pantalla debe estar redactado en **español** coherente con el lore científico de **PRIMORDIA**.
