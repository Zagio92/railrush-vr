using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Util
{
    /// <summary>Idiomas del juego.</summary>
    public enum Language
    {
        Espanol = 0,
        English = 1,
    }

    /// <summary>
    /// Textos en varios idiomas. El texto original (español) es la clave: <c>T("Garaje")</c> devuelve "Garage" en inglés y
    /// el propio texto en español o si falta la traducción (así nunca sale una clave rara en pantalla). Los textos con
    /// datos van con <c>F("{0} monedas", n)</c>. Se elige en Ajustes; la primera vez, según el idioma del sistema.
    /// Para añadir un idioma: un valor en <see cref="Language"/> y su diccionario.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Loc
    {
        const string Pref = "railrush_idioma";
        static Language? current;

        public static Language Current
        {
            get
            {
                if (!current.HasValue)
                {
                    int saved = PlayerPrefs.GetInt(Pref, -1);
                    current = saved >= 0 ? (Language)saved : SystemDefault();
                }
                return current.Value;
            }
            set
            {
                current = value;
                PlayerPrefs.SetInt(Pref, (int)value);
                PlayerPrefs.Save();
            }
        }

        static Language SystemDefault()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Spanish:
                case SystemLanguage.Catalan:
                case SystemLanguage.Basque:
                    return Language.Espanol;
                default:
                    return Language.English;
            }
        }

        /// <summary>Texto traducido al idioma actual.</summary>
        public static string T(string es)
        {
            if (string.IsNullOrEmpty(es) || Current == Language.Espanol) return es;
            return En.TryGetValue(es, out var en) ? en : es;
        }

        /// <summary>Texto con datos: string.Format sobre la traducción.</summary>
        public static string F(string esFormat, params object[] args) => string.Format(T(esFormat), args);

        /// <summary>Claves sin traducir (para la prueba de que todo el menú está en inglés).</summary>
        public static bool HasEnglish(string es) => En.ContainsKey(es);

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            // Menú: carril, pestañas y títulos.
            { "Garaje", "Garage" }, { "Circuitos", "Tracks" }, { "Récords", "Records" }, { "Multijugador", "Multiplayer" },
            { "Tienda", "Shop" }, { "Crear pistas", "Track builder" }, { "Ajustes", "Settings" }, { "próximamente", "coming soon" },
            { "PREPARAR", "SET UP" }, { "CORRER", "RACE" },
            { "Carrera", "Race" }, { "CARRERA  ›", "RACE  ›" }, { "NEUMÁTICOS", "TYRES" },
            { "Coge el coche con el gatillo y déjalo en un carril de la pista para correr en él.", "Grab the car with the trigger and put it on a lane of the track to race in it." },
            { "PREPARAR  ›  GARAJE", "SET UP  ›  GARAGE" }, { "GARAJE", "GARAGE" },
            { "PREPARAR  ›  GARAJE  ›  MEJORAS", "SET UP  ›  GARAGE  ›  UPGRADES" }, { "MEJORAS", "UPGRADES" },
            { "TIENDA", "SHOP" }, { "CORRER  ›  CARRERA", "RACE  ›  RACE" }, { "CARRERA", "RACE" },
            { "CORRER  ›  CIRCUITOS", "RACE  ›  TRACKS" }, { "CIRCUITOS", "TRACKS" },
            { "RÉCORDS Y RETOS", "RECORDS AND CHALLENGES" }, { "AJUSTES", "SETTINGS" },
            { "{0} monedas", "{0} coins" },
            { "Apunta y aprieta el gatillo  ·  Agarre: mover el menú  ·  B: carrera", "Point and pull the trigger  ·  Grip: move the menu  ·  B: race" },
            { "Ratón: clic y arrastrar  ·  Flechas e Intro  ·  Esc: carrera", "Mouse: click and drag  ·  Arrows and Enter  ·  Esc: race" },

            // Garaje.
            { "INFO", "INFO" }, { "TALLER DE PINTURA", "PAINT SHOP" }, { "Tono", "Hue" }, { "Saturación", "Saturation" },
            { "Brillo", "Brightness" }, { "De serie", "Stock" }, { "de serie", "stock" }, { "Mejoras  ›", "Upgrades  ›" }, { "‹  Garaje", "‹  Garage" },
            { "Neumáticos:  {0}   ›", "Tyres:  {0}   ›" }, { "Para {0}: {1}", "For {0}: {1}" }, { " (los llevas).", " (fitted)." },
            { "Montado:  ", "Fitted:  " },
            { "Con lo montado:  velocidad punta {0}  ·  aceleración {1}  ·  imán {2}  ·  peso {3:0.#} g (de serie {4:0.#} g)",
              "As fitted:  top speed {0}  ·  acceleration {1}  ·  magnet {2}  ·  weight {3:0.#} g (stock {4:0.#} g)" },
            { "Montada", "Fitted" }, { "Pieza de serie · montar", "Stock part · fit" }, { "Comprada · montar", "Owned · fit" },
            { "Compra antes la fase {0}", "Buy stage {0} first" }, { "{0}: montada la pieza {1}.", "{0}: fitted {1}." },
            { "Comprada y montada: {0} {1}.", "Bought and fitted: {0} {1}." },
            { "Te faltan {0} monedas. Gana carreras o cumple retos.", "You need {0} more coins. Win races or complete challenges." },
            { "Señala una pieza para ver qué cambia. Las compradas se pueden montar y desmontar cuando quieras.",
              "Point at a part to see what it changes. Parts you own can be fitted and removed whenever you like." },
            { "Carrocería {0:0.#} g · total {1:0.#} g", "Body {0:0.#} g · total {1:0.#} g" },
            { "Clásico", "Classic" },
            { "Barchetta de carreras de los 50 con alerón.\nBlanca con franjas azules. Carrocería de competición:\nligera, acelera y frena fuerte, pero colea rápido.",
              "1950s racing barchetta with a fin.\nWhite with blue stripes. Racing body:\nlight, quick to accelerate and brake, but the tail steps out fast." },
            { "GT de carrocería ancha, granate con filigranas doradas.\nAlerón trasero y aletas anchas: estable en curva,\npero pesa más que un coche de competición.",
              "Wide-body GT, maroon with gold filigree.\nRear wing and wide arches: stable in corners,\nbut heavier than a racing car." },
            { "Kart hot rod con el motor al aire y escapes cromados.\nCorto y ágil, con ruedas traseras gordas.\nPeso medio: el más equilibrado.",
              "Hot rod kart with an open engine and chrome exhausts.\nShort and nimble, with fat rear tyres.\nMid weight: the best balanced." },
            { "Muscle car con compresor sobre el capó.\nCarrocería gruesa de colección: pesada, tarda en\narrancar, pero derrapa suave y avisa antes de salirse.",
              "Muscle car with a blower on the bonnet.\nThick collector's body: heavy and slow off\nthe line, but it slides smoothly and warns before deslotting." },

            // Neumáticos.
            { "Blando", "Soft" }, { "Tacos", "Knobbly" }, { "Clavos", "Studded" }, { "Estándar", "Standard" },
            { "Goma blanda: el más rápido en asfalto y superdeslizante; en tierra y nieve, un patín.", "Soft rubber: fastest on tarmac and slick sections; on dirt and snow, a skate." },
            { "Tacos de rally: muerde el Colacao y aparta el polvo; en asfalto pierde agarre.", "Rally knobblies: bite into the dirt and push the dust away; lose grip on tarmac." },
            { "Clavos: imbatible en la nieve; en asfalto resbala y avisa poco.", "Studs: unbeatable on snow; on tarmac they slide with little warning." },
            { "De serie: equilibrado en todas las superficies.", "Stock: balanced on every surface." },

            // Mejoras.
            { "Motor", "Motor" }, { "Imán", "Magnet" }, { "Aligerado", "Lightening" },
            { "Más velocidad punta y aceleración", "More top speed and acceleration" },
            { "Más velocidad en curva antes de derrapar", "More cornering speed before sliding" },
            { "Carrocería 2,5 g más ligera: acelera, frena y agarra más", "Body 2.5 g lighter: accelerates, brakes and grips better" },
            { "Fase 1 · Sport", "Stage 1 · Sport" }, { "Fase 2 · Competición", "Stage 2 · Racing" }, { "Fase 3 · Bobinado a mano", "Stage 3 · Hand-wound" },
            { "Fase 1 · Ferrita", "Stage 1 · Ferrite" }, { "Fase 2 · Neodimio", "Stage 2 · Neodymium" }, { "Fase 3 · Neodimio doble", "Stage 3 · Double neodymium" },
            { "Fase 1 · −2,5 g", "Stage 1 · −2.5 g" }, { "Fase 2 · −5 g", "Stage 2 · −5 g" }, { "Fase 3 · −7,5 g", "Stage 3 · −7.5 g" },
            { "Motor de serie del coche.", "The car's stock motor." }, { "Imán de serie del coche.", "The car's stock magnet." },
            { "Carrocería de serie, sin aligerar.", "Stock body, not lightened." },
            { "+{0} % de velocidad punta y +{1} % de aceleración.", "+{0} % top speed and +{1} % acceleration." },
            { "Imán +{0} % más fuerte: entra más rápido en las curvas antes de derrapar.", "Magnet +{0} % stronger: carries more speed into corners before sliding." },
            { "Carrocería {0:0.#} g más ligera: acelera, frena y agarra más.", "Body {0:0.#} g lighter: accelerates, brakes and grips better." },

            // Tienda.
            { "Aquí verás los coches y circuitos nuevos que se puedan comprar: en paquetes (salen más a cuenta) o sueltos. Lo que ganas jugando sirve para mejorar los coches del juego base.",
              "New cars and tracks to buy will appear here: in packs (better value) or one by one. What you earn by playing upgrades the cars in the base game." },
            { "Paquete de coches", "Car pack" }, { "Varios coches nuevos de una categoría (GT, rally, clásicos...).", "Several new cars from one class (GT, rally, classics...)." },
            { "Paquete de circuitos", "Track pack" }, { "Circuitos nuevos con su decorado y sus retos.", "New tracks with their scenery and challenges." },
            { "Coches sueltos", "Single cars" }, { "Un coche nuevo, con su pintura y sus mejoras.", "A new car, with its paint and upgrades." },
            { "Circuitos sueltos", "Single tracks" }, { "Un circuito nuevo para correr contra el crono o la IA.", "A new track to race against the clock or the AI." },
            { "PRÓXIMAMENTE", "COMING SOON" }, { "Próximamente", "Coming soon" },

            // Carrera.
            { "Cambiar circuito  ›", "Change track  ›" }, { "MODO", "MODE" }, { "CONTRARRELOJ", "TIME TRIAL" }, { "CONTRA LA IA", "VS THE AI" },
            { "AJUSTES DE CARRERA", "RACE SETTINGS" }, { "¡A CORRER!", "RACE!" }, { "BLOQUEADO", "LOCKED" }, { "(bloqueado)", "(locked)" },
            { "Vueltas:   {0}   ›", "Laps:   {0}   ›" }, { "Vueltas:   sin límite", "Laps:   unlimited" },
            { "Rivales:   {0}   ›", "Rivals:   {0}   ›" }, { "Dificultad:   {0}   ›", "Difficulty:   {0}   ›" },
            { "Circuito bloqueado: ", "Track locked: " },
            { "El rally se corre solo contra el crono. Gana medallas para abrir la siguiente superficie.", "Rally is raced against the clock only. Win medals to open the next surface." },
            { "Tú solo contra el reloj, con tu mejor vuelta como fantasma. Vuelve al menú cuando quieras.", "Just you against the clock, with your best lap as a ghost. Go back to the menu whenever you like." },
            { "{0:0.0} m por vuelta   ·   {1} recomendados", "{0:0.0} m per lap   ·   {1} recommended" },
            { "Récord {0}   ·   Medalla {1}", "Record {0}   ·   Medal {1}" },
            { "Tu carril: {0} (lo elegiste dejando el coche en la pista)", "Your lane: {0} (chosen by placing the car on the track)" },
            { "Frenan antes, casi no se salen y solo cambian de carril con hueco de sobra.", "They brake early, rarely deslot and only change lanes with plenty of room." },
            { "Apuran las curvas, adelantan siempre que pueden y te cierran en el cambio de carril. Se salen más.", "They push in the corners, overtake whenever they can and block you at lane changes. They deslot more." },
            { "Unas vueltas van rapidísimo y otras se duermen. Fallan sin avisar.", "Some laps they fly, others they doze off. They make mistakes without warning." },
            { "Uno de cada: prudente, agresivo e inconsistente (con un solo rival, uno al azar).", "One of each: cautious, aggressive and inconsistent (with a single rival, one at random)." },
            { "Agresiva", "Aggressive" }, { "Inconsistente", "Inconsistent" }, { "Prudente", "Cautious" },
            { "Prudentes", "Cautious" }, { "Agresivos", "Aggressive" }, { "Inconsistentes", "Inconsistent" }, { "Variados", "Mixed" },
            { "Fácil", "Easy" }, { "Difícil", "Hard" }, { "Experto", "Expert" }, { "Normal", "Normal" },
            { "Oro", "Gold" }, { "Plata", "Silver" }, { "Bronce", "Bronze" },
            { "oro", "gold" }, { "plata", "silver" }, { "bronce", "bronze" }, { "ninguna", "none" },

            // Circuitos.
            { "Del Sur", "South" }, { "Valle (2 carriles)", "Valley (2 lanes)" }, { "Valle (4 carriles)", "Valley (4 lanes)" },
            { "Del Pinar", "Pinewood" }, { "Rizo (pruebas)", "Loop (test)" }, { "Del Ocho", "Figure Eight" },
            { "Rally Sierra (asfalto)", "Sierra Rally (tarmac)" }, { "Rally Sierra (tierra)", "Sierra Rally (dirt)" }, { "Rally Sierra (nieve)", "Sierra Rally (snow)" },
            { "Circuito del Sur", "South Circuit" }, { "Circuito del Valle", "Valley Circuit" }, { "Circuito del Valle (4 carriles)", "Valley Circuit (4 lanes)" },
            { "Circuito del Pinar", "Pinewood Circuit" }, { "Circuito del Rizo", "Loop Circuit" }, { "Circuito del Ocho", "Figure Eight Circuit" },
            { "Rally de la Sierra ({0})", "Sierra Rally ({0})" }, { "asfalto", "tarmac" }, { "tierra", "dirt" }, { "nieve", "snow" },
            { "Cumple {0} retos ({1}/{0})", "Complete {0} challenges ({1}/{0})" },
            { "Consigue una medalla en el Rally (asfalto)", "Win a medal in the Rally (tarmac)" },
            { "Consigue una medalla en el Rally (tierra)", "Win a medal in the Rally (dirt)" },

            // Récords y retos.
            { "récord {0}    medalla {1}    retos {2}/{3}", "record {0}    medal {1}    challenges {2}/{3}" },
            { "RETOS DE {0}", "{0} CHALLENGES" }, { "HECHO", "DONE" },
            { "Carreras ganadas: {0}    Monedas ganadas en total: {1}", "Races won: {0}    Total coins earned: {1}" },
            { "Gana una carrera contra la IA en Difícil o Experto", "Win a race against the AI on Hard or Expert" },
            { "Gana contra la IA sin salirte (5 vueltas o más)", "Beat the AI without deslotting (5 laps or more)" },
            { "Rally: medalla de plata contra el crono", "Rally: silver medal against the clock" },
            { "Rally: medalla de oro contra el crono", "Rally: gold medal against the clock" },
            { "Contrarreloj: 5 vueltas seguidas sin salirte", "Time trial: 5 laps in a row without deslotting" },

            // Ajustes.
            { "ALTURA DE LA MESA", "TABLE HEIGHT" },
            { "Ajústala para que quede a la altura de la cintura (también con el joystick derecho).", "Set it to waist height (you can also use the right thumbstick)." },
            { "REALIDAD MIXTA", "MIXED REALITY" }, { "La pista sobre tu mesa o tu suelo de verdad.", "The track on your real table or floor." },
            { "Apagada", "Off" }, { "Mesa", "Table" }, { "Suelo", "Floor" },
            { "Pista sobre tu mesa (escala {0:0}%).", "Track on your table ({0:0}% scale)." },
            { "Pista a tamaño real sobre tu suelo.", "Full-size track on your floor." },
            { "No hay mesa marcada en tu espacio de Quest: pista en el suelo.", "No table marked in your Quest space: track on the floor." },
            { "Sin visor: mesa simulada", "No headset: simulated table" },
            { "IDIOMA", "LANGUAGE" }, { "Textos del juego.", "Game text." }, { "Salir del juego", "Quit game" },

            // Durante la carrera.
            { "Gatillo", "Trigger" }, { "Agarre", "Grip" }, { "Total {0}", "Total {0}" },
            { "Cambio de carril preparado", "Lane change armed" }, { "Cambio de carril", "Lane change" },
            { "A / X o Intro: correr otra vez   ·   Menú o Esc: menú principal", "A / X or Enter: race again   ·   Menu or Esc: main menu" },
            { "Gatillo: acelerar   ·   B / Y: cambio de carril\nJoystick: lado de la mesa y altura   ·   Menú: menú", "Trigger: throttle   ·   B / Y: lane change\nThumbstick: table side and height   ·   Menu: menu" },
            { "¡YA!", "GO!" }, { "¡Medalla de {0}! {1}", "{0} medal! {1}" }, { "¡Vuelta rápida! ", "Fastest lap! " },
            { "¡Bandera a cuadros!", "Chequered flag!" }, { "¡Fuera de pista!", "Off the track!" },
            { "¡Bandera a cuadros!  {0}º  ·  +{1} monedas", "Chequered flag!  P{0}  ·  +{1} coins" },
            { "¡Bandera a cuadros!  {0}º  ·  Gana para llevarte monedas", "Chequered flag!  P{0}  ·  Win to earn coins" },
            { "¡Reto superado!  +{0} monedas", "Challenge complete!  +{0} coins" },
            { "Tú", "You" }, { "Rival ", "Rival " }, { "Rivales: ", "Rivals: " },
            { "Rally sobre {0} · contra el crono", "Rally on {0} · against the clock" },
            { "Oro {0}  ·  Plata {1}  ·  Bronce {2}", "Gold {0}  ·  Silver {1}  ·  Bronze {2}" },

            // Tablones.
            { "POS", "POS" }, { "Nº", "No." }, { "PILOTO", "DRIVER" }, { "SAL.", "OFFS" }, { "ÚLTIMA", "LAST" }, { "MEJOR", "BEST" },
            { "FINAL", "FINISH" }, { "VUELTA {0}/{1}", "LAP {0}/{1}" }, { "VUELTA {0}", "LAP {0}" }, { "RÉCORD ", "RECORD " }, { "TÚ", "YOU" },
            { "RÉCORDS", "RECORDS" }, { "AMIGOS", "FRIENDS" }, { "COCHE", "CAR" }, { "TIEMPO", "TIME" },
            { "  ·  amigos al conectar con Meta", "  ·  friends once connected to Meta" },
            { "Aún no hay récords en este circuito.\n¡Marca la primera vuelta!", "No records on this track yet.\nSet the first lap!" },
            { "Sin conexión con Meta: récords de este visor", "Not connected to Meta: records from this headset" },
            { "Clasificación de Meta", "Meta leaderboard" }, { "Conectando con Meta…", "Connecting to Meta…" },
            { "Meta no ha arrancado (¿falta el App ID?)", "Meta did not start (missing App ID?)" },
            { "Esta cuenta no tiene la app (entitlement)", "This account does not own the app (entitlement)" },
            { ": récords de este visor", ": records from this headset" },
            // Creador de pistas.
            { "Recta", "Straight" },
            { "Media recta", "Half straight" },
            { "Recta corta", "Short straight" },
            { "Curva cerrada", "Tight curve" },
            { "Curva normal", "Standard curve" },
            { "Curva abierta", "Wide curve" },
            { "Curva amplia", "Extra-wide curve" },
            { "Cruce", "Crossing" },
            { "Curva peraltada", "Banked curve" },
            { "Superdeslizante", "Slippery curve" },
            { "Rampa de subida", "Ramp up" },
            { "Rampa de bajada", "Ramp down" },
            { "Turbo", "Turbo" },
            { "Salto", "Jump" },
            { "Rizo", "Loop" },
            { "Doble rizo", "Double loop" },
            { "35 cm. La pieza de siempre.", "35 cm. The classic piece." },
            { "17,5 cm, para ajustar.", "17.5 cm, for adjusting." },
            { "8,75 cm, para afinar el cierre.", "8.75 cm, to fine-tune the closing." },
            { "Radio 1, 45°. La horquilla.", "Radius 1, 45°. The hairpin." },
            { "Radio 2, 45°.", "Radius 2, 45°." },
            { "Radio 3, 22,5°. Rápida.", "Radius 3, 22.5°. Fast." },
            { "Radio 4, 22,5°. Casi a fondo.", "Radius 4, 22.5°. Almost flat out." },
            { "Cambia de carril con B / Y.", "Change lanes with B / Y." },
            { "Cruce a nivel: se cruza con otro cruce (para hacer un ocho).", "Level crossing: it crosses another crossing (to make a figure eight)." },
            { "Radio 2, 45°, peralte de 15°: se toma más rápido.", "Radius 2, 45°, 15° banking: taken faster." },
            { "Radio 2, 45°, superficie lisa con poco agarre.", "Radius 2, 45°, smooth surface with little grip." },
            { "Sube 3 cm. Varias seguidas hacen un puente.", "Climbs 3 cm. Several in a row make a bridge." },
            { "Baja 3 cm.", "Drops 3 cm." },
            { "Con el gatillo, pasa de la velocidad punta.", "With the trigger, it goes past top speed." },
            { "Rampa, hueco y rampa. Ni lento ni a tope.", "Ramp, gap and ramp. Not too slow, not flat out." },
            { "Vuelta vertical de 36 cm. Hay que entrar rápido.", "36 cm vertical loop. Go in fast." },
            { "Dos rizos seguidos.", "Two loops in a row." },
            { "Mi pista {0}", "My track {0}" },
            { "Recta de meta", "Finish straight" },
            { "Cierre", "Closing" },
            { "Cono", "Cone" },
            { "Semáforo", "Start lights" },
            { "Casa", "House" },
            { "Árbol", "Tree" },
            { "Focos", "Floodlights" },
            { "Barriles", "Barrels" },
            { "Cartel", "Billboard" },
            { "Molino", "Windmill" },
            { "Neumáticos", "Tyres" },
            { "Para marcar las curvas.", "To mark the corners." },
            { "Pórtico con luces: se enciende con la salida. Encima de la pista se coloca solo.", "Gantry with lights that come on at the start. It snaps over the track by itself." },
            { "Casa de campo encalada con tejas.", "Whitewashed country house with a tiled roof." },
            { "Pino como los del resto del juego.", "A pine like the rest of the game's." },
            { "Torre de focos para carreras de noche.", "Floodlight tower for night races." },
            { "Bidones junto a la pista.", "Drums by the track." },
            { "Cartel publicitario: cada uno que pones lleva otro anuncio.", "Advertising billboard: each one you place shows a different ad." },
            { "Molino manchego: las aspas giran.", "Spanish windmill: the sails turn." },
            { "Muro de neumáticos en las escapatorias.", "Tyre wall for the run-off areas." },
            { "{0} piezas  ·  {1:0.0} m montados  ·  {2:0.0} m por vuelta al cerrarla", "{0} pieces  ·  {1:0.0} m built  ·  {2:0.0} m per lap once closed" },
            { "Cierre automático: {0:0.00} m (línea ámbar)", "Auto-close: {0:0.00} m (amber line)" },
            { "Cierra sola: ¡perfecto!", "It closes by itself: perfect!" },
            { "baja {0:0} cm", "drops {0:0} cm" },
            { "Se pisa consigo misma en {0} sitio(s) (aros rojos): sube una parte con rampas o usa cruces.", "It overlaps itself in {0} place(s) (red rings): raise a section with ramps or use crossings." },
            { "Una parte se sale de la mesa.", "Part of it goes off the table." },
            { "Correr  ›", "Race  ›" },
            { "Borrar", "Delete" },
            { "{0} piezas  ·  {1:0.0} m por vuelta", "{0} pieces  ·  {1:0.0} m per lap" },
            { "{0} carriles  ·  {1} decorados", "{0} lanes  ·  {1} decorations" },
            { "Se pisa consigo misma: revísala en el taller.", "It overlaps itself: check it in the workshop." },
            { "Hueco {0} libre", "Slot {0} empty" },
            { "Monta una pista pieza a pieza sobre la mesa. Se cierra sola cuando quieras probarla.", "Build a track piece by piece on the table. It closes by itself when you want to try it." },
            { "Editar en el taller", "Edit in the workshop" },
            { "Crear pista", "Create track" },
            { "PIEZAS DEL CIRCUITO", "TRACK PIECES" },
            { "DECORADOS", "DECORATIONS" },
            { "(gira hacia el lado elegido abajo)", "(turns to the side chosen below)" },
            { "‹  Curvas a la izquierda", "‹  Curves to the left" },
            { "Curvas a la derecha  ›", "Curves to the right  ›" },
            { "Las curvas y los rizos que añadas girarán hacia este lado.", "The curves and loops you add will turn to this side." },
            { "Apunta a la mesa y aprieta el gatillo para colocarlo; el joystick lo gira.", "Point at the table and pull the trigger to place it; the joystick rotates it." },
            { "‹  Girar", "‹  Rotate" },
            { "Girar  ›", "Rotate  ›" },
            { "Quitar", "Remove" },
            { "Quitar todos", "Remove all" },
            { "Gira el decorado que vas a colocar (también con el joystick).", "Rotates the decoration you are about to place (also with the joystick)." },
            { "Modo quitar: apunta a un decorado de la mesa y aprieta el gatillo.", "Remove mode: point at a decoration on the table and pull the trigger." },
            { "Quita todos los decorados de la mesa (pulsa dos veces).", "Removes every decoration from the table (press twice)." },
            { "Quitar la última pieza", "Remove last piece" },
            { "Deshace la última pieza añadida.", "Undoes the last piece you added." },
            { "Guardar", "Save" },
            { "Se guarda también al salir del taller o al probar la pista.", "It also saves when you leave the workshop or try the track." },
            { "2 carriles", "2 lanes" },
            { "4 carriles", "4 lanes" },
            { "Pista de 2 carriles (un rival) o de 4 (tres rivales). Con 4 las curvas son más abiertas.", "2-lane track (one rival) or 4-lane (three rivals). With 4 the curves are wider." },
            { "Césped, grava, guardarraíles, gradas y árboles alrededor de la pista al correrla.", "Grass, gravel, guardrails, stands and trees around the track when you race it." },
            { "Borrar todas las piezas", "Delete all pieces" },
            { "Empieza de cero (pulsa dos veces). Los decorados se quedan.", "Start from scratch (press twice). The decorations stay." },
            { "‹  Salir del taller", "‹  Leave the workshop" },
            { "Guarda la pista y vuelve a Mis pistas.", "Saves the track and goes back to My tracks." },
            { "PROBAR", "TRY IT" },
            { "Guarda, cierra la pista con las piezas que falten y te lleva a correrla.", "Saves, closes the track with the missing pieces and takes you to race it." },
            { "Guardada", "Saved" },
            { "Ambientación:  sí", "Scenery:  on" },
            { "Ambientación:  no", "Scenery:  off" },
            { "Elige un decorado y colócalo en la mesa apuntando con el mando.", "Pick a decoration and place it on the table by pointing with the controller." },
            { "Cada pieza se añade al final de la pista, donde está la flecha ámbar.", "Each piece is added at the end of the track, where the amber arrow is." },
            { "¿Seguro? Otra vez", "Sure? Press again" },
            { "«{0}» no cabe: la pista se saldría de la mesa. Prueba otra pieza o gira hacia el otro lado.", "“{0}” does not fit: the track would go off the table. Try another piece or turn the other way." },
            { "Apunta y aprieta el gatillo  ·  Joystick: girar el decorado  ·  Agarre: mover el menú", "Point and pull the trigger  ·  Joystick: rotate decoration  ·  Grip: move the menu" },
            { "Ratón: clic en el menú o en la mesa  ·  Flechas: girar el decorado", "Mouse: click the menu or the table  ·  Arrows: rotate decoration" },
            { "CREAR  ›  MIS PISTAS", "CREATE  ›  MY TRACKS" },
            { "CREAR  ›  TALLER", "CREATE  ›  WORKSHOP" },
            { "TALLER DE PISTAS", "TRACK WORKSHOP" },
            { "CREAR PISTAS", "CREATE TRACKS" },
            { "Pista propia (creador)", "Custom track" },

            // Race TV, resistencia (gasolina y boxes) y parrilla con varios coches por carril.
            { "¡Tiempo! Última vuelta", "Time's up! Last lap" },
            { "Poca gasolina: cambio de carril antes de la entrada a boxes", "Low fuel: lane change before the pit entry" },
            { "En boxes: para con el gatillo suelto", "In the pits: release the trigger to stop" },
            { "Repostando…", "Refuelling…" },
            { "Depósito al {0:0} %", "Tank at {0:0} %" },
            { "¡Sin gasolina! Llega como puedas a boxes", "Out of fuel! Limp back to the pits" },
            { "Poca gasolina: para en boxes", "Low fuel: stop in the pits" },
            { "{0} coches", "{0} cars" },
            { "Resistencia {0} min · para en boxes a repostar", "{0} min endurance · stop in the pits to refuel" },
            { "+{0} V", "+{0} L" },
            { "EN DIRECTO", "LIVE" },
            { "Elige una carrera en el menú y sal a la pista", "Pick a race in the menu and hit the track" },
            { "Récord de vuelta {0}", "Lap record {0}" },
            { "RailRush TV · retransmisión en directo desde la mesa", "RailRush TV · live from the table" },
            { "PARRILLA DE SALIDA", "STARTING GRID" },
            { "SALIDA EN {0}", "START IN {0}" },
            { "A PARRILLA", "TO THE GRID" },
            { "CARRIL", "LANE" },
            { "RESULTADOS", "RESULTS" },
            { "RESISTENCIA", "ENDURANCE" },
            { "CLASIFICACIÓN", "STANDINGS" },
            { "ÚLTIMA VUELTA", "FINAL LAP" },
            { "VUELTAS", "LAPS" },
            { "DIF.", "GAP" },
            { "GASOLINA", "FUEL" },
            { "—", "—" },
            { "LÍDER", "LEADER" },
            { "META", "FINISH" },
            { "BOXES", "PITS" },
            { "FUERA", "OFF" },
            { "SECO", "DRY" },
            { "Resistencia de {0} minutos · {1} coches en pista", "{0}-minute endurance · {1} cars on track" },
            { "Carrera a {0} vueltas · {1} coches en pista", "{0}-lap race · {1} cars on track" },
            { "Contrarreloj · tu mejor vuelta es el fantasma", "Time trial · your best lap is the ghost" },
            { "TÚ  P{0}", "YOU  P{0}" },
            { "Mejor vuelta {0}", "Best lap {0}" },
            { "Gasolina {0:0} %   ·   Paradas {1}", "Fuel {0:0} %   ·   Stops {1}" },
            { "¡Has ganado!", "You won!" },
            { "Gana {0}", "{0} wins" },
            { "Resistencia:   {0} min   ›", "Endurance:   {0} min   ›" },
            { "Duración:   {0} min   ›", "Duration:   {0} min   ›" },
            { "POR VUELTAS", "LAP RACE" },
            { "Coches en pista:   {0} ({1} carriles)   ›", "Cars on track:   {0} ({1} lanes)   ›" },
            { "Coches en pista:   {0}   ›", "Cars on track:   {0}   ›" },
            { "Resistencia: gana quien más vueltas dé en el tiempo. El gatillo gasta gasolina: pulsa cambio de carril antes de la entrada a boxes y para en el carril de boxes para repostar.", "Endurance: whoever does the most laps in the time wins. The trigger burns fuel: press lane change before the pit entry and stop in the pit lane to refuel." },
            { "P{0}/{1}", "P{0}/{1}" },
            { "Repostando {0:0} %", "Refuelling {0:0} %" },
            { "Gasolina {0:0} %", "Fuel {0:0} %" },
        };
    }
}
