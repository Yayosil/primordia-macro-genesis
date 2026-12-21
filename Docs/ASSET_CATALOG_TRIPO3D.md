# ASSET CATALOG TRIPO3D — PRIMORDIA: Macro-Genesis

> **Alcance:** Catálogo maestro de los **34 activos MVP externos (`.FBX` PBR)** para las **Eras III, IV y V** (`20` en Era III + `7` en Era IV + `7` en Era V), más clips de animación *In-Place* bajo `Animations/`, generados mediante flujo *Imagen de Referencia $\rightarrow$ Tripo3D $\rightarrow$ Unity URP*.  
> **Regla de Arquitectura Permanente (Fase 0+):** Queda prohibido el modelado procedural para props mayores y criaturas complejas a partir de Era III. El terreno, redes miceliales, agua/cascadas, partículas y atmósfera permanecen en código y shaders HLSL.

---

## 1. Pipeline de Exportación, Rutas y Compuertas Técnicas

| Parámetro | Estándar Obligatorio |
| :--- | :--- |
| **Entrada `.FBX`** | `Assets/Primordia/Models/Era3/`, `Era4/`, `Era5/` |
| **Salida Prefabs** | `Assets/Primordia/Prefabs/Era3/`, `Era4/`, `Era5/` |
| **Procesado automático** | `PrimordiaModelPostprocessor.cs` + `PrimordiaAssetValidator.cs` (`Primordia → Fase 0 → Auditar y Generar Prefabs Era3`) |
| **Presupuesto de triángulos** | `Pickup_* <= 3,500` tris · `Prop_* <= 6,500` tris (props héroe Era IV–V `<= 9,000` tris) · `Char_* <= 16,500` tris |
| **Shader y mapas URP** | `Universal Render Pipeline/Lit` con `BaseMap`, `NormalMap` (`NormalMap=True`) y `MetallicGlossMap` empacado. Cero materiales `Standard` o nulos. |
| **Emisión / Bloom** | Bioluminiscencia acotada al umbral `Bloom.threshold = 1.25` (`ART_BIBLE.md` Sec. 3); prohibido quemar a blanco puro sólido. |
| **Texturas y optimización** | Máx. `1024x1024` (`1K`), mipmaps + streaming activos, compresión `ASTC_6x6` (Android/iOS) y `CompressedHQ` (PC). **GPU Instancing obligatorio** en props repetidos. |
| **Pivote, orientación y colisión** | Pivote apoyado en suelo (`min.y = 0.000`). Criaturas `Char_*` en postura horizontal mirando a `+Z` con `CapsuleCollider` eje `Z`; props verticales con `CapsuleCollider` eje `Y`. |
| **Rig en Tripo3D (`Char_*`)** | Exportar con **`Exportar esqueleto`** activo $\rightarrow$ Unity configura `Animation Type = Generic` + `Avatar` automático. |
| **Higiene de nombres** | Prefijo estricto (`Prop_E[3\|4\|5]_Nombre_01.fbx` / `Char_E[3\|4\|5]_Nombre_01.fbx` / `Pickup_E[3\|4\|5]_Nombre_01.fbx`). Prohibidas dobles extensiones (`.fbx.fbx`) o `.meta` huérfanos. |

---

## 2. Plantilla Maestra de Imagen de Referencia (Pre-Tripo3D)

Antes de subir cualquier concepto a Tripo3D, generar la imagen de referencia siguiendo esta estructura exacta de `Docs/ART_BIBLE.md`:

> `Single isolated 3D game asset concept of [DESCRIPCIÓN DEL PROP O CRIATURA], dark atmospheric bioluminescent sci-fi realism, detailed organic PBR textures ([MATERIALES Y ACENTOS DE COLOR DE LA ERA]), three-quarter front view, neutral symmetrical standing pose, full body completely visible, centered on a pure solid white background, soft even studio lighting, no ground, no cast shadows, no floating particles, no text, no watermark, clean silhouette for 3D reconstruction.`

---

## 3. Lote Era III — III. Era Micorrízica (20 Activos PBR + 2 Clips Híbridos · Completado)

**Paleta y materiales:** Humus húmedo, roca estratificada oscura, corteza micelial, musgo profundo (`#1B2418` / `#2E3B23` / `#594633`) y bioluminiscencia ámbar cálido (`#FFB347`), turquesa (`#19F5D8`) y oro en trufas (`#FFD166`).

