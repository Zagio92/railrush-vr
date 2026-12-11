# Créditos y licencias de recursos externos

Todo lo demás (código, pista, ambientación, sonidos) está generado por el proyecto.

| Recurso | Archivos en el proyecto | Origen | Licencia |
|---|---|---|---|
| Coche "Bestia V8" (modelo 3D low-poly y su textura atlas) | `Assets/RailRush/Resources/RailRush/Cars/muscle_*` | Pixabay 3D models (https://pixabay.com/3d-models), aportado por Sergio. Archivo original: `ergoninane-fast-72.glb` | Pixabay Content License (https://pixabay.com/service/license/) |
| Dron del comisario de pista (tricóptero esférico con rotores carenados; reducido de 107 000 a unos 24 000 triángulos, colores propios) | `Assets/RailRush/Resources/RailRush/Drone/drone_*` | Open3dModel, ficha "Commercial Quad Drone" (https://open3dmodel.com/es/3d-models/commercial-quad-drone_301789.html), aportado por Sergio (`DRON.obj`; también `DRON.3ds` y `dron VEN.3dm`) | **Uso personal o educativo.** Vale para el prototipo, pero **hay que sustituirlo antes de publicar o vender el juego** |
| Coche "Saeta 57" (barchetta de los 50 con alerón, reducida de 117 000 a unos 60 000 triángulos con neumáticos de revolución, solo colores) | `Assets/RailRush/Resources/RailRush/Cars/roadster_*` | Pixabay 3D models (https://pixabay.com/3d-models), aportado por Sergio. Archivo original: `sputnikjfkennedy-car-4473.glb` | Pixabay Content License (https://pixabay.com/service/license/) |

## Notas sobre la licencia de Pixabay

Resumen (comprobar siempre el texto vigente antes de publicar):
- Se puede usar gratis, también con fines comerciales, y modificar; no exige atribución (la dejamos anotada igualmente).
- No se permite vender ni distribuir el contenido tal cual, como archivo suelto (aquí va integrado en el juego, convertido a otro formato).
- Hay que evitar usos que sugieran respaldo de marcas o personas que aparezcan en el contenido. Los modelos no llevan marcas ni logotipos reales: al importar el Saeta 57 se quitaron el emblema de una marca del morro y las texturas de marca de los neumáticos.

## Pendiente antes de publicar

- **Dron del comisario de pista:** su licencia es solo para uso personal o educativo. Sustituirlo por un modelo con
  licencia comercial (o uno propio) antes de publicar. Se importa con `Tools/drone_model/import_obj_drone.py`;
  un modelo nuevo necesitará ajustar las listas de piezas del principio del script.
