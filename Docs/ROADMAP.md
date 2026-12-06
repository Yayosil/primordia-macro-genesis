# ROADMAP — PRIMORDIA: Macro-Genesis

## Concepto Oficial
**PRIMORDIA: Macro-Genesis** es un juego **Incremental de Recolección Activa 3D para PC (Unity URP)** con progresión por escalas espaciales tipo *Powers of Ten* y narrativa ambiental emergente.

El jugador controla directamente a su organismo y navega libremente por arenas biológicas divididas en **3 zonas radiales progresivas** (Zona Central Segura Tier 1, Zona Media Densa Tier 2 y Zonas Periféricas Tóxicas Ámbar con Catalizadores Tier 3), absorbiendo nutrientes físicamente mediante movimiento (**WASD / Flechas** o mantener **Clic Izquierdo**) y **Pulso de Absorción** (`Espacio` / clic derecho breve). Con la Biomasa recolectada se mejoran **6 ramas físicas** por escala.

- **Plataforma objetivo:** Exclusivamente **PC (`StandaloneWindows64`)** — control nativo 100% ratón y teclado, relación panorámica 16:9.
- **Ritmo calibrado (~45–60 minutos por escala):** Curvas exponenciales auditadas sin producción pasiva descontrolada ni saltos a millones. La evolución de escala exige **Maestría Total** (completar **6/6 ramas de mejora** al nivel máximo + acumular la Biomasa de Ascensión de la escala).
- **Persistencia local:** Autoguardado automático en JSON (`primordia_save.json`) cada 15 segundos, al pausar y al salir.
- **Tono e identidad:** Ciencia ficción biológica atmosférica, orgánica y bioluminiscente. Fotografía macro científica + bioluminiscencia abisal. Sin estética infantil, sin anuncios ni dependencias móviles/nube.

---

## Los 5 Actos Espaciales (*Powers of Ten*)

| Acto | Escala Espacial | Unidad de Referencia | Arena Navegable y Evolución Ambiental |
| :--- | :--- | :--- | :--- |
| **Acto 1** | **Escala Microscópica** | Micras ($\mu\text{m}$) | Arena amplia en placa de Petri fracturada con 3 zonas radiales (centro seguro cian, anillo medio esmeralda y perímetro tóxico ámbar). El jugador controla un bacilo bioluminiscente con flagelos animados y radio físico de absorción; evoluciona hasta reclutar 14 recolectores simbióticos antes de ascender. |
| **Acto 2** | **Charco / Estanque** | Centímetros ($\text{cm}$) | Charco amplio en laboratorio en ruinas entre losas de hormigón fracturado y tuberías oxidadas navegables, con la placa de Petri rota del Acto 1 como monumento en el centro. Agua con transición de zona tóxica a cristalina y colonias de algas luminosas controlando un Núcleo de Colonia Simbiótica. |
| **Acto 3** | **Bosque Muerto** | Metros / Kilómetros | Terreno calcinado cubierto de ceniza volcánica y niebla densa gris-verdosa. Redes de micelio violeta/cian, esporas de alto valor y restauración de brotes procedurales. |
| **Acto 4** | **Continente** | Cientos de Kilómetros | Relieve continental árido ocre donde la recolección y propagación llenan cuencas fluviales azules y expanden biomas esmeralda. |
| **Acto 5** | **Planetaria (Escala Orbital)** | Miles de Kilómetros | Globo 3D completo en el espacio profundo, atmósfera azul-cian y auroras biológicas + **Evento de Extinción Controlada** (Prestige $\rightarrow$ **ADN Ancestral**). |

---

## Registro de Estado Actual e Hitos

### Completado
- [x] **Base PC URP y Documentación Maestra:** Limpieza de dependencias móviles/nube, estructura `Assets/Primordia/`, carpeta `/Docs/` y regla de sincronización con GitHub (`https://github.com/Yayosil/primordia-macro-genesis.git`).
- [x] **Corrección Visual Crítica (Bloom + Partículas + Zonas):**
  - Calibración estricta de `Global Volume` (`Bloom.threshold = 1.25`, `Bloom.intensity = 0.42`, `Bloom.clamp = 3.2`) y tope HDR en shaders para eliminar quemado a blanco puro.
  - Textura radial gaussiana suave (`Tex_SoftGlowCircle`) + shader `Primordia/SoftParticle` en todos los `ParticleSystem` y efectos (cero quads cuadrados).
  - Arenas navegables amplias con **3 zonas visuales** claras en Escala 1 y Escala 2.
- [x] **Rediseño a Recolección Activa (~60 min/escala) y Autoguardado:**
  - `PlayerOrganismController` (WASD/Flechas + sostener Clic Izq + Pulso de Absorción + avatares Escala 1/2 + anillo físico de absorción + obstáculos suaves).
  - `ResourceNodeManager` con object pooling (Esporas Tier 1, Lípidos móviles Tier 2, Catalizadores Tier 3) y hasta 14 recolectores autónomos de **Colonia Simbiótica**.
  - `EconomyManager` con 6 ramas (`maxLevel = 14`), tasa real en ventana móvil de 5s, requisito de Maestría **6/6** + Biomasa de Ascensión (`250K` Escala 1 / `6.5M` Escala 2).
  - `SaveSystem` en JSON local + reinicio con confirmación en Pausa + transición *Scale-Space Swapping* entre Escala 1 y Escala 2.

### Próximas Fases Pendientes
- [ ] **Fase 4 — Acto 3 (Bosque Muerto):** Arena calcinada navegable con zonas de esporas fúngicas, redes de micelio luminoso y brotes procedurales.
- [ ] **Fase 5 — Acto 4 (Continente):** Arena continental por altura, cuencas hídricas dinámicas y propagación de biomas.
- [ ] **Fase 6 — Acto 5 (Planetaria y Prestige):** Globo orbital 3D navegable/orbital, auroras biológicas y sistema **ADN Ancestral**.