| # | Archivo `.FBX` / Prefab | Rol en Escena | Tris Verificados | Collider / Rig | Notas de Arte y Estado |
| :-: | :--- | :--- | :---: | :--- | :--- |
| 1 | `Prop_E3_GiantMushroom_01` | Hongo gigante (landmark + soporte de *Trufas de Dosel*) | `5,474` | `Capsule (Y)` · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `minY=0.000`). Destructible por Coloso con descenso seguro de Trufa de Dosel y regeneración orgánica. |
| 2 | `Prop_E3_MossyRootArch_01` | Arco natural de raíces con musgo | `5,808` | `2x Capsule (Y)` en pilares | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `minY=0.000`). Obstáculo sólido para fauna regular y colapsable por Coloso con respawn orgánico. |
| 3 | `Prop_E3_MushroomCluster_01` | Cúmulo denso de setas fúngicas | `5,816` | `Capsule (Y)` · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `minY=0.000`). Vegetación aplastable elásticamente con nube de esporas y recuperación. |
| 4 | `Prop_E3_MossyLog_01` | Tronco caído musgoso (obstáculo saltable con `[E]`) | `5,768` | `Capsule (Z)` · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `minY=0.000`). Rodeado con histéresis por depredadores, saltable con `[E]` y colapsable por Coloso. |
| 5 | `Prop_E3_MotherNode_01` | **7 Nodos Madre** de la red micorrízica | `4,662` | `Capsule (Y)` | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`). Raíces ancladas en `Y=0` y dosel bioluminiscente; estado dormido vs. despierto controlado vía MPB (`_EmissionColor`) sin quemar Bloom. |
| 6 | `Prop_E3_StratifiedRock_01` | Rocas estratificadas de la arena (`6` instancias) | `4,952` | `Capsule (Y)` · GPU Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`). Reemplaza montículos lisos oscuros con rotación y escala orgánica sobre `TerrainRelief`. |
| 7 | `Char_E3_JumpingAmphipod_01` | Jugador Forma 1 (*Anfípodo Saltador*) | `11,846` | `Capsule (Z)` · `Generic + Avatar` (`31` huesos) | **Validado Híbrido** (`Src=WalkFBX`, `AC_E3_JumpingAmphipod`). Deformación `BakeMesh` verificada (`0.1231m` pico), `OnFootPlant` activo y capa aditiva en `LateUpdate()`. |
| 8 | `Char_E3_ArmoredIsopod_01` | Jugador Forma 2 (*Isópodo Acorazado*) | `14,906` | `Capsule (Z)` · `Generic + Avatar` (`30` huesos) | **Validado e Integrado** (`Override (0,-90,0)` -> `+Z`). Onda metacrónica en `8/8` patas y rodillas vía `boneWeights` + capas de estado. |
| 9 | `Char_E3_FungalSalamander_01` | Jugador Forma 3 (*Salamandra Fúngica*) | `15,458` | `Capsule (Z)` · `Generic + Avatar` (`40` huesos) | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`). Locomoción procedural en `LateUpdate()` (`4/4` patas/rodillas, cola y estados). |
| 10 | `Char_E3_Sovereign_01` | Jugador Forma 4 (*Soberano Micorrízico*) | `11,800` | `Capsule (Z)` · `Generic + Avatar` (`29` huesos) | **Validado e Integrado** (`Override (0,-90,0)` -> `+Z`). `4/4` patas vía `boneWeights` (`deform=0.2251m`), huellas de musgo en `OnFootPlant` y estados en `LateUpdate()`. |
| 11 | `Char_E3_GiantCentipede_01` | Depredador (*Escolopendra / Ciempiés Gigante*) | `14,956` | `Capsule (Z)` · `Generic + Avatar` (`89` huesos) | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`). Onda en S frontal sin patinaje, `14/13` patas/rodillas, emisión roja neón/carmesí nítida (`512×512`, `6.47%`, `HDR 3.15/0.36/0.32`), pulso hostil MPB e IA con histéresis de rodeo. |
| 12 | `Char_E3_MossColossus_01` | Leviatán (*Coloso Musgoso*) | `14,926` | `Capsule (Z)` · `Generic + Avatar` (`28` huesos) | **Validado e Integrado** (marcha procedural rígida desde `BaseFBX`, `stride=3.65`, `refSpeed=3.45`, `maxHp=2650`, `cruise=3.45 / chase=5.31`, resistencia a veneno de nivel bajo). 3 Trufas Colosales ámbar-doradas ancladas al dorso alto (`+7.49–7.55m`) con validación de recolección vertical 3D. |
| 13 | `Prop_E3_MutagenicRelic_01` | Evento terrestre *Reliquia Micorrízica* | `3,912` | `None` (VisualRoot) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`). Animación en 3 fases (`Emerge/Idle/Consume`) con 5 raíces coiling y polvo gaussiano sin mover colliders. |
| 14 | `Prop_E3_SporePod_01` | Evento terrestre *Saco de Esporas* (reemplaza Quiste) | `3,602` | `None` (VisualRoot) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`). Squash-and-stretch de brote, respiración fúngica con bocanadas de esporas (`<= 22`) y colapso al consumir. |
| 15 | `Prop_E3_AmberResin_01` | Evento terrestre *Nódulo de Savia Ámbar* (reemplaza Enzima) | `3,980` | `None` (VisualRoot) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`). Aflora con 4 raíces basales sobre `TerrainRelief`, pulso cálido MPB y hundimiento al drenar. |
| 16 | `Char_E3_SymbioticMite_01` | Aliados simbióticos (*Enjambre Micorrízico*) | `4,836` | `None` (VisualRoot) · `Shadows=Off` · Instancing | **Validado e Integrado** (`28` huesos, `minY=0.000`, Animator desactivado en pool). Corre sobre `TerrainRelief` orientado a `+Z` con inclinación en curvas y micro-saltos. |
| 17 | `Pickup_E3_SporeCluster_01` | Recolectable Tier 1 (*Esporas*) | `1,492` | `None` (Pool `PbrPickupHolder`) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`, `<= 3,500` tris). Brote `0->1` sobre humus con respiración suave y vuelo en arco al ser absorbido. |
| 18 | `Pickup_E3_AmberDrop_01` | Recolectable Tier 2 (*Gota de Ámbar*) | `1,498` | `None` (Pool `PbrPickupHolder`) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(-90,0,0)` -> `minY=0.000`, `<= 3,500` tris). Enraizada al relieve de `TerrainRelief` sin giro arcade ni deriva. |
| 19 | `Pickup_E3_TruffleBulb_01` | Recolectable Tier 3 (*Bulbo de Trufa / Dosel*) | `1,498` | `None` (Pool `PbrPickupHolder`) · `Shadows=Off` · Instancing | **Validado e Integrado** (`rot=(0,0,0)` -> `minY=0.000`, `<= 3,500` tris). Compartida entre suelo del bosque, *Trufas de Dosel* y *Trufas Colosales*. |
| 20 | `Char_E3_AshArachnid_01` | Depredador (*Arácnido de Ceniza*) | `9,778` | `Capsule (Z)` · `Generic + Avatar` (`45` huesos) · GPU Instancing | **Validado e Integrado** (`URP/Lit` + `ASTC 1K`, `Override (0,180,0)` -> `+Z`, `minY=0.000`). Locomoción procedural de `8/8` patas limpias con `localPosition`/`localScale` bloqueados (`updateWhenOffscreen=False`), emisión roja brasa nítida (`512×512`, `7.80%`, `HDR 3.25/0.52/0.24`) y pulso hostil MPB. |

### Fuentes de Animación Híbrida (`Assets/Primordia/Models/Era3/Animations/`)

| Archivo Fuente | Clip Extraído | Curvas | AnimatorController Generado | Integración |
| :--- | :--- | :---: | :--- | :--- |
| `Char_E3_JumpingAmphipod_Walk.fbx` | `Walk` (`2.58s`, `loop=True`, In-Place) | `320` | `Assets/Primordia/Animations/Era3/AC_E3_JumpingAmphipod.controller` | `Animator` en `Visual` + `ProceduralRigLocomotion` aditivo en `LateUpdate()` |
| `Char_E3_MossColossus_Walk.fbx` | `Walk` (`2.58s`, `loop=True`, In-Place) | `290` | `Assets/Primordia/Animations/Era3/AC_E3_MossColossus.controller` | `Animator` en `Visual` + `ProceduralRigLocomotion` aditivo en `LateUpdate()` |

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
| **III. Era Micorrízica** | `20` | `20` | `0` | Fase 1 + Cohesión Total PBR + Balanceo Era III *(Completada)* |
| **IV. Era Silvestre** | `7` | `0` | `7` | Fase 3 |
| **V. Era Titánica** | `7` | `0` | `7` | Fase 4 |
| **Total** | **`34`** | **`20`** | **`14`** | — |

---

## 7. Lecciones Aprendidas y Limitaciones de Tripo3D Pro (Guía para Eras IV y V)

> Referenciada desde [ART_BIBLE.md](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Docs/ART_BIBLE.md) y [QA_AND_ANTIGRAVITY_PROTOCOL.md](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Docs/QA_AND_ANTIGRAVITY_PROTOCOL.md). Todo lote de activos para **Era IV** y **Era V** debe cumplir estas 6 reglas de producción para evitar re-exportaciones o pérdida de créditos:

1. **`Animación AI` (texto a animación) está limitada a esqueletos bípedos/humanoides:** Queda estrictamente **prohibido** gastar créditos en *Animación AI* para cuadrúpedos, insectos, arácnidos, ciempiés o fauna no humanoide (en criaturas no bípedas fuerza posturas bípedas antinaturales o deforma el esqueleto).
2. **`Preajustes` nativos de movimiento y filtro obligatorio en vista previa:** Tripo3D ofrece un único ciclo confiable para cuadrúpedos (**`Caminar`**) y preajustes muy limitados para artrópodos (`araña`, que tiende a agrupar patas bajo el tórax y dejar rígido el abdomen). Aplicar siempre un filtro visual en la vista previa antes de exportar: comprobar que cada pata nace desde su articulación anatómica real, que torso/cola mantienen equilibrio natural y que el bucle cierra sin saltos. Si el preajuste falla el filtro visual, descartar la animación y usar animación procedural por `boneWeights`.
3. **Exportación obligatoria *In-Place* y ruta estándar:** Al exportar animaciones que aprueben el filtro visual, activar obligatoriamente **`Animación en el sitio` (In-Place)**, formato **`FBX`**, perfil **`Blender`**, texturas **`1k`**, **`Exportar esqueleto`** activo y unidades en **`m`**. Guardar cada clip dentro de su subcarpeta en `Assets/Primordia/Models/Era[3|4|5]/Animations/<NombreClip>/`. Nota técnica: `PrimordiaModelPostprocessor.cs` configura `Generic`, `Loop Time = true` y `Bake Into Pose` en Root Transform (XZ, Y y Rotation), y `PrimordiaAssetValidator.cs` construye el prefab híbrido desde el `*_Walk.fbx` cuando los nombres/rutas de huesos difieren del `.fbx` estático base.
4. **Estándar Híbrido del Proyecto (Eras III–V):** Cuando el clip `Walk` de Tripo3D pase el filtro de calidad, reproducirlo en un `AnimatorController` (`AC_E*`) sincronizando `animator.speed` en tiempo real con la velocidad sobre el terreno (y aportando cadencia de pasos en giros sobre el eje en colosos pesados). Dejar siempre en manos de la capa procedural aditiva en `LateUpdate()` (`ProceduralRigLocomotion.cs`) el *Idle* respiratorio, *banking* en curvas, ataques/habilidades especiales, salto/planeo, *hit-flinch*, colapso de muerte (`0.85s`) y eventos `OnFootPlant`.
5. **Requisitos estrictos de pose en la imagen de referencia:** Antes de generar en Tripo3D, verificar que todas las extremidades (patas, alas, antenas, colas) estén **bien separadas entre sí y del torso** sobre fondo blanco sólido puro. Extremidades pegadas al abdomen o superpuestas producen fusión de malla e impiden la separación limpia de `boneWeights` en Unity.
6. **Verificación de cabecera binaria real en imágenes/texturas descargadas:** Comprobar siempre la firma mágica de los archivos descargados de herramientas web antes de importarlos (no confiar en la extensión `.png`/`.jpg`; evitar archivos **WebP** renombrados como `.png` o `.jpg`, que Unity `TextureImporter` rechaza o no decodifica correctamente).