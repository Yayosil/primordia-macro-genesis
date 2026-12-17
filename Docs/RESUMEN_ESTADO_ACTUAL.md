# RESUMEN DE ESTADO ACTUAL — PRIMORDIA: Macro-Genesis

> **Fecha de corte:** 2026-12-17 · **Rama:** `main` (`https://github.com/Yayosil/primordia-macro-genesis.git`)

---

## 1. Resumen de los últimos cambios realizados

Desde el último estado sincronizado en `origin/main` (`4276b47`), se completaron los siguientes hitos sobre **III. Era Micorrízica**, UX/UI y pipeline PBR:

- **Migración PBR completa de Era III (8/8 activos Tripo3D):** Incorporados e integrados vía [Era3AssetRegistry.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Core/Era3AssetRegistry.cs) (`Era3AssetRegistry.asset`) los 4 props (`Prop_E3_GiantMushroom_01`, `Prop_E3_MossyRootArch_01`, `Prop_E3_MushroomCluster_01`, `Prop_E3_MossyLog_01`) y las 4 criaturas con esqueleto (`Char_E3_ArmoredIsopod_01`, `Char_E3_FungalSalamander_01` re-exportada con rig, `Char_E3_GiantCentipede_01`, `Char_E3_MossColossus_01`), además de sus retratos horneados en [PrimordiaCodexIconBaker.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Editor/PrimordiaCodexIconBaker.cs) y validación en [PrimordiaAssetValidator.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Editor/PrimordiaAssetValidator.cs).
- **Rediseño de locomoción y animación procedural PBR ([ProceduralRigLocomotion.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Visuals/ProceduralRigLocomotion.cs)):** Reescrito con `[DefaultExecutionOrder(500)]` y ejecución en `LateUpdate()`, supresión de `Animator`/`Animation` sin controller, selección automática de cadera/rodilla por masa de vértices (`GetAllBoneWeights() >= 0.25`), zancada guiada 1:1 por distancia frontal (`strideLength`), elevación real en *mid-swing* (`cos(cycle)`), evento `OnFootPlant` y máquina de estados completa (*Idle* vivo, Salto `[E]`, Dash `[Shift]`, Nube Venenosa `[Espacio]`, Comer, *hit-flinch*, Embestida, Golpe de Leviatán y colapso de muerte `0.85s`).
- **Locomoción direccional, histéresis IA y anti-hundimiento del Coloso ([PredatorManager.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Gameplay/PredatorManager.cs), [PlayerOrganismController.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Player/PlayerOrganismController.cs)):** Avance terrestre acoplado estrictamente a `transform.forward` (`maxSlip = 0.00°` en Coloso y `0.02°` en Ciempiés), steering de evasión con bloqueo de histéresis (`0.75–1.1s`), apoyo multi-punto del Coloso Musgoso (`[0.059m, 0.079m]` sobre `TerrainRelief`), *Terremoto Sísmico* en 3 fases (`-17.55°` sin hundir patas traseras) y sombras de contacto suaves en todas las criaturas Era III.
- **Props interactivos con física, polvo de pisadas y flora reactiva ([Scale3MycorrhizalRig.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Scales/Scale3MycorrhizalRig.cs), [ResourceNodeManager.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Gameplay/ResourceNodeManager.cs), [PrimordiaAudio.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Audio/PrimordiaAudio.cs)):** `GiantMushroom`, `MossyRootArch` y `MossyLog` se rompen al paso del Coloso (haciendo descender Trufas de Dosel al relieve) y regeneran tras `20–28s` con `PlayPropCrush()`; `MushroomCluster` y helechos se aplastan y recuperan al paso de jugador, Coloso y depredadores regulares; pool de partículas de polvo en `OnFootPlant` y balanceo ambiental de viento.
- **Nube Venenosa `[Espacio]` en Era III + `EvolutionTimelineUI` ([PlayerOrganismController.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Player/PlayerOrganismController.cs), [PrimordiaHUD.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/UI/PrimordiaHUD.cs), [EvolutionShowcaseController.cs](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/Primordia/Scripts/Core/EvolutionShowcaseController.cs), [es.json](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/StreamingAssets/Localization/es.json), [en.json](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Assets/StreamingAssets/Localization/en.json)):** Sustitución del Vórtice por Nube Venenosa en Era III, barra visual animada de línea temporal evolutiva (`0..3750 Ma`) y ampliación de ambos diccionarios a `506` claves.

---

## 2. Estado actual de cada sistema principal del proyecto

