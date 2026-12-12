# Cómo abrir y probar el prototipo

Guía paso a paso para abrir RailRush VR en tu PC con Unity 6.7 y jugarlo en las Meta Quest 3.
La primera vez lleva unos 30 a 45 minutos, sobre todo por las descargas e importaciones.

> **Suposiciones marcadas con ⚠️.** No he podido abrir Unity ni compilar para Quest desde aquí,
> así que algunos nombres de menús pueden variar un poco en tu versión. Si algo no coincide,
> dime qué ves y lo ajusto.

## Lo que necesitas

- Unity 6.7 LTS (6000.7.0f1) con el módulo **Android Build Support** (incluye OpenJDK y Android SDK & NDK Tools).
- Git (o GitHub Desktop) para clonar el repositorio.
- Las Quest 3 en **modo desarrollador** y un cable USB-C (o Air Link / Quest Link para probar desde el editor).
- Recomendado: **Meta Quest Developer Hub** (MQDH) en el PC, para activar el modo desarrollador y ver los registros.

## 1. Clonar y abrir el proyecto

1. Clona el repositorio: `git clone https://github.com/Zagio92/railrush-vr.git`
   (o en GitHub Desktop: *File > Clone repository*).
2. Abre **Unity Hub > Projects > Add > Add project from disk** y elige la carpeta `railrush-vr`.
3. Ábrelo con **6000.7.0f1**. La primera importación tarda varios minutos.

⚠️ Si Unity avisa de versiones de paquetes (Input System, URP, Test Framework), acepta las que proponga:
en Unity 6.7 esos paquetes van fijados a la versión del editor y Unity los ajusta solo.
Si Unity pregunta si quieres activar el nuevo sistema de entrada (*Input System*) y reiniciar, di que **sí**.

## 2. Instalar el SDK de Meta

1. En el navegador, abre la página de **Meta XR All-in-One SDK** en la Unity Asset Store y pulsa **Add to My Assets**
   (gratis, con tu cuenta de Unity).
2. En Unity: **Window > Package Management > Package Manager**, sección **My Assets**, busca
   *Meta XR All-in-One SDK* e **Install**. Acepta los reinicios que pida.
   ⚠️ También puedes crear el proyecto base desde Meta Quest Developer Hub, pero para este repositorio es más sencillo así.
3. Si en **Edit > Project Settings** no aparece **XR Plug-in Management** (pasa con Unity 6.7: el SDK de Meta no lo instala solo),
   abre el Package Manager, elige **Unity Registry** en la columna izquierda e instala **XR Plugin Management** y **OpenXR Plugin**.
   Si Unity pide reiniciar, acepta.
4. Lo que sigue (pasos 4 y 5) lo hace solo el menú **RailRush > 3. Preparar para Meta Quest (Link y APK)**; si lo usas,
   salta al paso 6. Si el menú dice que XR Plug-in Management aún no está creado, abre una vez
   **Edit > Project Settings > XR Plug-in Management** y repítelo. A mano sería:
   **Edit > Project Settings > XR Plug-in Management**:
   - Pestaña **Android** (icono del robot): marca **OpenXR** y, debajo, el grupo de funciones **Meta XR**.
   - Pestaña **Windows** (monitor): lo mismo, para probar con Quest Link desde el editor.
5. **Edit > Project Settings > XR Plug-in Management > OpenXR**, en las dos pestañas, en *Enabled Interaction Profiles*
   comprueba que aparece **Oculus Touch Controller Profile** o **Meta Quest Touch Plus Controller Profile**
   (si no hay ninguno, añádelos con el `+`). Sin perfil de mandos, el gatillo no llega al juego.
6. **Meta > Tools > Project Setup Tool**: pulsa **Fix All** en *Outstanding Issues*, en la pestaña **Android** y en la de **Windows**.
   Es normal que salgan muchos avisos la primera vez. Si te pide cambiar a Direct3D11 en Windows, acepta.

## 3. Configurar el proyecto y crear la escena (un clic)

Menú **RailRush > 1. Configurar proyecto y crear escena**. Hace esto:

- Crea (o reutiliza) un asset de URP con ajustes para Quest (MSAA 4x, sin HDR, sombras cercanas)
  y lo asigna en *Graphics* y en todos los niveles de *Quality*.
- Crea dos materiales base en `Assets/RailRush/Resources/RailRush/` para que los shaders entren en la build.
- Pone el nombre del producto *RailRush VR* y un identificador provisional `com.railrush.vr`.
- Deja el proyecto listo para las Quest (lo mismo que *RailRush > 3. Preparar para Meta Quest*): Android con IL2CPP,
  ARM64, API mínima 32, Vulkan, color lineal y ASTC; Windows con Direct3D 11 para Quest Link; OpenXR activado
  en las dos plataformas con el soporte de Meta Quest, los perfiles de mando Touch y Touch Plus, y render en una pasada.
- Crea la escena `Assets/RailRush/Scenes/Prototipo.unity`, la abre y la pone la primera de la build.

