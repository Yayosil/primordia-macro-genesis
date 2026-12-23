# PRIMORDIA v2.0 — Contrato Arquitectónico

> **Estado:** Vigente · **Rama de desarrollo:** `feat/v2-evolution-world` · **Respaldo Demo v1.0 (`main`):** `ea48238`

Este documento fija el contrato cerrado de las 3 fases de la reestructuración v2.0 de **PRIMORDIA: Macro-Genesis**. Toda implementación debe respetar los guardrails técnicos y preservar los sistemas cerrados de v1.0.

---

## Guardrails Técnicos Globales

- **Rendimiento:** Era III `>= 85–90 FPS` (tope `90 FPS`).
- **Activos y shaders:** `Era3AssetRegistry = 20/20 PASS`, `GPU Instancing = true`, `0` PointLights nuevas.
- **Física y colisiones:** `0` movimiento de colliders en `Update()`; preservación íntegra de colisiones corregidas en Eras I–III.
- **Integridad visual y gameplay v1.0:** Animación de cerata del *Nudibranquio Abisal*, anillo rojo fino de terremoto del *Coloso Musgoso* y fixes del *Duelo de Colosos* intactos.
- **Calidad de código:** `0` errores y `0` warnings C#/HLSL; `0` textos hardcodeados sin localizar (`es.json` y `en.json` con conteo idéntico de claves).

---

## Fase 1 — Cimiento Evolutivo, Ramas con Sinergias y Ascenso Voluntario

1. **Genoma Persistente (`EconomyManager` + `SaveSystem v17`):**
   - Enum `EvolutionBranch`: `None = 0`, `Symbiotic = 1`, `Seismic = 2`, `TechRadioactive = 3`, `ApexAerial = 4`.
   - Afinidades acumulativas (`symbioticAffinity`, `seismicAffinity`, `techRadAffinity`), lista persistente `unlockedKeystones` y sellos de maestría `era1Mastery100`, `era2Mastery100`, `era3Mastery100`.
   - `DominantBranch`: `ApexAerial` si `ApexFlightUnlocked` (`era1 && era2 && era3`); en otro caso la rama de mayor afinidad con mínimo `>= 2` puntos (desempate determinista: `TechRadioactive > Seismic > Symbiotic`).
   - Las mejoras locales (`0..5` pasivas, `1..5` activas) siguen reseteándose al cambiar de Era; la Memoria Genética persiste entre Eras y se guarda en `saveVersion = 17` con migración retrocompatible desde `v16`.

2. **Ascenso Voluntario, Sellos 100% y Presión por Permanencia:**
   - Al alcanzar el nivel de evolución (`EraLevel >= 22`) en Eras I–II se activa `CanAscendNextEra = true` sin teletransporte automático. El jugador asciende manualmente desde el botón del HUD o con `[G]`.
   - `IsEraMastered100(scaleIndex)` exige **estrictamente** todas las ramas pasivas en `5/5` y todas las habilidades activas disponibles de la Era en `5/5`. `ComputeEraMasteryPercent(scaleIndex)` reporta `0–100%`.
   - **Sello I (`100% Era I`) — Vesículas de Flotabilidad:** `+12%` agilidad y `-15%` enfriamiento de Impulso en Eras II–III.
   - **Sello II (`100% Era II`) — Aletas Planeadoras:** `+15%` control aéreo y `+0.8m` de altura base en Salto `[E]` en Era III.
   - **Sello III (`100% Era III` con Sellos I+II):** desbloquea `ApexFlightUnlocked` (linaje secreto **Ápice Alado**) y un impulso aéreo prolongado de adelanto en `[E]`.
   - Permanecer en la Era tras habilitar el ascenso aplica presión progresiva en `PredatorManager` (`+15%` velocidad/cadencia tras `20s`, tope `+25%`).

3. **9 Mutaciones Clave (*Keystones*) con Sinergias Reales:**
   - **Simbiótica (`#1FE0D4`):** `ks_sym_chain_harvest` (E1), `ks_sym_venom_swarm` (E2), `ks_sym_spore_burst` (E3).
   - **Sísmica (`#E8922D`):** `ks_sei_reactive_shell` (E1), `ks_sei_juggernaut_ram` (E2), `ks_sei_quake_slam` (E3).
   - **Química → Tecno-Radiactiva (`#6BFF38`):** `ks_rad_corrosive_trail` (E1), `ks_rad_isotope_overload` (E2), `ks_rad_arc_discharge` (E3).
   - Modal de selección de 3 cartas (1 por rama principal) disparado en hitos evolutivos o Reliquias Mutagénicas; cada elección suma `+2` de afinidad.

4. **Divergencia Visual y Panel `MI ORGANISMO`:**
   - Eras I–II: modulación vía `MaterialPropertyBlock` sobre mallas procedurales hacia la paleta de `DominantBranch` (más brillo iridiscente con sellos).
   - Era III: modulación vía `MaterialPropertyBlock` (`_EmissionColor` HDR `1.9–2.9`) en `Amphipod`, `Isopod`, `Salamander` y `Sovereign` sin instanciar `.material` ni romper `GPU Instancing`.
   - Panel `MI ORGANISMO`: muestra linaje dominante, barras de afinidad, Keystones equipadas, Sellos `I/II/III` (`???` hasta descubrir) y estado del 4.º linaje secreto.

---

## Fase 2 — Mundo Expandido Era III (`7×7` Chunks, Ruinas y Restauración Ecológica)

- **Streaming determinista de chunks `7×7` con ventana activa `3×3` en pool:** `0` `Instantiate`/`Destroy` en runtime, colliders estáticos por chunk y transiciones continuas sobre `TerrainRelief`.
- **Ruinas Post-Humanas (POIs):** estructuras metálicas/concreto semi-sepultadas con narrativa ambiental, loot de alto valor y zonas de riesgo radiactivo.
- **Partículas radiactivas acotadas y Brújula multi-objetivo:** lectura espacial limpia de Nodos Madre, Ruinas, Colosos y eventos simultáneos sin ruido visual ni `PointLights`.
- **Restauración Ecológica Regional:** purificar sectores y despertar Nodos Madre alimenta progresivamente `_TerraformProgress` y transforma el bioma del chunk.

---

## Fase 3 — Vuelo Secreto (`I+II+III` 100%), Asimilación Bio-Metálica y Clímax/Teaser Era IV

- **Vuelo Secreto (`ApexAerial`):** mecánica completa de planeo, corrientes térmicas y control vertical sostenido exclusiva para quienes obtengan `era1Mastery100 && era2Mastery100 && era3Mastery100`.
- **Asimilación Visual Bio-Metálica:** evolución visual progresiva del organismo según su rama dominante (filamentos miceliales / placas tectónicas / nodos cobre-neón / alas translúcidas).
- **Clímax de Era III y Teaser de Era IV:** secuencia final tras restaurar la red y abatir la amenaza ápice, conectando la memoria genética con el salto hacia **IV. Era Silvestre**.
