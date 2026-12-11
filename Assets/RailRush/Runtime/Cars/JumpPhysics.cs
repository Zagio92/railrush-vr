using RailRush.Track;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Números de las piezas especiales del creador de pistas: el turbo y el salto.
    /// El salto es tiro parabólico de verdad (g = 9,81 m/s² a escala de la maqueta): el coche despega del labio de la rampa con
    /// su velocidad y su ángulo, y tiene que caer en la rampa de bajada. Si va lento no llega y cae al hueco; si va
    /// demasiado rápido se pasa de la rampa y el golpe lo saca de la ranura. Con el turbo justo antes es fácil pasarse.
    /// </summary>
    public static class JumpPhysics
    {
        /// <summary>Aceleración del turbo con el gatillo a fondo (m/s²).</summary>
        public const float TurboAccel = 4.5f;
        /// <summary>Velocidad máxima en el turbo, sobre la punta del coche.</summary>
        public const float TurboTopFactor = 1.3f;
        /// <summary>Parte de la velocidad horizontal que se conserva al aterrizar.</summary>
        public const float LandingKeep = 0.9f;
        /// <summary>Hasta dónde se puede aterrizar pasado el final de la rampa de bajada (m) sin salirse.</summary>
        public const float OvershootMargin = 0.06f;

        /// <summary>Ángulo de despegue (rad) en el labio de la rampa de subida del salto.</summary>
        public static float TakeoffAngle(TrackPath path, float gapStart)
        {
            var f = path.Evaluate(gapStart - 0.002f).forward;
            return Mathf.Atan2(f.y, new Vector2(f.x, f.z).magnitude);
        }

        /// <summary>Alcance (m) a la misma altura con velocidad v y ángulo a.</summary>
        public static float Range(float v, float angle) => v * v * Mathf.Sin(2f * angle) / SlotCarPhysics.Gravity;

        static float SpeedForRange(float range, float angle) =>
            Mathf.Sqrt(Mathf.Max(0f, range) * SlotCarPhysics.Gravity / Mathf.Max(0.01f, Mathf.Sin(2f * angle)));

        /// <summary>Velocidades mínima, ideal (cae en el primer tercio de la rampa de bajada) y máxima para la pieza de salto.</summary>
        public static bool Window(TrackPath path, int pieceIndex, out float min, out float ideal, out float max)
        {
            min = ideal = max = 0f;
            if (!path.TryGetJumpGap(pieceIndex, out float a, out float b)) return false;
            float landing = path.Pieces[pieceIndex].end - b;
            float angle = TakeoffAngle(path, a);
            float gap = b - a;
            min = SpeedForRange(gap + 0.006f, angle);
            ideal = SpeedForRange(gap + landing * 0.35f, angle);
            max = SpeedForRange(gap + landing + OvershootMargin * 0.8f, angle);
            return true;
        }

        /// <summary>
        /// Si hay un salto en los próximos metros desde s (o s está dentro de uno), un punto anterior desde el que, saliendo
        /// parado y a fondo, se llega al labio con la velocidad ideal. Si no, devuelve s.
        /// </summary>
        public static float RecoverBeforeJump(TrackPath path, CarSpec spec, float s, float lookAhead = 2.5f)
        {
            float best = s;
            for (int i = 0; i < path.Pieces.Count; i++)
            {
                var span = path.Pieces[i];
                if (span.piece.type != PieceType.Jump) continue;
                if (!Window(path, i, out _, out float ideal, out _)) continue;
                float lip = span.start + span.Length * TrackPath.JumpGapStart;
                float ahead = path.Wrap(lip - s);
                bool inside = path.Wrap(s - span.start) < span.Length * TrackPath.JumpGapEnd;
                if (!inside && ahead > lookAhead) continue;
                // Algo más de carrerilla que en llano: la rampa de subida frena un poco.
                float runUp = RunUp(spec, ideal) * 1.15f;
                if (inside || ahead < runUp)
                {
                    float candidate = path.Wrap(lip - runUp);
                    float backBest = path.Wrap(s - best), backCand = path.Wrap(s - candidate);
                    if (backCand > backBest && backCand < path.Length * 0.5f) best = candidate;
                }
            }
            return best;
        }

        /// <summary>Metros para pasar de parado a la velocidad v a fondo, en llano.</summary>
        public static float RunUp(CarSpec spec, float v)
        {
            const float dt = 1f / 120f;
            float speed = 0f, d = 0f;
            for (int i = 0; i < 2400 && speed < v; i++)
            {
                speed += SlotCarPhysics.LongitudinalAccel(speed, 1f, spec) * dt;
                d += speed * dt;
            }
            return d + 0.05f;
        }
    }
}
