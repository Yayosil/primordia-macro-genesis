# ARCHITECTURE — PRIMORDIA: Macro-Genesis

## 1. Organización del Proyecto (`Assets/Primordia/`)

```text
Assets/
├── Primordia/
│   ├── Animations/Era3/        # AnimatorControllers hibridos (AC_E3_JumpingAmphipod, AC_E3_MossColossus)
│   ├── Data/                   # ScriptableObjects (Upgrade_*.asset, Scale_*.asset)
│   ├── Editor/                 # PrimordiaSceneBuilder, PrimordiaDemoBuilder, PrimordiaModelPostprocessor,
│   │                           # PrimordiaAssetValidator, PrimordiaCodexIconBaker
│   ├── Generated/CodexIcons/   # 39 retratos 3D ortograficos horneados de Bichopedia (.png)
│   ├── GeneratedMeshes/        # Mallas organicas/fracturadas generadas
│   ├── GeneratedTextures/      # Texturas procedurales (Tex_SoftGlowCircle, PetriGlass, Concrete, Rust)
│   ├── Materials/              # Materiales URP y HLSL configurados por escala (incl. Mat_MycelialTerrain)
│   ├── Models/Era3/            # 12 modelos externos Tripo3D (.FBX + texturas 1K + URP/Lit) y subcarpeta Animations/
│   ├── Prefabs/Era3/           # 12 prefabs PBR validados de Era III (6 Props + 6 Char)
│   ├── Resources/              # Era3AssetRegistry.asset (12 prefabs + 2 AnimatorControllers + horizonte Era III)
│   ├── Scripts/ (34 C#)
│   │   ├── Audio/              # PrimordiaAudio.cs (sintesis subacuatica, bank terrestre y crujidos de props)
│   │   ├── Core/               # PrimordiaGameController, PrimordiaPalette, NumberFormatter, BiologicalCodex,
│   │   │                       # LocalizationManager, GraphicsSettingsManager, TutorialDirector,
│   │   │                       # DiscoverySpotlightManager, EvolutionShowcaseController, Era3AssetRegistry, TerrainRelief
│   │   ├── Economy/            # UpgradeBranchDefinition.cs, ScaleConfig.cs, EconomyManager.cs
│   │   ├── Gameplay/           # ResourceNodeManager, PredatorManager, EcosystemEventManager, AmbientEcosystemController
│   │   ├── Persistence/        # SaveSystem.cs (autoguardado JSON v13 retrocompatible v2..v12)
│   │   ├── Player/             # PlayerOrganismController.cs (locomocion, Dash, Vortice, Nube Venenosa, Salto [E])
│   │   ├── Scales/             # ScaleRig, Scale1MicroscopicRig, Scale2PuddleRig, Scale3MycorrhizalRig, ScaleSpaceManager
│   │   ├── UI/                 # PrimordiaHUD.cs (HUD vidrio organico, Bichopedia 7 tabs, EvolutionTimelineUI, Opciones)
│   │   └── Visuals/            # ProceduralRigLocomotion (Hibrido Animator + LateUpdate/boneWeights), ProceduralSculptMeshFactory,
│   │                           # ProceduralMeshFactory, ProceduralTextureFactory, OrbitalCameraRig,
│   │                           # VolumeAtmosphereController, ShockwavePulseEffect
│   └── Shaders/ (16 HLSL)      # BioDroplet, DiatomCrystal, DiegeticAbilityArc, EraBackdropSilhouette,
│                               # LeviathanOrganicArea, MicrobeOrganism, MycelialTerrain, MycelialVein, OrganicAura,
│                               # PetriGlassLandmark, PrimordiaSolidPBR, PuddleWater, ShockwavePulse, SoftParticle,
│                               # VortexSwirl, ZoneArenaFloor
└── StreamingAssets/
    └── Localization/           # es.json y en.json (506 claves cada uno, recarga abierta en runtime)
```

---

## 2. Bucle de Recolección Activa 3D (Eras I–III)

