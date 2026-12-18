# QA & ANTIGRAVITY PROTOCOL — PRIMORDIA: Macro-Genesis

> **Propósito:** Garantizar `0` errores antes de cualquier commit a `main` y proteger la cuota semanal de Antigravity evitando lecturas redundantes, iteraciones largas o cambios accidentales fuera de alcance.

---

## 1. Reglas de Ejecución para Antigravity (Ahorro de Cuota)

Toda sesión de Antigravity en este repositorio debe respetar estas restricciones salvo instrucción explícita en contrario:

1. **Hilo limpio por hito:** Cada fase o tarea cerrada se ejecuta en una conversación nueva de Antigravity para no arrastrar historiales largos.
2. **Alcance quirúrgico (Prohibido escanear todo el repo):**
   - Leer **únicamente** las carpetas y scripts indicados en el prompt y el documento puntual de `Docs/` relevante para esa tarea.
   - **NO** leer, formatear ni refactorizar sistemas cerrados de **Eras I–II** ni `SampleScene.unity` si el prompt no lo exige explícitamente.
3. **Ejecución en una sola pasada:** Completar implementación, compilación, validación y limpieza sin pausar por confirmaciones intermedias innecesarias.
4. **Cero commits automáticos:** Antigravity **nunca** ejecuta `git commit` ni `git push` a `main`. Solo prepara los archivos verificados y entrega el `git status` resumido para revisión humana.
5. **Higiene de archivos temporales:** Todo script de verificación temporal (`inspect_*.cs`, `verify_*.cs`, `phase*_playmode_verify.cs`) y captura de diagnóstico (`.png`) debe eliminarse antes de cerrar el Editor y reportar `git status`.
6. **Reporte conciso:** Máximo 15–20 líneas con: archivos tocados, tabla de métricas/auditoría, resultado de compilación/Play Mode y `git status` resumido.

---

## 2. Compuertas Obligatorias de QA (Antes de Cada Commit a `main`)

Ningún cambio pasa a `main` sin aprobar las 4 compuertas siguientes:

### Compuerta A — Compilación y Consola
- `0` errores de compilación en C# y shaders HLSL.
- `0` excepciones (`NullReferenceException`, `MissingReferenceException`, etc.) al iniciar y cerrar **Play Mode**.
- Sin advertencias críticas de shaders faltantes ni materiales en rosa/blanco.

### Compuerta B — Auditoría de Activos 3D (Eras III–V)
Ejecutar el validador de Editor (`Primordia → Fase 0 → Auditar y Generar Prefabs Era[3|4|5]`):
- **Polígonos:** `Prop_* <= 6,500` tris (héroes Era IV–V `<= 9,000`); `Char_* <= 16,500` tris.
- **Shader y Mapas:** `Universal Render Pipeline/Lit` con `BaseMap`, `NormalMap` (`NormalMap=True`) y `MetallicGlossMap` empacado. Cero materiales `Standard` o nulos.
- **Texturas:** Máximo `1024px` (`1K`), mipmaps + streaming activos, `ASTC_6x6` en Android/iOS y `CompressedHQ` en PC.
- **Geometría y Colisiones:** Pivote apoyado en suelo (`prefabMinY = 0.000`), criaturas orientadas en horizontal mirando hacia `+Z`, `CapsuleCollider` alineado al eje mayor (`dir=Z` en cuadrúpedos/horizontales, `dir=Y` en props verticales).
- **Rig y Animación Híbrida (`Char_*` y `Animations/`):** `Animation Type = Generic` y `Avatar` automático en todo `.FBX` con esqueleto. Los clips bajo `Assets/Primordia/Models/Era[3|4|5]/Animations/` deben estar exportados *In-Place*, configurados con `Loop Time = true` y `Bake Into Pose` en Root Transform (sin generar prefabs duplicados), produciendo su `AnimatorController` (`AC_E*`) enlazado y deformación `BakeMesh` verificada en Play Mode (cumpliendo [Docs/ASSET_CATALOG_TRIPO3D.md Sec. 7](file:///c:/Users/Eduardo/Documents/ProyectosUnity/MicroPlanet/Docs/ASSET_CATALOG_TRIPO3D.md)).
- **Nombres e imágenes limpias:** Cero dobles extensiones (`.fbx.fbx`), cero `.meta` huérfanos y verificación de cabecera binaria real en texturas/imágenes antes de importar (evitar archivos WebP renombrados a `.png`/`.jpg`).

### Compuerta C — Integridad Multiplataforma
Aplicable siempre que se modifiquen sistemas de UI, entrada, monetización, guardado o render:
- El código de ads o tienda móvil queda encapsulado en `#if PRIMORDIA_MOBILE_FREE` (o `#if PRIMORDIA_MOBILE_PAID`) detrás de `IMonetizationService` / `IPlatformStoreService`.
- `PRIMORDIA_STEAM` compila con `0` referencias a SDKs de anuncios.
- Atajos de desarrollo (`F12` y cheats) permanecen encapsulados bajo `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
- Todos los shaders personalizados de `Assets/Primordia/Shaders/` permanecen listados en `m_AlwaysIncludedShaders`.

### Compuerta D — Higiene de Git
- Verificar con `git status` que no existan cambios accidentales en `SampleScene.unity`, `ProjectSettings/` no solicitados ni archivos temporales.
- Confirmar que cada archivo nuevo en `Assets/` incluye su correspondiente `.meta`.

---

## 3. Convención de Commits en `main`

Usar mensajes cortos con prefijo semántico para mantener historial trazable:
- `feat(phase0): ...` / `feat(era3): ...` — Nuevas funciones, pipelines o contenido jugable.
- `fix(era3): ...` — Correcciones de bugs, orientación, colisiones o shaders.
- `assets(era3): ...` — Incorporación o actualización de `.FBX`, texturas o prefabs de Tripo3D.
- `docs: ...` — Actualizaciones de `Docs/`.
- `chore(build): ...` — Configuración de símbolos de compilación, perfiles URP o tiendas.

---

## 4. Plantilla Estándar de Prompt para Antigravity (Fases Futuras)

Copiar y rellenar esta cabecera al iniciar cualquier tarea nueva en Antigravity:

```text
MODO DE EJECUCIÓN EFICIENTE (VER Docs/QA_AND_ANTIGRAVITY_PROTOCOL.md):
- NO escanees todo el repositorio ni modifiques Eras I-II salvo indicación explícita.
- Lee únicamente: [RUTAS EXACTAS DE DOCS Y SCRIPTS].
- Ejecuta en una sola pasada, limpia cualquier archivo temporal de diagnóstico y NO hagas commit a `main`.

OBJETIVO — [FASE / TAREA]:
[Descripción puntual en 3-5 bullets verificables]

QA OBLIGATORIO:
- Compilación: 0 errores.
- Play Mode check: 0 errores y 0 excepciones en Consola.
- `git status`: solo archivos del alcance (con sus `.meta`), sin temporales.

REPORTE FINAL (CONCISO):
1. Archivos creados/modificados.
2. Resultado de pruebas y métricas clave.
3. `git status` resumido listo para commit.