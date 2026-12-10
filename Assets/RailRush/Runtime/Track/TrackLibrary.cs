using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Circuitos incluidos, definidos en código para no depender de assets en el prototipo.
    /// </summary>
    public static class TrackLibrary
    {
        /// <summary>
        /// "Circuito del Sur": trazado inspirado en Jerez (sentido horario), según la tabla
        /// del documento de diseño. Mide unos 2,7 × 2,6 m y unos 8,4 m por vuelta.
        /// Las longitudes de la recta de meta y de la recta larga están calculadas para que
        /// el circuito cierre exacto; si cambias una curva, recalcula esas dos rectas
        /// (el test TrackPathTests avisa si el circuito deja de cerrar).
        /// </summary>
        public static TrackLayout CircuitoDelSur()
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "CircuitoDelSur";
            t.trackId = "circuito-del-sur";
            t.displayName = "Circuito del Sur";

            const float U = 0.175f;          // recta corta estándar
            const float meta = 1.9666f;      // recta de meta completa
            const float larga = 0.9066f;     // recta larga (con rampa) completa

            var p = t.pieces;
            // Recta de meta: salida, cambio de carril y resto de la recta.
            p.Add(TrackPiece.Straight(2 * U, "Recta de meta"));
            p.Add(TrackPiece.LaneChange(2 * U, "Cambio de carril"));
            p.Add(TrackPiece.Straight(meta - 4 * U, "Recta de meta"));
            // Curva 1: cerrada a derechas.
            p.Add(TrackPiece.Curve(1, -90f, "Curva 1"));
            p.Add(TrackPiece.Straight(U, "Curva 1 salida"));
            // Curvas 2 a 5: radio 2 alternando sentido.
            p.Add(TrackPiece.Curve(2, -45f, "Curva 2"));
            p.Add(TrackPiece.Curve(2, 45f, "Curva 3"));
            p.Add(TrackPiece.Curve(2, -45f, "Curva 4"));
            p.Add(TrackPiece.Curve(2, 45f, "Curva 5"));
            // Recta larga con ligera rampa (sube y baja).
            p.Add(TrackPiece.Straight(larga * 0.5f, "Recta larga", rise: 0.04f));
            p.Add(TrackPiece.Straight(larga * 0.5f, "Recta larga", rise: -0.04f));
            // Curva 6: horquilla, la frenada clave.
            p.Add(TrackPiece.Curve(1, -180f, "Curva 6 (horquilla)"));
            // Curvas 7 y 8: a izquierdas, amplias y peraltadas.
            p.Add(TrackPiece.Curve(3, 45f, "Curva 7", bankDeg: 12f));
            p.Add(TrackPiece.Curve(3, 45f, "Curva 8", bankDeg: 12f));
            // Curvas 9 y 10: enlazadas a derechas.
            p.Add(TrackPiece.Curve(2, -45f, "Curva 9"));
            p.Add(TrackPiece.Curve(2, -45f, "Curva 10"));
            p.Add(TrackPiece.Straight(U, "Curva 10 salida"));
            // Curvas 11 y 12: las más rápidas.
            p.Add(TrackPiece.Curve(4, 45f, "Curva 11"));
            p.Add(TrackPiece.Curve(4, 45f, "Curva 12"));
            // Curva 13: última horquilla antes de meta.
            p.Add(TrackPiece.Curve(2, -180f, "Curva 13"));
            return t;
        }
    }
}
