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
        /// <summary>Rizo vertical de 360°: sale en la misma dirección, desplazado de lado para no chocar consigo mismo.</summary>
        Loop,
        /// <summary>Cruce a nivel: recta corta que se cruza con otra pieza Crossing del mismo circuito (el ocho).</summary>
        Crossing,
        /// <summary>Salto: rampa de subida, hueco sin pista y rampa de bajada. Hay que llegar con la velocidad justa.</summary>
        Jump,
        /// <summary>
        /// Entrada a boxes: recta en la que, con el cambio de carril pulsado (y los boxes abiertos), el coche pasa de su
        /// carril al carril de boxes, un carril único paralelo a la pista por el lado de fuera.
        /// </summary>
        PitEntry,
        /// <summary>Recta con el carril de boxes al lado (donde se para a repostar).</summary>
        PitLane,
        /// <summary>Salida de boxes: el carril de boxes vuelve al carril exterior de la pista.</summary>
        PitExit,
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

        [Tooltip("Rizo: desplazamiento lateral a la salida en metros (positivo = derecha).")]
        public float shift;

        [Tooltip("Separación extra entre los carriles en esta pieza (m). Rally: cada carril con su trazada. Se pasa de la separación de la pieza anterior a ésta en el primer tramo de la pieza.")]
        public float laneSplit;

        [Tooltip("Tramo superdeslizante: superficie lisa con mucho menos agarre (ver Tires.SlickFactor).")]
        public bool slippery;

        [Tooltip("Turbo: con el gatillo apretado empuja el coche por encima de su velocidad punta (ver SlotCar).")]
        public bool boost;

        [Tooltip("Salto: altura del labio de las rampas en metros (hasta 3 cm, para que sean rampas macizas).")]
        public float jumpHeight;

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

        /// <summary>Rizo vertical de radio <paramref name="radius"/> (línea central) que sale desplazado <paramref name="shift"/> metros a la derecha.</summary>
        public static TrackPiece Loop(float radius, float shift, string label = null) =>
            new TrackPiece { type = PieceType.Loop, radius = radius, shift = shift, label = label };

        /// <summary>Cruce a nivel de largo <paramref name="length"/> (normalmente el ancho de la pista, para que sea cuadrado).</summary>
        public static TrackPiece Crossing(float length, string label = null) =>
            new TrackPiece { type = PieceType.Crossing, length = length, label = label };

        /// <summary>
        /// Salto de largo <paramref name="length"/>: sube hasta <paramref name="height"/> en el primer 35 %, hueco en el 30 % central
        /// y baja en el último 35 % (ver <see cref="TrackPath.JumpGapStart"/>).
        /// </summary>
        public static TrackPiece Jump(float length, float height, string label = null) =>
            new TrackPiece { type = PieceType.Jump, length = length, jumpHeight = height, label = label };

        /// <summary>Entrada a boxes (recta de <paramref name="length"/> m): ver <see cref="PieceType.PitEntry"/>.</summary>
        public static TrackPiece PitEntry(float length, string label = null) =>
            new TrackPiece { type = PieceType.PitEntry, length = length, label = label };

        /// <summary>Recta con carril de boxes paralelo.</summary>
        public static TrackPiece PitLane(float length, string label = null) =>
            new TrackPiece { type = PieceType.PitLane, length = length, label = label };

        /// <summary>Salida de boxes (recta de <paramref name="length"/> m).</summary>
        public static TrackPiece PitExit(float length, string label = null) =>
            new TrackPiece { type = PieceType.PitExit, length = length, label = label };

        /// <summary>Pieza del complejo de boxes (entrada, carril o salida): todas son rectas con el carril de boxes al lado.</summary>
        public bool IsPit => type == PieceType.PitEntry || type == PieceType.PitLane || type == PieceType.PitExit;

        /// <summary>Copia con turbo (ver <see cref="boost"/>).</summary>
        public TrackPiece Boost() { var p = this; p.boost = true; return p; }

        public bool IsCurve => type == PieceType.Curve;

        /// <summary>Copia superdeslizante.</summary>
        public TrackPiece Slick() { var p = this; p.slippery = true; return p; }

        /// <summary>Copia con otra separación entre carriles (ver <see cref="laneSplit"/>).</summary>
        public TrackPiece WithSplit(float split) { var p = this; p.laneSplit = split; return p; }

        /// <summary>Copia con otro desnivel (ver <see cref="rise"/>).</summary>
        public TrackPiece WithRise(float r) { var p = this; p.rise = r; return p; }
    }
}
