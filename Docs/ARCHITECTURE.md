# ARCHITECTURE — PRIMORDIA: Macro-Genesis

## 1. Organización del Proyecto (`Assets/Primordia/`)

```text
Assets/Primordia/
├── Data/                   # ScriptableObjects (Upgrade_*.asset, Scale_*.asset)
├── Editor/                 # PrimordiaSceneBuilder.cs (reconstruccion determinista)
├── GeneratedMeshes/        # Mallas organicas/fracturadas generadas
├── GeneratedTextures/      # Texturas procedurales (Tex_SoftGlowCircle, PetriGlass, Concrete, Rust)
├── Materials/              # Materiales URP y HLSL configurados por escala
├── Scripts/
│   ├── Audio/              # PrimordiaAudio.cs (sintesis subacuatica, pops de recoleccion, pulsos)
│   ├── Core/               # PrimordiaPalette.cs, NumberFormatter.cs, PrimordiaGameController.cs
│   ├── Economy/            # UpgradeBranchDefinition.cs, ScaleConfig.cs, EconomyManager.cs
│   ├── Gameplay/           # ResourceNodeManager.cs (pooling de nodos 3 tiers y aliados autonomos)
│   ├── Persistence/        # SaveSystem.cs (autoguardado JSON local cada 15s / pausa / salida)
│   ├── Player/             # PlayerOrganismController.cs (WASD + Clic Izq, anillo, Pulso, avatares)
│   ├── Scales/             # ScaleRig.cs, Scale1MicroscopicRig.cs, Scale2PuddleRig.cs, ScaleSpaceManager.cs
│   ├── UI/                 # PrimordiaHUD.cs (HUD 16:9, 6 mejoras, maestria, popups y pausa)
│   └── Visuals/            # ProceduralMeshFactory.cs, ProceduralTextureFactory.cs,
│                           # OrbitalCameraRig.cs, VolumeAtmosphereController.cs, ShockwavePulseEffect.cs
└── Shaders/                # SoftParticle.shader, ZoneArenaFloor.shader,
                            # BioDroplet.shader, MicrobeOrganism.shader, PuddleWater.shader
```

---

## 2. Bucle de Recolección Activa 3D

1. **Control del Jugador (`PlayerOrganismController`):**
   - **Movimiento simultáneo 100% PC:** `WASD / Flechas` y guiado suave hacia el cursor manteniendo **Clic Izquierdo**.
   - **Zonas y Resistencia:** Evalúa el radio respecto al centro del `ScaleRig`. Entrar en Zona 3 (Periferia Tóxica $> \text{zone2Radius}$) aplica la penalización de velocidad gobernada por *Resistencia Extremófila*, mientras que los **Catalizadores Tier 3** requieren canalización dentro del radio cuando la resistencia aún es baja.
   - **Avatares evolutivos:** Activa el bacilo con flagelos animados en Escala 1 o el Núcleo de Colonia Simbiótica con zarcillos/satélites en Escala 2, junto a un **anillo físico de absorción** en el plano del suelo escalado dinámicamente al radio real.
   - **Pulso de Absorción (`Espacio` o Clic Derecho breve):** Onda limpia con cooldown de 6s que atrae nutrientes en radio ampliado (`2.15x`).
2. **Nodos y Aliados Simbióticos (`ResourceNodeManager`):**
   - Pool de hasta `150` nodos distribuidos según las 3 zonas (Tier 1 cian, Tier 2 esmeralda con deriva orgánica, Tier 3 catalizador dorado/violeta).
   - Magnetismo parabólico al entrar en el radio de absorción, pop circular suave y suma directa en `EconomyManager`.
   - Pool de hasta `14` organismos aliados (**Colonia Simbiótica**) que patrullan y recolectan nodos cercanos autónomamente.
3. **Cámara de Seguimiento Orbital (`OrbitalCameraRig`):**
   - Sigue suavemente al `PlayerOrganismController` en vista cenital inclinada (~52°), rotando con `Q/E` o arrastrando **Clic Derecho**, zoom con rueda del ratón y soporte de transición volumétrica.

---

## 3. Economía Calibrada (~60 min/escala) y Maestría

- **Precisión `double` sin errores de escala:**
  - Eliminada la producción pasiva exponencial descontrolada. Toda la Biomasa proviene de recolección activa del jugador y sus aliados simbióticos, medida en `EconomyManager.RecentBiomassPerSecond` mediante una **ventana móvil real de 5 segundos**.
- **6 Ramas de Mejora (`UpgradeBranchDefinition`, Nivel Máx `14` c/u):**
  1. **Propulsión Flagelar (`Motility`)**: Velocidad y agilidad (`growth: 1.56`).
  2. **Campo Quimiotáctico (`Chemotaxis`)**: Radio físico de absorción y velocidad de imán (`growth: 1.58`).
  3. **Metabolismo Enzimático (`Metabolism`)**: Multiplicador acotado por nodo (`1.0x` hasta `14.7x`, `growth: 1.60`).
  4. **Resistencia Extremófila (`Resistance`)**: Mitiga ralentización tóxica y canalización Tier 3 (`growth: 1.60`).
  5. **Fecundidad del Ecosistema (`Fecundity`)**: Densidad máxima (`45 -> 143`), respawn (`1.25s -> 0.28s`) y ratio Tier 2/3 (`growth: 1.62`).
  6. **Colonia Simbiótica (`SymbioticColony`)**: Instancia recolectores autónomos 3D (`0 -> 14`, `growth: 1.64`).
- **Compuerta de Maestría Obligatoria:**
  - Desbloquear **EXPANDIR ESCALA** requiere simultáneamente: **`MasteredBranchCount == 6`** (todas las ramas al nivel máximo) **Y** **`Biomass >= AscensionBiomassRequired`** (`250,000` en Escala 1).
  - Atajos del Director: **`F9`** otorga biomasa acotada de prueba; **`[1]` / `[2]`** inspeccionan Escala 1 y Escala 2.

---

## 4. Scale-Space Swapping y Persistencia Local

- **Scale-Space Swapping (`ScaleSpaceManager`):** Cada acto vive centrado en `(0,0,0)` dentro de su `ScaleRig` normalizado. Al evolucionar, escala ambos rigs simultáneamente a través de un puente de niebla exponencial, FOV dinámico y transferencia directa del jugador, nodos y cámara al nuevo acto.
- **Autoguardado (`SaveSystem`):** Serializa `PrimordiaSaveData` en `Application.persistentDataPath/primordia_save.json` automáticamente cada 15s, al pausar (`[ESC]`) y al cerrar la aplicación. Permite reiniciar partida con confirmación en el menú de Pausa.

---

## 5. Sincronización GitHub y Reglas Técnicas

- **Repositorio remoto oficial (`origin`):** `https://github.com/Yayosil/primordia-macro-genesis.git` en rama `main`.
- **Regla estricta:** Cero builds `.exe` automáticas sin orden del Director; validación continua en Play Mode con 0 errores/advertencias de consola y shaders HLSL puros.
- **Regla de Arquitectura Permanente (Fase 0+):** Queda prohibido el modelado procedural para props y criaturas complejas en las Eras III, IV y V; todos estos activos ingresan exclusivamente como `.FBX` PBR externos bajo `Assets/Primordia/Models/Era3/`, `Era4/` y `Era5/`, importados a `Universal Render Pipeline/Lit` por `PrimordiaModelPostprocessor` hacia prefabs en `Assets/Primordia/Prefabs/Era3..5/`.
