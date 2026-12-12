# Arquitectura del prototipo

El prototipo construye toda la escena por código desde un único componente (`RailRushGame`).
Así la escena casi no tiene contenido que se pueda romper al fusionar cambios en Git, y cada pieza
del juego se puede sustituir por otra sin tocar las demás.

```
Assets/RailRush/
├── Runtime/                    (ensamblado RailRush.Runtime)
│   ├── Core/RailRushGame.cs    punto de entrada: monta sala, pista, coches, jugador y carrera
│   ├── Track/                  pista modular
│   │   ├── TrackPiece.cs       una pieza: recta, curva (radio 1-4 o libre, ángulo), cambio de carril; peralte y rampa
│   │   ├── TrackLayout.cs      un circuito = lista de piezas (ScriptableObject, se puede crear como asset)
│   │   ├── TrackLibrary.cs     circuitos incluidos: "Circuito del Sur" (inspirado en Jerez)
│   │   ├── TrackPath.cs        geometría calculada: posición, orientación y curvatura en cada punto
│   │   ├── TrackMeshBuilder.cs malla de la pista (asfalto, ranuras hundidas con pletinas, pianos, meta)
│   │   └── TrackScenery.cs     ambientación: césped, grava, guardarraíles, tribuna, boxes, vallas, árboles
│   ├── Cars/
│   │   ├── CarSpec.cs          parámetros del coche + física pura (SlotCarPhysics)
│   │   ├── SlotCar.cs          el coche: carril, derrape, salida de pista, recolocación
│   │   ├── CarVisual.cs        monta el modelo 3D (Resources/RailRush/Cars) y las ruedas
│   │   ├── CarModelLibrary.cs  carga los modelos de coche generados (JSON)
│   │   ├── SlotCarSynth.cs     sintetizador del sonido del coche (motor, rodadura, derrape, uniones)
│   │   └── CarFeedback.cs      conecta coche, sonido y vibración del mando
│   ├── Input/
│   │   ├── IRacerInput.cs      lo que un piloto pide al coche (gatillo, cambio de carril, recolocar)
│   │   ├── PlayerRacerInput.cs jugador: mandos de Quest, teclado o mando de consola
│   │   ├── AIRacerInput.cs     IA que mira la pista por delante y frena a tiempo
│   │   ├── AIProfiles.cs       perfiles de IA (prudente, agresiva, inconsistente) y dificultad
│   │   └── XRControllers.cs    lectura de mandos y vibración vía OpenXR
│   ├── Race/                   semáforo, vueltas, tiempos, récord guardado, cámara lenta
│   │   ├── Ghost.cs            graba la mejor vuelta (JSON en persistentDataPath) y la repite como fantasma
│   │   ├── Medals.cs           vuelta ideal del circuito y tiempos de oro, plata y bronce
│   │   └── TrackMarshal.cs     comisario de pista: dron que recoge los coches salidos y los devuelve a la ranura
│   ├── Progress/               monedas, mejoras del garaje y retos (progreso.json) y el reparto de premios por carrera
│   ├── Modes/                  dónde se juega (IPlayArea): sala virtual hoy, mesa real mañana
│   ├── Player/PlayerRig.cs     cámara y manos, puntos de vista alrededor de la mesa
│   ├── UI/RaceHud.cs           marcador flotante
│   └── Util/                   materiales y sonidos generados por código
├── Editor/                     menú "RailRush" que configura URP y crea la escena
├── Tests/Editor/               pruebas de pista y física
└── Resources/RailRush/         portada, materiales base y modelos de coche

Tools/
├── drone_model/                import_glb_drone.py importa el dron del comisario (.glb de Sloyd, 4 hélices)
├── car_model/                  import_glb.py importa un .glb con atlas; import_glb_scene.py importa un .glb de muchas piezas (reduce polígonos, separa ruedas y luces); import_glb_textured.py reduce un .glb denso de una pieza conservando la textura (Filigrana GT)
├── track_trace/trace_track.py  calca un circuito desde una imagen del trazado y escribe las piezas
└── track_trace/trace_lanes.py  calca un circuito de carriles de colores en perspectiva (quita la perspectiva, puente)
```

## Decisiones

- **La pista es datos.** Un circuito es una lista de piezas como las de un Scalextric real.
  El futuro editor de pistas solo tiene que producir un `TrackLayout`; la malla, la física, la IA y los
  tiempos salen de `TrackPath`. Añadir una pieza nueva (cruce, loop, salto) es añadir un tipo y su geometría.
- **El coche no sabe quién lo conduce.** `SlotCar` lee un `IRacerInput`. El jugador, la IA y en el futuro
  un jugador en red son intercambiables.
- **Física arcade predecible.** Fuerza lateral = v² / radio del carril; límite = (agarre de neumáticos + imán + peralte) · g.
  Por encima del límite el coche derrapa y pierde velocidad; más de un 15 % por encima se sale con física de
  cuerpo rígido. La IA usa las mismas funciones para saber a qué velocidad puede entrar en cada curva.
