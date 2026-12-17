# PLATFORMS & MONETIZATION — PRIMORDIA: Macro-Genesis

> **Objetivo:** Mantener **un solo repositorio Unity** capaz de compilar tres productos comerciales limpios (**PC Steam**, **Móvil Completa** y **Móvil Gratuita con Ads**) sin duplicar escenas, sin contaminar la build de Steam con SDKs de anuncios y sin romper el balance jugable.

---

## 1. Matriz de Versiones (3 Productos, 1 Repositorio)

| Atributo | PC — Steam (`PRIMORDIA_STEAM`) | Móvil Completa (`PRIMORDIA_MOBILE_PAID`) | Móvil Gratuita (`PRIMORDIA_MOBILE_FREE`) |
| :--- | :--- | :--- | :--- |
| **Modelo comercial** | Pago único (Premium) | Pago único (Premium) | Gratuita con anuncios (Ad-Supported) |
| **Contenido jugable** | 100% Eras I–V + Prestigio | 100% Eras I–V + Prestigio | 100% Eras I–V + Prestigio (sin muros de pago) |
| **Anuncios / SDK Ads** | **Prohibido (0 SDKs en build)** | **Prohibido (0 SDKs en build)** | Rewarded Ads opcionales + Intersticiales suaves |
| **Juego Offline** | 100% soportado | 100% soportado | Jugable offline (Rewarded solo con conexión) |
| **Controles** | Teclado/Mouse + Gamepad | Táctil (Joystick flotante + botones) | Táctil (Joystick flotante + botones) |
| **Identificador sugerido** | Steam AppID | `com.estudio.primordia` | `com.estudio.primordia.free` |

> **Nota de tiendas móviles:** Al publicarse como **dos aplicaciones separadas** (Completa vs. Gratuita), cada versión debe compilarse con su propio `Application Identifier` (`Package Name` en Android / `Bundle ID` en iOS) y su propio icono con distintivo visual sutil en la edición gratuita para evitar rechazos por "aplicación duplicada" en Google Play y App Store.

---

## 2. Arquitectura de Repositorio Único (*Scripting Define Symbols*)

El gameplay núcleo (`Eras I–V`, evolución, física, cámara, Bichopedia y Prestigio) **nunca** debe depender directamente de Steamworks ni de un SDK de anuncios. Toda variación se controla con **3 símbolos exclusivos de compilación** y servicios detrás de interfaces.

### Símbolos obligatorios (mutuamente excluyentes)
* `PRIMORDIA_STEAM` — Activo únicamente en builds de Windows/Linux/macOS para Steam.
* `PRIMORDIA_MOBILE_PAID` — Activo en builds Android/iOS de la versión completa de pago.
* `PRIMORDIA_MOBILE_FREE` — Activo en builds Android/iOS de la versión gratuita con ads.

### Desacoplamiento mediante Interfaces (`Assets/Primordia/Scripts/Platform/`)
1. **`IMonetizationService`**
   * Propiedades y métodos mínimos: `bool AdsEnabled`, `bool IsRewardedReady()`, `void ShowRewarded(string placementId, Action onReward, Action onFailed)`, `void TryShowInterstitial(string contextId)`.
   * En `PRIMORDIA_STEAM` y `PRIMORDIA_MOBILE_PAID`: se inyecta **`NullMonetizationService`** (`AdsEnabled = false`, métodos vacíos). Los scripts del SDK de anuncios (AdMob / Unity LevelPlay) quedan envueltos en `#if PRIMORDIA_MOBILE_FREE` y sus plugins nativos excluidos fuera de esa build.
2. **`IPlatformInputService`**
   * Expone entradas normalizadas (`MoveVector`, `DashPressed`, `AbilityPressed`, `JumpOrGlidePressed`, `CodexTogglePressed`) desacoplando la locomoción del dispositivo físico.
3. **`IPlatformStoreService`**
   * Gestiona logros y guardado en la nube: **Steamworks** (Steam Cloud + Achievements) en PC; **Google Play Games / Game Center** (o guardado local JSON seguro en `Application.persistentDataPath` en primera versión) en móvil.

---

## 3. Diseño de Monetización Ética (Solo `PRIMORDIA_MOBILE_FREE`)

El objetivo es monetizar sin destruir la atmósfera científica ni frustrar al jugador:

### A. Rewarded Ads (Opcionales — Principal fuente de ingresos)
El jugador elige ver un video voluntariamente para obtener un impulso justo y acotado:
* **Flujo Metabólico `x2` (10 min):** Duplica la recolección de Biomasa (no apilable con el Frenesí `x5` del Núcleo Mutagénico para no romper la economía; pausa su contador durante el Frenesí).
* **Segunda Oportunidad en Depredador/Duelo:** Permite reaparecer tras ser derrotado conservando la biomasa acumulada del ciclo actual (máximo 1 vez por etapa evolutiva).
* **Impulso de Prestigio (`+25%` Esencia):** Botón opcional en la pantalla de cierre de ciclo antes de iniciar la extinción controlada.

