using System;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>Tipos de pieza de pista. Añadir aquí las futuras (cruce, loop, salto...).</summary>
    public enum PieceType
    {
        Straight,
        Curve,
        LaneChange,
    }

    /// <summary>
    /// Definición de una pieza de pista, como una pieza física de Scalextric.
    /// Es solo datos: la geometría la calcula <see cref="TrackPath"/>.
    /// Convención: ángulos positivos giran a la IZQUIERDA y negativos a la DERECHA,
    /// vistos desde el piloto.
    /// </summary>
    [Serializable]
    public struct TrackPiece
    {
        public PieceType type;

        [Tooltip("Longitud en metros (rectas y cambio de carril).")]
        public float length;

        [Tooltip("Radio de curva 1 a 4 (ver TrackLayout.curveRadii).")]
        [Range(1, 4)] public int radiusIndex;

        [Tooltip("Radio libre en metros. Si es mayor que 0 se usa en lugar de radiusIndex (circuitos calcados de trazados reales).")]
        public float radius;

        [Tooltip("Ángulo de la curva en grados. Positivo = izquierda, negativo = derecha.")]
        public float angleDeg;

        [Tooltip("Peralte en grados (solo curvas). Suma agarre.")]
        public float bankDeg;

        [Tooltip("Cambio de altura en metros a lo largo de la pieza (rampas).")]
        public float rise;

        [Tooltip("Nombre del tramo, para depurar y para el HUD.")]
        public string label;

        public static TrackPiece Straight(float length, string label = null, float rise = 0f) =>
            new TrackPiece { type = PieceType.Straight, length = length, label = label, rise = rise };

        public static TrackPiece Curve(int radiusIndex, float angleDeg, string label = null, float bankDeg = 0f) =>
            new TrackPiece { type = PieceType.Curve, radiusIndex = radiusIndex, angleDeg = angleDeg, label = label, bankDeg = bankDeg };

        /// <summary>Curva con radio libre (metros), para calcar trazados reales.</summary>
        public static TrackPiece Arc(float radius, float angleDeg, string label = null, float bankDeg = 0f, float rise = 0f) =>
            new TrackPiece { type = PieceType.Curve, radius = radius, radiusIndex = 1, angleDeg = angleDeg, label = label, bankDeg = bankDeg, rise = rise };

        public static TrackPiece LaneChange(float length, string label = null) =>
            new TrackPiece { type = PieceType.LaneChange, length = length, label = label };

        public bool IsCurve => type == PieceType.Curve;
    }
}
