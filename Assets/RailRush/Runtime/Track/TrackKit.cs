using System.Collections.Generic;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Track
{
    /// <summary>
    /// Piezas del creador de pistas (valores fijos: se guardan en las pistas de los jugadores; no cambiar ni reutilizar).
    /// Inspiradas en el catálogo de una maqueta de slot, con nombres propios.
    /// </summary>
    public enum KitPiece
    {
        Recta = 0,
        MediaRecta = 1,
        RectaCorta = 2,
        CurvaCerrada = 10,
        CurvaNormal = 11,
        CurvaAbierta = 12,
        CurvaAmplia = 13,
        CambioCarril = 20,
        Cruce = 21,
        CurvaPeraltada = 30,
        CurvaDeslizante = 31,
        RampaSubida = 32,
        RampaBajada = 33,
        Turbo = 40,
        Salto = 41,
        Rizo = 42,
        DobleRizo = 43,
    }

    /// <summary>Grupos de piezas en el menú Crear.</summary>
    public enum KitGroup { Basicas, Tecnicas, Especiales }

    /// <summary>
    /// Catálogo del creador de pistas: qué piezas reales (<see cref="TrackPiece"/>) da cada pieza del kit, su nombre y su
    /// descripción. Las curvas y el rizo tienen sentido (izquierda o derecha); el resto no.
    /// Medidas: recta de 35 cm (y media y cuarto), curvas de los radios 1-4 del circuito, desniveles de 3 cm.
    /// </summary>
    public static class TrackKit
    {
        public const float Straight = 0.35f;
        public const float Rise = 0.03f;
        public const float JumpLength = 0.5f;
        public const float JumpHeight = 0.028f;
        public const float LoopRadius = 0.18f;   // 36 cm de alto: con 26 cm el coche (rígido) asomaba por fuera de la curva
        /// <summary>Desplazamiento lateral de cada rizo (como en el Circuito del Rizo: 8 cm de hueco entre tramos).</summary>
        public const float LoopShift = 0.24f;

        public static readonly KitPiece[] All =
        {
            KitPiece.Recta, KitPiece.MediaRecta, KitPiece.RectaCorta,
            KitPiece.CurvaCerrada, KitPiece.CurvaNormal, KitPiece.CurvaAbierta, KitPiece.CurvaAmplia,
            KitPiece.CambioCarril, KitPiece.Cruce,
            KitPiece.CurvaPeraltada, KitPiece.CurvaDeslizante, KitPiece.RampaSubida, KitPiece.RampaBajada,
            KitPiece.Turbo, KitPiece.Salto, KitPiece.Rizo, KitPiece.DobleRizo,
        };

        public static KitGroup Group(KitPiece k) => k switch
        {
            KitPiece.Turbo or KitPiece.Salto or KitPiece.Rizo or KitPiece.DobleRizo => KitGroup.Especiales,
            KitPiece.CurvaPeraltada or KitPiece.CurvaDeslizante or KitPiece.RampaSubida or KitPiece.RampaBajada
                or KitPiece.CambioCarril or KitPiece.Cruce => KitGroup.Tecnicas,
            _ => KitGroup.Basicas,
        };

        /// <summary>¿Tiene sentido izquierda/derecha?</summary>
        public static bool Turns(KitPiece k) => k switch
        {
            KitPiece.CurvaCerrada or KitPiece.CurvaNormal or KitPiece.CurvaAbierta or KitPiece.CurvaAmplia
                or KitPiece.CurvaPeraltada or KitPiece.CurvaDeslizante or KitPiece.Rizo or KitPiece.DobleRizo => true,
            _ => false,
        };

        public static string Name(KitPiece k) => k switch
        {
            KitPiece.Recta => T("Recta"),
            KitPiece.MediaRecta => T("Media recta"),
            KitPiece.RectaCorta => T("Recta corta"),
            KitPiece.CurvaCerrada => T("Curva cerrada"),
            KitPiece.CurvaNormal => T("Curva normal"),
            KitPiece.CurvaAbierta => T("Curva abierta"),
            KitPiece.CurvaAmplia => T("Curva amplia"),
            KitPiece.CambioCarril => T("Cambio de carril"),
            KitPiece.Cruce => T("Cruce"),
            KitPiece.CurvaPeraltada => T("Curva peraltada"),
            KitPiece.CurvaDeslizante => T("Superdeslizante"),
            KitPiece.RampaSubida => T("Rampa de subida"),
            KitPiece.RampaBajada => T("Rampa de bajada"),
            KitPiece.Turbo => T("Turbo"),
            KitPiece.Salto => T("Salto"),
            KitPiece.Rizo => T("Rizo"),
            KitPiece.DobleRizo => T("Doble rizo"),
            _ => k.ToString(),
        };

        public static string Description(KitPiece k) => k switch
        {
            KitPiece.Recta => T("35 cm. La pieza de siempre."),
            KitPiece.MediaRecta => T("17,5 cm, para ajustar."),
            KitPiece.RectaCorta => T("8,75 cm, para afinar el cierre."),
            KitPiece.CurvaCerrada => T("Radio 1, 45°. La horquilla."),
            KitPiece.CurvaNormal => T("Radio 2, 45°."),
            KitPiece.CurvaAbierta => T("Radio 3, 22,5°. Rápida."),
            KitPiece.CurvaAmplia => T("Radio 4, 22,5°. Casi a fondo."),
            KitPiece.CambioCarril => T("Cambia de carril con B / Y."),
            KitPiece.Cruce => T("Cruce a nivel: se cruza con otro cruce (para hacer un ocho)."),
            KitPiece.CurvaPeraltada => T("Radio 2, 45°, peralte de 15°: se toma más rápido."),
            KitPiece.CurvaDeslizante => T("Radio 2, 45°, superficie lisa con poco agarre."),
            KitPiece.RampaSubida => T("Sube 3 cm. Varias seguidas hacen un puente."),
            KitPiece.RampaBajada => T("Baja 3 cm."),
            KitPiece.Turbo => T("Con el gatillo, pasa de la velocidad punta."),
            KitPiece.Salto => T("Rampa, hueco y rampa. Ni lento ni a tope."),
            KitPiece.Rizo => T("Vuelta vertical de 36 cm. Hay que entrar rápido."),
            KitPiece.DobleRizo => T("Dos rizos seguidos."),
            _ => "",
        };

        /// <summary>Icono del menú (Resources/RailRush/Icons; si no existe se usa uno genérico).</summary>
        public static string Icon(KitPiece k) => k switch
        {
            KitPiece.Recta or KitPiece.MediaRecta or KitPiece.RectaCorta => "pieza_recta",
            KitPiece.CambioCarril => "pieza_cambio",
            KitPiece.Cruce => "pieza_cruce",
            KitPiece.RampaSubida or KitPiece.RampaBajada => "pieza_rampa",
            KitPiece.Turbo => "pieza_turbo",
            KitPiece.Salto => "pieza_salto",
            KitPiece.Rizo or KitPiece.DobleRizo => "pieza_rizo",
            _ => "pieza_curva",
        };

        /// <summary>
        /// Piezas reales de una pieza del kit en una pista de <paramref name="layout"/>.
        /// <paramref name="dir"/>: +1 izquierda, −1 derecha (solo curvas y rizos).
        /// </summary>
        public static void Append(List<TrackPiece> list, KitPiece k, int dir, TrackLayout layout)
        {
            float d = dir >= 0 ? 1f : -1f;
            string label = Name(k);
            // Entrada y salida del rizo separadas el ancho de la pista + 8 cm (con 4 carriles no cabe en 24 cm).
            float shift = Mathf.Max(LoopShift, layout.trackWidth + 0.08f);
            switch (k)
            {
                case KitPiece.Recta: list.Add(TrackPiece.Straight(Straight, label)); break;
                case KitPiece.MediaRecta: list.Add(TrackPiece.Straight(Straight * 0.5f, label)); break;
                case KitPiece.RectaCorta: list.Add(TrackPiece.Straight(Straight * 0.25f, label)); break;
                case KitPiece.CurvaCerrada: list.Add(TrackPiece.Curve(1, 45f * d, label)); break;
                case KitPiece.CurvaNormal: list.Add(TrackPiece.Curve(2, 45f * d, label)); break;
                case KitPiece.CurvaAbierta: list.Add(TrackPiece.Curve(3, 22.5f * d, label)); break;
                case KitPiece.CurvaAmplia: list.Add(TrackPiece.Curve(4, 22.5f * d, label)); break;
                case KitPiece.CambioCarril: list.Add(TrackPiece.LaneChange(Straight, label)); break;
                case KitPiece.Cruce: list.Add(TrackPiece.Crossing(layout.trackWidth, label)); break;
                case KitPiece.CurvaPeraltada: list.Add(TrackPiece.Curve(2, 45f * d, label, 15f)); break;
                case KitPiece.CurvaDeslizante: list.Add(TrackPiece.Curve(2, 45f * d, label).Slick()); break;
                case KitPiece.RampaSubida: list.Add(TrackPiece.Straight(Straight, label, Rise)); break;
                case KitPiece.RampaBajada: list.Add(TrackPiece.Straight(Straight, label, -Rise)); break;
                case KitPiece.Turbo: list.Add(TrackPiece.Straight(Straight, label).Boost()); break;
                case KitPiece.Salto: list.Add(TrackPiece.Jump(JumpLength, JumpHeight, label)); break;
                // El rizo se desplaza hacia el lado elegido (derecha = −1 en dir, + en shift).
                case KitPiece.Rizo: list.Add(TrackPiece.Loop(LoopRadius, -d * shift, label)); break;
                case KitPiece.DobleRizo:
                    list.Add(TrackPiece.Loop(LoopRadius, -d * shift, label));
                    list.Add(TrackPiece.Loop(LoopRadius, -d * shift, label));
                    break;
            }
        }

        /// <summary>Radios de las curvas 1-4 según los carriles (con 4 carriles hacen falta más abiertas).</summary>
        public static float[] Radii(int lanes) => lanes >= 4
            ? new[] { 0.33f, 0.46f, 0.59f, 0.72f }
            : new[] { 0.214f, 0.33f, 0.46f, 0.59f };
    }
}