### B. Intersticiales (Estrictamente controlados)
* **Período de gracia:** **0 anuncios durante los primeros 8 minutos** de partida (permite engancharse con la Era I sin fricción).
* **Cooldown duro:** Mínimo **5 minutos reales** entre un intersticial y el siguiente.
* **Momentos permitidos (solo transiciones naturales):** Al completar una evolución de Era o al cerrar un ciclo de Prestigio.
* **Prohibición absoluta:** **NUNCA** disparar un intersticial durante exploración activa, combate, Duelo de Leviatanes, saltos anfibios, planeo o dentro de la Bichopedia.
* **Sin banners fijos:** Prohibido colocar banners rectangulares permanentes en el HUD (rompen el diseño de vidrio orgánico y la inmersión).

### C. Cumplimiento Legal Móvil
* Integrar formulario de consentimiento **UMP (GDPR/CCPA)** en Android/iOS y diálogo **ATT (App Tracking Transparency)** en iOS únicamente bajo `#if PRIMORDIA_MOBILE_FREE`.

---

## 4. Controles y Adaptación de Interfaz (PC vs. Móvil)

### PC (`PRIMORDIA_STEAM`)
* **Movimiento:** `WASD` / Flechas o Stick Izquierdo (Gamepad), y guiado suave por **Clic Izquierdo**.
* **Habilidades:** `Shift` (Impulso Flagelar), `Espacio` (Vórtice en Era II / Nube Venenosa en Era III), `E` (Salto Anfibio en Era III / Planeo en Era IV–V), `Tab` (Selección de pasivas / Bichopedia), `Esc` (Pausa).
* **HUD y Opciones:** Minimalista en vidrio orgánico, sin controles virtuales en pantalla, escalado para `16:9` y `16:10` (Steam Deck compatible). `GraphicsSettingsManager.cs` ya expone presets de calidad, VSync, FPS, Render Scale, Bloom, resolución/modo de pantalla y audio. *(Nota de estado: la capa `Assets/Primordia/Scripts/Platform/` con símbolos exclusivos, controles táctiles y `SafeAreaFitter` queda planificada para Fase 2).*

### Móvil (`PRIMORDIA_MOBILE_PAID` y `PRIMORDIA_MOBILE_FREE`)
* **Movimiento:** Joystick virtual **flotante** en el cuadrante inferior izquierdo (aparece donde apoya el pulgar, opacidad suave para no tapar bioluminiscencia).
* **Habilidades:** 2 botones circulares translúcidos diegéticos en el cuadrante inferior derecho (`Impulso` y `Habilidad de Era`) replicando los arcos de recarga del jugador.
* **Safe Area obligatorio:** Todo elemento HUD debe vivir dentro de un contenedor `SafeAreaFitter` para respetar *notches*, cámaras frontales y barras de gestos de Android/iOS.
* **Botones táctiles:** Tamaño mínimo de toque `48dp` en fichas de Bichopedia y cartas de evolución.

---

## 5. Perfiles de Calidad y Presupuesto de Rendimiento (URP)

| Parámetro | PC — Steam (High / Ultra) | Móvil (Medium / Default) | Móvil (Low / Ahorro) |
| :--- | :--- | :--- | :--- |
| **FPS objetivo** | `60+` FPS (VSync / ilimitado) | `60` FPS (configurable a `30`) | `30` FPS bloqueados |
| **Resolución de render** | `100%` nativa | `85%–100%` dinámica | `75%` |
| **Texturas PBR (Eras III–V)** | `1K` (`CompressedHQ`) | `1K` (`ASTC_6x6`) | `512px` (Mipmap Limit = 1) |
| **Sombras URP** | Soft Shadows (`2048`, 2–4 cascadas) | Hard/Soft (`1024`, 1 cascada) | Desactivadas o blob shadow |
| **Bloom / Post-FX** | ACES + Bloom completo | ACES + Bloom en *Fast Mode* | Tonemapping básico |
| **Presupuesto en pantalla** | `<= 180k` tris / `<= 150` draw calls | `<= 75k` tris / `<= 80` draw calls | `<= 45k` tris / `<= 55` draw calls |

* **GPU Instancing obligatorio** en todos los materiales de props repetidos (`Prop_E3_GiantMushroom_01`, `Prop_E3_MushroomCluster_01`, rocas, pilares de Era IV) para mantener bajos los *draw calls* en teléfonos gama media.
* **Streaming de Mipmaps** activo en todas las texturas de Eras III–V (ya automatizado por `PrimordiaModelPostprocessor.cs`).

---

## 6. Checklist Antes de Compilar Cada Build

1. **Verificar Define Symbol activo:** Solo uno de los tres (`PRIMORDIA_STEAM`, `PRIMORDIA_MOBILE_PAID` o `PRIMORDIA_MOBILE_FREE`).
2. **Validar ausencia de atajos Dev:** Confirmar que `DEVELOPMENT_BUILD` esté desactivado (bloqueando `F12` y herramientas de depuración).
3. **Validar shaders:** Confirmar que todos los shaders de `Assets/Primordia/Shaders/` sigan en `m_AlwaysIncludedShaders` para evitar materiales blancos o rosas por *shader stripping*.
4. **Prueba limpia de 5 minutos:** Validar en el dispositivo objetivo (PC o Android) 0 excepciones en consola, lectura correcta del HUD dentro de `SafeArea` y fluidez estable en cambios de Era.