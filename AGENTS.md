# Reglas Obligatorias para Agentes — PRIMORDIA: Macro-Genesis

1. **LECTURA OBLIGATORIA PREVIA:** Todo agente debe leer `/Docs/ROADMAP.md`, `/Docs/ART_BIBLE.md` y `/Docs/ARCHITECTURE.md` **antes de escribir código o modificar escenas**.
2. **GOBERNANZA DEL DIRECTOR:** Seguir estrictamente las directivas de diseño (Incremental de Recolección Activa 3D ~60 min/escala, Maestría 6/6), dirección artística (ciencia ficción biológica atmosférica, Bloom contenido sin quemar a blanco, partículas circulares suaves), plataforma (100% PC) y alcance establecidas por el Director del Proyecto.
3. **SINCRONIZACIÓN OBLIGATORIA CON GITHUB:** Al finalizar cada tarea y verificar 0 errores de compilación en Unity, ejecuta obligatoriamente `git add .`, `git commit -m '<resumen descriptivo>'` y `git push origin main` hacia `https://github.com/Yayosil/primordia-macro-genesis.git` para mantener el repositorio de GitHub siempre actualizado.
4. **ACTUALIZACIÓN DE HITOS:** Actualizar `/Docs/ROADMAP.md` al completar cada hito o fase del proyecto.
5. **REGLA DE VALIDACIÓN:** NO ejecutar compilaciones `.exe` completas (`StandaloneWindows64`) automáticamente al cerrar tareas a menos que el Director lo pida explícitamente; validar con **0 errores de consola** y pruebas directas en **Play Mode**.
6. **SHADERS URP:** Escribir shaders personalizados en código HLSL limpio (`.shader`). **Prohibido** editar archivos `.shadergraph` manualmente como texto.
7. **TELEMETRÍA (cuando se modifiquen eventos):** When adding features, screens, levels, economy, ads, or IAP, update `Assets/Resources/Telemetry/telemetry_registry.ugtr` first (and publish any new or re-versioned `.ugtsevent` schemas), then update the `Telemetry` instrumentation second.
8. **SKILLS DE UNITY:** When building gameplay, feel, audio, shell, or live features, load the `craft-game-floors` skill; if it isn't installed, ask the user whether to run `unity skill install <client>` (ask: never run it without a yes).