Al terminar verás un mensaje de resumen. Puedes repetirlo cuando quieras; no rompe nada.

## 4. Probar sin visor (en el PC)

Con la escena *Prototipo* abierta pulsa **Play**. Verás la sala, la mesa y la pista desde un lado.

Primero aparece el **menú principal**: *Contrarreloj* (tú solo), *Carrera contra la IA*, *Coche* (página de
selección con el coche girando en una peana), *Vueltas* (3, 5, 10 o 20) y *Salir*. En el PC se usa con el ratón
(clic) o con las flechas e Intro; en el visor, apuntando con el mando y apretando el gatillo, o con el joystick y A.
Durante la carrera, **Esc** (o el botón **Menú** del mando izquierdo) vuelve al menú. Si prefieres saltarte el menú
al probar, desmarca *Show Menu* en el componente *RailRush Game*.

| Tecla | Acción |
|---|---|
| Espacio, W o Flecha arriba | Acelerar (Mayús a la vez = medio gas) |
| R | Recolocar el coche tras salirse |
| L | Preparar el cambio de carril |
| Q / E | Cambiar de lado de la mesa |
| Re Pág / Av Pág | Subir o bajar la mesa |
| Intro | Reiniciar la carrera |
| Esc | Volver al menú principal |
| Botón derecho del ratón + mover ratón | Mirar alrededor (cámara libre) |
| Botón derecho + W A S D | Moverse por la sala (Q / E bajan y suben; Mayús = más rápido) |
| Rueda del ratón | Acercar o alejar |
| Botón central + mover ratón | Desplazar la vista |
| V | Volver a la vista fija junto a la mesa |

Mientras tengas el botón derecho pulsado, la W mueve la cámara y no acelera: acelera con Espacio.

Un mando de Xbox o PlayStation también vale: gatillo derecho para acelerar, A / X para recolocar,
Y / Triángulo para el cambio de carril y Start para reiniciar.

Es solo para comprobar que todo funciona: el gatillo analógico de verdad se nota en el visor.

## 5. Probar en las Quest 3

### Opción rápida: Quest Link desde el editor

1. Conecta las Quest con cable (o Air Link) y entra en **Quest Link** desde el visor.
2. En Unity pulsa **Play**. La escena se ve en el visor y el gatillo funciona.

**Si al dar a Play se sigue viendo en el monitor:**
1. En la app **Meta Quest Link** del PC: *Ajustes > General > OpenXR Runtime* > **Establecer Meta Quest Link como activo**.
   Si tienes SteamVR instalado, suele quedarse él como runtime y el juego no llega a las gafas.
2. En la misma pestaña *General*, activa **Orígenes desconocidos** (*Unknown Sources*).
3. *Project Settings > XR Plug-in Management*, pestaña **Windows**: **OpenXR** marcado e **Initialize XR on Startup** activado.
4. Entra en Link en el visor **antes** de dar a Play. Si lo activas después, el juego lo reintenta unos segundos.
5. Mira la consola: el juego escribe `[RailRush] Visor activo` o, si no arranca, qué falta. El menú
   *RailRush > 3* también comprueba el runtime de OpenXR del PC.

### Opción real: instalar la app en el visor

1. **File > Build Profiles**: elige **Meta Quest** (o **Android** si no aparece) y pulsa **Switch Platform**.
2. Conecta las Quest por USB y acepta en el visor el aviso de depuración USB.
3. En *Build Profiles*, en **Run Device** elige tus Quest y pulsa **Build And Run**. Guarda el `.apk` donde quieras
   (por ejemplo una carpeta `Builds/`, que Git ignora).
4. La app se abre sola. Después la encuentras en la Biblioteca del visor, en **Orígenes desconocidos**.

## 6. Controles en el visor

| Mando | Acción |
|---|---|
| Gatillo (cualquier mano) | Acelerador analógico. Soltar del todo = freno motor |
| A / X | Recolocar el coche tras salirse (si no, vuelve solo a los 1,5 s) |
| B / Y | Preparar el cambio de carril; el coche cambia al pasar por la pieza de cambio (en la recta de meta) |
| Joystick derecho izquierda / derecha | Cambiar de lado de la mesa |
| Joystick arriba / abajo | Subir o bajar la mesa (para jugar sentado o de pie) |
| Clic del joystick | Recentrar la vista |
| Botón Menú | Volver al menú principal |

## 7. Qué probar y qué contarme

Lo más útil para ajustar el juego:

1. **El límite de las curvas.** ¿Se entiende cuándo vas a salirte? ¿La barra de *Agarre* de la caja de conexiones
   y la vibración avisan con tiempo? ¿El margen de derrape (15 %) es demasiado corto o largo?
2. **El gatillo.** ¿Es demasiado sensible? En el objeto *RailRush* de la escena, en el Inspector,
   prueba *Throttle Curve* = *Suave* o *Agresiva*.
3. **Velocidad y escala.** Una vuelta al Circuito del Sur ronda los 8 o 9 segundos con buena conducción. ¿Se siente como un Scalextric?
   ¿Los coches se ven bien de tamaño?