1. **Control del Jugador (`PlayerOrganismController`):**
   - **Movimiento PC:** `WASD / Flechas` y guiado suave con **Clic Izquierdo**. En Era III aplica locomoción terrestre direccional con avance acoplado al eje frontal, *banking* en curvas (`<= 10°`), tracción en tierra y sombras de contacto suaves.
   - **Habilidades Activas (niveles `1..10` vía Núcleos Mutagénicos, con arcos diegéticos en mundo):**
     * **`Shift` — Impulso Flagelar:** Arremetida frontal con proa luminosa; desde Nivel 7 empuja y aturde depredadores regulares y daña al Coloso Eurípterido.
     * **`Espacio` (Era II) — Vórtice de Absorción:** Espiral bioluminiscente (`5.5u → 18u`) que atrae nutrientes y frena depredadores (100% oculto en Era I).
     * **`Espacio` (Era III) — Nube Venenosa:** Aspersión ácida en área (`IsVenomCloudMode`) que ralentiza y daña depredadores y al Coloso Musgoso sin atraer comida.
     * **`E` (Era III) — Salto Anfibio / Impacto Sísmico:** Parábola 3D que supera obstáculos bajos y telarañas, impactando con onda sísmica que aturde enemigos, destruye telarañas y despierta Nodos Madre.
   - **Guiado y Evolución Cinematográfica:** `TutorialDirector` (tutorial interactivo de 5 pasos), `DiscoverySpotlightManager` (fichas contextuales en primer encuentro), `EvolutionShowcaseController` (estudio 3D al evolucionar de forma) y `EvolutionTimelineUI` en `PrimordiaHUD` (`0..3750 Ma` en Eras I–III).
2. **Nodos, Eventos y Aliados Simbióticos (`ResourceNodeManager`, `EcosystemEventManager`):**
   - Pool de nodos (`PoolSize = 340`) en 3 tiers (ATP, ARN, Plásmidos Mutagénicos), además de **Trufas de Dosel** en sombreros de hongos gigantes y **Trufas Colosales** en el lomo del Coloso Musgoso en Era III.
   - Eventos dinámicos: **Quiste Nutritivo / Nódulo Algal**, **Corriente de Esporas**, **Caída de Detrito** (con eventos dobles `~25%`), **Enzima Catalítica** (`x2/x3/x4`, atajo `F2`) y **Núcleo Mutagénico** en carrera contra Leviatanes.
   - Hasta `10` aliados simbióticos recolectores autónomos (5 especies acuáticas en Eras I–II; *Colémbolos* y *Escarabajos Esporíferos* en Era III).
3. **Cámara Orbital (`OrbitalCameraRig`):**
   - Seguimiento orbital cenital inclinado, rotación con `Q/E` o **Clic Derecho**, zoom progresivo con rueda y transición entre escalas / `EvolutionShowcaseController`.

---

## 3. Economía, Maestría y Rig Procedural PBR

- **Curva XP *Vampire Survivors* (`EconomyManager`):**
  - `EraLocalLevel` (`1..22` por Era, evolucionando de forma en `1/6/12/17`) + `DisplayLevel` continuo entre Eras.
  - **6 Ramas Pasivas (`MaxPassiveBranchLevel = 5`, sin mejoras infinitas):** *Propulsión*, *Quimiotaxis*, *Metabolismo*, *Resistencia*, *Fecundidad* y *Colonia Simbiótica*, elegibles mediante selector modal de 3 cartas con `DECIDIR LUEGO [TAB]` anti-reroll.
  - **Frenesí Mutagénico (`x5` / `60s`)** al recoger Núcleos Mutagénicos tras maximizar habilidades activas (`10/10`) y desbloqueo de **EXPANDIR ESCALA** al dominar la Era (`AscensionTargetLevel = 22`).
