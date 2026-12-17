# ASSET CATALOG TRIPO3D — PRIMORDIA: Macro-Genesis

> **Alcance:** Catálogo maestro de los **22 activos MVP externos (`.FBX` PBR)** para las **Eras III, IV y V** generados mediante flujo *Imagen de Referencia $\rightarrow$ Tripo3D $\rightarrow$ Unity URP*.  
> **Regla de Arquitectura Permanente (Fase 0+):** Queda prohibido el modelado procedural para props mayores y criaturas complejas a partir de Era III. El terreno, redes miceliales, agua/cascadas, partículas y atmósfera permanecen en código y shaders HLSL.

---

## 1. Pipeline de Exportación, Rutas y Compuertas Técnicas

| Parámetro | Estándar Obligatorio |
| :--- | :--- |
| **Entrada `.FBX`** | `Assets/Primordia/Models/Era3/`, `Era4/`, `Era5/` |
| **Salida Prefabs** | `Assets/Primordia/Prefabs/Era3/`, `Era4/`, `Era5/` |
| **Procesado automático** | `PrimordiaModelPostprocessor.cs` + `PrimordiaAssetValidator.cs` (`Primordia → Fase 0 → Auditar y Generar Prefabs Era3`) |
| **Presupuesto de triángulos** | `Prop_* <= 6,500` tris (props héroe Era IV–V `<= 9,000` tris) · `Char_* <= 16,500` tris |
| **Shader y mapas URP** | `Universal Render Pipeline/Lit` con `BaseMap`, `NormalMap` (`NormalMap=True`) y `MetallicGlossMap` empacado. Cero materiales `Standard` o nulos. |
| **Emisión / Bloom** | Bioluminiscencia acotada al umbral `Bloom.threshold = 1.25` (`ART_BIBLE.md` Sec. 3); prohibido quemar a blanco puro sólido. |
| **Texturas y optimización** | Máx. `1024x1024` (`1K`), mipmaps + streaming activos, compresión `ASTC_6x6` (Android/iOS) y `CompressedHQ` (PC). **GPU Instancing obligatorio** en props repetidos. |
| **Pivote, orientación y colisión** | Pivote apoyado en suelo (`min.y = 0.000`). Criaturas `Char_*` en postura horizontal mirando a `+Z` con `CapsuleCollider` eje `Z`; props verticales con `CapsuleCollider` eje `Y`. |
| **Rig en Tripo3D (`Char_*`)** | Exportar con **`Exportar esqueleto`** activo $\rightarrow$ Unity configura `Animation Type = Generic` + `Avatar` automático. |
| **Higiene de nombres** | Prefijo estricto (`Prop_E[3\|4\|5]_Nombre_01.fbx` / `Char_E[3\|4\|5]_Nombre_01.fbx`). Prohibidas dobles extensiones (`.fbx.fbx`) o `.meta` huérfanos. |

---

## 2. Plantilla Maestra de Imagen de Referencia (Pre-Tripo3D)

Antes de subir cualquier concepto a Tripo3D, generar la imagen de referencia siguiendo esta estructura exacta de `Docs/ART_BIBLE.md`:

> `Single isolated 3D game asset concept of [DESCRIPCIÓN DEL PROP O CRIATURA], dark atmospheric bioluminescent sci-fi realism, detailed organic PBR textures ([MATERIALES Y ACENTOS DE COLOR DE LA ERA]), three-quarter front view, neutral symmetrical standing pose, full body completely visible, centered on a pure solid white background, soft even studio lighting, no ground, no cast shadows, no floating particles, no text, no watermark, clean silhouette for 3D reconstruction.`

---

## 3. Lote Era III — III. Era Micorrízica (8 Activos MVP · Fase 1)

**Paleta y materiales:** Humus húmedo, pizarra gris erosionada, corteza oscura, musgo profundo (`#1B2418` / `#2E3B23` / `#594633`) y bioluminiscencia ámbar cálido (`#FFB347`), turquesa (`#19F5D8`) y oro en trufas (`#FFD166`).

