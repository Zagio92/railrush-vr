# RailRush VR

RailRush VR es un juego de coches de ranura (slot cars) para Meta Quest 3 donde el jugador solo controla una cosa: cuánto aprieta el gatillo.

![Portada](Assets/RailRush/Resources/RailRush/Portada.jpg)

## Estado: primer prototipo jugable

- El **Bestia V8** (modelo .glb importado) como coche principal, con guía y trencillas de cobre; y el **Saeta 57** (barchetta de los 50, rival por defecto), los dos con faros y pilotos, en el **Circuito del Sur**, calcado del trazado de Jerez (unos 16,4 m por
  vuelta), con rampa en la recta de atrás.
- El **Circuito del Valle**, en versión de 2 y de 4 carriles (20,4 m por vuelta), calcado de un plano en perspectiva, con un
  puente de 9 cm donde el trazado se cruza consigo mismo. En la de 4 carriles corren tres rivales de la IA. Se elige en el menú.
- **Ambientación de maqueta**: césped, escapatorias de grava, guardarraíles, tribuna, boxes, vallas
  publicitarias y bosquecillos de coníferas, generados alrededor del trazado.
- **Gatillo analógico** como acelerador; soltarlo frena, como el mando de un Scalextric.
- **Derrape y salida de pista**: si entras demasiado rápido la cola se abre, y si te pasas sale volando
  (con cámara lenta breve) y el comisario lo devuelve a la pista.
- **Cambio de carril** con B / Y en la pieza de cambio de la recta de meta.
- **Modo inmersivo**: una sala de juegos virtual con una mesa de slot; puedes cambiar de lado de la mesa
  y ajustar su altura.
- Semáforo de salida, vueltas, tiempos, vuelta rápida guardada y vibración.
- **Sonido sintetizado en tiempo real**: zumbido del motor eléctrico, engranajes, rodadura, chirrido al derrapar,
  "clac" en las uniones de la pista y golpes de plástico al salirse.
- **Menú principal** en VR: contrarreloj, carrera contra la IA, selección de coche con vista previa y número de vueltas.

La **realidad mixta** (pista sobre tu mesa real) es el siguiente paso.

## Empezar

- **[Cómo abrir y probar el prototipo](Docs/CONFIGURACION.md)** (Unity 6.7, SDK de Meta, Quest 3).
- **[Arquitectura](Docs/ARQUITECTURA.md)**: cómo está organizado el código y qué viene después.

## Tecnología

Unity 6.7 LTS · Universal Render Pipeline · OpenXR · Meta XR All-in-One SDK (incluye MR Utility Kit).
