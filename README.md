# RailRush VR

RailRush VR es un juego de coches de ranura (slot cars) para Meta Quest 3 donde el jugador solo controla una cosa: cuánto aprieta el gatillo.

![Portada](Assets/RailRush/Resources/RailRush/Portada.jpg)

## Estado: primer prototipo jugable

- El **Bestia V8** (modelo .glb importado) como coche principal, con guía y trencillas de cobre; y el **Saeta 57** (barchetta de los 50, rival por defecto), los dos con faros y pilotos, en el **Circuito del Sur**, calcado del trazado de Jerez (unos 16,4 m por
  vuelta), con rampa en la recta de atrás.
- El **Chispa**, un kart hot rod con el motor al aire (modelo CC BY 4.0, ver `Docs/CREDITOS.md`): corto, con
  ruedas traseras más grandes que giran a su ritmo, cromados con mapa de metal, faros y pilotos.
- El **Circuito del Valle**, en versión de 2 y de 4 carriles (20,4 m por vuelta), calcado de un plano en perspectiva, con un
  puente de 9 cm donde el trazado se cruza consigo mismo. En la de 4 carriles corren tres rivales de la IA. Se elige en el menú.
- El **Circuito del Pinar**, corto y técnico (6,4 m por vuelta, 2,75 × 1,0 m): dos horquillas, recta larga y una ese,
  con dos cambios de carril.
- El **Circuito del Rizo (pruebas)**, un óvalo de 6,5 m con un **rizo vertical** de 26 cm en la recta de atrás. La
  gravedad frena en la subida y, arriba, boca abajo, solo la velocidad y el imán sujetan el coche: hay que entrar a
  unos 2 m/s a fondo (o ~2,4 m/s sin acelerar); si no, se cae y lo recoge el comisario antes del rizo.
- **Ambientación de maqueta**: césped, escapatorias de grava, guardarraíles, tribuna, boxes, vallas
  publicitarias y bosquecillos de coníferas, generados alrededor del trazado. Todo tiene colisión sencilla (cajas y
  cápsulas): un coche que se sale choca con los árboles, las vallas o la tribuna.
- **Gatillo analógico** como acelerador; soltarlo frena, como el mando de un Scalextric.
- **Derrape y salida de pista**: si entras demasiado rápido la cola se abre, y si te pasas sale volando
  (con cámara lenta breve) y el comisario lo devuelve a la pista.
- **Cambio de carril** con B / Y en la pieza de cambio de la recta de meta.
- **Modo inmersivo**: una sala de juegos virtual con una mesa de slot; puedes cambiar de lado de la mesa
  y ajustar su altura.
- Semáforo de salida, vueltas, tiempos, vuelta rápida guardada y vibración.
- **Sonido sintetizado en tiempo real**: zumbido del motor eléctrico, engranajes, rodadura, chirrido al derrapar,
  "clac" en las uniones de la pista y golpes de plástico al salirse.
- **Comisario de pista**: un dron despega de su helipuerto, recoge el coche que se ha salido, lo lleva colgando
  hasta la ranura y vuelve a casa. El viaje (unos 2,5 s) es la penalización.
- **Progresión**: monedas solo al ganar carreras contra la IA (más con más dificultad y vueltas) y al cumplir los tres
  retos de cada circuito; con ellas se mejoran motor, agarre y peso de cada coche en el **Garaje**. Pantalla de récords y retos.
- **Contrarreloj con fantasma** (sin límite de vueltas): tu mejor vuelta en cada circuito se repite como un coche translúcido, y hay
  medallas de bronce, plata y oro calculadas a partir de la vuelta ideal del circuito.
- **IA con perfiles**: rivales prudentes, agresivos (te cierran en los cambios de carril) o inconsistentes,
  con cuatro niveles de dificultad.
- **Menú principal** en VR: contrarreloj, carrera contra la IA (con su propia pantalla de vueltas, rivales y
  dificultad), circuito y coche con vista previa.

- **Realidad mixta** con passthrough (Ajustes > Realidad mixta): la pista sobre tu **mesa** real (la más grande
  marcada en la configuración del espacio de las Quest, escalada para que quepa) o a tamaño real sobre tu **suelo**.

## Empezar

- **[Cómo abrir y probar el prototipo](Docs/CONFIGURACION.md)** (Unity 6.7, SDK de Meta, Quest 3).
- **[Arquitectura](Docs/ARQUITECTURA.md)**: cómo está organizado el código y qué viene después.

## Tecnología

Unity 6.7 LTS · Universal Render Pipeline · OpenXR · Meta XR All-in-One SDK (incluye MR Utility Kit).
