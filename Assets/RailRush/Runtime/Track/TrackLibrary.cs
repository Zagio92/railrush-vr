using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Track
{
    /// <summary>
    /// Circuitos incluidos, definidos en código para no depender de assets en el prototipo.
    /// </summary>
    /// <summary>Circuitos incluidos (valores fijos: se guardan en las preferencias).</summary>
    public enum TrackChoice
    {
        [InspectorName("Circuito del Sur")] Sur = 0,
        [InspectorName("Circuito del Valle (2 carriles)")] Valle = 1,
        [InspectorName("Circuito del Valle (4 carriles)")] Valle4 = 2,
        [InspectorName("Circuito del Pinar")] Pinar = 3,
        [InspectorName("Circuito del Rizo (pruebas)")] Rizo = 4,
        [InspectorName("Rally de la Sierra (asfalto)")] RallyAsfalto = 5,
        [InspectorName("Rally de la Sierra (tierra)")] RallyTierra = 6,
        [InspectorName("Rally de la Sierra (nieve)")] RallyNieve = 7,
        [InspectorName("Circuito del Ocho")] Ocho = 8,
        [InspectorName("Circuito del Lago (bosque)")] Lago = 9,
        /// <summary>Pista del creador de pistas (la del hueco activo, ver <see cref="CustomTracks.ActiveSlot"/>).</summary>
        [InspectorName("Pista propia (creador)")] Custom = 100,
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrackLibrary
    {
        /// <summary>
        /// "Circuito del Sur": calcado del plano del circuito de Jerez (sentido horario, 13 curvas)
        /// y reconstruido con piezas de pista. Mide unos 3,7 × 3,4 m y 16,4 m por vuelta.
        ///
        /// Se genera con Tools/track_trace/trace_track.py a partir de una imagen del trazado:
        /// extrae la línea, la convierte en rectas y curvas de radio libre (mínimo 21 cm, como la curva
        /// más cerrada de un Scalextric real, para que dos coches quepan en las horquillas) y ajusta dos rectas para que cierre exacto.
        /// La salida está en la recta de meta, con la pieza de cambio de carril justo después.
        /// </summary>
        public static TrackLayout CircuitoDelSur()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelSur";
            t.trackId = "circuito-del-sur-v3";
            t.displayName = T("Circuito del Sur");

            var p = t.pieces;
            // 61 piezas, 16.37 m por vuelta, error de cierre 0.03 mm
            // Boxes (pedido de Sergio): entrada antes de meta, carril de boxes paralelo a la recta y salida después.
            // Las piezas de boxes son rectas: ocupan los mismos 1,96 m de recta de meta que antes (el cambio de carril
            // pasa al final de la recta).
            p.Add(TrackPiece.PitLane(0.4000f, "Boxes"));
            p.Add(TrackPiece.PitExit(0.3500f, "Salida de boxes"));
            p.Add(TrackPiece.LaneChange(0.3500f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.1815f, "Recta de meta"));
            p.Add(TrackPiece.Arc(0.2153f, -13.46f));
            p.Add(TrackPiece.Arc(0.2100f, -62.38f));
            p.Add(TrackPiece.Arc(0.2176f, -35.52f));
            p.Add(TrackPiece.Arc(2.3679f, 3.67f));
            p.Add(TrackPiece.Arc(2.9978f, -7.41f));
            p.Add(TrackPiece.Arc(0.2100f, -18.78f));
            p.Add(TrackPiece.Arc(0.2100f, -79.67f));
            p.Add(TrackPiece.Arc(0.2100f, -36.47f));
            p.Add(TrackPiece.Arc(0.3245f, -8.93f));
            p.Add(TrackPiece.Arc(0.4725f, 16.35f));
            p.Add(TrackPiece.Arc(0.3198f, 45.31f));
            p.Add(TrackPiece.Straight(0.2520f, null));
            p.Add(TrackPiece.Arc(0.9227f, 8.37f));
            p.Add(TrackPiece.Arc(0.5453f, 19.48f));
            p.Add(TrackPiece.Arc(0.3482f, 38.83f));
            p.Add(TrackPiece.Arc(0.6972f, 11.08f));
            p.Add(TrackPiece.Straight(0.8736f, null));
            p.Add(TrackPiece.Arc(0.5447f, -7.09f));
            p.Add(TrackPiece.Arc(0.2805f, -55.10f));
            p.Add(TrackPiece.Arc(0.3582f, -70.10f));
            p.Add(TrackPiece.Straight(1.2193f, "Recta de atrás", rise: 0.035f));
            p.Add(TrackPiece.Straight(1.0248f, "Recta de atrás", rise: -0.035f));
            p.Add(TrackPiece.Arc(0.2966f, -9.77f));
            p.Add(TrackPiece.Arc(0.2100f, -25.97f));
            p.Add(TrackPiece.Arc(0.2100f, -66.66f));
            p.Add(TrackPiece.Arc(0.2100f, -30.65f));
            p.Add(TrackPiece.Arc(0.2477f, -15.60f));
            p.Add(TrackPiece.Arc(0.9653f, -6.00f));
            p.Add(TrackPiece.Straight(0.4872f, null));
            p.Add(TrackPiece.Arc(0.3623f, 63.99f));
            p.Add(TrackPiece.Straight(0.6048f, null));
            p.Add(TrackPiece.Arc(0.2700f, 46.51f));
            p.Add(TrackPiece.Arc(0.3497f, 52.48f));
            p.Add(TrackPiece.Arc(0.5030f, 13.44f));
            p.Add(TrackPiece.Arc(1.3839f, 9.77f));
            p.Add(TrackPiece.Straight(0.2856f, null));
            p.Add(TrackPiece.Arc(0.6204f, -12.46f));
            p.Add(TrackPiece.Arc(0.2301f, -12.59f));
            p.Add(TrackPiece.Arc(0.2100f, -44.47f));
            p.Add(TrackPiece.Arc(0.2100f, -25.28f));
            p.Add(TrackPiece.Arc(0.3675f, -15.77f));
            p.Add(TrackPiece.Arc(2.2006f, 3.07f));
            p.Add(TrackPiece.Arc(0.5942f, -6.50f));
            p.Add(TrackPiece.Arc(0.2100f, -16.12f));
            p.Add(TrackPiece.Arc(0.2100f, -40.75f));
            p.Add(TrackPiece.Arc(0.2639f, -10.98f));
            p.Add(TrackPiece.Arc(1.4254f, -8.81f));
            p.Add(TrackPiece.Straight(0.6216f, null));
            p.Add(TrackPiece.Arc(0.3086f, -37.55f));
            p.Add(TrackPiece.Arc(0.4293f, -27.00f));
            p.Add(TrackPiece.Arc(4.7521f, -4.47f));
            p.Add(TrackPiece.Arc(0.3865f, -7.50f));
            p.Add(TrackPiece.Arc(0.2100f, -25.34f));
            p.Add(TrackPiece.Arc(0.4990f, -9.68f));
            p.Add(TrackPiece.Straight(0.9072f, null));
            p.Add(TrackPiece.Arc(0.2170f, 13.35f));
            p.Add(TrackPiece.Arc(0.2100f, 149.13f));
            p.Add(TrackPiece.PitEntry(0.3500f, "Entrada a boxes"));
            p.Add(TrackPiece.PitLane(0.3310f, "Boxes"));
            return t;
        }
    
        /// <summary>
        /// "Circuito del Valle": calcado de la imagen en perspectiva de un circuito de 4 carriles que
        /// pasó Sergio (se cruza consigo mismo con un puente en el centro). Mide unos 2,2 × 6,1 m.
        ///
        /// Se genera con Tools/track_trace/trace_lanes.py: separa los 4 carriles de colores, quita la
        /// perspectiva (separación de carriles constante), saca la línea central, la ajusta con rectas y
        /// curvas (radio mínimo 25 cm en la línea central, para que quepan 4 carriles) y eleva 9 cm el
        /// paso superior con rampas de 1,3 m.
        /// </summary>
        public static TrackLayout CircuitoDelValle(int lanes)
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            lanes = lanes >= 4 ? 4 : 2;
            t.name = "CircuitoDelValle" + lanes;
            t.trackId = lanes == 4 ? "circuito-del-valle-4c-v2" : "circuito-del-valle-2c-v2";
            t.displayName = lanes == 4 ? T("Circuito del Valle (4 carriles)") : T("Circuito del Valle");
            t.laneCount = lanes;
            t.trackWidth = 0.078f * lanes;

            var p = t.pieces;
            // 83 piezas + boxes, 20.44 m por vuelta. v2 (pedido de Sergio): la meta pasa a la recta larga, con boxes
            // (entrada antes de meta, carril de boxes paralelo y salida después) en los mismos 1,70 m de recta.
            p.Add(TrackPiece.PitLane(0.4500f, "Boxes"));
            p.Add(TrackPiece.PitExit(0.3500f, "Salida de boxes"));
            p.Add(TrackPiece.Arc(0.2500f, 37.39f));
            p.Add(TrackPiece.Arc(0.3449f, 9.04f));
            p.Add(TrackPiece.Arc(0.2500f, -21.30f));
            p.Add(TrackPiece.Arc(0.2500f, -34.44f));
            p.Add(TrackPiece.Arc(0.2500f, -11.46f));
            p.Add(TrackPiece.Straight(0.0500f, null));
            p.Add(TrackPiece.Arc(0.5450f, 5.26f));
            p.Add(TrackPiece.Arc(0.2500f, 16.80f));
            p.Add(TrackPiece.Arc(0.3062f, 13.76f));
            p.Add(TrackPiece.Arc(0.4494f, 110.56f));
            p.Add(TrackPiece.Straight(0.7740f, null));
            p.Add(TrackPiece.Arc(0.3596f, 118.08f));
            p.Add(TrackPiece.Arc(0.2618f, 79.92f));
            p.Add(TrackPiece.Arc(0.5022f, 9.16f));
            p.Add(TrackPiece.Arc(0.2500f, -17.65f));
            p.Add(TrackPiece.Arc(0.2500f, -45.71f));
            p.Add(TrackPiece.Arc(0.2500f, -91.65f));
            p.Add(TrackPiece.Straight(0.2747f, null));
            p.Add(TrackPiece.Arc(0.2837f, -11.45f));
            p.Add(TrackPiece.Arc(0.2500f, -22.55f));
            p.Add(TrackPiece.Arc(0.4796f, 5.98f));
            p.Add(TrackPiece.Arc(0.2500f, 24.78f));
            p.Add(TrackPiece.Arc(0.3249f, 29.93f));
            p.Add(TrackPiece.Arc(0.7833f, 2.44f));
            p.Add(TrackPiece.Arc(0.7833f, 2.04f, "Rampa del puente", rise: 0.0019f));
            p.Add(TrackPiece.Arc(0.4453f, -23.04f, "Rampa del puente", rise: 0.0124f));
            p.Add(TrackPiece.Arc(0.8416f, -20.45f, "Rampa del puente", rise: 0.0208f));
            p.Add(TrackPiece.Straight(0.6822f, "Rampa del puente", rise: 0.0472f));
            p.Add(TrackPiece.Arc(0.2500f, -19.29f, "Rampa del puente", rise: 0.0058f));
            p.Add(TrackPiece.Arc(0.2500f, -6.04f, "Rampa del puente", rise: 0.0018f));
            p.Add(TrackPiece.Arc(0.2500f, -40.10f, "Puente", rise: 0.0000f));
            p.Add(TrackPiece.Arc(0.2500f, -13.48f, "Puente", rise: 0.0000f));
            p.Add(TrackPiece.Arc(0.4500f, -12.23f, "Puente", rise: 0.0000f));
            p.Add(TrackPiece.Straight(0.2302f, "Puente"));
            p.Add(TrackPiece.Straight(0.3278f, "Rampa del puente", rise: -0.0227f));
            p.Add(TrackPiece.Arc(0.2500f, -22.73f, "Rampa del puente", rise: -0.0069f));
            p.Add(TrackPiece.Arc(0.2500f, -43.81f, "Rampa del puente", rise: -0.0132f));
            p.Add(TrackPiece.Arc(0.2500f, -27.66f, "Rampa del puente", rise: -0.0084f));
            p.Add(TrackPiece.Straight(0.5612f, "Rampa del puente", rise: -0.0389f));
            p.Add(TrackPiece.Straight(0.0756f, null));
            p.Add(TrackPiece.Arc(0.3545f, 13.61f));
            p.Add(TrackPiece.Straight(0.0500f, null));
            p.Add(TrackPiece.Arc(0.2500f, -26.25f));
            p.Add(TrackPiece.Arc(0.2500f, -32.21f));
            p.Add(TrackPiece.Arc(0.2500f, -21.56f));
            p.Add(TrackPiece.Arc(0.2578f, -93.48f));
            p.Add(TrackPiece.Straight(0.9030f, null));
            p.Add(TrackPiece.LaneChange(0.3500f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.9030f, null));
            p.Add(TrackPiece.Arc(0.4865f, 17.27f));
            p.Add(TrackPiece.Arc(0.3124f, 50.34f));
            p.Add(TrackPiece.Arc(0.5292f, 13.27f));
            p.Add(TrackPiece.Arc(0.2685f, -87.64f));
            p.Add(TrackPiece.Arc(0.2500f, -24.57f));
            p.Add(TrackPiece.Arc(0.2500f, -40.12f));
            p.Add(TrackPiece.Arc(0.2500f, -17.02f));
            p.Add(TrackPiece.Arc(0.2500f, -23.69f));
            p.Add(TrackPiece.Straight(0.3829f, null));
            p.Add(TrackPiece.Arc(0.2500f, 23.67f));
            p.Add(TrackPiece.Arc(0.2500f, 43.02f));
            p.Add(TrackPiece.Arc(0.2500f, 37.47f));
            p.Add(TrackPiece.Arc(0.4120f, 81.14f));
            p.Add(TrackPiece.Straight(1.0082f, null));
            p.Add(TrackPiece.Arc(0.3476f, 19.44f));
            p.Add(TrackPiece.Arc(0.2507f, 80.88f));
            p.Add(TrackPiece.Arc(0.4617f, 7.51f));
            p.Add(TrackPiece.Straight(0.6608f, null));
            p.Add(TrackPiece.Arc(0.4889f, 37.40f));
            p.Add(TrackPiece.Straight(0.1395f, null));
            p.Add(TrackPiece.Arc(0.8181f, -7.17f));
            p.Add(TrackPiece.Arc(0.2582f, -31.17f));
            p.Add(TrackPiece.Straight(0.3214f, null));
            p.Add(TrackPiece.Arc(0.2500f, -13.60f));
            p.Add(TrackPiece.Arc(0.2500f, -25.50f));
            p.Add(TrackPiece.Arc(0.2500f, -12.05f));
            p.Add(TrackPiece.Arc(0.8871f, 5.05f));
            p.Add(TrackPiece.Arc(0.3205f, 46.88f));
            p.Add(TrackPiece.Straight(0.2213f, "Recta de meta"));
            p.Add(TrackPiece.Straight(0.0818f, "Recta de meta"));
            p.Add(TrackPiece.Arc(4.5618f, -1.00f));
            p.Add(TrackPiece.Straight(0.0385f, null));
            p.Add(TrackPiece.LaneChange(0.3500f, "Cambio de carril"));
            p.Add(TrackPiece.PitEntry(0.3500f, "Entrada a boxes"));
            p.Add(TrackPiece.PitLane(0.5471f, "Boxes"));
            return t;
        }

        /// <summary>
        /// "Circuito del Pinar": circuito corto y técnico de mesa (unos 3,3 × 0,9 m, 7,8 m por vuelta, con boxes), a partir
        /// de la ampliación de catálogo que pasó Sergio: dos horquillas de 180° con una recta en diagonal, la
        /// recta larga de atrás y una ese en la recta de meta. Dos cambios de carril: al empezar la recta de
        /// atrás y en la subida de la ese. Todas las curvas son de 45° y 30 cm de radio (como la curva estándar).
        /// Sentido antihorario visto desde arriba; la salida está en la recta de meta, tras la ese.
        /// </summary>
        public static TrackLayout CircuitoDelPinar()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelPinar";
            t.trackId = "circuito-del-pinar-v2";
            t.displayName = T("Circuito del Pinar");

            const float R = 0.30f;    // radio de la línea central
            const float L = 0.35f;    // recta estándar
            var p = t.pieces;
            // v2 (pedido de Sergio): recta de meta alargada 70 cm para los boxes (y la recta de atrás otro tanto, para
            // que siga cerrando): salida de boxes tras la meta y entrada antes de ella.
            p.Add(TrackPiece.PitLane(0.2000f, "Boxes"));
            p.Add(TrackPiece.PitExit(L, "Salida de boxes"));
            // Horquilla de la derecha: 45°, recta en diagonal y 135°.
            p.Add(TrackPiece.Arc(R, 45f, "Horquilla del lago"));
            p.Add(TrackPiece.Straight(L, "Horquilla del lago"));
            for (int i = 0; i < 3; i++) p.Add(TrackPiece.Arc(R, 45f, "Horquilla del lago"));
            // Recta de atrás, con el primer cambio de carril.
            p.Add(TrackPiece.LaneChange(L, "Cambio de carril"));
            for (int i = 0; i < 6; i++) p.Add(TrackPiece.Straight(L, "Recta de los pinos"));
            // Horquilla de la izquierda (igual que la otra).
            p.Add(TrackPiece.Arc(R, 45f, "Horquilla del refugio"));
            p.Add(TrackPiece.Straight(L, "Horquilla del refugio"));
            for (int i = 0; i < 3; i++) p.Add(TrackPiece.Arc(R, 45f, "Horquilla del refugio"));
            // La ese: sube a la izquierda (segundo cambio de carril), cresta a la derecha y baja a la meta.
            p.Add(TrackPiece.Arc(R, 45f, "La ese"));
            p.Add(TrackPiece.LaneChange(L, "Cambio de carril"));
            p.Add(TrackPiece.Arc(R, -45f, "La ese"));
            p.Add(TrackPiece.Arc(R, -45f, "La ese"));
            p.Add(TrackPiece.Straight(L, "La ese"));
            p.Add(TrackPiece.Arc(R, 45f, "La ese"));
            // Entrada a boxes y carril de boxes hasta la meta (la recta corta de antes, alargada).
            p.Add(TrackPiece.PitEntry(L, "Entrada a boxes"));
            p.Add(TrackPiece.PitLane(0.2065f, "Boxes"));
            return t;
        }

        /// <summary>
        /// "Circuito del Rizo": óvalo de pruebas (unos 1,1 × 2,6 m, 6,63 m por vuelta) con un rizo vertical de
        /// 26 cm de alto en la recta de atrás, para probar la física: la velocidad a la entrada y el imán deciden
        /// si el coche da la vuelta o se cae arriba (hacen falta unos 2 m/s a fondo, ~2,4 m/s sin acelerar).
        /// El rizo sale 19 cm desplazado hacia fuera para no chocar consigo mismo; por eso la segunda horquilla
        /// es algo más abierta (R + 9,5 cm). Sentido antihorario visto desde arriba.
        /// </summary>
        public static TrackLayout CircuitoDelRizo()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelRizo";
            t.trackId = "circuito-del-rizo-v2";
            t.displayName = T("Circuito del Rizo");

            const float R1 = 0.35f;            // primera horquilla
            const float LoopR = 0.13f;         // radio del rizo (26 cm de alto)
            const float Shift = 0.24f;         // desplazamiento lateral del rizo, hacia fuera (8 cm de hueco entre tramos)
            const float R2 = R1 + Shift * 0.5f; // la segunda horquilla compensa el desplazamiento
            var p = t.pieces;
            p.Add(TrackPiece.Straight(0.5f, "Recta de meta"));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.75f, "Recta de meta"));
            for (int i = 0; i < 4; i++) p.Add(TrackPiece.Arc(R1, 45f, "Horquilla norte"));
            p.Add(TrackPiece.Straight(0.5f, "Recta del rizo"));
            p.Add(TrackPiece.Loop(LoopR, Shift, "El rizo"));
            p.Add(TrackPiece.Straight(1.1f, "Recta del rizo"));
            for (int i = 0; i < 4; i++) p.Add(TrackPiece.Arc(R2, 45f, "Horquilla sur"));
            return t;
        }

        /// <summary>
        /// "Circuito del Ocho" (pedido de Sergio: el ocho con rizo, gracias a la pieza de cruce). Dos lazos de 270° de
        /// radio 0,5 m que se cruzan a nivel en el centro, con todas las piezas especiales:
        /// - cruce a 90° (los coches pueden chocar de lado si coinciden);
        /// - rizo de 26 cm en la recta que sale del cruce hacia el lazo norte;
        /// - curva superdeslizante en el centro del lazo norte (a derechas);
        /// - lazo sur peraltado 15° (a izquierdas), que se puede tomar mucho más rápido;
        /// - cambio de carril antes del cruce.
        /// Geometría: con L = ancho de la pista (cruce cuadrado) y s = desplazamiento del rizo, las rectas valen
        /// R − L/2 y la que vuelve al cruce, s + R − L/2; así el trazado cierra exacto. Unos 2,3 × 2,0 m y 7,8 m por vuelta.
        /// Las dos pasadas por cada lazo van una por dentro y otra por fuera, así que los dos carriles miden lo mismo.
        /// </summary>
        public static TrackLayout CircuitoDelOcho()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelOcho";
            t.trackId = "circuito-del-ocho-v1";
            t.displayName = T("Circuito del Ocho");
            const float R = 0.5f, LoopR = 0.13f, Shift = 0.24f;
            float L = t.trackWidth;
            float a = R - L * 0.5f;
            const float beforeLoop = 0.3f;
            var p = t.pieces;
            p.Add(TrackPiece.Straight(Shift + a, "Recta de meta"));
            p.Add(TrackPiece.Crossing(L, "Cruce"));
            p.Add(TrackPiece.Straight(a, "Recta del cruce"));
            p.Add(TrackPiece.Arc(R, 270f, "Lazo peraltado", bankDeg: 15f));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(a - 0.35f, "Recta del cruce"));
            p.Add(TrackPiece.Crossing(L, "Cruce"));
            p.Add(TrackPiece.Straight(beforeLoop, "Recta del rizo"));
            p.Add(TrackPiece.Loop(LoopR, Shift, "El rizo"));
            p.Add(TrackPiece.Straight(a - beforeLoop, "Recta del rizo"));
            p.Add(TrackPiece.Arc(R, -90f, "Lazo norte"));
            p.Add(TrackPiece.Arc(R, -90f, "Curva superdeslizante").Slick());
            p.Add(TrackPiece.Arc(R, -90f, "Lazo norte"));
            return t;
        }

        /// <summary>
        /// "Rally de la Sierra": tramo de montaña de diorama (unos 2,3 × 3,7 m, 12,9 m por vuelta), inspirado en la
        /// maqueta de rally que pasó Sergio. Sube por unas eses hasta la cresta, cruza por un puente de 12,5 cm sobre
        /// la recta de salida y baja por la horquilla de la Umbría. En las cuatro curvas grandes los carriles se
        /// separan (laneSplit): el de dentro es más corto pero más cerrado, el de fuera más largo y más rápido.
        /// Antes de cada una hay un cambio de carril para elegir trazada. Se corre contra el crono.
        /// Tres versiones con el mismo trazado: asfalto, tierra (Colacao) y nieve (harina).
        /// </summary>
        public static TrackLayout RallyDeLaSierra(TrackSurface surface)
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            string suf = surface == TrackSurface.Tierra ? "tierra" : surface == TrackSurface.Nieve ? "nieve" : "asfalto";
            t.name = "RallyDeLaSierra_" + suf;
            t.trackId = "rally-sierra-" + suf + "-v1";
            t.displayName = F("Rally de la Sierra ({0})", T(suf));
            t.surface = surface;
            t.rally = true;

            var p = t.pieces;
            p.Add(TrackPiece.Straight(0.45f, "Recta de meta"));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.25f, "Recta de meta"));
            // Horquilla de la Ermita: los carriles se abren (dentro corto y cerrado, fuera largo y rápido).
            p.Add(TrackPiece.Arc(0.40f, 90f, "Horquilla de la Ermita").WithSplit(0.10f));
            p.Add(TrackPiece.Arc(0.40f, 90f, "Horquilla de la Ermita"));
            // Subida por las eses del Pinar.
            p.Add(TrackPiece.Straight(0.35f, "Subida", 0.025f));
            p.Add(TrackPiece.Arc(0.32f, -70f, "Eses del Pinar", rise: 0.025f));
            p.Add(TrackPiece.Arc(0.32f, 70f, "Eses del Pinar", rise: 0.025f));
            p.Add(TrackPiece.Arc(0.32f, -70f, "Eses del Pinar", rise: 0.025f));
            p.Add(TrackPiece.Straight(0.30f, "Subida", 0.025f));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            // Horquilla del Mirador, en lo alto.
            p.Add(TrackPiece.Arc(0.30f, 90f, "Horquilla del Mirador").WithSplit(0.12f));
            p.Add(TrackPiece.Arc(0.30f, 90f, "Horquilla del Mirador"));
            p.Add(TrackPiece.Straight(0.30f, "La cresta"));
            p.Add(TrackPiece.Arc(0.50f, -45f, "La cresta"));
            p.Add(TrackPiece.Arc(0.50f, 45f, "Puente del Barranco"));
            p.Add(TrackPiece.LaneChange(0.40f, "Puente del Barranco"));
            // Bajada por la horquilla de la Umbría.
            p.Add(TrackPiece.Arc(0.35f, -90f, "Horquilla de la Umbría", rise: -0.03f).WithSplit(0.10f));
            p.Add(TrackPiece.Arc(0.35f, -90f, "Horquilla de la Umbría", rise: -0.03f));
            p.Add(TrackPiece.Straight(0.30f, "Bajada", -0.03f));
            p.Add(TrackPiece.Arc(0.40f, 60f, "Bajada", rise: -0.015f));
            p.Add(TrackPiece.Arc(0.40f, -60f, "Bajada", rise: -0.01f));
            p.Add(TrackPiece.LaneChange(0.30f, "Cambio de carril").WithRise(-0.01f));
            // Curvón del Valle y recta de meta (pasa bajo el puente). Ángulos y recta calculados para cerrar.
            p.Add(TrackPiece.Arc(0.40f, -159.846168f, "Curvón del Valle").WithSplit(0.08f));
            p.Add(TrackPiece.Straight(1.970571f, "Recta de meta"));
            p.Add(TrackPiece.Arc(0.40f, 49.846168f, "Recta de meta"));
            return t;
        }

        /// <summary>
        /// "Circuito del Lago": la pista va sobre el escenario modelado del bosque (diorama de Meshy que pasó Sergio, ver
        /// <see cref="ForestScenery"/>), unos 3,8 × 3,4 m con la pista de 2,5 × 2,9 m y 8,1 m por vuelta. Sale por la pradera
        /// norte, cruza el lago por un puente de 1,55 m que va subiendo 10 cm, pasa por una trinchera abierta en las rocas
        /// del sur y baja por unas eses entre los pinos. Las piezas son las mismas que Tools/forest_scene/lago_layout.json,
        /// con las que se esculpió el terreno: si se cambian aquí hay que cambiarlas allí y volver a generar el escenario.
        /// </summary>
        public static TrackLayout CircuitoDelLago()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelLago";
            t.trackId = "circuito-del-lago-v1";
            t.displayName = T("Circuito del Lago");
            t.sceneModel = ForestScenery.ModelName;
            t.ground = ForestScenery.GroundHeight;
            t.helipad = new Vector2(0.45f, 0.30f);   // claro llano preparado en lago_layout.json
            var p = t.pieces;
            p.Add(TrackPiece.Straight(0.35f, "Recta de meta"));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.5f, "Recta de meta"));
            p.Add(TrackPiece.Arc(0.4f, -90.0f, "Curva del Embarcadero"));
            p.Add(TrackPiece.Straight(1.55f, "Puente del Lago", 0.1f));
            p.Add(TrackPiece.Arc(0.4f, -90.0f, "Curva de las Rocas", rise: 0.02f));
            p.Add(TrackPiece.Straight(0.4f, "Trinchera"));
            p.Add(TrackPiece.LaneChange(0.35f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.45f, "Trinchera"));
            p.Add(TrackPiece.Arc(0.4f, -90.0f, "Curva del Mirador"));
            p.Add(TrackPiece.Straight(0.2f, "Bajada"));
            p.Add(TrackPiece.Arc(0.3f, -40.0f, "Eses del Pinar", rise: -0.02f));
            p.Add(TrackPiece.Arc(0.3f, 40.0f, "Eses del Pinar", rise: -0.03f));
            p.Add(TrackPiece.Straight(0.35f, "Eses del Pinar", -0.04f));
            p.Add(TrackPiece.Arc(0.3f, 40.0f, "Eses del Pinar", rise: -0.02f));
            p.Add(TrackPiece.Arc(0.3f, -40.0f, "Eses del Pinar", rise: -0.01f));
            p.Add(TrackPiece.Straight(0.229f, "Bajada"));
            p.Add(TrackPiece.Arc(0.4f, -90.0f, "Curva de la Meta"));
            return t;
        }

        /// <summary>Superficie del circuito sin construirlo.</summary>
        public static TrackSurface Surface(TrackChoice c) => c switch
        {
            TrackChoice.RallyTierra => TrackSurface.Tierra,
            TrackChoice.RallyNieve => TrackSurface.Nieve,
            _ => TrackSurface.Asfalto,
        };

        public static bool IsRally(TrackChoice c) => c == TrackChoice.RallyAsfalto || c == TrackChoice.RallyTierra || c == TrackChoice.RallyNieve;

        /// <summary>Circuitos que se pueden elegir en el menú, en orden (de más corto y fácil a más largo).</summary>
        public static readonly TrackChoice[] All = { TrackChoice.Pinar, TrackChoice.Sur, TrackChoice.Valle, TrackChoice.Valle4, TrackChoice.RallyAsfalto, TrackChoice.RallyTierra, TrackChoice.RallyNieve, TrackChoice.Lago, TrackChoice.Ocho, TrackChoice.Rizo };

        public static TrackLayout Get(TrackChoice c) => c switch
        {
            TrackChoice.Valle => CircuitoDelValle(2),
            TrackChoice.Valle4 => CircuitoDelValle(4),
            TrackChoice.Pinar => CircuitoDelPinar(),
            TrackChoice.Rizo => CircuitoDelRizo(),
            TrackChoice.Ocho => CircuitoDelOcho(),
            TrackChoice.Lago => CircuitoDelLago(),
            TrackChoice.RallyAsfalto => RallyDeLaSierra(TrackSurface.Asfalto),
            TrackChoice.RallyTierra => RallyDeLaSierra(TrackSurface.Tierra),
            TrackChoice.RallyNieve => RallyDeLaSierra(TrackSurface.Nieve),
            TrackChoice.Custom => CustomTracks.ActiveLayout(),
            _ => CircuitoDelSur(),
        };

        static readonly System.Collections.Generic.Dictionary<TrackChoice, string> ids = new System.Collections.Generic.Dictionary<TrackChoice, string>();

        /// <summary>Identificador del circuito (récords, fantasma y medallas se guardan con él).</summary>
        public static string Id(TrackChoice c)
        {
            // La pista propia cambia al editarla: su identificador no se guarda.
            if (c == TrackChoice.Custom)
            {
                int slot = CustomTracks.ActiveSlot;
                return CustomTracks.Id(slot, CustomTracks.Load(slot));
            }
            if (!ids.TryGetValue(c, out var id))
            {
                var layout = Get(c);
                id = layout.trackId;
                ids[c] = id;
                if (Application.isPlaying) Object.Destroy(layout); else Object.DestroyImmediate(layout);
            }
            return id;
        }

        public static string Name(TrackChoice c) => c switch
        {
            TrackChoice.Valle => T("Valle (2 carriles)"),
            TrackChoice.Valle4 => T("Valle (4 carriles)"),
            TrackChoice.Pinar => T("Del Pinar"),
            TrackChoice.Rizo => T("Rizo (pruebas)"),
            TrackChoice.Ocho => T("Del Ocho"),
            TrackChoice.Lago => T("Del Lago"),
            TrackChoice.RallyAsfalto => T("Rally Sierra (asfalto)"),
            TrackChoice.RallyTierra => T("Rally Sierra (tierra)"),
            TrackChoice.RallyNieve => T("Rally Sierra (nieve)"),
            TrackChoice.Custom => CustomTracks.Name(CustomTracks.ActiveSlot),
            _ => T("Del Sur"),
        };
}
}
