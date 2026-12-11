# Créditos y licencias de recursos externos

Todo lo demás (código, pista, ambientación, sonidos) está generado por el proyecto.

| Recurso | Archivos en el proyecto | Origen | Licencia |
|---|---|---|---|
| Coche "Bestia V8" (modelo 3D low-poly y su textura atlas) | `Assets/RailRush/Resources/RailRush/Cars/muscle_*` | Pixabay 3D models (https://pixabay.com/3d-models), aportado por Sergio. Archivo original: `ergoninane-fast-72.glb` | Pixabay Content License (https://pixabay.com/service/license/) |
| Dron del comisario de pista (tricóptero esférico con rotores carenados; reducido de 107 000 a unos 24 000 triángulos, colores propios) | `Assets/RailRush/Resources/RailRush/Drone/drone_*` | Open3dModel, ficha "Commercial Quad Drone" (https://open3dmodel.com/es/3d-models/commercial-quad-drone_301789.html), aportado por Sergio (`DRON.obj`; también `DRON.3ds` y `dron VEN.3dm`) | **Uso personal o educativo.** Vale para el prototipo, pero **hay que sustituirlo antes de publicar o vender el juego** |
| Coche "Saeta 57" (barchetta de los 50 con alerón, reducida de 117 000 a unos 60 000 triángulos con neumáticos de revolución, solo colores) | `Assets/RailRush/Resources/RailRush/Cars/roadster_*` | Pixabay 3D models (https://pixabay.com/3d-models), aportado por Sergio. Archivo original: `sputnikjfkennedy-car-4473.glb` | Pixabay Content License (https://pixabay.com/service/license/) |
| Coche "Chispa" (kart hot rod: ruedas separadas para que giren, neumáticos oscurecidos, normales suavizadas, faros y pilotos añadidos, mapa de metal propio) | `Assets/RailRush/Resources/RailRush/Cars/kart_*` | Sloyd, "A Fun Racing Kart That Would Look Good In A Mario Kart Game" por **KerwinExtrude**, generado con Sloyd (https://www.sloyd.ai/free-3d-models/model/a-fun-racing-kart-that-would-look-good-in-a-mario-kart-game-rz48n), aportado por Sergio (`rz48n.glb`) | **CC BY 4.0** (https://creativecommons.org/licenses/by/4.0/): uso comercial permitido, **obliga a citar al autor** (ver abajo) |
| Pino "Large Dense Pine Tree" (de 82 000 triángulos a 3 niveles de detalle: unos 3 900, 960 y un impostor de 4; texturas reducidas, versión nevada propia) | `Assets/RailRush/Resources/RailRush/Trees/pine_*` | Pixabay 3D models, ficha "pine-tree-nature-large-dense-6099" (https://pixabay.com/3d-models/pine-tree-nature-large-dense-6099/), autor BlenderTimer (Daniel Roberts), aportado por Sergio. Importado con `Tools/tree_model/import_pine.py` | Pixabay Content License (https://pixabay.com/service/license/) |
| Matas de hierba (hojas rectas y espiga; colores propios, espiga simplificada) | `Assets/RailRush/Resources/RailRush/Grass/grass*` | Pixabay 3D models, aportadas por Sergio (`grass1.glb`, `grass2.glb`). Importadas con `Tools/grass_model/import_grass.py` | Pixabay Content License (https://pixabay.com/service/license/) |

## Notas sobre la licencia de Pixabay

Resumen (comprobar siempre el texto vigente antes de publicar):
- Se puede usar gratis, también con fines comerciales, y modificar; no exige atribución (la dejamos anotada igualmente).
- No se permite vender ni distribuir el contenido tal cual, como archivo suelto (aquí va integrado en el juego, convertido a otro formato).
- Hay que evitar usos que sugieran respaldo de marcas o personas que aparezcan en el contenido. Los modelos no llevan marcas ni logotipos reales: al importar el Saeta 57 se quitaron el emblema de una marca del morro y las texturas de marca de los neumáticos.

## Atribución obligatoria (CC BY 4.0)

El "Chispa" es un modelo con licencia Creative Commons Atribución 4.0. Hay que mostrar este texto en los créditos del
juego (pantalla de créditos o ficha de la tienda), y señalar que el modelo se ha modificado:

> "A Fun Racing Kart That Would Look Good In A Mario Kart Game" by KerwinExtrude, generated with Sloyd, licensed under
> CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Modificado para RailRush VR (ruedas separadas, materiales,
> faros y pilotos).

En el juego se llama "Chispa" y no se usa el nombre de ninguna marca ni juego de terceros.

## Pendiente antes de publicar

- **Pantalla de créditos:** el juego aún no tiene; hace falta una (o la ficha de la tienda) con la atribución del
  "Chispa" de arriba, que exige la licencia CC BY 4.0.
- **Dron del comisario de pista:** su licencia es solo para uso personal o educativo. Sustituirlo por un modelo con
  licencia comercial (o uno propio) antes de publicar. Se importa con `Tools/drone_model/import_obj_drone.py`;
  un modelo nuevo necesitará ajustar las listas de piezas del principio del script.
- **Interruptor de desarrollo:** `Progress/DevFlags.UnlockAll` está a `true` para probar (todo desbloqueado y
  mejoras gratis). Ponerlo a `false` o borrarlo antes de publicar.
