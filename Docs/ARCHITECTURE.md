# ARCHITECTURE — PRIMORDIA: Macro-Genesis

## 1. Organización del Proyecto (`Assets/Primordia/`)

```text
Assets/
├── Primordia/
│   ├── Data/                   # ScriptableObjects (Upgrade_*.asset, Scale_*.asset)
│   ├── Editor/                 # PrimordiaSceneBuilder, PrimordiaDemoBuilder, PrimordiaModelPostprocessor,
│   │                           # PrimordiaAssetValidator, PrimordiaCodexIconBaker
│   ├── Generated/CodexIcons/   # 39 retratos 3D ortograficos horneados de Bichopedia (.png)
│   ├── GeneratedMeshes/        # Mallas organicas/fracturadas generadas
│   ├── GeneratedTextures/      # Texturas procedurales (Tex_SoftGlowCircle, PetriGlass, Concrete, Rust)
│   ├── Materials/              # Materiales URP y HLSL configurados por escala
│   ├── Models/Era3/            # 8 modelos externos Tripo3D (.FBX + texturas 1K + URP/Lit .mat)
│   ├── Prefabs/Era3/           # 8 prefabs PBR validados de Era III (4 Props + 4 Char)
│   ├── Resources/              # Era3AssetRegistry.asset (referencias directas a los 8 prefabs Era III)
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
│   │   └── Visuals/            # ProceduralRigLocomotion (LateUpdate + boneWeights), ProceduralSculptMeshFactory,
│   │                           # ProceduralMeshFactory, ProceduralTextureFactory, OrbitalCameraRig,
│   │                           # VolumeAtmosphereController, ShockwavePulseEffect
│   └── Shaders/ (15 HLSL)      # BioDroplet, DiatomCrystal, DiegeticAbilityArc, LeviathanOrganicArea, MicrobeOrganism,
│                               # MycelialTerrain, MycelialVein, OrganicAura, PetriGlassLandmark, PrimordiaSolidPBR,
│                               # PuddleWater, ShockwavePulse, SoftParticle, VortexSwirl, ZoneArenaFloor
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
- **Pipeline PBR y Animación Procedural de Era III (`Fase 1`):**
  - **`Era3AssetRegistry` + `Scale3MycorrhizalRig`:** 8 prefabs Tripo3D PBR (`4` props + `4` criaturas). Los props rígidos (`GiantMushroom`, `MossyRootArch`, `MossyLog`) se rompen físicamente al paso del Coloso (haciendo descender las Trufas de Dosel al relieve sin dejarlas flotando) y se regeneran orgánicamente tras `20–28s`; `MushroomCluster` y helechos se aplastan/doblan elásticamente para todos los actores y mantienen balanceo ambiental.
  - **`ProceduralRigLocomotion` (`DefaultExecutionOrder(500)`, `LateUpdate()`):** Deshabilita `Animator`/`Animation` sin controller en prefabs PBR, detecta patas y rodillas mediante masa real de vértices (`GetAllBoneWeights() >= 0.25`), avanza fase 1:1 por distancia frontal (`strideLength`), emite `OnFootPlant` (partículas de polvo + audio) y mezcla capas de estado (*Idle* vivo, Salto `[E]`, Dash `[Shift]`, Nube Venenosa `[Espacio]`, Comer, Embestida, Golpe de Leviatán, *hit-flinch* y colapso de muerte de `0.85s`).
  - **IA Direccional y Terremoto del Coloso (`PredatorManager`):** Depredadores terrestres avanzan estrictamente por `transform.forward` (`maxSlip <= 0.02°`), con steering con histéresis (`0.75–1.1s`) rodeando obstáculos y nubes venenosas; el Coloso Musgoso apoya sobre 4 muestras de `TerrainRelief` (`[-0.04m, +0.10m]`) y ejecuta un *Terremoto Sísmico* en 3 fases sin hundir patas traseras.

---

## 4. Scale-Space Swapping, Localización, Opciones y Persistencia

- **Scale-Space Swapping (`ScaleSpaceManager`):** Transición continua entre `Scale1MicroscopicRig`, `Scale2PuddleRig` (OBB exactas en losas) y `Scale3MycorrhizalRig` (`TerrainRelief` 3D compartido).
- **Localización (`LocalizationManager`):** Carga abierta de `Assets/StreamingAssets/Localization/es.json` y `en.json` (`506` claves en cada idioma), cambio en caliente desde Opciones / Título y soporte de traducciones de comunidad.
- **Gráficos, Rendimiento y Audio (`GraphicsSettingsManager`, `PrimordiaAudio`):** Menú de Opciones con presets (`Low`/`Medium`/`High`), VSync, límite de FPS, Render Scale, Bloom, Ambient FX, modo de pantalla/resolución, contador FPS opcional y volúmenes Master/Ambient/SFX independientes.
- **Persistencia (`SaveSystem`):** Autoguardado JSON (`Application.persistentDataPath/primordia_save.json`, `saveVersion = 13` retrocompatible `v2..v12`) cada `15s`, al pausar (`[ESC]`) y al salir.
- **Repositorio oficial (`origin`):** `https://github.com/Yayosil/primordia-macro-genesis.git` (rama `main`). Activos complejos de Eras III–V ingresan exclusivamente como `.FBX` PBR externos vía `PrimordiaModelPostprocessor` y `PrimordiaAssetValidator` (ver `Docs/ASSET_CATALOG_TRIPO3D.md`).