- **Pipeline PBR, Terreno Continuo y Animación Híbrida de Era III (`Fase 1 + Bloques 1B/1C/2`):**
  - **`Era3AssetRegistry` + `Scale3MycorrhizalRig`:** **`12` prefabs Tripo3D PBR** (`6` props + `6` criaturas) y `2` `RuntimeAnimatorController`s híbridos. Incluye `Prop_E3_MotherNode_01` (`7` nodos con emisión controlada por MPB) y `Prop_E3_StratifiedRock_01` (`6` rocas instanciadas). Terreno continuo extendido a **`r = 175m`** con taludes/colinas FBM, height-splat blending sobre `12` texturas 1K PBR en `MycelialTerrain.shader` (humus, musgo, suelo ácido agrietado y roca volcánica), niebla abisal (`58m..165m`), **`44` siluetas ancladas (`__Era3BackdropRing`) + `28` props de transición** y domo panorámico de 2 capas a `182m` (`EraBackdropSilhouette.shader`) con `SSAO` activo y `farClip >= 320m`. Los props rígidos (`GiantMushroom`, `MossyRootArch`, `MossyLog`) se rompen al paso del Coloso (haciendo descender Trufas de Dosel al relieve) y rebrotan tras `20–28s`; `MushroomCluster` y helechos se aplastan elásticamente.
  - **Animación Híbrida y Procedural (`ProceduralRigLocomotion`, `DefaultExecutionOrder(500)`, `LateUpdate()`):**
    * **Modo Híbrido (`Char_E3_JumpingAmphipod_01` y `Char_E3_MossColossus_01`):** Conserva activo el `Animator` sobre `Visual` (construido desde `*_Walk.fbx` con `AC_E3_*.controller`), escala `animator.speed` en tiempo real según velocidad real (y aporta cadencia de giro en el Coloso), sincroniza `OnFootPlant` con `normalizedTime` y mantiene `LateUpdate()` estrictamente aditivo (respiración en *Idle*, *banking*, Salto `[E]`, Dash `[Shift]`, *Terremoto Sísmico* de 3 fases, *hit-flinch* y colapso de muerte `0.85s`).
    * **Modo Procedural (`Sovereign`, `FungalSalamander`, `ArmoredIsopod`, `GiantCentipede`):** Suprime `Animator`/`Animation` sin controller, detecta cadera/rodilla por `GetAllBoneWeights() >= 0.25`, avanza fase 1:1 por distancia (`strideLength`), emite `OnFootPlant` y mezcla capas de estado en `LateUpdate()`.
  - **Pulido de Cohesión (`PredatorManager`, `PlayerOrganismController`):** *Arácnido de Ceniza* con material `Primordia/SolidPBR` (quitina volcánica oscura y acentos ámbar/brasa), *Nube Venenosa `[Espacio]`* con humo ácido gaussiano volumétrico (`_venomSmokeParticles`), *Trufas Colosales* integradas con menor saturación y venas micorrízicas suavizadas sobre el suelo.

---

## 4. Scale-Space Swapping, Localización, Opciones y Persistencia

- **Scale-Space Swapping (`ScaleSpaceManager`):** Transición continua entre `Scale1MicroscopicRig`, `Scale2PuddleRig` (OBB exactas en losas) y `Scale3MycorrhizalRig` (`TerrainRelief` 3D compartido).
- **Localización (`LocalizationManager`):** Carga abierta de `Assets/StreamingAssets/Localization/es.json` y `en.json` (`506` claves en cada idioma), cambio en caliente desde Opciones / Título y soporte de traducciones de comunidad.
- **Gráficos, Rendimiento y Audio (`GraphicsSettingsManager`, `PrimordiaAudio`):** Menú de Opciones con presets (`Low`/`Medium`/`High`), VSync, límite de FPS, Render Scale, Bloom, Ambient FX, modo de pantalla/resolución, contador FPS opcional y volúmenes Master/Ambient/SFX independientes.
- **Persistencia (`SaveSystem`):** Autoguardado JSON (`Application.persistentDataPath/primordia_save.json`, `saveVersion = 13` retrocompatible `v2..v12`) cada `15s`, al pausar (`[ESC]`) y al salir.
- **Repositorio oficial (`origin`):** `https://github.com/Yayosil/primordia-macro-genesis.git` (rama `main`). Activos complejos de Eras III–V ingresan exclusivamente como `.FBX` PBR externos vía `PrimordiaModelPostprocessor` y `PrimordiaAssetValidator` (ver `Docs/ASSET_CATALOG_TRIPO3D.md`).
