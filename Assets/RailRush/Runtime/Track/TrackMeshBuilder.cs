using System.Collections.Generic;
using RailRush.Util;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailRush.Track
{
    /// <summary>
    /// Genera la malla visual de la pista a partir de un <see cref="TrackPath"/>:
    /// asfalto, ranuras, líneas, pianos en las curvas, laterales y línea de meta.
    /// Una sola malla con varios submeshes (uno por material) para pocas draw calls en Quest.
    /// </summary>
    public static class TrackMeshBuilder
    {
        enum Sub { Road, Groove, Line, CurbRed, CurbWhite, Side, Checker, Rail, Slick, Concrete, Boost, Count }

        public const float GrooveHalfWidth = 0.0025f;
        const float LineHalfWidth = 0.002f;
        const float LineInset = 0.008f;
        const float CurbWidth = 0.022f;
        const float CurbStripe = 0.03f;
        /// <summary>Muro bajo de hormigón en las curvas de los tramos elevados (en vez de un piano que quedaría volando).</summary>
        const float ParapetWidth = 0.012f, ParapetHeight = 0.02f;
        const float Lift = 0.0006f; // separa capas para evitar z-fighting
        public const float RailWidth = 0.0030f;  // pletina metálica a cada lado de la ranura
        const float SlotDepth = 0.0060f;  // profundidad de la ranura

        class Builder
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<int>[] tris = new List<int>[(int)Sub.Count];

            public Builder()
            {
                for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();
            }

            public void Quad(Sub sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                // a-b en el borde inicial (izq-der), d-c en el borde final.
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
                var t = tris[(int)sub];
                t.Add(i); t.Add(i + 3); t.Add(i + 1);
                t.Add(i + 1); t.Add(i + 3); t.Add(i + 2);
            }

            /// <summary>Pared vertical (dos caras) a un desplazamiento lateral, desde la superficie hacia abajo.</summary>
            public void Wall(Sub sub, TrackPath path, int from, int to, System.Func<TrackPath.Sample, float> offset, float depth)
            {
                var samples = path.Samples;
                for (int k = from; k < to; k++)
                {
                    var s0 = samples[k];
                    var s1 = samples[k + 1];
                    Vector3 a = s0.position + s0.right * offset(s0);
                    Vector3 c = s1.position + s1.right * offset(s1);
                    Vector3 a2 = a - s0.up * depth;
                    Vector3 c2 = c - s1.up * depth;
                    Quad(sub, a, a2, c2, c, s0.right);
                    Quad(sub, a2, a, c, c2, -s0.right);
                }
            }

            /// <summary>Tira continua entre dos desplazamientos laterales, con normales suaves.</summary>
            public void Strip(Sub sub, TrackPath path, int from, int to, System.Func<TrackPath.Sample, (float l, float r)> offsets, float lift)
            {
                var samples = path.Samples;
                int start = verts.Count;
                int count = 0;
                for (int k = from; k <= to; k++)
                {
                    var smp = samples[k];
                    var (l, r) = offsets(smp);
                    verts.Add(smp.position + smp.right * l + smp.up * lift);
                    verts.Add(smp.position + smp.right * r + smp.up * lift);
                    normals.Add(smp.up); normals.Add(smp.up);
                    count++;
                }
                var t = tris[(int)sub];
                for (int k = 0; k < count - 1; k++)
                {
                    int a = start + k * 2;
                    // Orden de vértices para que la cara mire hacia arriba (Unity: horario visto de frente).
                    t.Add(a); t.Add(a + 2); t.Add(a + 1);
                    t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
                }
            }
        }

        public static Mesh Build(TrackPath path)
        {
            var b = new Builder();
            var layout = path.Layout;
            float half = layout.trackWidth * 0.5f;
            int last = path.Samples.Count - 1;

            // Tramos con cambio de carril o cruce (allí la ranura se dibuja plana, pintada encima).
            // isSlick: tramos superdeslizantes (otra superficie). hideRoad: segundo paso de un cruce, cuyo
            // tablero ya está dibujado por el primero (si no, los dos se pelearían en pantalla).
            var isCross = new bool[last + 1];
            var isSlick = new bool[last + 1];
            var hideRoad = new bool[last + 1];
            // Hueco de los saltos: ahí no hay pista (ni ranuras, ni líneas, ni laterales).
            var isGap = GapMask(path);
            var crossingCenters = new List<Vector3>();
            foreach (var span in path.Pieces)
            {
                int f0 = Mathf.Clamp(Mathf.FloorToInt(span.start / path.Length * last), 0, last);
                int t0 = Mathf.Clamp(Mathf.CeilToInt(span.end / path.Length * last), 0, last);
                if (span.piece.slippery)
                    for (int k = f0; k <= t0; k++) isSlick[k] = true;
                // La entrada y la salida de boxes también llevan ranuras cruzadas pintadas encima.
                if (span.piece.type != PieceType.LaneChange && span.piece.type != PieceType.Crossing
                    && span.piece.type != PieceType.PitEntry && span.piece.type != PieceType.PitExit) continue;
                bool second = false;
                if (span.piece.type == PieceType.Crossing)
                {
                    var c = path.Evaluate((span.start + span.end) * 0.5f).position;
                    foreach (var o in crossingCenters) if ((o - c).sqrMagnitude < 0.03f * 0.03f) second = true;
                    crossingCenters.Add(c);
                }
                for (int k = f0; k <= t0; k++)
                {
                    isCross[k] = true;
                    // Solo el interior: los extremos de la pieza siguen dibujando su tablero.
                    if (second && k > f0 && k < t0) hideRoad[k] = true;
                }
            }
            int nl = layout.LaneCount;
            var lanes = new float[nl];
            for (int i = 0; i < nl; i++) lanes[i] = layout.LaneOffset(i);
            float g = GrooveHalfWidth;
            int runStart = 0;
            for (int k = 1; k <= last; k++)
            {
                bool cut = k == last || isCross[k] != isCross[runStart] || isSlick[k] != isSlick[runStart] || hideRoad[k] != hideRoad[runStart]
                           || isGap[k] != isGap[runStart];
                if (!cut) continue;
                int from = runStart, to = k;
                if (isGap[runStart]) { runStart = k; continue; }
                if (isCross[runStart])
                {
                    // Asfalto entero; las ranuras rectas y cruzadas van pintadas encima.
                    if (!hideRoad[runStart])
                        b.Strip(isSlick[runStart] ? Sub.Slick : Sub.Road, path, from, to, smp => (-path.HalfWidth(smp), path.HalfWidth(smp)), 0f);
                    foreach (float o in lanes)
                        b.Strip(Sub.Groove, path, from, to, smp => (path.LaneLateral(smp, o) - g, path.LaneLateral(smp, o) + g), Lift);
                }
                else
                {
                    // Asfalto con hueco en cada ranura, paredes y fondo: se ve el rail hundido.
                    // Bordes de cada franja de asfalto: borde izquierdo, ranuras, borde derecho (todo según el punto,
                    // porque en el rally los carriles se separan).
                    for (int li = 0; li <= lanes.Length; li++)
                    {
                        int lo = li - 1, hi = li;
                        b.Strip(isSlick[runStart] ? Sub.Slick : Sub.Road, path, from, to, smp => (
                            lo < 0 ? -path.HalfWidth(smp) : path.LaneLateral(smp, lanes[lo]) + g,
                            hi >= lanes.Length ? path.HalfWidth(smp) : path.LaneLateral(smp, lanes[hi]) - g), 0f);
                    }
                    foreach (float o in lanes)
                    {
                        b.Strip(Sub.Groove, path, from, to, smp => (path.LaneLateral(smp, o) - g, path.LaneLateral(smp, o) + g), -SlotDepth);
                        b.Wall(Sub.Groove, path, from, to, smp => path.LaneLateral(smp, o) - g, SlotDepth);
                        b.Wall(Sub.Groove, path, from, to, smp => path.LaneLateral(smp, o) + g, SlotDepth);
                    }
                }
                // Pletinas metálicas a ambos lados de cada ranura.
                foreach (float o in lanes)
                {
                    b.Strip(Sub.Rail, path, from, to, smp => (path.LaneLateral(smp, o) - g - RailWidth, path.LaneLateral(smp, o) - g), Lift);
                    b.Strip(Sub.Rail, path, from, to, smp => (path.LaneLateral(smp, o) + g, path.LaneLateral(smp, o) + g + RailWidth), Lift);
                }
                runStart = k;
            }

            if (path.HasPitLane) BuildPitRoad(b, path, lanes);

            // Líneas de borde: blancas, negras en los superdeslizantes y sin línea en los cruces
            // (cruzarían el asfalto del otro paso).
            var noLine = (bool[])isGap.Clone();
            foreach (var span in path.Pieces)
            {
                if (span.piece.type != PieceType.Crossing) continue;
                int f0 = Mathf.Clamp(Mathf.FloorToInt(span.start / path.Length * last), 0, last);
                int t0 = Mathf.Clamp(Mathf.CeilToInt(span.end / path.Length * last), 0, last);
                for (int k = f0; k < t0; k++) noLine[k] = true;
            }
            int ls = 0;
            for (int k = 1; k <= last; k++)
            {
                if (k != last && noLine[k] == noLine[ls] && isSlick[k] == isSlick[ls]) continue;
                if (!noLine[ls])
                {
                    int f = ls, t = k;
                    b.Strip(isSlick[ls] ? Sub.Checker : Sub.Line, path, f, t, smp => (-path.HalfWidth(smp) + LineInset - LineHalfWidth, -path.HalfWidth(smp) + LineInset + LineHalfWidth), Lift);
                    b.Strip(isSlick[ls] ? Sub.Checker : Sub.Line, path, f, t, smp => (path.HalfWidth(smp) - LineInset - LineHalfWidth, path.HalfWidth(smp) - LineInset + LineHalfWidth), Lift);
                }
                ls = k;
            }

            foreach (var span in path.Pieces)
            {
                int from = Mathf.Clamp(Mathf.FloorToInt(span.start / path.Length * last), 0, last);
                int to = Mathf.Clamp(Mathf.CeilToInt(span.end / path.Length * last), 0, last);

                if (span.piece.type == PieceType.LaneChange)
                {
                    // Ranuras cruzadas: de cada carril al otro.
                    var sp = span;
                    var pairs = new List<(float, float)>();
                    for (int i = 0; i < nl; i++)
                    {
                        int j = layout.CrossLane(i);
                        if (j != i) pairs.Add((lanes[i], lanes[j]));
                    }
                    foreach (var (fa, fb) in pairs)
                        b.Strip(Sub.Groove, path, from, to, smp => CrossOffsets(smp, sp, fa, fb), Lift * 1.5f);
                    // Pletinas de los cruces.
                    foreach (var (fa, fb) in pairs)
                    {
                        b.Strip(Sub.Rail, path, from, to, smp => Shift(CrossOffsets(smp, sp, fa, fb), -GrooveHalfWidth - RailWidth, -GrooveHalfWidth), Lift * 1.2f);
                        b.Strip(Sub.Rail, path, from, to, smp => Shift(CrossOffsets(smp, sp, fa, fb), GrooveHalfWidth, GrooveHalfWidth + RailWidth), Lift * 1.2f);
                    }
                }

                if (span.piece.IsCurve)
                {
                    // Pianos rojos y blancos en el exterior de la curva; en los tramos elevados (puentes), un muro bajo
                    // de hormigón pegado al borde del tablero.
                    float side = Mathf.Sign(span.piece.angleDeg); // exterior: derecha (+1) si gira a la izquierda
                    bool loopPiece = span.piece.type == PieceType.Loop;
                    for (int k = from; k < to; k++)
                    {
                        var s0 = path.Samples[k];
                        var s1 = path.Samples[k + 1];
                        if (!loopPiece && (path.Clearance(s0) > 0.03f || path.Clearance(s1) > 0.03f))
                        {
                            Parapet(b, path, s0, s1, side);
                            continue;
                        }
                        int stripe = Mathf.FloorToInt(s0.s / CurbStripe);
                        var sub = (stripe & 1) == 0 ? Sub.CurbRed : Sub.CurbWhite;
                        float hw = path.HalfWidth(s0);
                        float inner = side * hw, outer = side * (hw + CurbWidth);
                        Vector3 a = s0.position + s0.right * inner;
                        Vector3 bb = s0.position + s0.right * outer + s0.up * 0.002f;
                        Vector3 c = s1.position + s1.right * outer + s1.up * 0.002f;
                        Vector3 d = s1.position + s1.right * inner;
                        if (side > 0) b.Quad(sub, a, bb, c, d, s0.up);
                        else b.Quad(sub, bb, a, d, c, s0.up);
                    }
                }
            }

            // Laterales: de los bordes de la pista hasta la base (la mesa, o el suelo del escenario), para dar volumen y tapar rampas.
            // En los tramos altos (puentes) la pista es un tablero de grosor fijo con su cara inferior,
            // para que por debajo pueda pasar otro tramo; lo sujetan pilares.
            for (int k = 0; k < last; k++)
            {
                var s0 = path.Samples[k];
                var s1 = path.Samples[k + 1];
                if (isGap[k] || isGap[k + 1])
                {
                    // Bordes del hueco de un salto: tapa vertical de la rampa, de la superficie a la mesa.
                    if (!isGap[k]) GapCap(b, path, s0, true);
                    if (!isGap[k + 1]) GapCap(b, path, s1, false);
                    continue;
                }
                // Hasta 3 cm de altura la rampa es maciza; por encima, tablero con pilares.
                // En los rizos la pista es siempre un tablero, con su grosor hacia "abajo" de la propia pista.
                bool loop = path.Pieces[s0.pieceIndex].piece.type == PieceType.Loop
                            || path.Pieces[s1.pieceIndex].piece.type == PieceType.Loop;
                bool deck = loop || (path.Clearance(s0) > 0.03f && path.Clearance(s1) > 0.03f);
                Vector3 Bottom(TrackPath.Sample smp, Vector3 top)
                {
                    if (loop) return top - smp.up * BridgeDeck;
                    return new Vector3(top.x, deck ? smp.position.y - BridgeDeck : path.BaseAt(top), top.z);
                }
                foreach (float side in new[] { -1f, 1f })
                {
                    // Por el lado de los boxes, el tablero es más ancho en sus piezas (calle de boxes).
                    float extra0 = side == path.PitSide && path.Pieces[s0.pieceIndex].piece.IsPit ? path.PitRoadWidth : 0f;
                    float extra1 = side == path.PitSide && path.Pieces[s1.pieceIndex].piece.IsPit ? path.PitRoadWidth : 0f;
                    Vector3 top0 = s0.position + s0.right * side * (path.HalfWidth(s0) + extra0);
                    Vector3 top1 = s1.position + s1.right * side * (path.HalfWidth(s1) + extra1);
                    Vector3 bot0 = Bottom(s0, top0);
                    Vector3 bot1 = Bottom(s1, top1);
                    Vector3 n = s0.right * side;
                    if (side > 0) b.Quad(Sub.Side, top0, bot0, bot1, top1, n);
                    else b.Quad(Sub.Side, bot0, top0, top1, bot1, n);
                }
                if (deck)
                {
                    // Cara inferior del tablero.
                    float h0 = path.HalfWidth(s0), h1 = path.HalfWidth(s1);
                    Vector3 l0 = Bottom(s0, s0.position + s0.right * -h0), r0 = Bottom(s0, s0.position + s0.right * h0);
                    Vector3 l1 = Bottom(s1, s1.position + s1.right * -h1), r1 = Bottom(s1, s1.position + s1.right * h1);
                    b.Quad(Sub.Side, l0, l1, r1, r0, loop ? -s0.up : Vector3.down);
                }
            }

            BuildPillars(b, path, half);
            BuildBoostArrows(b, path, lanes);

            // Línea de meta a cuadros en s = 0.
            {
                var s0 = path.Evaluate(0.0f);
                const int cols = 8, rows = 2;
                float cell = layout.trackWidth / cols;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        var sub = ((r + c) & 1) == 0 ? Sub.Checker : Sub.Line;
                        float l = -half + c * cell, rr = l + cell;
                        float f0 = r * cell, f1 = f0 + cell;
                        Vector3 o = s0.position + s0.up * Lift * 2f;
                        // Los cuadros no tapan las ranuras ni las pletinas.
                        var pieces = new List<(float, float)> { (l, rr) };
                        foreach (float lo in lanes)
                        {
                            float cut0 = lo - GrooveHalfWidth - RailWidth, cut1 = lo + GrooveHalfWidth + RailWidth;
                            var next = new List<(float, float)>();
                            foreach (var (p0, p1) in pieces)
                            {
                                if (p1 <= cut0 || p0 >= cut1) { next.Add((p0, p1)); continue; }
                                if (p0 < cut0) next.Add((p0, cut0));
                                if (p1 > cut1) next.Add((cut1, p1));
                            }
                            pieces = next;
                        }
                        foreach (var (p0, p1) in pieces)
                            b.Quad(sub,
                                o + s0.right * p0 + s0.forward * f0,
                                o + s0.right * p1 + s0.forward * f0,
                                o + s0.right * p1 + s0.forward * f1,
                                o + s0.right * p0 + s0.forward * f1,
                                s0.up);
                    }
            }

            var mesh = new Mesh { name = "Pista_" + layout.trackId, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(b.verts);
            mesh.SetNormals(b.normals);
            // UV planas (vista cenital): la textura de asfalto se repite cada AsphaltTile metros sin costuras.
            var uv = new List<Vector2>(b.verts.Count);
            // La altura también desplaza la UV para que en las paredes verticales de un rizo la textura no se estire
            // (en la mesa y las rampas no se nota: la altura cambia poco y de forma continua, sin costuras).
            foreach (var v in b.verts) uv.Add(new Vector2(v.x + 0.83f * v.y, v.z + 0.56f * v.y) / TrackTextures.AsphaltTile);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = (int)Sub.Count;
            for (int i = 0; i < (int)Sub.Count; i++) mesh.SetTriangles(b.tris[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Malla de colisión de la pista, para que un coche que se sale (o se cae de un rizo) rebote en ella y no la
        /// atraviese nunca: la superficie de rodadura y sus laterales, como un sólido cerrado. En los tramos altos y
        /// en los rizos es un tablero con cara inferior (grosor <see cref="BridgeDeck"/>); en el resto los laterales
        /// bajan hasta la mesa. Más ligera que la malla visual (un corte cada ~2 cm, sin ranuras).
        /// </summary>
        public static Mesh BuildCollider(TrackPath path, float spacing = 0.02f)
        {
            var samples = path.Samples;
            int last = samples.Count - 1;
            int stride = Mathf.Max(1, Mathf.RoundToInt(spacing / Mathf.Max(1e-4f, path.Length / last)));
            var gap = GapMask(path);
            // Tramos continuos (los huecos de los saltos cortan la colisión: por ahí se cae el coche que no llega).
            var runs = new List<List<int>>();
            List<int> run = null;
            for (int k = 0; k <= last; k++)
            {
                if (gap[k]) { run = null; continue; }
                bool edge = k == last || gap[Mathf.Min(last, k + 1)] || (k > 0 && gap[k - 1]);
                if (run == null) { run = new List<int>(); runs.Add(run); }
                if (edge || k % stride == 0 || run.Count == 0) run.Add(k);
            }

            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (var idx in runs)
            {
                if (idx.Count < 2) continue;
                int baseV = verts.Count;
                // Por sección: 0 = arriba izq., 1 = arriba der., 2 = abajo der., 3 = abajo izq.
                foreach (int k in idx)
                {
                    var smp = samples[k];
                    bool loop = path.Pieces[smp.pieceIndex].piece.type == PieceType.Loop;
                    bool deck = loop || path.Clearance(smp) > 0.03f;
                    float hw = path.HalfWidth(smp);
                    Vector3 l = smp.position - smp.right * hw, r = smp.position + smp.right * hw;
                    // En el rizo, la colisión es más gruesa que el tablero visible: un coche que se cae desde arriba
                    // va rápido y no debe colarse a través de una lámina de 12 mm.
                    float thick = loop ? LoopColliderDeck : BridgeDeck;
                    Vector3 Bottom(Vector3 top) => deck ? top - smp.up * thick : new Vector3(top.x, path.BaseAt(top), top.z);
                    verts.Add(l); verts.Add(r); verts.Add(Bottom(r)); verts.Add(Bottom(l));
                }
                for (int i = 0; i + 1 < idx.Count; i++)
                {
                    int a = baseV + i * 4, b = baseV + (i + 1) * 4;
                    void Quad(int p0, int p1, int q1, int q0)
                    {
                        tris.Add(a + p0); tris.Add(b + q0); tris.Add(a + p1);
                        tris.Add(a + p1); tris.Add(b + q0); tris.Add(b + q1);
                    }
                    Quad(0, 1, 1, 0); // arriba
                    Quad(1, 2, 2, 1); // lado derecho
                    Quad(2, 3, 3, 2); // abajo
                    Quad(3, 0, 0, 3); // lado izquierdo
                }
                // Tapas en los extremos de un tramo cortado por un salto (el circuito cerrado no las necesita).
                bool cutStart = idx[0] > 0 || gap[last], cutEnd = idx[idx.Count - 1] < last || gap[0];
                if (runs.Count > 1 || !path.Closed)
                {
                    if (cutStart || !path.Closed) { int a = baseV; tris.Add(a); tris.Add(a + 1); tris.Add(a + 2); tris.Add(a); tris.Add(a + 2); tris.Add(a + 3); }
                    if (cutEnd || !path.Closed) { int a = baseV + (idx.Count - 1) * 4; tris.Add(a); tris.Add(a + 2); tris.Add(a + 1); tris.Add(a); tris.Add(a + 3); tris.Add(a + 2); }
                }
            }
            var mesh = new Mesh { name = "PistaColision_" + path.Layout.trackId, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Muestras que caen en el hueco de un salto.</summary>
        static bool[] GapMask(TrackPath path)
        {
            int last = path.Samples.Count - 1;
            var gap = new bool[last + 1];
            for (int i = 0; i < path.Pieces.Count; i++)
            {
                if (!path.TryGetJumpGap(i, out float a, out float c)) continue;
                for (int k = 0; k <= last; k++)
                {
                    float sk = path.Samples[k].s;
                    if (sk > a && sk < c) gap[k] = true;
                }
            }
            return gap;
        }

        /// <summary>Tapa vertical al borde del hueco de un salto (cara hacia el hueco).</summary>
        static void GapCap(Builder b, TrackPath path, TrackPath.Sample smp, bool facingForward)
        {
            float hw = path.HalfWidth(smp);
            Vector3 l = smp.position - smp.right * hw, r = smp.position + smp.right * hw;
            Vector3 lb = new Vector3(l.x, path.BaseAt(l), l.z), rb = new Vector3(r.x, path.BaseAt(r), r.z);
            Vector3 n = facingForward ? smp.forward : -smp.forward;
            n.y = 0f;
            n = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward;
            if (facingForward) b.Quad(Sub.Side, r, rb, lb, l, n);
            else b.Quad(Sub.Side, l, lb, rb, r, n);
        }

        /// <summary>
        /// Flechas ámbar pintadas en las piezas de turbo: una fila de "^" entre cada pareja de ranuras y otra junto a cada
        /// borde, cada 6 cm.
        /// </summary>
        static void BuildBoostArrows(Builder b, TrackPath path, float[] lanes)
        {
            const float spacing = 0.06f, arm = 0.016f, thick = 0.005f;
            foreach (var span in path.Pieces)
            {
                if (!span.piece.boost) continue;
                for (float s = span.start + spacing * 0.5f; s < span.end - spacing * 0.3f; s += spacing)
                {
                    var smp = path.Evaluate(s);
                    float hw = path.HalfWidth(smp);
                    var centers = new List<float>();
                    float edgeIn = GrooveHalfWidth + RailWidth;
                    centers.Add((-hw + path.LaneLateral(smp, lanes[0]) - edgeIn) * 0.5f);
                    for (int i = 0; i + 1 < lanes.Length; i++)
                        centers.Add((path.LaneLateral(smp, lanes[i]) + path.LaneLateral(smp, lanes[i + 1])) * 0.5f);
                    centers.Add((hw + path.LaneLateral(smp, lanes[lanes.Length - 1]) + edgeIn) * 0.5f);
                    foreach (float c in centers)
                    {
                        // Dos brazos en V que apuntan hacia delante.
                        float w = Mathf.Min(arm, (hw - Mathf.Abs(c)) * 1.6f + arm * 0.5f);
                        Vector3 tip = smp.position + smp.right * c + smp.forward * w * 0.5f + smp.up * Lift * 1.5f;
                        foreach (float side in new[] { -1f, 1f })
                        {
                            Vector3 end = tip - smp.forward * w + smp.right * side * w * 0.75f;
                            Vector3 along = (end - tip).normalized;
                            Vector3 off = -smp.forward * thick;
                            Vector3 a = tip, bb = end, c2 = end + off, d = tip + off;
                            // Orden para que la cara mire hacia arriba (como Strip).
                            if (Vector3.Dot(Vector3.Cross(bb - a, d - a), smp.up) < 0f) b.Quad(Sub.Boost, a, bb, c2, d, smp.up);
                            else b.Quad(Sub.Boost, a, d, c2, bb, smp.up);
                        }
                    }
                }
            }
        }

        /// <summary>Grosor del tablero en los tramos elevados (m).</summary>
        public const float BridgeDeck = 0.012f;
        /// <summary>Grosor de la colisión del tablero en los rizos (más que el visible, para que nada lo atraviese).</summary>
        public const float LoopColliderDeck = 0.03f;

        /// <summary>
        /// Pilares bajo los tramos elevados: parejas a los dos lados cada ~22 cm, sin ponerlos encima
        /// de otro tramo de pista que pase por debajo.
        /// </summary>
        static void BuildPillars(Builder b, TrackPath path, float half)
        {
            const float spacing = 0.22f, size = 0.014f;
            float lastS = -1f;
            for (int k = 0; k < path.Samples.Count; k++)
            {
                var smp = path.Samples[k];
                float h = path.Clearance(smp) - BridgeDeck;
                // Los rizos se sostienen solos (y llevan sus propios soportes, ver BuildLoopSupports).
                if (path.Pieces[smp.pieceIndex].piece.type == PieceType.Loop) { lastS = -1f; continue; }
                if (h < 0.03f) { lastS = -1f; continue; }
                if (lastS >= 0f && smp.s - lastS < spacing) continue;
                lastS = smp.s;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 top = smp.position + smp.right * side * (path.HalfWidth(smp) - size);
                    top.y -= BridgeDeck;
                    if (OverOtherTrack(path, top, smp.s, half + size)) continue;
                    Vector3 bottom = new Vector3(top.x, path.Layout.ground != null ? path.GroundAt(top) - 0.01f : TrackPath.SurfaceHeight, top.z);
                    Box(b, (top + bottom) * 0.5f, new Vector3(size, top.y - bottom.y, size), smp.forward);
                }
            }
        }

        static bool OverOtherTrack(TrackPath path, Vector3 p, float ownS, float clearance)
        {
            foreach (var o in path.Samples)
            {
                float ds = Mathf.Abs(o.s - ownS);
                ds = Mathf.Min(ds, path.Length - ds);
                if (ds < 0.5f) continue;
                if (o.position.y > p.y) continue;
                var d = o.position - p;
                d.y = 0f;
                if (d.sqrMagnitude < clearance * clearance) return true;
            }
            return false;
        }

        static void Box(Builder b, Vector3 center, Vector3 size, Vector3 fwd)
        {
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 ex = right * size.x * 0.5f, ey = Vector3.up * size.y * 0.5f, ez = fwd * size.z * 0.5f;
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                Vector3 c = center + n;
                b.Quad(Sub.Side, c - u - v, c - u + v, c + u + v, c + u - v, n.normalized);
            }
            // Caras exteriores (u × v apunta hacia fuera, orden de Unity).
            Face(ex, ey, ez); Face(-ex, ez, ey);
            Face(ez, ex, ey); Face(-ez, ey, ex);
            Face(ey, ez, ex);
        }

        /// <summary>Banda paralela a una ranura cruzada (centro de la ranura + desplazamientos).</summary>
        /// <summary>
        /// Calle de boxes: tablero de un carril más por el lado de los boxes en sus piezas, con el carril de boxes (ranura y
        /// pletinas), las ranuras de entrada (de cada carril al de boxes) y de salida (al carril exterior) y la línea de borde.
        /// </summary>
        static void BuildPitRoad(Builder b, TrackPath path, float[] lanes)
        {
            int last = path.Samples.Count - 1;
            float side = path.PitSide, pit = path.PitLaneOffset, w = path.PitRoadWidth;
            float back = path.Layout.LaneOffset(path.PitReturnLane);
            (float, float) Range(float a, float c) => a < c ? (a, c) : (c, a);
            foreach (var span in path.Pieces)
            {
                if (!span.piece.IsPit) continue;
                int from = Mathf.Clamp(Mathf.FloorToInt(span.start / path.Length * last), 0, last);
                int to = Mathf.Clamp(Mathf.CeilToInt(span.end / path.Length * last), 0, last);
                if (to <= from) continue;
                var sp = span;
                b.Strip(Sub.Road, path, from, to, smp => Range(side * path.HalfWidth(smp), side * (path.HalfWidth(smp) + w)), 0f);
                b.Strip(Sub.Line, path, from, to, smp => Range(side * (path.HalfWidth(smp) + w - LineInset - LineHalfWidth),
                                                                side * (path.HalfWidth(smp) + w - LineInset + LineHalfWidth)), Lift);
                var grooves = new List<System.Func<TrackPath.Sample, (float, float)>>();
                if (span.piece.type == PieceType.PitLane)
                    grooves.Add(smp => (pit - GrooveHalfWidth, pit + GrooveHalfWidth));
                else if (span.piece.type == PieceType.PitEntry)
                    foreach (float o in lanes) { float from0 = o; grooves.Add(smp => CrossOffsets(smp, sp, from0, pit)); }
                else
                    grooves.Add(smp => CrossOffsets(smp, sp, pit, back));
                foreach (var g in grooves)
                {
                    b.Strip(Sub.Groove, path, from, to, g, Lift * 1.5f);
                    b.Strip(Sub.Rail, path, from, to, smp => Shift(g(smp), -GrooveHalfWidth - RailWidth, -GrooveHalfWidth), Lift * 1.2f);
                    b.Strip(Sub.Rail, path, from, to, smp => Shift(g(smp), GrooveHalfWidth, GrooveHalfWidth + RailWidth), Lift * 1.2f);
                }
            }
        }

        static (float, float) Shift((float l, float r) groove, float a, float bOff)
        {
            float c = (groove.l + groove.r) * 0.5f;
            return (c + a, c + bOff);
        }

        public static (float, float) CrossOffsets(TrackPath.Sample smp, TrackPath.PieceSpan span, float from, float to)
        {
            float u = Mathf.Clamp01((smp.s - span.start) / span.Length);
            float o = Mathf.Lerp(from, to, u * u * (3f - 2f * u));
            return (o - GrooveHalfWidth, o + GrooveHalfWidth);
        }

        /// <summary>Muro bajo en el borde exterior del tablero, entre dos muestras: cara de dentro, de arriba y de fuera
        /// (que baja hasta la cara inferior del tablero, para que se vea parte del puente).</summary>
        static void Parapet(Builder b, TrackPath path, TrackPath.Sample s0, TrackPath.Sample s1, float side)
        {
            float h0 = path.HalfWidth(s0), h1 = path.HalfWidth(s1);
            Vector3 In(TrackPath.Sample smp, float hw) => smp.position + smp.right * side * hw;
            Vector3 Out(TrackPath.Sample smp, float hw) => smp.position + smp.right * side * (hw + ParapetWidth);
            Vector3 up = Vector3.up * ParapetHeight;
            Vector3 down = Vector3.down * BridgeDeck;
            var i0 = In(s0, h0); var i1 = In(s1, h1);
            var o0 = Out(s0, h0); var o1 = Out(s1, h1);
            var nIn = -s0.right * side;
            var nOut = s0.right * side;
            // Orden de vértices igual que los laterales y los pianos (cara visible hacia la normal).
            if (side < 0)
            {
                b.Quad(Sub.Concrete, i0 + up, i0, i1, i1 + up, nIn);               // cara de dentro
                b.Quad(Sub.Concrete, o0 + up, i0 + up, i1 + up, o1 + up, Vector3.up); // arriba
                b.Quad(Sub.Concrete, o0 + down, o0 + up, o1 + up, o1 + down, nOut);    // cara de fuera
            }
            else
            {
                b.Quad(Sub.Concrete, i0, i0 + up, i1 + up, i1, nIn);
                b.Quad(Sub.Concrete, i0 + up, o0 + up, o1 + up, i1 + up, Vector3.up);
                b.Quad(Sub.Concrete, o0 + up, o0 + down, o1 + down, o1 + up, nOut);
            }
        }

        /// <summary>Materiales en el mismo orden que los submeshes.</summary>
        public static Material[] Materials(TrackLayout layout = null)
        {
            // En el diorama del rally los costados de la pista que quedan a la vista son muros de piedra.
            var side = layout != null && layout.rally
                ? MaterialLibrary.Lit(layout.surface == TrackSurface.Tierra ? new Color(0.50f, 0.41f, 0.33f)
                    : layout.surface == TrackSurface.Nieve ? new Color(0.44f, 0.45f, 0.49f) : new Color(0.45f, 0.43f, 0.40f), 0.1f)
                : MaterialLibrary.Lit(new Color(0.08f, 0.08f, 0.09f), 0.2f);
            return new[]
            {
                TrackTextures.AsphaltMaterial(),                            // asfalto rugoso
                MaterialLibrary.Lit(new Color(0.02f, 0.02f, 0.02f), 0.1f),  // ranura
                MaterialLibrary.Lit(new Color(0.92f, 0.92f, 0.9f), 0.3f),   // líneas
                MaterialLibrary.Lit(new Color(0.85f, 0.1f, 0.1f), 0.35f),   // piano rojo
                MaterialLibrary.Lit(new Color(0.95f, 0.95f, 0.95f), 0.35f), // piano blanco
                side,                                                       // laterales
                MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.05f), 0.3f),  // cuadros negros
                MaterialLibrary.Lit(new Color(0.74f, 0.75f, 0.78f), 0.8f, 0.9f), // pletinas metálicas
                MaterialLibrary.Lit(new Color(0.30f, 0.33f, 0.40f), 0.92f, 0.15f), // superdeslizante: liso y brillante
                GroundTextures.Concrete() ?? MaterialLibrary.Lit(new Color(0.62f, 0.61f, 0.58f), 0.15f), // muro de hormigón
                MaterialLibrary.Lit(new Color(1f, 0.70f, 0.10f), 0.45f),    // flechas del turbo (ámbar RailRush)
            };
        }
    }
}
