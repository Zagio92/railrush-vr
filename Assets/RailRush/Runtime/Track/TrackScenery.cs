using System.Collections.Generic;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Ambientación de maqueta alrededor del circuito, generada por código a partir del trazado:
    /// césped con franjas de corte, escapatorias de grava naranja y guardarraíles en las curvas
    /// cerradas, vallas publicitarias en las rectas, tribuna y boxes en la recta de meta,
    /// y bosquecillos de coníferas en los huecos libres.
    /// Todo se coloca comprobando la distancia a la pista para no tapar nunca el trazado,
    /// y se agrupa en pocas mallas (una por material) para que vaya fluido en Quest.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class TrackScenery
    {
        // Media anchura de la pista con pianos (0,10 m en 2 carriles; se recalcula en Build según el circuito).
        static float EdgeHalf = 0.10f;
        const float GroundY = 0.0015f;     // grava, ligeramente sobre el tablero

        /// <param name="root">Raíz de la pista (coordenadas locales del trazado).</param>
        /// <param name="area">Rectángulo libre del tablero, en coordenadas locales de la pista (x, z).</param>
        public static GameObject Build(Transform root, TrackPath path, Rect area, int seed = 1234)
        {
            EdgeHalf = path.Layout.trackWidth * 0.5f + path.MaxLaneSplit * 0.5f + 0.022f;
            var go = new GameObject("Ambientación");
            go.transform.SetParent(root, false);
            var ctx = new Context(path, area, seed) { Root = go.transform };
            PitsAt = null;

            // Rally: diorama de montaña en vez de circuito (sin tribuna, boxes ni pancartas).
            if (path.Layout.rally)
            {
                BuildRallyDiorama(ctx, go.transform);
                ctx.Mesh.CreateObjects(go.transform);
                ctx.CreateColliders(go.transform);
                return go;
            }

            ReservePitRoad(ctx);
            BuildGravelAndBarriers(ctx);
            BuildMainStraight(ctx);
            BuildAdBoards(ctx);
            Helipad = FindHelipad(ctx);
            if (Helipad.HasValue)
            {
                ctx.Occupy(Helipad.Value, HelipadRadius + 0.03f);
                ctx.NoGrass(Helipad.Value, HelipadRadius + 0.06f);
            }
            BuildTrees(ctx);
            BuildGrass(ctx, null);

            ctx.Mesh.CreateObjects(go.transform);
            ctx.CreateColliders(go.transform);
            return go;
        }

        /// <summary>Boxes que dejó la última ambientación: x = punto de la vuelta (m) de su centro, y = largo (m); o null.</summary>
        public static Vector2? PitsAt { get; private set; }

        /// <summary>Radio del helipuerto del comisario de pista (dron).</summary>
        public const float HelipadRadius = 0.11f;

        /// <summary>Sitio libre del helipuerto que dejó la última ambientación (x, z locales de la pista), o null.</summary>
        public static Vector2? Helipad { get; private set; }

        /// <summary>Busca sitio para el helipuerto sin ambientación (solo evita la pista).</summary>
        public static Vector2? FindHelipad(TrackPath path, Rect area)
        {
            EdgeHalf = path.Layout.trackWidth * 0.5f + path.MaxLaneSplit * 0.5f + 0.022f;
            var ctx = new Context(path, area, 1);
            ReservePitRoad(ctx);
            return FindHelipad(ctx);
        }

        /// <summary>
        /// El sitio libre más cercano a la línea de meta, fuera de la pista (con margen para la grava y los
        /// guardarraíles), dentro del tablero y lejos de la tribuna, los boxes y las pancartas.
        /// </summary>
        static Vector2? FindHelipad(Context ctx)
        {
            var start = ctx.Path.Evaluate(0f).position;
            var origin = new Vector2(start.x, start.z);
            Vector2? best = null;
            float bestD = float.MaxValue;
            const float step = 0.04f;
            for (float x = ctx.Area.xMin; x <= ctx.Area.xMax; x += step)
            for (float z = ctx.Area.yMin; z <= ctx.Area.yMax; z += step)
            {
                var p = new Vector2(x, z);
                float d = (p - origin).sqrMagnitude;
                if (d >= bestD) continue;
                if (!ctx.InArea(p, HelipadRadius + 0.03f)) continue;
                if (ctx.Clearance(p, 0.6f) < EdgeHalf + 0.06f + HelipadRadius) continue;
                if (!ctx.FreeOfDecor(p, HelipadRadius)) continue;
                best = p;
                bestD = d;
            }
            return best;
        }

        /// <summary>Textura de césped con franjas de corte para el tablero.</summary>
        public static Texture2D GrassTexture(int stripes = 10)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Cesped", wrapMode = TextureWrapMode.Repeat };
            var light = new Color(0.30f, 0.55f, 0.20f);
            var dark = new Color(0.24f, 0.47f, 0.16f);
            var px = new Color[size * size];
            var rng = new System.Random(5);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool band = ((x * stripes) / size & 1) == 0;
                var c = band ? light : dark;
                float n = (float)rng.NextDouble() * 0.06f - 0.03f;
                px[y * size + x] = new Color(c.r + n, c.g + n * 1.3f, c.b + n * 0.5f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ------------------------------------------------------------------ contexto

        sealed class Context
        {
            public readonly TrackPath Path;
            public readonly Rect Area;
            public readonly System.Random Rng;
            public readonly MultiMesh Mesh = new MultiMesh();
            /// <summary>Objeto de la ambientación (para colgar el bosque instanciado).</summary>
            public Transform Root;
            TreeField pines;

            /// <summary>
            /// Pone un pino (modelo de Pixabay, instanciado) si está disponible; si no, devuelve false y se dibuja el
            /// abeto de conos de siempre.
            /// </summary>
            public bool Pine(Vector3 pos, float height, float yaw, bool snowy)
            {
                if (Root == null || !TreeField.Available) return false;
                if (pines == null) pines = TreeField.Create(Root, snowy);
                pines.Add(pos, height, yaw);
                return true;
            }
            /// <summary>Huellas ocupadas por decorados (centro xz, radio), para no amontonarlos.</summary>
            public readonly List<Vector3> Occupied = new List<Vector3>();

            readonly List<Vector2> pts = new List<Vector2>();
            readonly List<float> ptS = new List<float>();
            readonly List<float> ptY = new List<float>();
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
            const float Cell = 0.25f;

            public Context(TrackPath path, Rect area, int seed)
            {
                Path = path;
                Area = area;
                Rng = new System.Random(seed);
                for (float s = 0f; s < path.Length; s += 0.03f)
                {
                    var p = path.Evaluate(s).position;
                    int idx = pts.Count;
                    pts.Add(new Vector2(p.x, p.z));
                    ptS.Add(s);
                    ptY.Add(p.y);
                    long key = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                    list.Add(idx);
                }
            }

            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            /// <summary>
            /// Distancia del punto a la línea central de la pista, ignorando los tramos a menos
            /// de <paramref name="ignoreWindow"/> metros de <paramref name="s"/> (para el propio tramo).
            /// Solo busca hasta <paramref name="maxDist"/>.
            /// </summary>
            public float Clearance(Vector2 p, float maxDist = 0.6f, float s = -1f, float ignoreWindow = 0f)
            {
                float best = maxDist;
                int r = Mathf.CeilToInt(maxDist / Cell);
                int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.y / Cell);
                for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (!grid.TryGetValue(Key(cx + dx, cz + dz), out var list)) continue;
                    foreach (int i in list)
                    {
                        if (s >= 0f)
                        {
                            float ds = Mathf.Abs(ptS[i] - s);
                            ds = Mathf.Min(ds, Path.Length - ds);
                            if (ds < ignoreWindow) continue;
                        }
                        float d = Vector2.Distance(p, pts[i]);
                        if (d < best) best = d;
                    }
                }
                return best;
            }

            /// <summary>Puntos de la línea central a menos de <paramref name="radius"/>: distancia en planta y altura.</summary>
            public void Nearby(Vector2 p, float radius, List<(float d, float y)> result)
            {
                result.Clear();
                int r = Mathf.CeilToInt(radius / Cell);
                int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.y / Cell);
                for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (!grid.TryGetValue(Key(cx + dx, cz + dz), out var list)) continue;
                    foreach (int i in list)
                    {
                        float d = Vector2.Distance(p, pts[i]);
                        if (d < radius) result.Add((d, ptY[i]));
                    }
                }
            }

            public bool InArea(Vector2 p, float margin) =>
                p.x > Area.xMin + margin && p.x < Area.xMax - margin && p.y > Area.yMin + margin && p.y < Area.yMax - margin;

            public bool FreeOfDecor(Vector2 p, float radius)
            {
                foreach (var o in Occupied)
                    if ((new Vector2(o.x, o.y) - p).sqrMagnitude < (radius + o.z) * (radius + o.z)) return false;
                return true;
            }

            public void Occupy(Vector2 p, float radius) => Occupied.Add(new Vector3(p.x, p.y, radius));

            /// <summary>Zonas sin hierba (grava, helipuerto) además de los decorados ocupados.</summary>
            public readonly List<Vector3> Bare = new List<Vector3>();
            public void NoGrass(Vector2 p, float radius) => Bare.Add(new Vector3(p.x, p.y, radius));

            public bool GrassAllowed(Vector2 p)
            {
                foreach (var o in Bare)
                    if ((new Vector2(o.x, o.y) - p).sqrMagnitude < o.z * o.z) return false;
                // Bajo los decorados (tribuna, boxes, rocas) tampoco; los árboles sí dejan hierba alrededor.
                foreach (var o in Occupied)
                    if ((new Vector2(o.x, o.y) - p).sqrMagnitude < o.z * o.z * 0.5f) return false;
                return true;
            }

            // Colisiones sencillas de los decorados (cajas y cápsulas), para que un coche que se sale choque con
            // ellos. Pocas y simples: las Quest van sobradas con unos cientos de colisionadores estáticos.
            readonly List<(Vector3 center, Vector3 size, Quaternion rot)> solidBoxes = new List<(Vector3, Vector3, Quaternion)>();
            readonly List<(Vector3 basePos, float radius, float height)> solidCapsules = new List<(Vector3, float, float)>();

            public void Solid(Vector3 center, Vector3 size, Quaternion rot) => solidBoxes.Add((center, size, rot));

            /// <summary>Pared fina entre dos puntos del suelo (guardarraíles).</summary>
            public void SolidWall(Vector3 a, Vector3 b, float height, float thickness)
            {
                var d = b - a; d.y = 0f;
                if (d.sqrMagnitude < 1e-6f) return;
                var mid = (a + b) * 0.5f; mid.y = height * 0.5f;
                solidBoxes.Add((mid, new Vector3(thickness, height, d.magnitude + thickness), Quaternion.LookRotation(d.normalized)));
            }

            public void SolidCapsule(Vector3 basePos, float radius, float height) => solidCapsules.Add((basePos, radius, height));

            public void CreateColliders(Transform parent)
            {
                if (solidBoxes.Count == 0 && solidCapsules.Count == 0) return;
                var root = new GameObject("Colisiones decorado").transform;
                root.SetParent(parent, false);
                var mat = new PhysicsMaterial("Decorado") { bounciness = 0.2f, dynamicFriction = 0.5f, staticFriction = 0.6f };
                foreach (var (center, size, rot) in solidBoxes)
                {
                    var g = new GameObject("Caja");
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = center;
                    g.transform.localRotation = rot;
                    var c = g.AddComponent<BoxCollider>();
                    c.size = size;
                    c.sharedMaterial = mat;
                }
                foreach (var (basePos, radius, height) in solidCapsules)
                {
                    var g = new GameObject("Arbol");
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = basePos;
                    var c = g.AddComponent<CapsuleCollider>();
                    c.radius = radius;
                    c.height = Mathf.Max(height, radius * 2f);
                    c.center = new Vector3(0f, c.height * 0.5f, 0f);
                    c.sharedMaterial = mat;
                }
            }

            public int SolidCount => solidBoxes.Count + solidCapsules.Count;

            public float Range(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        }

        // ------------------------------------------------------------------ grava y guardarraíles

        static void BuildGravelAndBarriers(Context ctx)
        {
            var path = ctx.Path;
            var gravel = ctx.Mesh.Get("grava", new Color(0.86f, 0.55f, 0.27f), 0.05f);
            var gravelEdge = ctx.Mesh.Get("grava_borde", new Color(0.72f, 0.44f, 0.2f), 0.05f);
            var armco = ctx.Mesh.Get("guardarrail", new Color(0.82f, 0.84f, 0.86f), 0.6f, 0.7f);
            var post = ctx.Mesh.Get("poste", new Color(0.35f, 0.36f, 0.38f), 0.3f, 0.5f);

            foreach (var corner in FindCorners(path))
            {
                float side = Mathf.Sign(corner.angle); // exterior de la curva (+ = derecha)
                float s0 = corner.start - 0.08f;
                float s1 = corner.end + 0.35f; // la escapatoria sigue un poco tras la salida
                const float step = 0.02f;
                int n = Mathf.CeilToInt((s1 - s0) / step);
                float inner = EdgeHalf + 0.006f;
                float maxW = corner.minRadius < 0.2f ? 0.17f : 0.13f;

                var widths = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float s = s0 + i * step;
                    float t = i / (float)n;
                    // Perfil: entra suave, máximo en el vértice y la salida, y se estrecha al final.
                    float prof = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.25f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - t) / 0.3f));
                    float w = maxW * prof;
                    var smp = path.Evaluate(s);
                    // Que no invada otra parte de la pista ni se salga del tablero.
                    while (w > 0.005f)
                    {
                        var p3 = smp.position + smp.right * side * (inner + w + 0.03f);
                        var p = new Vector2(p3.x, p3.z);
                        if (ctx.InArea(p, 0.01f) && ctx.Clearance(p, 0.4f, s, 0.45f) > EdgeHalf + 0.04f) break;
                        w -= 0.01f;
                    }
                    widths[i] = Mathf.Max(0f, w);
                }
                // Suavizar para que no haya dientes al recortar.
                var smooth = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float acc = 0f, cnt = 0f;
                    for (int k = -4; k <= 4; k++)
                    {
                        int j = Mathf.Clamp(i + k, 0, n);
                        acc += Mathf.Min(widths[j], widths[i] + 0.02f * Mathf.Abs(k));
                        cnt++;
                    }
                    smooth[i] = Mathf.Min(widths[i], acc / cnt);
                }

                Vector3 prevIn = default, prevOut = default, prevEdge = default;
                Vector3 prevA = default, runStart = default;
                bool havePrev = false, haveArmco = false, runOpen = false;
                float sinceLastPost = 0f;
                for (int i = 0; i <= n; i++)
                {
                    float s = s0 + i * step;
                    var smp = path.Evaluate(s);
                    var right = smp.right; right.y = 0f; right.Normalize();
                    var basePos = new Vector3(smp.position.x, 0f, smp.position.z);
                    float w = smooth[i];
                    var pin = basePos + right * side * inner + Vector3.up * GroundY;
                    // Sin hierba sobre la grava (ni sobre el guardarraíl).
                    if (w > 0.005f && (i & 1) == 0)
                    {
                        var c = basePos + right * side * (inner + w * 0.5f);
                        ctx.NoGrass(new Vector2(c.x, c.z), w * 0.5f + 0.02f);
                    }
                    var pout = basePos + right * side * (inner + w) + Vector3.up * GroundY;
                    var pedge = basePos + right * side * (inner + w + 0.006f) + Vector3.up * (GroundY * 0.6f);
                    if (havePrev)
                    {
                        gravel.Quad(prevIn, pin, pout, prevOut, Vector3.up);
                        gravelEdge.Quad(prevOut, pout, pedge, prevEdge, Vector3.up);
                    }
                    prevIn = pin; prevOut = pout; prevEdge = pedge; havePrev = true;
                    ctx.Occupy(new Vector2(pout.x, pout.z), 0.05f);

                    // Guardarraíl detrás de la grava, solo donde la escapatoria es ancha.
                    bool wantArmco = w > 0.06f;
                    var a = basePos + right * side * (inner + w + 0.018f);
                    if (wantArmco && haveArmco)
                    {
                        Rail(armco, prevA, a, 0.008f, 0.020f);
                        // Colisión del guardarraíl en tramos rectos de ~8 cm.
                        if (!runOpen) { runStart = prevA; runOpen = true; }
                        if ((a - runStart).sqrMagnitude >= 0.08f * 0.08f) { ctx.SolidWall(runStart, a, 0.022f, 0.004f); runStart = a; }
                        sinceLastPost += step;
                        if (sinceLastPost >= 0.06f)
                        {
                            post.Box(a + Vector3.up * 0.007f - right * side * 0.003f, new Vector3(0.003f, 0.014f, 0.003f), Quaternion.LookRotation(right));
                            sinceLastPost = 0f;
                        }
                    }
                    else if (runOpen)
                    {
                        ctx.SolidWall(runStart, prevA, 0.022f, 0.004f);
                        runOpen = false;
                    }
                    prevA = a;
                    haveArmco = wantArmco;
                }
                if (runOpen) ctx.SolidWall(runStart, prevA, 0.022f, 0.004f);
            }
        }

        struct Corner { public float start, end, angle, minRadius; }

        /// <summary>Agrupa curvas seguidas hacia el mismo lado en "curvas de verdad" y devuelve las cerradas.</summary>
        static List<Corner> FindCorners(TrackPath path)
        {
            var result = new List<Corner>();
            Corner cur = default;
            bool open = false;
            foreach (var span in path.Pieces)
            {
                var piece = span.piece;
                bool curve = piece.type == PieceType.Curve && Mathf.Abs(piece.angleDeg) > 0.5f;
                float r = curve ? path.Layout.RadiusOf(piece) : 0f;
                bool tight = curve && r < 0.8f;
                if (tight && open && Mathf.Sign(piece.angleDeg) == Mathf.Sign(cur.angle))
                {
                    cur.end = span.end;
                    cur.angle += piece.angleDeg;
                    cur.minRadius = Mathf.Min(cur.minRadius, r);
                    continue;
                }
                if (open) Close(ref cur, result);
                open = tight;
                if (tight) cur = new Corner { start = span.start, end = span.end, angle = piece.angleDeg, minRadius = r };
            }
            if (open) Close(ref cur, result);

            // Curvas seguidas hacia el mismo lado cuyas escapatorias se tocarían (por ejemplo una horquilla
            // partida en dos por una recta corta) se unen en una sola: una grava y un guardarraíl continuos.
            var merged = new List<Corner>();
            foreach (var c in result)
            {
                if (merged.Count > 0)
                {
                    var last = merged[merged.Count - 1];
                    if (Mathf.Sign(last.angle) == Mathf.Sign(c.angle) && c.start - last.end < 0.6f)
                    {
                        last.end = c.end;
                        last.angle += c.angle;
                        last.minRadius = Mathf.Min(last.minRadius, c.minRadius);
                        merged[merged.Count - 1] = last;
                        continue;
                    }
                }
                merged.Add(c);
            }
            return merged;

            static void Close(ref Corner c, List<Corner> list)
            {
                if (Mathf.Abs(c.angle) >= 45f && c.minRadius <= 0.35f) list.Add(c);
            }
        }

        static void Rail(MeshPart part, Vector3 a, Vector3 b, float y0, float y1)
        {
            var d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-8f) return;
            var nrm = Vector3.Cross(Vector3.up, d.normalized);
            // Dos caras para que se vea desde ambos lados.
            part.Quad(a + Vector3.up * y0, b + Vector3.up * y0, b + Vector3.up * y1, a + Vector3.up * y1, -nrm);
            part.Quad(b + Vector3.up * y0, a + Vector3.up * y0, a + Vector3.up * y1, b + Vector3.up * y1, nrm);
            // Canto superior.
            part.Quad(a + Vector3.up * y1, b + Vector3.up * y1, b + Vector3.up * y1 + nrm * 0.002f, a + Vector3.up * y1 + nrm * 0.002f, Vector3.up);
        }

        // ------------------------------------------------------------------ tribuna y boxes

        static void BuildMainStraight(Context ctx)
        {
            var path = ctx.Path;
            // Tramo recto que contiene la línea de meta (s = 0), contando hacia atrás y hacia delante.
            float fwd = 0f, back = 0f;
            var pieces = path.Pieces;
            for (int i = 0; i < pieces.Count && pieces[i].piece.type != PieceType.Curve; i++) fwd = pieces[i].end;
            for (int i = pieces.Count - 1; i >= 0 && pieces[i].piece.type != PieceType.Curve; i--) back = path.Length - pieces[i].start;
            float total = fwd + back;
            if (total < 0.8f) return;
            float mid = fwd - total * 0.5f; // centro de la recta (puede ser negativo: se envuelve)

            // Tribuna en el lado con más sitio y boxes en el otro. Si al otro lado no caben,
            // ambos van en el mismo lado: tribuna tras la meta y boxes antes (el pórtico queda entre medias).
            float standSide = Room(ctx, mid, +1f) >= Room(ctx, mid, -1f) ? 1f : -1f;
            if (path.HasPitLane)
            {
                // Con calle de boxes: el edificio de boxes detrás de ella y la tribuna enfrente.
                standSide = -path.PitSide;
                Grandstand(ctx, mid + 0.1f, standSide, Mathf.Min(1.1f, total - 0.5f));
                Pits(ctx, path.PitStopS, path.PitSide, Mathf.Clamp(path.PitLaneLength + 0.2f, 0.4f, 0.9f));
            }
            else if (Room(ctx, mid, -standSide) >= 0.3f)
            {
                Grandstand(ctx, mid + 0.1f, standSide, Mathf.Min(1.1f, total - 0.5f));
                Pits(ctx, mid, -standSide, Mathf.Min(0.9f, total - 0.6f));
            }
            else
            {
                float standLen = Mathf.Min(0.8f, fwd - 0.25f);
                float pitLen = Mathf.Min(0.6f, back - 0.25f);
                Grandstand(ctx, 0.12f + standLen * 0.5f, standSide, standLen);
                // Los boxes se acortan desde el fondo, manteniéndolos pegados a la meta.
                for (float len = pitLen; len > 0.3f; len -= 0.05f)
                {
                    if (!FitAlong(ctx, -0.12f - len * 0.5f, standSide, len, 0.12f, EdgeHalf + 0.05f, out _)) continue;
                    Pits(ctx, -0.12f - len * 0.5f, standSide, len);
                    break;
                }
            }
        }

        /// <summary>Rotación cuyo eje X local va a lo largo de la pista (largo de los bloques) y Z hacia el lateral.</summary>
        static Quaternion AlongTrack(Vector3 fwd) => Quaternion.LookRotation(Vector3.Cross(fwd, Vector3.up), Vector3.up);

        static float Room(Context ctx, float s, float side)
        {
            var smp = ctx.Path.Evaluate(s);
            float room = 0f;
            for (float d = EdgeHalf; d < 0.8f; d += 0.02f)
            {
                var p3 = smp.position + smp.right * side * d;
                var p = new Vector2(p3.x, p3.z);
                if (!ctx.InArea(p, 0f) || ctx.Clearance(p, 0.5f, s, d + 0.3f) < EdgeHalf + 0.02f) break;
                room = d;
            }
            return room;
        }

        /// <summary>La calle de boxes es parte de la pista: ni decorado ni hierba encima.</summary>
        static void ReservePitRoad(Context ctx)
        {
            var path = ctx.Path;
            if (!path.HasPitLane) return;
            float w = path.PitRoadWidth;
            foreach (var span in path.Pieces)
            {
                if (!span.piece.IsPit) continue;
                for (float s = span.start; s <= span.end; s += 0.03f)
                {
                    var smp = path.Evaluate(s);
                    var p3 = smp.position + smp.right * path.PitSide * (path.HalfWidth(smp) + w * 0.5f);
                    var p = new Vector2(p3.x, p3.z);
                    ctx.Occupy(p, w * 0.5f + 0.012f);
                    ctx.NoGrass(p, w * 0.5f + 0.02f);
                }
            }
        }

        /// <summary>Busca a qué distancia lateral cabe un bloque de fondo <paramref name="depth"/> a lo largo de [s-len/2, s+len/2].</summary>
        static bool FitAlong(Context ctx, float s, float side, float len, float depth, float startOffset, out float offset)
        {
            for (offset = startOffset; offset < startOffset + 0.12f; offset += 0.01f)
            {
                bool ok = true;
                for (float u = -len * 0.5f; u <= len * 0.5f + 1e-4f && ok; u += 0.05f)
                {
                    var smp = ctx.Path.Evaluate(s + u);
                    foreach (float d in new[] { offset, offset + depth * 0.5f, offset + depth })
                    {
                        var p3 = smp.position + smp.right * side * d;
                        var p = new Vector2(p3.x, p3.z);
                        if (!ctx.InArea(p, 0.02f) || ctx.Clearance(p, 0.5f, s + u, d + 0.35f) < EdgeHalf + 0.03f || !ctx.FreeOfDecor(p, 0.004f)) { ok = false; break; }
                    }
                }
                if (ok) return true;
            }
            return false;
        }

        static void Grandstand(Context ctx, float s, float side, float len)
        {
            const float depth = 0.17f;
            float offset = 0f;
            while (len > 0.3f && !FitAlong(ctx, s, side, len, depth, EdgeHalf + 0.05f, out offset)) len -= 0.1f;
            if (len <= 0.3f) return;

            var smp = ctx.Path.Evaluate(s);
            var fwd = smp.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd) * side; // hacia fuera
            var rot = AlongTrack(fwd);
            var basePos = new Vector3(smp.position.x, 0f, smp.position.z) + right * offset;

            var concrete = ctx.Mesh.Get("hormigon", new Color(0.72f, 0.72f, 0.7f), 0.2f);
            var seatsA = ctx.Mesh.Get("asientos_a", new Color(0.12f, 0.32f, 0.75f), 0.4f);
            var seatsB = ctx.Mesh.Get("asientos_b", new Color(0.85f, 0.15f, 0.12f), 0.4f);
            var roof = ctx.Mesh.Get("tejado", new Color(0.93f, 0.93f, 0.95f), 0.5f, 0.2f);
            var pillar = ctx.Mesh.Get("poste", new Color(0.35f, 0.36f, 0.38f), 0.3f, 0.5f);
            var people = new Crowd(ctx);

            const int tiers = 6;
            float tierD = depth / tiers, tierH = 0.012f;
            for (int t = 0; t < tiers; t++)
            {
                float h = tierH * (t + 1);
                var c = basePos + right * (tierD * (t + 0.5f)) + Vector3.up * (h * 0.5f);
                concrete.Box(c, new Vector3(len, h, tierD), rot);
                ctx.Solid(c, new Vector3(len, h, tierD), rot);
                // Franja de asientos en dos colores alternos por bloques.
                int blocks = Mathf.Max(2, Mathf.RoundToInt(len / 0.15f));
                for (int b = 0; b < blocks; b++)
                {
                    float u = -len * 0.5f + len * (b + 0.5f) / blocks;
                    var sc = basePos + fwd * u + right * (tierD * (t + 0.35f)) + Vector3.up * (h + 0.002f);
                    ((b + t) % 3 == 0 ? seatsB : seatsA).Box(sc, new Vector3(len / blocks * 0.94f, 0.004f, tierD * 0.45f), rot);
                }
                // Público sentado (muñecos con camiseta, cabeza, pelo y brazos; algunos animando con los brazos en alto).
                for (float u = -len * 0.5f + 0.008f; u < len * 0.5f - 0.006f; u += 0.0115f)
                {
                    if (ctx.Rng.NextDouble() > 0.72) continue;
                    var seat = basePos + fwd * (u + ctx.Range(-0.002f, 0.002f)) + right * (tierD * (t + 0.55f)) + Vector3.up * (h + 0.0005f);
                    people.Seated(seat, rot, right);
                }
            }
            // Tejado sobre pilares.
            float roofH = tierH * tiers + 0.07f;
            for (float u = -len * 0.5f + 0.02f; u <= len * 0.5f; u += 0.25f)
                pillar.Box(basePos + fwd * u + right * (depth - 0.01f) + Vector3.up * (roofH * 0.5f), new Vector3(0.006f, roofH, 0.006f), rot);
            var roofCenter = basePos + right * (depth * 0.5f) + Vector3.up * roofH;
            roof.Box(roofCenter, new Vector3(len + 0.04f, 0.005f, depth + 0.05f), Quaternion.AngleAxis(-side * 6f, fwd) * rot);
            ctx.Solid(roofCenter, new Vector3(len + 0.04f, 0.005f, depth + 0.05f), Quaternion.AngleAxis(-side * 6f, fwd) * rot);

            ctx.Occupy(new Vector2(basePos.x, basePos.z) + new Vector2(right.x, right.z) * depth * 0.5f, len * 0.5f + 0.05f);
        }

        /// <summary>
        /// Muñecos de público para las gradas, hechos con cajas (unos 16 mm sentados), en pocos materiales: camisetas
        /// de varios colores, tonos de piel, pelo y pantalones. Miran a la pista (hacia -<c>outward</c>).
        /// </summary>
        sealed class Crowd
        {
            readonly Context ctx;
            readonly MeshPart[] shirts, skins, hair;
            readonly MeshPart legs;

            public Crowd(Context ctx)
            {
                this.ctx = ctx;
                var shirtColors = new[]
                {
                    new Color(0.85f, 0.12f, 0.1f), new Color(0.16f, 0.66f, 1f), new Color(1f, 0.70f, 0.1f), new Color(0.95f, 0.95f, 0.93f),
                    new Color(0.12f, 0.45f, 0.2f), new Color(0.1f, 0.12f, 0.2f), new Color(0.6f, 0.2f, 0.6f),
                };
                shirts = new MeshPart[shirtColors.Length];
                for (int i = 0; i < shirts.Length; i++) shirts[i] = ctx.Mesh.Get("publico_camiseta_" + i, shirtColors[i], 0.25f);
                var skinColors = new[] { new Color(0.95f, 0.78f, 0.64f), new Color(0.78f, 0.57f, 0.42f), new Color(0.45f, 0.30f, 0.2f) };
                skins = new MeshPart[skinColors.Length];
                for (int i = 0; i < skins.Length; i++) skins[i] = ctx.Mesh.Get("publico_piel_" + i, skinColors[i], 0.3f);
                var hairColors = new[] { new Color(0.12f, 0.08f, 0.05f), new Color(0.35f, 0.22f, 0.1f), new Color(0.8f, 0.65f, 0.35f), new Color(0.55f, 0.55f, 0.55f) };
                hair = new MeshPart[hairColors.Length];
                for (int i = 0; i < hair.Length; i++) hair[i] = ctx.Mesh.Get("publico_pelo_" + i, hairColors[i], 0.2f);
                legs = ctx.Mesh.Get("publico_pantalon", new Color(0.13f, 0.16f, 0.26f), 0.2f);
            }

            public void Seated(Vector3 seat, Quaternion rot, Vector3 outward)
            {
                var rng = ctx.Rng;
                // Que la pista quede a su -z (mirando al frente).
                if (Vector3.Dot(rot * Vector3.forward, outward) < 0f) rot *= Quaternion.Euler(0f, 180f, 0f);
                float k = 0.9f + 0.25f * (float)rng.NextDouble();   // niños y mayores
                var turn = rot * Quaternion.Euler(0f, ctx.Range(-12f, 12f), 0f);
                Vector3 P(float x, float y, float z) => seat + turn * new Vector3(x, y, z) * k;
                Vector3 S(float x, float y, float z) => new Vector3(x, y, z) * k;
                var shirt = shirts[rng.Next(shirts.Length)];
                var skin = skins[rng.Next(skins.Length)];
                // Muslos hacia la pista (local -z) y espinillas colgando del escalón.
                legs.Box(P(0f, 0.0016f, -0.0032f), S(0.0062f, 0.0028f, 0.0062f), turn);
                legs.Box(P(0f, -0.0022f, -0.0062f), S(0.0058f, 0.0055f, 0.0024f), turn);
                // Tronco y cabeza.
                shirt.Box(P(0f, 0.0068f, 0f), S(0.0068f, 0.0078f, 0.0042f), turn);
                skin.Box(P(0f, 0.0128f, -0.0002f), S(0.0044f, 0.0046f, 0.0044f), turn);
                if (rng.NextDouble() < 0.75) hair[rng.Next(hair.Length)].Box(P(0f, 0.0154f, 0.0004f), S(0.0048f, 0.0014f, 0.0048f), turn);
                // Brazos: abajo, o en alto animando.
                bool cheer = rng.NextDouble() < 0.22;
                foreach (float sx in new[] { -1f, 1f })
                {
                    if (cheer) skin.Box(P(sx * 0.0045f, 0.0135f, -0.0005f), S(0.0017f, 0.0068f, 0.0017f), turn * Quaternion.Euler(0f, 0f, -sx * 12f));
                    else shirt.Box(P(sx * 0.0043f, 0.0062f, -0.0012f), S(0.0017f, 0.0062f, 0.0018f), turn);
                }
            }
        }

        static void Pits(Context ctx, float s, float side, float len)
        {
            const float depth = 0.12f;
            float offset = 0f;
            while (len > 0.3f && !FitAlong(ctx, s, side, len, depth, EdgeHalf + 0.05f, out offset)) len -= 0.1f;
            if (len <= 0.3f) return;
            PitsAt = new Vector2(ctx.Path.Wrap(s), len);

            var smp = ctx.Path.Evaluate(s);
            var fwd = smp.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd) * side;
            var rot = AlongTrack(fwd);
            var basePos = new Vector3(smp.position.x, 0f, smp.position.z) + right * offset;

            var wall = ctx.Mesh.Get("boxes", new Color(0.95f, 0.95f, 0.96f), 0.4f);
            var glass = ctx.Mesh.Get("cristal", new Color(0.15f, 0.25f, 0.35f), 0.9f, 0.3f);
            var doorA = ctx.Mesh.Get("puerta_a", new Color(0.85f, 0.15f, 0.12f), 0.4f);
            var doorB = ctx.Mesh.Get("puerta_b", new Color(0.12f, 0.32f, 0.75f), 0.4f);
            var asphalt = ctx.Mesh.Get("asfalto_boxes", new Color(0.25f, 0.25f, 0.27f), 0.2f);
            var wallLow = ctx.Mesh.Get("muro", new Color(0.9f, 0.9f, 0.9f), 0.3f);

            const float h = 0.055f;
            // Calle de boxes (asfalto) entre la pista y el edificio, con muro bajo.
            asphalt.Box(basePos + right * (-0.025f) + Vector3.up * 0.0008f, new Vector3(len, 0.0016f, 0.05f), rot);
            wallLow.Box(basePos + right * (-0.052f) + Vector3.up * 0.006f, new Vector3(len, 0.012f, 0.004f), rot);
            ctx.Solid(basePos + right * (-0.052f) + Vector3.up * 0.006f, new Vector3(len, 0.012f, 0.004f), rot);
            // Edificio.
            wall.Box(basePos + right * (depth * 0.5f) + Vector3.up * (h * 0.5f), new Vector3(len, h, depth), rot);
            ctx.Solid(basePos + right * (depth * 0.5f) + Vector3.up * (h * 0.5f), new Vector3(len, h, depth), rot);
            // Planta alta acristalada.
            glass.Box(basePos + right * (0.002f) + Vector3.up * (h * 0.78f), new Vector3(len * 0.98f, h * 0.28f, 0.006f), rot);
            // Portones de garaje.
            int doors = Mathf.Max(3, Mathf.RoundToInt(len / 0.09f));
            for (int d = 0; d < doors; d++)
            {
                float u = -len * 0.5f + len * (d + 0.5f) / doors;
                (d % 2 == 0 ? doorA : doorB).Box(basePos + fwd * u + right * 0.0f + Vector3.up * (h * 0.3f), new Vector3(len / doors * 0.7f, h * 0.5f, 0.005f), rot);
            }
            ctx.Occupy(new Vector2(basePos.x, basePos.z) + new Vector2(right.x, right.z) * depth * 0.5f, len * 0.5f + 0.05f);
        }

        // ------------------------------------------------------------------ vallas publicitarias

        static void BuildAdBoards(Context ctx)
        {
            var path = ctx.Path;
            var colors = new[]
            {
                new Color(0.9f, 0.12f, 0.1f), new Color(1f, 0.8f, 0.1f), new Color(0.1f, 0.35f, 0.85f),
                new Color(0.1f, 0.6f, 0.25f), new Color(0.95f, 0.45f, 0.05f),
            };
            var white = ctx.Mesh.Get("valla_blanco", new Color(0.95f, 0.95f, 0.95f), 0.3f);
            var leg = ctx.Mesh.Get("poste", new Color(0.35f, 0.36f, 0.38f), 0.3f, 0.5f);
            int colorIdx = 0;

            foreach (var span in path.Pieces)
            {
                if (span.piece.type == PieceType.Curve || span.piece.type == PieceType.Loop || span.Length < 0.5f) continue;
                if (span.piece.label == "Recta de meta" || span.piece.IsPit) continue; // ahí van tribuna y boxes
                for (float side = -1f; side <= 1f; side += 2f)
                {
                    for (float s = span.start + 0.12f; s + 0.16f < span.end - 0.08f; s += 0.24f)
                    {
                        float sm = s + 0.08f;
                        var smp = path.Evaluate(sm);
                        var fwd = smp.forward; fwd.y = 0f; fwd.Normalize();
                        var right = Vector3.Cross(Vector3.up, fwd) * side;
                        var c = new Vector3(smp.position.x, 0f, smp.position.z) + right * (EdgeHalf + 0.035f);
                        var p = new Vector2(c.x, c.z);
                        if (!ctx.InArea(p, 0.02f) || ctx.Clearance(p, 0.4f, sm, 0.4f) < EdgeHalf + 0.06f || !ctx.FreeOfDecor(p, 0.08f)) continue;
                        var col = colors[colorIdx++ % colors.Length];
                        var mat = ctx.Mesh.Get("valla_" + ColorUtility.ToHtmlStringRGB(col), col, 0.35f);
                        var rot = AlongTrack(fwd);
                        float bh = 0.024f;
                        mat.Box(c + Vector3.up * (0.006f + bh * 0.5f), new Vector3(0.15f, bh, 0.003f), rot);
                        ctx.Solid(c + Vector3.up * ((0.006f + bh) * 0.5f), new Vector3(0.15f, 0.006f + bh, 0.004f), rot);
                        // Franja blanca para que parezca un anuncio.
                        white.Box(c + Vector3.up * (0.006f + bh * 0.5f) + right * 0.0f, new Vector3(0.09f, bh * 0.35f, 0.0034f), rot);
                        leg.Box(c + fwd * 0.065f + Vector3.up * 0.003f, new Vector3(0.003f, 0.006f, 0.003f), rot);
                        leg.Box(c - fwd * 0.065f + Vector3.up * 0.003f, new Vector3(0.003f, 0.006f, 0.003f), rot);
                        ctx.Occupy(p, 0.08f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ árboles

        static void BuildTrees(Context ctx)
        {
            var foliage = new[]
            {
                ctx.Mesh.Get("hoja_a", new Color(0.09f, 0.30f, 0.13f), 0.1f),
                ctx.Mesh.Get("hoja_b", new Color(0.13f, 0.38f, 0.15f), 0.1f),
                ctx.Mesh.Get("hoja_c", new Color(0.07f, 0.24f, 0.12f), 0.1f),
            };
            var trunk = ctx.Mesh.Get("tronco", new Color(0.36f, 0.24f, 0.14f), 0.1f);
            float ox = ctx.Range(0f, 100f), oz = ctx.Range(0f, 100f);
            const float spacing = 0.085f;
            int count = 0;
            for (float x = ctx.Area.xMin + 0.06f; x < ctx.Area.xMax - 0.06f; x += spacing)
            for (float z = ctx.Area.yMin + 0.06f; z < ctx.Area.yMax - 0.06f; z += spacing)
            {
                var p = new Vector2(x + ctx.Range(-0.03f, 0.03f), z + ctx.Range(-0.03f, 0.03f));
                // Bosquecillos: solo donde el ruido supera un umbral.
                float density = Mathf.PerlinNoise(ox + p.x * 1.6f, oz + p.y * 1.6f);
                if (density < 0.52f) continue;
                if (ctx.Clearance(p, 0.5f) < EdgeHalf + 0.13f) continue;
                if (!ctx.FreeOfDecor(p, 0.06f)) continue;
                if (count >= 450) return;
                float height = ctx.Range(0.09f, 0.19f) * (0.8f + 0.4f * density);
                float yaw = ctx.Range(0f, 360f);
                if (!ctx.Pine(new Vector3(p.x, 0f, p.y), height, yaw, false))
                    Conifer(foliage[ctx.Rng.Next(foliage.Length)], trunk, new Vector3(p.x, 0f, p.y), height, yaw);
                // Cápsula algo más estrecha que la copa: el coche roza las ramas y choca con el árbol.
                ctx.SolidCapsule(new Vector3(p.x, 0f, p.y), height * 0.27f * 0.7f, height);
                ctx.Occupy(p, height * 0.22f);
                count++;
            }
        }

        static void Conifer(MeshPart leaves, MeshPart trunk, Vector3 pos, float height, float yaw)
        {
            float trunkH = height * 0.18f;
            trunk.Cylinder(pos, height * 0.035f, trunkH, 6, yaw);
            // Tres pisos de conos, cada uno más estrecho.
            float baseR = height * 0.27f;
            float y = trunkH * 0.7f;
            float remaining = height - y;
            for (int i = 0; i < 3; i++)
            {
                float h = remaining * (i == 2 ? 0.55f : 0.45f);
                float r = baseR * (1f - i * 0.25f);
                leaves.Cone(pos + Vector3.up * y, r, h, 7, yaw + i * 20f);
                y += h * 0.55f;
            }
        }

        // ------------------------------------------------------------------ mallas combinadas

        sealed class MeshPart
        {
            public Material material;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<int> t = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) n.Add(normal);
                // Orientar los triángulos según la normal pedida.
                var face = Vector3.Cross(b - a, c - a);
                // En Unity la cara visible de (a, b, c) es la de Cross(b - a, c - a).
                if (Vector3.Dot(face, normal) >= 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            public void Box(Vector3 center, Vector3 size, Quaternion rot)
            {
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
                Vector3 N(float x, float y, float z) => rot * new Vector3(x, y, z);
                Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), N(0, 1, 0));
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), N(0, 0, -1));
                Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), N(0, 0, 1));
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), N(-1, 0, 0));
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), N(1, 0, 0));
            }

            public void Cone(Vector3 basePos, float radius, float height, int segs, float yawDeg)
            {
                var apex = basePos + Vector3.up * height;
                float slope = radius / height;
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (yawDeg + i * 360f / segs) * Mathf.Deg2Rad;
                    float a1 = (yawDeg + (i + 1) * 360f / segs) * Mathf.Deg2Rad;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    var p0 = basePos + d0 * radius;
                    var p1 = basePos + d1 * radius;
                    int k = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(apex);
                    n.Add((d0 + Vector3.up * slope).normalized);
                    n.Add((d1 + Vector3.up * slope).normalized);
                    n.Add(((d0 + d1).normalized + Vector3.up * slope).normalized);
                    t.Add(k); t.Add(k + 2); t.Add(k + 1);
                }
            }

            public void Cylinder(Vector3 basePos, float radius, float height, int segs, float yawDeg)
            {
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (yawDeg + i * 360f / segs) * Mathf.Deg2Rad;
                    float a1 = (yawDeg + (i + 1) * 360f / segs) * Mathf.Deg2Rad;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Quad(basePos + d0 * radius, basePos + d1 * radius, basePos + d1 * radius + Vector3.up * height, basePos + d0 * radius + Vector3.up * height, (d0 + d1).normalized);
                }
            }
        }

        sealed class MultiMesh
        {
            readonly Dictionary<string, MeshPart> parts = new Dictionary<string, MeshPart>();
            readonly List<string> order = new List<string>();

            public MeshPart Get(string key, Color color, float smoothness, float metallic = 0f)
            {
                if (parts.TryGetValue(key, out var p)) return p;
                p = new MeshPart { material = MaterialLibrary.Lit(color, smoothness, metallic) };
                parts[key] = p;
                order.Add(key);
                return p;
            }

            /// <summary>Crea un objeto con submallas; parte en varios si pasa del límite de vértices.</summary>
            public void CreateObjects(Transform parent)
            {
                var batch = new List<MeshPart>();
                int verts = 0;
                foreach (var key in order)
                {
                    var p = parts[key];
                    if (p.v.Count == 0) continue;
                    if (verts + p.v.Count > 60000 && batch.Count > 0)
                    {
                        Emit(parent, batch);
                        batch.Clear();
                        verts = 0;
                    }
                    batch.Add(p);
                    verts += p.v.Count;
                }
                if (batch.Count > 0) Emit(parent, batch);
            }

            static void Emit(Transform parent, List<MeshPart> batch)
            {
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var mesh = new Mesh { name = "Ambientacion" };
                if (batch.Count > 0)
                {
                    int total = 0;
                    foreach (var p in batch) total += p.v.Count;
                    if (total > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                }
                var tris = new List<int[]>();
                var mats = new Material[batch.Count];
                for (int i = 0; i < batch.Count; i++)
                {
                    var p = batch[i];
                    int baseIdx = v.Count;
                    v.AddRange(p.v);
                    n.AddRange(p.n);
                    var tri = new int[p.t.Count];
                    for (int k = 0; k < tri.Length; k++) tri[k] = p.t[k] + baseIdx;
                    tris.Add(tri);
                    mats[i] = p.material;
                }
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.subMeshCount = batch.Count;
                for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();

                var go = new GameObject("Decorado");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }
    }
}
