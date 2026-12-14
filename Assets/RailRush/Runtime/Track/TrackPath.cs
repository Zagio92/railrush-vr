using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Geometría calculada de un circuito: la línea central muestreada a lo largo de su
    /// distancia "s" (metros), en el espacio local de la pista (Y arriba, origen en la salida).
    /// Todo lo demás (coches, IA, malla, tiempos) se apoya en esta clase.
    /// No depende de escenas ni de componentes, así que se puede probar en tests de editor.
    /// </summary>
    public sealed class TrackPath
    {
        public struct Sample
        {
            public float s;
            public Vector3 position;   // centro de la pista, a nivel de la superficie
            public Vector3 forward;
            public Vector3 up;
            public Vector3 right;
            /// <summary>Curvatura con signo de la línea central (1/radio). Positiva = gira a la izquierda.</summary>
            public float curvature;
            public float bankDeg;
            /// <summary>Curvatura vertical (1/m): positiva si la pista se curva hacia su "arriba" (rizo, fondo de un valle).</summary>
            public float verticalCurvature;
            /// <summary>Separación extra entre los carriles exteriores (m) y su segunda derivada (1/m) en este punto.</summary>
            public float laneSplit, laneSplitCurv;
            public int pieceIndex;
        }

        public struct PieceSpan
        {
            public int index;
            public TrackPiece piece;
            public float start;
            public float end;
            public float Length => end - start;
        }

        /// <summary>Altura de la superficie sobre la base de la pista (grosor de las piezas).</summary>
        public const float SurfaceHeight = 0.012f;

        public TrackLayout Layout { get; }
        public float Length { get; }
        public IReadOnlyList<PieceSpan> Pieces => pieces;
        public IReadOnlyList<Sample> Samples => samples;
        /// <summary>Distancia entre el final y el principio antes de corregir (debería ser ~0).</summary>
        public float ClosureError { get; }
        /// <summary>Diferencia de rumbo al cerrar, en grados (debería ser múltiplo de 360).</summary>
        public float ClosureHeadingDeg { get; }
        public Bounds LocalBounds { get; }
        /// <summary>Mayor separación extra entre carriles del circuito (rally), en metros.</summary>
        public float MaxLaneSplit { get; }

        readonly List<PieceSpan> pieces = new List<PieceSpan>();
        readonly List<Sample> samples = new List<Sample>();
        readonly float step;

        // Estado de inicio de cada pieza, para la evaluación analítica.
        readonly List<Vector3> pieceStartPos = new List<Vector3>();
        readonly List<float> pieceStartYaw = new List<float>();
        readonly List<float> pieceStartHeight = new List<float>();
        Vector3 closureCorrection;

        /// <summary>Circuito cerrado (lo normal) o tramo abierto (el creador de pistas mientras se monta).</summary>
        public bool Closed { get; }

        /// <param name="closed">
        /// false = tramo abierto (creador de pistas): no se reparte el error de cierre ni se enlaza la pendiente del final
        /// con la del principio.
        /// </param>
        public TrackPath(TrackLayout layout, float sampleStep = 0.01f, bool closed = true)
        {
            Closed = closed;
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            if (layout.pieces == null || layout.pieces.Count == 0)
                throw new ArgumentException("El circuito no tiene piezas", nameof(layout));

            // 1) Recorrer las piezas acumulando posición y rumbo (yaw en grados, + = derecha).
            Vector3 pos = Vector3.zero;
            float yaw = 0f;
            float height = 0f;
            float s = 0f;
            for (int i = 0; i < layout.pieces.Count; i++)
            {
                var piece = layout.pieces[i];
                float len = PieceLength(piece);
                pieces.Add(new PieceSpan { index = i, piece = piece, start = s, end = s + len });
                pieceStartPos.Add(pos);
                pieceStartYaw.Add(yaw);
                pieceStartHeight.Add(height);
                EvaluatePiece(i, len, out pos, out yaw);
                height += piece.rise;
                s += len;
            }
            Length = s;

            // Pendiente en cada unión de piezas (Hermite monótono): las rampas de varias piezas
            // quedan suaves y una pieza que sube junto a una llana empieza con pendiente cero.
            int np_ = pieces.Count;
            jointSlope = new float[np_ + 1];
            for (int i = 0; i <= np_; i++)
            {
                float gPrev = !closed && i == 0 ? 0f : PieceGrade((i - 1 + np_) % np_);
                float gNext = !closed && i == np_ ? 0f : PieceGrade(i % np_);
                jointSlope[i] = gPrev * gNext <= 0f ? 0f : 2f * gPrev * gNext / (gPrev + gNext);
            }

            Vector3 closure = pos - Vector3.zero;
            ClosureError = new Vector2(closure.x, closure.z).magnitude;
            ClosureHeadingDeg = Mathf.DeltaAngle(0f, yaw);
            // Si el circuito no cierra exacto (redondeos), repartimos el error a lo largo de la vuelta.
            closureCorrection = closed ? -new Vector3(closure.x, 0f, closure.z) : Vector3.zero;

            // 2) Muestrear a paso fijo.
            int n = Mathf.Max(8, Mathf.CeilToInt(Length / sampleStep));
            step = Length / n;
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int k = 0; k <= n; k++)
            {
                var smp = ComputeSample(Mathf.Min(k * step, Length));
                samples.Add(smp);
                min = Vector3.Min(min, smp.position);
                max = Vector3.Max(max, smp.position);
                MaxLaneSplit = Mathf.Max(MaxLaneSplit, smp.laneSplit);
            }
            SetupPitLane();
            var b = new Bounds();
            b.SetMinMax(min, max);
            b.Expand(new Vector3(layout.trackWidth + MaxLaneSplit, 0f, layout.trackWidth + MaxLaneSplit));
            // Calle de boxes: solo por su lado y solo donde está (no ensancha todo el circuito).
            if (HasPitLane)
            {
                float reach = layout.trackWidth * 0.5f + PitRoadWidth;
                foreach (var smp in samples)
                    if (pieces[smp.pieceIndex].piece.IsPit) b.Encapsulate(smp.position + smp.right * PitSide * reach);
            }
            LocalBounds = b;
        }

        // ------------------------------------------------------------------ boxes

        /// <summary>El circuito tiene piezas de boxes (entrada, carril de boxes y salida).</summary>
        public bool HasPitLane { get; private set; }
        /// <summary>Lado del carril de boxes: +1 derecha, −1 izquierda (el que tiene más sitio libre); 0 sin boxes.</summary>
        public float PitSide { get; private set; }
        /// <summary>Desplazamiento lateral del carril de boxes: un carril más allá del carril exterior de ese lado.</summary>
        public float PitLaneOffset => PitSide * ((Layout.LaneCount - 1) * 0.5f * Layout.laneSpacing + Layout.laneSpacing);
        /// <summary>Carril al que se vuelve al salir de boxes (el exterior del lado de los boxes).</summary>
        public int PitReturnLane => PitSide > 0f ? Layout.LaneCount - 1 : 0;
        /// <summary>Ancho extra del tablero en las piezas de boxes, por el lado de los boxes (calle de un carril).</summary>
        public float PitRoadWidth => Layout.laneSpacing;
        /// <summary>Punto de la vuelta en el centro del carril de boxes (donde se para a repostar).</summary>
        public float PitStopS { get; private set; }
        /// <summary>Largo total de las piezas de carril de boxes (sin entrada ni salida).</summary>
        public float PitLaneLength { get; private set; }

        /// <summary>¿Es de boxes (entrada, carril o salida) la pieza en el punto s?</summary>
        public bool IsPitAt(float s) => HasPitLane && pieces[PieceIndexAt(s)].piece.IsPit;

        /// <summary>Distancia por delante desde s hasta el principio de la siguiente entrada a boxes (o −1 si no hay).</summary>
        public float DistanceToPitEntry(float s)
        {
            float best = -1f;
            foreach (var span in pieces)
            {
                if (span.piece.type != PieceType.PitEntry) continue;
                float d = Wrap(span.start - s);
                if (best < 0f || d < best) best = d;
            }
            return best;
        }

        void SetupPitLane()
        {
            HasPitLane = false;
            foreach (var span in pieces) if (span.piece.IsPit) HasPitLane = true;
            if (!HasPitLane) return;

            // Centro del carril de boxes: tras la entrada, las piezas de carril seguidas (pueden pasar por la meta).
            int entry = pieces.FindIndex(x => x.piece.type == PieceType.PitEntry);
            int first = entry >= 0 ? (entry + 1) % pieces.Count : pieces.FindIndex(x => x.piece.type == PieceType.PitLane);
            float total = 0f;
            for (int k = 0; k < pieces.Count; k++)
            {
                var span = pieces[(first + k) % pieces.Count];
                if (span.piece.type != PieceType.PitLane) break;
                total += span.Length;
            }
            PitLaneLength = total;
            PitStopS = first >= 0 ? Wrap(pieces[first].start + total * 0.5f) : 0f;

            // Lado: el que deja más sitio libre hasta otros tramos del circuito (que no choque la calle de boxes).
            float clearR = PitClearance(+1f), clearL = PitClearance(-1f);
            PitSide = clearR >= clearL ? 1f : -1f;
        }

        /// <summary>Menor distancia (en planta) del borde exterior de la calle de boxes a otro tramo de la pista.</summary>
        public float PitClearance(float side)
        {
            float best = float.MaxValue;
            float reach = Layout.trackWidth * 0.5f + Layout.laneSpacing + 0.04f;
            for (int i = 0; i < samples.Count; i += 2)
            {
                var a = samples[i];
                if (!pieces[a.pieceIndex].piece.IsPit) continue;
                var p = a.position + a.right * side * reach;
                for (int j = 0; j < samples.Count; j += 3)
                {
                    var o = samples[j];
                    float ds = Mathf.Abs(o.s - a.s);
                    if (Mathf.Min(ds, Length - ds) < 0.6f) continue;
                    float d = new Vector2(p.x - o.position.x, p.z - o.position.z).magnitude - HalfWidth(o);
                    if (d < best) best = d;
                }
            }
            return best;
        }

        public float PieceLength(TrackPiece piece)
        {
            switch (piece.type)
            {
                case PieceType.Curve:
                    return Layout.RadiusOf(piece) * Mathf.Abs(piece.angleDeg) * Mathf.Deg2Rad;
                case PieceType.Loop:
                {
                    // Longitud de la hélice (vuelta completa más el desplazamiento lateral suave).
                    float len = 0f;
                    Vector3 prev = LoopOffset(piece, 0f);
                    for (int k = 1; k <= 128; k++)
                    {
                        var p = LoopOffset(piece, k / 128f);
                        len += Vector3.Distance(prev, p);
                        prev = p;
                    }
                    return len;
                }
                default:
                    return Mathf.Max(0.001f, piece.length);
            }
        }

        static Vector3 Forward(float yawDeg) => Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
        static Vector3 Right(float yawDeg) => Quaternion.Euler(0f, yawDeg, 0f) * Vector3.right;

        /// <summary>
        /// Posición dentro de un rizo en u = 0..1, en ejes de la pieza: x = derecha, y = arriba, z = delante.
        /// Da una vuelta vertical completa mientras se desplaza de lado (con entrada y salida suaves).
        /// </summary>
        public static Vector3 LoopOffset(TrackPiece piece, float u)
        {
            float r = Mathf.Max(0.05f, piece.radius);
            float th = u * 2f * Mathf.PI;
            return new Vector3(piece.shift * Smooth(u), r * (1f - Mathf.Cos(th)), r * Mathf.Sin(th));
        }

        /// <summary>Posición plana (XZ) y rumbo tras recorrer t metros de la pieza i.</summary>
        void EvaluatePiece(int i, float t, out Vector3 pos, out float yaw)
        {
            var piece = Layout.pieces[i];
            Vector3 p0 = pieceStartPos[i];
            float yaw0 = pieceStartYaw[i];
            if (piece.type == PieceType.Curve)
            {
                float r = Layout.RadiusOf(piece);
                float side = Mathf.Sign(piece.angleDeg); // +1 izquierda, -1 derecha
                float thetaDeg = t / r * Mathf.Rad2Deg;
                Vector3 center = p0 - side * r * Right(yaw0);
                yaw = yaw0 - side * thetaDeg;
                pos = center + side * r * Right(yaw);
            }
            else if (piece.type == PieceType.Loop)
            {
                // En planta, el rizo solo avanza y vuelve (y se desplaza de lado); la altura va en ComputeSample.
                var o = LoopOffset(piece, pieces[i].Length > 0f ? Mathf.Clamp01(t / pieces[i].Length) : 0f);
                yaw = yaw0;
                pos = p0 + Right(yaw0) * o.x + Forward(yaw0) * o.z;
            }
            else
            {
                yaw = yaw0;
                pos = p0 + Forward(yaw0) * t;
            }
        }

        float[] jointSlope;

        float PieceGrade(int i) => pieces[i].Length > 0f ? pieces[i].piece.rise / pieces[i].Length : 0f;

        /// <summary>Altura (sobre la superficie) y pendiente dentro de la pieza i, en u = 0..1.</summary>
        void HeightAt(int i, float u, out float h, out float slope)
        {
            float L = pieces[i].Length;
            float h0 = pieceStartHeight[i], h1 = h0 + pieces[i].piece.rise;
            float m0 = jointSlope[i] * L, m1 = jointSlope[i + 1] * L;
            float u2 = u * u, u3 = u2 * u;
            h = (2f * u3 - 3f * u2 + 1f) * h0 + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * h1 + (u3 - u2) * m1;
            float dh = (6f * u2 - 6f * u) * h0 + (3f * u2 - 4f * u + 1f) * m0 + (-6f * u2 + 6f * u) * h1 + (3f * u2 - 2f * u) * m1;
            slope = L > 0f ? dh / L : 0f;
            var piece = pieces[i].piece;
            if (piece.type == PieceType.Jump && piece.jumpHeight > 0f && L > 0f)
            {
                // Salto: joroba sin(πu)² (pendiente cero en los extremos); el centro es el hueco (ver JumpGapStart).
                float sn = Mathf.Sin(Mathf.PI * u);
                h += piece.jumpHeight * sn * sn;
                slope += piece.jumpHeight * Mathf.PI / L * Mathf.Sin(2f * Mathf.PI * u);
            }
        }

        /// <summary>Altura del suelo bajo el punto (x, z): la mesa (0) o el terreno del escenario si el circuito lo tiene.</summary>
        public float GroundAt(Vector3 p) => Layout.ground != null ? Layout.ground(p.x, p.z) : 0f;

        /// <summary>Hasta dónde bajan los laterales macizos de la pista: la mesa, o un poco por debajo del terreno.</summary>
        public float BaseAt(Vector3 p) => Layout.ground != null ? Layout.ground(p.x, p.z) - 0.004f : 0f;

        /// <summary>Hueco entre la base de la pista y el suelo de debajo (más de 3 cm = tablero con pilares).</summary>
        public float Clearance(Sample smp) => smp.position.y - SurfaceHeight - GroundAt(smp.position);

        /// <summary>Altura de la pista sobre la mesa en la distancia s (para pilares y decorado).</summary>
        public float HeightAtS(float s)
        {
            s = Wrap(s);
            int i = PieceIndexAt(s);
            float u = pieces[i].Length > 0f ? Mathf.Clamp01((s - pieces[i].start) / pieces[i].Length) : 0f;
            HeightAt(i, u, out float h, out _);
            return h;
        }

        /// <summary>Fracción de la pieza de salto donde acaba la rampa de subida y empieza el hueco.</summary>
        public const float JumpGapStart = 0.35f;
        /// <summary>Fracción de la pieza de salto donde acaba el hueco y empieza la rampa de bajada.</summary>
        public const float JumpGapEnd = 0.65f;

        /// <summary>Hueco del salto de la pieza i (distancias s del principio y del final del hueco). false si no es un salto.</summary>
        public bool TryGetJumpGap(int pieceIndex, out float gapStart, out float gapEnd)
        {
            gapStart = gapEnd = 0f;
            if (pieceIndex < 0 || pieceIndex >= pieces.Count) return false;
            var span = pieces[pieceIndex];
            if (span.piece.type != PieceType.Jump) return false;
            gapStart = span.start + span.Length * JumpGapStart;
            gapEnd = span.start + span.Length * JumpGapEnd;
            return true;
        }

        /// <summary>¿Cae la distancia s en el hueco de un salto (donde no hay pista)?</summary>
        public bool InJumpGap(float s)
        {
            s = Wrap(s);
            return TryGetJumpGap(PieceIndexAt(s), out float a, out float b) && s > a && s < b;
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
        static float SmoothDeriv(float x) => 6f * x * (1f - x);

        /// <summary>Parte de la pieza (desde su principio) en la que los carriles pasan a la separación de la pieza.</summary>
        public const float SplitTransition = 0.6f;

        Sample ComputeSample(float s)
        {
            var smp = ComputeSampleBase(s);
            // Separación de carriles: de la de la pieza anterior a la de ésta, con suavidad (sin saltos de curvatura).
            int i = smp.pieceIndex;
            var span = pieces[i];
            float prev = pieces[(i - 1 + pieces.Count) % pieces.Count].piece.laneSplit;
            float target = span.piece.laneSplit;
            float L = Mathf.Max(1e-4f, span.Length * SplitTransition);
            float x = Mathf.Clamp01((s - span.start) / L);
            // Rampa "smootherstep": su segunda derivada también empieza y acaba en cero.
            float x3 = x * x * x;
            float f = x3 * (x * (6f * x - 15f) + 10f);
            float f2 = (60f * x - 180f * x * x + 120f * x3) / (L * L);
            smp.laneSplit = prev + (target - prev) * f;
            smp.laneSplitCurv = x > 0f && x < 1f ? (target - prev) * f2 : 0f;
            return smp;
        }

        Sample ComputeSampleBase(float s)
        {
            int i = PieceIndexAt(s);
            var span = pieces[i];
            var piece = span.piece;
            float t = Mathf.Clamp(s - span.start, 0f, span.Length);
            float u = span.Length > 0f ? t / span.Length : 0f;

            EvaluatePiece(i, t, out Vector3 flat, out float yaw);
            flat += closureCorrection * (s / Length);

            HeightAt(i, u, out float h, out float slope);

            if (piece.type == PieceType.Loop)
                return LoopSample(s, i, piece, u, flat, yaw, h);

            Vector3 fwdFlat = Forward(yaw);
            Vector3 fwd = (fwdFlat + Vector3.up * slope).normalized;
            Vector3 rightFlat = Right(yaw);

            float curvature = 0f;
            float bank = 0f;
            if (piece.type == PieceType.Curve)
            {
                float side = Mathf.Sign(piece.angleDeg);
                curvature = side / Layout.RadiusOf(piece);
                // El peralte entra y sale suavemente en el primer y último 20 % de la curva.
                float w = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.2f);
                bank = piece.bankDeg * Smooth(w);
            }

            // Arriba perpendicular a la pendiente; el peralte levanta el lado exterior.
            Vector3 up = Vector3.Cross(fwd, rightFlat).normalized;
            float roll = Mathf.Sign(curvature) * bank;
            Quaternion rollQ = Quaternion.AngleAxis(roll, fwd);
            up = rollQ * up;
            Vector3 right = Vector3.Cross(up, fwd).normalized;

            return new Sample
            {
                s = s,
                position = new Vector3(flat.x, SurfaceHeight + h, flat.z),
                forward = fwd,
                up = up,
                right = right,
                curvature = curvature,
                bankDeg = bank,
                pieceIndex = i,
            };
        }

        Sample LoopSample(float s, int i, TrackPiece piece, float u, Vector3 flat, float yaw, float h)
        {
            // Dirección: derivada numérica de la hélice, pasada a ejes del mundo de la pista.
            const float du = 1e-3f;
            var a = LoopOffset(piece, Mathf.Clamp01(u - du));
            var c = LoopOffset(piece, Mathf.Clamp01(u + du));
            var o = LoopOffset(piece, u);
            Vector3 F = Forward(yaw), R = Right(yaw);
            Vector3 d = c - a;
            Vector3 fwd = (R * d.x + Vector3.up * d.y + F * d.z).normalized;
            // La derecha es siempre la del rizo (sin girar sobre sí misma); arriba apunta al centro del rizo.
            Vector3 right = (R - fwd * Vector3.Dot(fwd, R)).normalized;
            Vector3 up = Vector3.Cross(fwd, right).normalized;
            right = Vector3.Cross(up, fwd).normalized;
            return new Sample
            {
                s = s,
                position = new Vector3(flat.x, SurfaceHeight + h + o.y, flat.z),
                forward = fwd,
                up = up,
                right = right,
                curvature = 0f,
                bankDeg = 0f,
                verticalCurvature = 1f / Mathf.Max(0.05f, piece.radius),
                pieceIndex = i,
            };
        }

        /// <summary>Normaliza una distancia al rango [0, Length).</summary>
        public float Wrap(float s)
        {
            s %= Length;
            if (s < 0f) s += Length;
            return s;
        }

        public int PieceIndexAt(float s)
        {
            s = Mathf.Clamp(s, 0f, Length);
            // Búsqueda binaria sobre los tramos.
            int lo = 0, hi = pieces.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (pieces[mid].start <= s) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>Muestra interpolada en la distancia s (se normaliza a la vuelta).</summary>
        public Sample Evaluate(float s)
        {
            s = Wrap(s);
            float f = s / step;
            int i = Mathf.Clamp((int)f, 0, samples.Count - 2);
            float t = f - i;
            var a = samples[i];
            var b = samples[i + 1];
            return new Sample
            {
                s = s,
                position = Vector3.Lerp(a.position, b.position, t),
                forward = Vector3.Slerp(a.forward, b.forward, t).normalized,
                up = Vector3.Slerp(a.up, b.up, t).normalized,
                right = Vector3.Slerp(a.right, b.right, t).normalized,
                curvature = t < 0.5f ? a.curvature : b.curvature,
                bankDeg = Mathf.Lerp(a.bankDeg, b.bankDeg, t),
                verticalCurvature = t < 0.5f ? a.verticalCurvature : b.verticalCurvature,
                laneSplit = Mathf.Lerp(a.laneSplit, b.laneSplit, t),
                laneSplitCurv = Mathf.Lerp(a.laneSplitCurv, b.laneSplitCurv, t),
                pieceIndex = t < 0.5f ? a.pieceIndex : b.pieceIndex,
            };
        }

        /// <summary>Posición en un carril desplazado lateralmente (positivo = derecha).</summary>
        public Vector3 PositionAt(float s, float lateralOffset, float heightOffset = 0f)
        {
            var smp = Evaluate(s);
            return smp.position + smp.right * lateralOffset + smp.up * heightOffset;
        }

        /// <summary>
        /// Curvatura efectiva de un carril desplazado. Un carril exterior tiene un radio mayor
        /// (curvatura menor) que el interior.
        /// </summary>
        /// <summary>Ancho entre los carriles exteriores sin separación extra (m).</summary>
        float LaneSpan => Layout.laneSpacing * (Layout.LaneCount - 1);

        /// <summary>
        /// Desplazamiento lateral real (m, + = derecha) de un carril cuyo desplazamiento nominal es baseOffset
        /// (<see cref="TrackLayout.LaneOffset"/>), teniendo en cuenta la separación de carriles del rally.
        /// </summary>
        public float LaneLateral(Sample smp, float baseOffset) =>
            smp.laneSplit == 0f ? baseOffset : baseOffset * (1f + smp.laneSplit / Mathf.Max(1e-4f, LaneSpan));

        /// <summary>Curvatura (+ = izquierda) del carril, incluida la ese que hace al separarse o juntarse.</summary>
        public float LaneK(Sample smp, float baseOffset)
        {
            float k = LaneCurvature(smp.curvature, LaneLateral(smp, baseOffset));
            if (smp.laneSplitCurv != 0f) k -= baseOffset / Mathf.Max(1e-4f, LaneSpan) * smp.laneSplitCurv;
            return k;
        }

        /// <summary>Cuánto avanza la línea central cuando un coche recorre laneDistance por su carril.</summary>
        public float CenterDistance(float laneDistance, Sample smp, float baseOffset) =>
            CenterDistanceFromLane(laneDistance, smp.curvature, LaneLateral(smp, baseOffset));

        /// <summary>Media anchura de la pista en este punto (más ancha donde los carriles se separan).</summary>
        public float HalfWidth(Sample smp) => Layout.trackWidth * 0.5f + smp.laneSplit * 0.5f;

        public static float LaneCurvature(float centerCurvature, float lateralOffset)
        {
            float denom = 1f + lateralOffset * centerCurvature;
            return denom > 0.05f ? centerCurvature / denom : centerCurvature / 0.05f;
        }

        /// <summary>
        /// Cuánto avanza la línea central cuando un coche recorre "laneDistance" metros por su carril.
        /// </summary>
        public static float CenterDistanceFromLane(float laneDistance, float centerCurvature, float lateralOffset)
        {
            float denom = 1f + lateralOffset * centerCurvature;
            return laneDistance / Mathf.Max(0.05f, denom);
        }
    }
}
