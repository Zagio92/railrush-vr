using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Circuitos incluidos, definidos en código para no depender de assets en el prototipo.
    /// </summary>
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
            t.displayName = "Circuito del Sur";

            var p = t.pieces;
            // 61 piezas, 16.37 m por vuelta, error de cierre 0.03 mm
            p.Add(TrackPiece.Straight(0.2000f, "Recta de meta"));
            p.Add(TrackPiece.LaneChange(0.3500f, "Cambio de carril"));
            p.Add(TrackPiece.Straight(0.7315f, "Recta de meta"));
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
            p.Add(TrackPiece.Straight(0.6810f, "Recta de meta"));
            return t;
        }
    }
}