| Sistema | Scripts / Archivos Clave | Estado Actual |
| :--- | :--- | :--- |
| **Core y Flujo de Juego** | `PrimordiaGameController.cs`, `ScaleSpaceManager.cs`, `TutorialDirector.cs`, `DiscoverySpotlightManager.cs`, `EvolutionShowcaseController.cs` | **Operativo (Eras I–III):** Inicio, transición *Scale-Space*, tutorial interactivo de 5 pasos, spotlight contextual, showcase 3D de evolución y cierre `FIN DE LA DEMO` tras Era III. |
| **Eras I y II (Microscópica y Charco)** | `Scale1MicroscopicRig.cs`, `Scale2PuddleRig.cs`, `AmbientEcosystemController.cs` | **Cerradas y verificadas:** Pipeline procedural HLSL estable, colisiones OBB exactas en Era II y regresión validada sin errores. |
| **Era III (Micorrízica PBR)** | `Scale3MycorrhizalRig.cs`, `TerrainRelief.cs`, `Era3AssetRegistry.cs`, `Prefabs/Era3/*` | **Funcional (Fase 1 completada):** Terreno 3D con Suelo Ácido, 7 Nodos Madre, 8/8 prefabs Tripo3D PBR integrados, props destructibles/aplastables y flora reactiva para todos los actores. |
| **Jugador, Habilidades e IA** | `PlayerOrganismController.cs`, `PredatorManager.cs`, `ProceduralRigLocomotion.cs` | **Verificado en Play Mode:** `Shift` Impulso, `Espacio` Vórtice (Era II) / Nube Venenosa (Era III), `E` Salto Anfibio (Era III), `ProceduralRigLocomotion` en `LateUpdate()` con `boneWeights`, IA direccional sin patinaje, duelos con `Converging` + escombros 3D y Terremoto Sísmico de 3 fases. |
| **Economía, Eventos y Recolección** | `EconomyManager.cs`, `ResourceNodeManager.cs`, `EcosystemEventManager.cs` | **Calibrado (~20–25 min/Era):** 6 ramas pasivas (`0..5`, sin mejoras infinitas), `EraLocalLevel 1..22` + `DisplayLevel` continuo, Núcleos Mutagénicos (`1..10`), Frenesí `x5`, Enzima Catalítica `x2/x3/x4`, Detrito, Eventos Dobles y Trufas de Dosel/Colosales. |
| **UI, Bichopedia y Línea Temporal** | `PrimordiaHUD.cs`, `BiologicalCodex.cs`, `PrimordiaCodexIconBaker.cs` | **Operativo (`52` fichas / `39` PNGs):** Vidrio orgánico anti-clipping, `DECIDIR LUEGO [TAB]`, Bichopedia con 7 pestañas (incluyendo visor 3D `MI ORGANISMO` en vivo con animación PBR) y `EvolutionTimelineUI`. |
| **Localización (ES/EN)** | `LocalizationManager.cs`, `StreamingAssets/Localization/es.json`, `en.json` | **Completo para Eras I–III (`506/506` claves):** Cambio de idioma y recarga abierta en runtime; nombres científicos con copy accesible. |
| **Audio y Gráficos / Opciones** | `PrimordiaAudio.cs`, `GraphicsSettingsManager.cs`, `OrbitalCameraRig.cs`, `VolumeAtmosphereController.cs` | **Operativo:** Audio procedural subacuático y terrestre (incl. pasos pesados y crujido de props), presets URP, VSync, FPS limit, Render Scale, Bloom, resolución y modo de pantalla. |
| **Persistencia y Activos Editor** | `SaveSystem.cs`, `PrimordiaModelPostprocessor.cs`, `PrimordiaAssetValidator.cs` | **Estable (`saveVersion = 13`):** Autoguardado JSON retrocompatible (`v2..v12`) y pipeline automático `.FBX` $\rightarrow$ `URP/Lit` + `ASTC_6x6` / `CompressedHQ`. |

---

## 3. Bugs conocidos, pendientes o tareas a medias

1. **Advertencias `UAC0009` por `DEVELOPMENT_BUILD`:** Persisten 3 warnings de compilación deprecada (`DEVELOPMENT_BUILD`) en `PrimordiaGameController.cs` (líneas `429` y `556`) y `PrimordiaHUD.cs` (línea `2696`), pendientes de migrar a `Debug.isDebugBuild` o directivas vigentes.
2. **Cobertura parcial de modelos externos en Era III:** *Isópodo*, *Salamandra*, *Escolopendra*, *Coloso* y los 4 props ya usan `.FBX` de Tripo3D, pero las formas 1 y 4 del jugador (*Anfípodo Saltador* y *Soberano Micorrízico*) y el depredador *Arácnido de Ceniza* (`AshArachnid`) siguen usando mallas procedurales esculpidas (`ProceduralSculptMeshFactory.cs`).
3. **Capa multiplataforma sin implementar (Fase 2):** No existe aún `Assets/Primordia/Scripts/Platform/` (`PRIMORDIA_STEAM`, `PRIMORDIA_MOBILE_PAID`, `PRIMORDIA_MOBILE_FREE`, `IMonetizationService`, `IPlatformInputService`, `IPlatformStoreService`, joystick táctil flotante ni `SafeAreaFitter`).
4. **Contenido de Eras IV y V pendiente (Fases 3–4):** No existen todavía las carpetas `Models/Era4`, `Models/Era5` ni los `14` activos MVP externos restantes (de `22` totales en `Docs/ASSET_CATALOG_TRIPO3D.md`), la mecánica de Planeo ni el sistema de Prestigio (*ADN Ancestral*).
5. **Pendientes de publicación (Fase 5):** Falta integración de Steamworks, registro/eventos de telemetría (`AGENTS.md` #7 cuando aplique) y compilación/playtest en build Release standalone tras el rehaul de Era III (la última build `.exe` empaquetada corresponde a hitos previos).

---

## 4. Próximos pasos prioritarios

1. **Playtest humano en Editor + build Release de prueba (Eras I–III):** Confirmar sensación de control, visibilidad de animaciones PBR en cámara orbital, equilibrio de Nube Venenosa y corregir los 3 warnings `UAC0009`.
2. **Decidir si completar los 3 actores procedurales restantes de Era III** (*Anfípodo*, *Soberano*, *Arácnido de Ceniza*) o pasar directo a Fase 2 manteniendo su acabado esculpido PBR actual.
3. **Ejecutar Fase 2 (Arquitectura Multiplataforma):** Crear `Assets/Primordia/Scripts/Platform/`, implementar símbolos de compilación, controles táctiles y `SafeAreaFitter`.
4. **Ejecutar Fase 3 (IV. Era Silvestre):** Producir los 7 activos Tripo3D de ruinas/selva e implementar verticalidad y mecánica de Planeo.
5. **Ejecutar Fase 4 (V. Era Titánica) y Fase 5 (Pulido Comercial):** Completar los 7 activos planetarios, bifurcación final, Prestigio (*ADN Ancestral*), Steamworks y empaquetado final.