| # | Archivo `.FBX` / Prefab | Rol en Escena | Tope Tris | Collider / Rig | Notas de Arte y Estado |
| :-: | :--- | :--- | :---: | :--- | :--- |
| 1 | `Prop_E3_GiantMushroom_01` | Hongo gigante (landmark + soporte de *Trufas de Dosel*) | `<= 6,500` | `Capsule (Y)` · GPU Instancing | **Validado e Integrado** (`5,474` tris, `URP/Lit` + `ASTC 1K`). Destructible por Coloso con descenso seguro de Trufa de Dosel y regeneración orgánica. |
| 2 | `Prop_E3_MossyRootArch_01` | Arco natural de raíces con musgo | `<= 6,500` | `Capsule (Y)` | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `Era3AssetRegistry`). Obstáculo sólido para fauna regular y colapsable por Coloso con respawn orgánico. |
| 3 | `Prop_E3_MushroomCluster_01` | Cúmulo denso de setas fúngicas | `<= 6,500` | `Capsule (Y)` · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `Era3AssetRegistry`). Vegetación aplastable elásticamente con nube de esporas y recuperación. |
| 4 | `Prop_E3_MossyLog_01` | Tronco caído musgoso (obstáculo saltable con `[E]`) | `<= 6,500` | `Capsule (Z)` · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `Era3AssetRegistry`). Rodeado con histéresis por depredadores, saltable con `[E]` y colapsable por Coloso. |
| 5 | `Char_E3_FungalSalamander_01` | Jugador Forma 3 (*Salamandra Fúngica*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Validado e Integrado con Esqueleto** (`URP/Lit` + `ASTC 1K`). Re-exportado con huesos; animado en `LateUpdate()` por `ProceduralRigLocomotion` (`4/4` patas/rodillas, cola y estados). |
| 6 | `Char_E3_ArmoredIsopod_01` | Jugador Forma 2 (*Isópodo Acorazado*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Validado e Integrado con Esqueleto** (`URP/Lit` + `ASTC 1K`). Onda metacrónica en `8/8` patas y rodillas vía `boneWeights` + capas de estado. |
| 7 | `Char_E3_GiantCentipede_01` | Depredador (*Escolopendra / Ciempiés Gigante*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Validado e Integrado con Esqueleto** (`URP/Lit` + `ASTC 1K`). Onda en S frontal sin patinaje, `14/13` patas/rodillas e IA con histéresis de rodeo. |
| 8 | `Char_E3_MossColossus_01` | Leviatán (*Coloso Musgoso*, escala `+25%`) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Validado e Integrado con Esqueleto** (`URP/Lit` + `ASTC 1K`). Cuadrúpedo (`4/4` patas/rodillas, 3 Trufas Colosales), apoyo 4 puntos y Terremoto Sísmico en 3 fases. |

---

## 4. Lote Era IV — IV. Era Silvestre (7 Activos MVP · Fase 3)

**Paleta y materiales:** Contraste entre concreto agrietado desaturado (`#7C8278`) y acero oxidado (`#6B4736`) contra vegetación selvática, lianas, luz diurna con *god-rays* (`#E9F2C2`) y fauna verde-esmeralda/iridiscente. Prioriza **verticalidad y plataformas para planeo**.

| # | Archivo `.FBX` / Prefab | Rol en Escena | Tope Tris | Collider / Rig | Notas de Arte y Estado |
| :-: | :--- | :--- | :---: | :--- | :--- |
| 9 | `Prop_E4_RuinedPillar_01` | Columna industrial agrietada con lianas | `<= 6,500` | `Capsule (Y)` · GPU Instancing | **Pendiente.** Concreto fracturado con varillas expuestas y musgo trepador; funciona como punto elevado de despegue. |
| 10 | `Prop_E4_SteelBeamRuin_01` | Vigas de acero oxidadas colapsadas | `<= 6,500` | `Capsule (Z)` | **Pendiente.** Estructura metálica inclinada envuelta en enredaderas; crea rampas y cornisas de planeo. |
| 11 | `Prop_E4_OvergrownRubble_01` | Escombros de losas reclamados por helechos | `<= 6,500` | `Capsule (Y)` · GPU Instancing | **Pendiente.** Bloques rotos de hormigón y vegetación densa para dar lectura de ruina postapocalíptica en el suelo. |
| 12 | `Prop_E4_JungleCanopyTree_01` | Árbol de dosel selvático *(Prop Héroe)* | `<= 9,000` | `Capsule (Y)` | **Pendiente.** Copa ancha y ramas altas navegables que sostienen niveles superiores y corrientes de planeo. |
| 13 | `Char_E4_GliderDrake_01` | Jugador / Forma planeadora (*Draco Planeador*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Pose simétrica con membranas patagiales extendidas en verde esmeralda/ámbar traslúcido. |
| 14 | `Char_E4_GiantMantis_01` | Depredador terrestre/dosel (*Mantis Gigante*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Silueta afilada en verde oliva nítido y acentos bioluminiscentes en patas raptoras. |
| 15 | `Char_E4_ApexWyvern_01` | Depredador / Leviatán del dosel (*Guiverno Ápice*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Criatura alada de gran envergadura con crestas luminosas dominando el espacio aéreo superior. |

---

## 5. Lote Era V — V. Era Titánica (7 Activos MVP · Fase 4)

**Paleta y materiales:** Escala megaplanetaria bajo cielo tormentoso (`#3D4E59`) y haces solares dorados; rascacielos esqueletizados abrazados por árboles colosales y venas bioluminiscentes cian/esmeralda (`#2BFFB4` / `#19F5D8`).

| # | Archivo `.FBX` / Prefab | Rol en Escena | Tope Tris | Collider / Rig | Notas de Arte y Estado |
| :-: | :--- | :--- | :---: | :--- | :--- |
| 16 | `Prop_E5_RuinedSkyscraper_01` | Rascacielos colapsado e inclinado *(Prop Héroe)* | `<= 9,000` | `Capsule (Y)` | **Pendiente.** Fachada de acero/hormigón esqueletizada con pisos huecos envueltos en raíces luminosas. |
| 17 | `Prop_E5_WorldTree_01` | Árbol colosal planetario *(Prop Héroe)* | `<= 9,000` | `Capsule (Y)` | **Pendiente.** Tronco monumental con raíces gigantes recorridas por venas cian/esmeralda; ancla visual del mapa. |
| 18 | `Prop_E5_BioRootBridge_01` | Puente natural de raíces bioluminiscentes | `<= 6,500` | `Capsule (Z)` | **Pendiente.** Raíces entrelazadas que conectan torres y acantilados a gran altura. |
| 19 | `Prop_E5_CliffMonolith_01` | Monolito rocoso estratificado | `<= 6,500` | `Capsule (Y)` · GPU Instancing | **Pendiente.** Formación megalítica de roca oscura con vetas minerales para enmarcar el horizonte y cañones. |
| 20 | `Char_E5_AntleredGuardian_01` | Bifurcación Terrestre (*Guardián de Astas*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Cuadrúpedo felino-cérvido acorazado en piedra/escamas esmeralda con astas ramificadas luminosas (`#4DFF88` / `#FFD166`). |
| 21 | `Char_E5_SkySovereign_01` | Bifurcación Aérea (*Soberano del Cielo*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Titán alado bioluminiscente con silueta majestuosa preparado para planear sobre corrientes de tormenta. |
| 22 | `Char_E5_WaterfallTitan_01` | Coloso Planetario (*Titán de Cascadas*) | `<= 16,500` | `Capsule (Z)` · `Generic + Avatar` | **Pendiente.** Megacriatura de roca estratificada y musgo diseñada con terrazas en el lomo para emitir cascadas vivas en VFX (eje visual del ciclo de Prestigio). |

---

## 6. Resumen de Progreso

| Era | Total MVP | Validados | Pendientes | Fase del Roadmap |
| :--- | :---: | :---: | :---: | :--- |
| **III. Era Micorrízica** | `8` | `8` | `0` | Fase 1 *(Completada)* |
| **IV. Era Silvestre** | `7` | `0` | `7` | Fase 3 |
| **V. Era Titánica** | `7` | `0` | `7` | Fase 4 |
| **Total** | **`22`** | **`8`** | **`14`** | — |