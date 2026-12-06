# ARCHITECTURE — PRIMORDIA: Macro-Genesis

## 1. Organización del Proyecto (`Assets/Primordia/`)

Todo el código fuente, shaders, configuraciones y recursos generados para **PRIMORDIA: Macro-Genesis** viven de forma aislada y ordenada bajo `Assets/Primordia/`:

```text
Assets/Primordia/
├── Audio/                  # Activos o perfiles de audio procedural si se serializan
├── Data/                   # ScriptableObjects (Mutation_*.asset, Scale_*.asset)
├── Editor/                 # PrimordiaSceneBuilder.cs (construcción determinista de escena y assets)
├── Materials/              # Materiales URP y custom HLSL por escala
├── Prefabs/                # Prefabs reutilizables si aplica
├── Scripts/
│   ├── Audio/              # PrimordiaAudio.cs (síntesis subacuática/biológica en tiempo real)
│   ├── Core/               # PrimordiaPalette.cs, NumberFormatter.cs, PrimordiaGameController.cs
│   ├── Economy/            # EconomyManager.cs, MutationDefinition.cs, ScaleConfig.cs
│   ├── Scales/             # ScaleRig.cs, ScaleSpaceManager.cs, Scale1MicroscopicRig.cs, Scale2PuddleRig.cs
│   ├── UI/                 # PrimordiaHUD.cs (HUD 16:9 sci-fi PC en español)
│   └── Visuals/            # ProceduralMeshFactory.cs, ProceduralTextureFactory.cs,
│                           # OrbitalCameraRig.cs, VolumeAtmosphereController.cs, ShockwavePulseEffect.cs
└── Shaders/                # BioDroplet.shader, MicrobeOrganism.shader, PuddleWater.shader (HLSL URP puro)
```

---

## 2. Economía Incremental (`double` + `ScriptableObjects`)

- **Precisión numérica:** Todos los contadores de Biomasa (`Biomass`, `TotalBiomass`, `StageBiomass`), producción pasiva (`BiomassPerSecond`), potencia de pulso activo y costos utilizan `double` en `EconomyManager` para escalar sin desbordamientos desde micras hasta escala planetaria ($10^{308}$).
- **Formateo científico/idle (`NumberFormatter`):** Convierte valores `double` a cadenas legibles con sufijos estándar (`K`, `M`, `B`, `T`, `Qa`, `Qi`, `Sx`, `Sp`, `Oc`, `No`, `Dc`) o notación científica limpia para magnitudes extremas.
- **Curvas configurables:** Cada mutación hereda su balance de un `ScriptableObject` (`MutationDefinition`):
  $$\text{Costo}(n) = \text{BaseCost} \cdot (\text{CostGrowth})^n$$
  y expone efectos paramétricos que tanto `EconomyManager` como los `ScaleRig` consumen directamente en tiempo real (cantidad de bacterias, intensidad de flagelos, factor de pureza del medio `0..1`, intensidad bioluminiscente `0..1`).
- **Estímulo activo 3D (Pulso Químico/Térmico):** El clic izquierdo lanza un raycast contra el collider del `ScaleRig` activo, inyecta Biomasa instantánea, activa un multiplicador temporal de metabolismo decaimiento suave y dispara una onda expansiva 3D + impulso físico sobre las bacterias y partículas cercanas.

---

## 3. Patrón **Scale-Space Swapping** (Anti Floating-Point Jitter)

Para evitar pérdida de precisión de coma flotante al recorrer desde micras ($10^{-6}\text{ m}$) hasta un planeta ($10^7\text{ m}$), **las escalas nunca coexisten en coordenadas del mundo reales absolutas**.

1. **Coordenadas normalizadas (`1` a `100` unidades de Unity):**
   - Cada Acto vive encapsulado dentro de un componente `ScaleRig` centrado en `(0, 0, 0)` con diámetro de trabajo aproximado de `10` a `80` unidades de Unity.
   - Esto garantiza sombras nítidas, precisión de física/raycast y ausencia total de *floating-point jitter*.
2. **Puente volumétrico continuo sin pantallas de carga (`ScaleSpaceManager`):**
   - El arreglo de `ScaleRig` contempla las **5 escalas** (Escala 1 y Escala 2 completamente implementadas y conectadas; Escalas 3–5 preparadas estructuralmente).
   - Al ejecutar el cambio (expansión por umbral o inspección `[1]`/`[2]`):
     - La cámara orbital (`OrbitalCameraRig` + `CinemachineCamera`) realiza un zoom out cinematográfico ampliando el **FOV** y alejando el enfoque.
     - La niebla exponencial (`VolumeAtmosphereController`) aumenta su densidad transitoriamente en la mitad de la curva para actuar como velo volumétrico atmosférico sin cortes.
     - El `ScaleRig` saliente reduce su escala hacia el origen (`1.0 -> 0.015`) mientras el `ScaleRig` entrante emerge desde escala expandida/contenida hasta `(1, 1, 1)` perfectamente alineado en el centro (por ejemplo, la gota microscópica de Escala 1 queda embebida dentro de la placa de Petri fracturada en el centro exacto del charco de Escala 2).
     - El *Depth of Field* macro transiciona suavemente a profundidad ambiental de diorama.

---

## 4. Rendimiento de Organismos y Partículas

- **Instancing masivo (`Graphics.DrawMeshInstanced`):** Se utiliza para renderizar cientos de esporas bioluminiscentes y microorganismos flotantes periféricos en un solo *draw call* por tipo de malla, manteniendo fluidez en 16:9 a alto framerate.
- **Organismos hero con animación orgánica:** El enjambre bacteriano principal (piscina dinámica escalada por *Mitosis Extremófila*) utiliza movimiento browniano/boids 3D acotado al volumen elipsoidal/esférico de la gota, animación sinusoidal de flagelos procedurales y secuencia visual de **mitosis celular** (elongación $\rightarrow$ estrangulación $\rightarrow$ escisión en dos células hijas con destello cian).
- **Sistemas de partículas (`ParticleSystem`):**
  - Capa de toxinas ámbar/ácidas en suspensión cuya densidad/opacidad responde al nivel de *Enzimas Purificadoras*.
  - Capa de micro-motas luminosas bokeh para resaltar el *Depth of Field* macro en Escala 1 y esporas flotantes sobre el agua en Escala 2.

---

## 5. Restricciones Técnicas Estrictas

- **100% PC:** Cero dependencias activas de móviles, orientación táctil, `OnScreenStick`, anuncios, IAP ni pantallas de leaderboards de nube.
- **Cero compilaciones `.exe` automáticas:** Los agentes **no** deben lanzar builds `StandaloneWindows64` salvo instrucción expresa del Director del Proyecto. La validación continua se realiza verificando **0 errores en la consola de Unity** y probando en **Play Mode**.
- **Shaders HLSL puros:** Todos los shaders personalizados se escriben en código HLSL compatible con URP (`UniversalPipeline`). Prohibido editar `.shadergraph` manualmente como texto.