- **La carrocería pivota sobre la guía como un sólido rígido.** (`SlotCarPhysics.StepBodyYaw`) La guía va en la
  ranura; la carrocería gira a su alrededor por el momento de tres fuerzas: la centrífuga en el centro de gravedad
  (saca la cola hacia fuera de la curva), el agarre lateral de las ruedas traseras (lineal con su ángulo de deriva
  hasta `rearPeakSlip`, luego desliza, y se reduce al acelerar o frenar) y el rozamiento de la guía. Así la cola se
  abre más cuanto más rápido se va, derrapa al pasar del límite, colea al salir y hace trompo si gira más de
  `spinOutAngle`. Prueba de signos en `TrackAndPhysicsTests.Derrape_LaColaSaleHaciaFuera`. La carrocería cabecea y
  se balancea (`CarVisual`) y lleva faros y pilotos que se apagan al salirse (sin corriente) y se avivan al frenar.
- **Gravedad y rizos.** La pendiente frena al subir y empuja al bajar (`SlotCarPhysics.SlopeAccel`). Cada muestra
  de `TrackPath` lleva su eje "arriba" y su curvatura vertical; en un rizo (`PieceType.Loop`) el coche se cae si la
  carga normal N = v²/r + imán + g·arriba.y se hace negativa (`SlotCarPhysics.NormalLoad`; el imán tira con
  `MagnetPullFactor` × agarre magnético × g) o si se para en una subida empinada. Al caerse, el comisario lo deja lo bastante
  atrás para darlo a fondo (`SlotCar.RecoverBeforeLoop` simula la salida desde parado). La pista tiene una malla de
  colisión (`TrackMeshBuilder.BuildCollider`, tablero cerrado también en rizos y puentes) para que un coche suelto
  nunca la atraviese. La IA entra a fondo. Pruebas en `LoopTests`.
- **Cada carril tiene su radio.** El carril exterior de una curva es más largo pero permite ir más rápido,
  como en la realidad. Por eso el cambio de carril tiene valor táctico.
- **Todo en el espacio local de la pista.** Los coches se mueven relativos a la pista, así que da igual si la
  pista está sobre la mesa virtual o sobre una mesa real detectada por MR Utility Kit, o si está escalada.
- **Sin dependencias de prefabs del SDK de Meta.** La cámara y los mandos usan la API XR estándar de Unity
  sobre OpenXR. El SDK de Meta se instala ya (para el Project Setup Tool, passthrough y MRUK) y se usará
  en el modo de realidad mixta.
- **Sin TextMeshPro ni assets externos.** El marcador usa uGUI con la fuente integrada, y los sonidos
  se sintetizan por código. Todo se puede sustituir por arte definitivo más adelante.

## Rally de la Sierra

- **Trazado** (`TrackLibrary.RallyDeLaSierra`): 26 piezas y 12,9 m. Tiene subida, bajada y un puente sobre la recta de salida. En las horquillas los carriles se separan (`TrackPiece.laneSplit`): el de dentro es más corto y cerrado, el de fuera más largo y rápido, así que el cambio de carril es táctico.
- **Modo**: solo contra el crono. `RailRushGame` fuerza la contrarreloj y el menú no deja correr contra la IA.
- **Desbloqueo** (`Progress/Unlocks.cs`): asfalto con 3 retos cumplidos, tierra con una medalla en asfalto y nieve con una medalla en tierra.
- **Polvo** (`Track/SurfacePowder.cs`): capa de Colacao (tierra) o harina (nieve) sobre la pista, en una rejilla de 2×3 mm con texturas por tramos.
  - De salida hay más polvo en el exterior de las curvas.
  - Las ruedas lo apartan, abren surcos y lo amontonan hacia fuera, más cuanto más derrapan.
  - El polvo bajo las ruedas traseras cambia el agarre y frena (`SlotCar.SurfaceGripScale`, `SurfaceDrag`). Al derrapar se levanta una nube de partículas.
- **Diorama** (`Track/TrackSceneryRally.cs`): terreno con terraplenes y desmontes que nunca tapa la pista, con colisión. Lleva rocas, bosque, balas de paja, cinta de balizamiento, arco de salida, cantos con capas de tierra y marco. Cada superficie tiene su paleta, y en nieve hay nieve en las cunetas, las rocas y los árboles.

## Caja de conexiones y mando con cable

Nada de paneles flotantes (pedido de Sergio). `UI/ConnectionBox` es la caja de un circuito real, enganchada al
borde de la mesa delante del jugador y a su derecha (se mueve con él al cambiar de lado). Lleva dos tomas y una
pantalla inclinada donde `RaceHud` pinta avisos, gatillo y agarre. `Player/SlotHandset` pone un mando de slot
(empuñadura con gatillo de émbolo que se hunde al acelerar) en la mano que acelera, con un cable de 1,8 m que
cuelga hasta la toma y nunca baja del suelo; sin mando seguido, queda colgado del gancho de la caja.

## Peso de los coches

