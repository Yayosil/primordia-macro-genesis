=== PRIMORDIA: GUÍA DE TRADUCCIÓN COMUNITARIA / TRANSLATION GUIDE ===

Idiomas incluidos de serie / Official built-in languages:
- Español ("es"): StreamingAssets/Localization/es.json
- English ("en"): StreamingAssets/Localization/en.json

[ESPAÑOL]
1. Copia "es.json" o "en.json" (de StreamingAssets/Localization/) y cámbiale el nombre al código de tu idioma (ej: pt_BR.json, fr.json, de.json).
2. Abre el archivo con cualquier editor de texto (UTF-8) y edita las primeras tres líneas:
   "_meta_code": "pt_BR",
   "_meta_name": "Português (BR)",
   "_meta_author": "Tu Nombre"
3. Traduce solo el texto de la DERECHA de cada clave, manteniendo intactos marcadores como {0}, {1}, {0:0.0} y saltos de línea "\n".
4. Coloca tu archivo .json en la carpeta "Languages/" junto al ejecutable del juego (o dentro de persistentDataPath/Languages/).
5. Abre OPCIONES -> GENERAL en el juego y pulsa "RECARGAR IDIOMAS" para cambiar al instante entre Español, English o tu traducción.
Nota: Si creas un "es.json" o "en.json" en "Languages/", sobrescribirás únicamente las claves que edites; cualquier clave omitida usa automáticamente el archivo oficial.

[ENGLISH]
1. Copy "en.json" or "es.json" (from StreamingAssets/Localization/) and rename it to your target language code (e.g., pt_BR.json, fr.json, de.json).
2. Open it in any UTF-8 text editor and update the metadata header:
   "_meta_code": "pt_BR",
   "_meta_name": "Português (BR)",
   "_meta_author": "Your Name"
3. Translate only the RIGHT-HAND values of each key, keeping placeholders like {0}, {1}, {0:0.0} and escapes like "\n" intact.
4. Place your .json file inside the "Languages/" folder next to the game executable (or inside persistentDataPath/Languages/).
5. Open OPTIONS -> GENERAL in-game and click "RELOAD LANGUAGES" to switch live between Español, English, or your custom translation.
Note: Placing an edited "en.json" or "es.json" inside "Languages/" overrides only the keys you include; any omitted key cleanly falls back to the built-in pack.