4. **Comodidad.** ¿Marea algo? ¿Se lee bien la pantalla de la caja de conexiones? ¿El mando y su cable se ven bien en la mano?
5. **Rendimiento.** Si notas tirones, dímelo (o mira el FPS con el OVR Metrics Tool).

Todos los valores del coche (velocidad, agarre, imán, freno...) se pueden cambiar en el Inspector, en el
componente *RailRush Game* > *Player Car*, sin tocar código. Si encuentras unos valores que te gusten,
pásamelos y los dejo por defecto.

## 8. Pruebas automáticas

**Window > General > Test Runner > EditMode > Run All.** Comprueban que el circuito cierra,
que las curvas a fondo sacan el coche y que una vuelta prudente se completa sin salidas.

## Problemas conocidos o probables

- ⚠️ **Todo se ve rosa:** faltan los shaders de URP. Ejecuta otra vez *RailRush > 1. Configurar proyecto*.
- ⚠️ **El gatillo no hace nada en el visor:** falta el perfil de mandos en OpenXR (paso 2.5).
- ⚠️ **La mesa aparece a la altura de los pies o de la cabeza:** pulsa el clic del joystick para recentrar
  y ajusta la altura con el joystick. Si sigue mal, dime qué ves (puede ser el modo de origen de seguimiento).
- **Error de shader `MixedReality/SceneMeshDefault` ... `VertexPositionInputs`:** viene del MR Utility Kit de Meta,
  que aún no es del todo compatible con el URP de Unity 6.7. No afecta al prototipo (no usamos ese shader);
  puedes limpiar la consola e ignorarlo. Lo revisaremos al montar la realidad mixta.
- **Rival IA:** hay un rival de prueba que se activa marcando *Ai Rival* en el Inspector. Todavía no hay choques
  entre coches, así que en el cambio de carril se pueden atravesar.
- **Ambientación:** se puede quitar desmarcando *Scenery* en el componente *RailRush Game* (útil para comparar rendimiento).
- **Realidad mixta (Ajustes > Realidad mixta: Apagada / Mesa / Suelo):**
  - Necesita passthrough y datos espaciales en la configuración de Meta: los activa *RailRush > 3. Preparar para Meta Quest*
    (y antes de cada APK de Android). La primera vez el visor pide permiso para usar los datos espaciales: acéptalo.
  - **Mesa:** usa la mesa más grande marcada en *Ajustes de Quest > Espacio físico > Configuración del espacio*. Si no
    hay ninguna (o no das el permiso), la pista va al suelo y Ajustes lo dice. La pista se escala para caber en el tablero.
  - **Suelo:** pista a tamaño real sobre una alfombra de césped, delante de donde mires al elegirla.
  - **Clic del joystick** (fuera de carrera): vuelve a colocar la pista. En realidad mixta no hay saltos de lado:
    se camina alrededor. El joystick arriba/abajo hace un ajuste fino de la altura (±8 cm).
  - Por Quest Link el passthrough y la escena solo funcionan con "Datos espaciales por Link" activado en la app de Link;
    lo fiable es probarlo con el APK. En la consola sale un error de MRUK "OVRCameraRig is not present": es esperado
    (usamos nuestra propia cámara) y no afecta.

## Tablón de récords (AMIGOS / GLOBAL) con Meta

El tablón del lateral de la mesa funciona ya con los récords de este visor. Para que **AMIGOS** y **GLOBAL**
usen la clasificación de Meta (todos los jugadores del mundo y tus amigos):

1. En [developers.meta.com](https://developers.meta.com/horizon/) entra en **My Apps > Create New App**
   (plataforma Meta Horizon Store / Quest). Copia el **App ID**.
2. En Unity: **Meta > Platform > Edit Settings** y pega el App ID en *Meta Quest/2/Pro/3* (Android).
3. En el panel de la app: **Engagement > Leaderboards > Create Leaderboard**, una por circuito, con
   **Sort Order: Lower is Better** (el tiempo va en milisegundos) y estos *API Name*:
   - `rr_circuito_del_pinar_v1`
   - `rr_circuito_del_sur_v3`
   - `rr_circuito_del_valle_2c_v1` y `rr_circuito_del_valle_4c_v1`
   - `rr_circuito_del_rizo_v2`
   - `rr_circuito_del_ocho_v1`
   - `rr_rally_sierra_asfalto_v1`, `rr_rally_sierra_tierra_v1` y `rr_rally_sierra_nieve_v1`
4. Para probar antes de publicar: sube el APK a un canal de pruebas (**Distribution > Release Channels**, por
   ejemplo *Alpha*) e invita a tu cuenta, o añádete en **Members** como desarrollador. Sin tener la app
   «comprada» (entitlement), Meta no deja usar la clasificación.
5. Instala desde ese canal (o con el APK firmado igual) y corre: el pie del tablón dirá *Clasificación de Meta*.

Si algo falla, el tablón sigue con los récords locales y el pie dice el motivo; en el registro sale `[RailRush] Clasificación de Meta`.