Todos los coches comparten chasis (motor, ruedas, imán y guía: `CarSpec.ChassisGrams` = 55 g); cambia la
carrocería (`CarSpec.bodyGrams`, 20-35 g, valor por coche en `CarCatalog.BodyGrams`). `accelRate`, `brakeRate`
y `magnetGrip` están ajustados para 83 g; la física usa `AccelRateEff`, `BrakeRateEff` y `MagnetGripEff`, que
escalan con 83 / peso total, y la inercia de giro de la carrocería crece con el peso. Resultado: Saeta 57 (22 g)
acelera, frena y agarra más pero colea rápido; Bestia V8 (33 g) es más lenta y progresiva; Chispa (26 g) en
medio. La mejora de Peso del garaje quita 2,5 g de carrocería por nivel.

## Neumáticos y piezas nuevas

- `Cars/Tires.cs`: compuestos Estándar, Blando, Tacos y Clavos. `SurfaceFactor` multiplica el agarre según la superficie
  (blando: asfalto 1,18 / tierra 0,78 / nieve 0,72; tacos: 0,86 / 1,32 / 1,15; clavos: 0,80 / 1,08 / 1,48).
  Los tacos notan menos el polvo del rally (`PowderSensitivity`). Se elige por coche en la página de coche del menú
  (PlayerPrefs `railrush_neumaticos_<coche>`); rivales y medallas van con los de serie.
- Piezas: `PieceType.Crossing` (cruce: dos piezas con el mismo centro; la segunda no repite el asfalto), peralte
  (`bankDeg` en curvas, suma `tan(peralte)` al límite lateral) y superdeslizante (`TrackPiece.Slick()`: agarre × 0,45
  con neumático de serie, ver `Tires.SlickFactor`; asfalto brillante con bordes de damero).
- `CarCollisions`: ignora pares a distinta altura (puentes) y en el cruce el que embiste saca de la ranura al otro.
- Circuito del Ocho (`TrackChoice.Ocho`): ocho con cruce, lazo peraltado de 270°, rizo y curva superdeslizante.
- Cámara lenta al salirse: solo con un jugador humano (`RaceController.HumanPlayers`).

## Menú (RailRush VR Look) y taller de pintura

- `UI/MainMenu.cs`: panel flotante con migas de pan, título grande (Rajdhani) y monedas; carril de iconos a la izquierda
  (Coche, Garaje, Circuitos, Récords, Multijugador próximamente, Ajustes) y pestañas PREPARAR / CORRER abajo.
  Páginas: Coche (ventana con el coche girando, flechas, INFO, neumáticos y taller de pintura), Garaje, Carrera (plano del
  circuito, modo, vueltas, rivales, dificultad, ¡A CORRER!), Circuitos (rejilla con planos), Récords y Ajustes (altura de mesa).
  Seleccionado = relleno azul; foco = marco ámbar. Al cambiar de circuito el mundo se reconstruye y el menú se reabre en Carrera.
- `UI/UiKit.cs`: paleta, fuentes (Resources/RailRush/Fonts, OFL en Docs/Licencias) y sprites redondeados generados al vuelo.
- `UI/TrackMaps.cs`: planos de los circuitos dibujados desde el trazado.
- Garaje: elegir coche y botón Mejoras (página propia): motor, imán y aligerado en fases 1-3; se compran en orden y se
  monta cualquiera de las compradas, también la de serie (`CarUpgrades.Equipped/Equip`, campos `motorOn/gripOn/weightOn`).
- Carril: Tienda (página informativa, próximamente) y Crear pistas (desactivado, próximamente).
- Pantalla de inicio: `Editor/SplashSetup.cs` pone la portada (Assets/RailRush/Splash) sin el logo de Unity antes de cada build.
- `Cars/CarPaint.cs`: color por coche (PlayerPrefs `railrush_pintura_<coche>`). Los coches con textura usan la máscara
  `<modelo>_paint.png` (`Tools/car_model/make_paint_masks.py`) y se repinta la chapa conservando el sombreado; el Saeta 57 cambia
  `bodyColor`. Solo el coche del jugador lleva la pintura; las ruedas quedan de serie.

## Siguientes pasos propuestos

1. **Realidad mixta (hecha, primera versión):** `Modes/MixedRealityArea` (otra `IPlayArea`), `Modes/SceneSurfaces`
   (mesas y suelo con MR Utility Kit) y `Modes/MixedRealityPassthrough` (OVRManager + OVRPassthroughLayer añadidos
   en tiempo de ejecución). Falta: colocación manual con el mando, oclusión con la profundidad del entorno y
   sombras sobre la mesa real.
2. **Retos y campeonato:** condiciones por circuito (vueltas sin salirse, ganar con un coche lento) y puntos
   en varias pistas, con desbloqueos.
3. **Más coches** (un modelo por categoría) y ajuste fino del sonido.
4. **Catálogo de piezas** (curvas de 4 radios, cambio en curva, cruce, puente, chicane...), **más circuitos**
   y después el editor de pistas.
