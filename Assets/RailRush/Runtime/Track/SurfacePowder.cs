using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Capa de polvo sobre la pista del rally, como en los dioramas de slot: Colacao en el de tierra y harina en el
    /// de nieve. Cada neumático que pasa la va apartando y deja surcos; donde el coche derrapa (curvas) aparta más
    /// y amontona el polvo hacia fuera. Las ranuras y sus pletinas quedan limpias (la guía y las trencillas barren).
    ///
    /// No hay la misma cantidad en todo el circuito: se acumula en el exterior de las curvas y junto a los bordes, y
    /// hay menos por dentro. Con cada pasada los coches lo empujan hacia fuera (más cuanto más derrapan), así que esos
    /// montones crecen vuelta a vuelta mientras la trazada se va limpiando.
    ///
    /// Física: el polvo que pisan las ruedas traseras quita agarre (en la trazada limpia se agarra más que en el
    /// montón) y frena al arrastrarlo. Al derrapar o pasar rápido se levanta una nube de polvo.
    ///
    /// Se guarda la cantidad de polvo en una rejilla a lo largo de la pista (2 mm de ancho × 3 mm de largo) repartida
    /// en tramos con su propia textura, y solo se suben a la GPU los tramos que han cambiado.
    /// </summary>
    public class SurfacePowder : MonoBehaviour
    {
        const float TexelLat = 0.002f;
        const float TexelLong = 0.003f;
        const int ChunkRows = 512;
        const float Height = 0.0014f;   // por encima de pletinas y líneas
        const float TireHalfWidth = 0.0042f;
        const float UploadInterval = 0.06f;
        const float MaxAmount = 2.6f;
        // Agarre según el polvo bajo las ruedas traseras: limpio ×1,12, capa entera ×0,87, montón gordo ×0,62.
        const float GripClean = 1.12f, GripPerAmount = 0.25f, MinGripScale = 0.55f;
        const float DragPerAmount = 0.12f;

        TrackPath path;
        TrackSurface surface;
        float maxHalf;
        int cols, rows;
        float[] amount;      // polvo por celda (1 = capa recién echada)
        byte[] grain;        // grano fijo de cada celda (para que no se vea liso)
        bool[] bare;         // ranuras, pletinas y fuera de la pista: ahí no se queda polvo
        int[] edgeLo, edgeHi; // primera y última celda con polvo de cada fila (bordes de la pista)
        Chunk[] chunks;
        float uploadTimer;
        Color32 baseColor, pileColor, thinColor;

        class Chunk
        {
            public Texture2D tex;
            public Color32[] px;
            public bool dirty;
        }

        class Tracked
        {
            public SlotCar car;
            public Transform[] wheels;
            public Vector2[] prev; // (s, lateral) de cada rueda en el fotograma anterior
            public bool[] hasPrev;
            public bool[] rear;
        }

        ParticleSystem dust;

        readonly List<Tracked> cars = new List<Tracked>();

        public TrackSurface Surface => surface;

        public static SurfacePowder Build(Transform trackRoot, TrackPath path, TrackSurface surface)
        {
            var go = new GameObject("Polvo " + SurfaceGrip.Name(surface));
            go.transform.SetParent(trackRoot, false);
            var p = go.AddComponent<SurfacePowder>();
            p.Init(path, surface);
            return p;
        }

        void Init(TrackPath p, TrackSurface s)
        {
            path = p;
            surface = s;
            if (s == TrackSurface.Nieve)
            {
                baseColor = new Color32(244, 243, 238, 255);
                pileColor = new Color32(226, 228, 233, 255);
                thinColor = new Color32(250, 250, 248, 255);
            }
            else
            {
                baseColor = new Color32(124, 78, 44, 255);   // Colacao
                pileColor = new Color32(96, 58, 32, 255);
                thinColor = new Color32(150, 104, 66, 255);
            }

            maxHalf = 0f;
            foreach (var smp in path.Samples) maxHalf = Mathf.Max(maxHalf, path.HalfWidth(smp));
            cols = Mathf.CeilToInt(2f * maxHalf / TexelLat) + 1;
            rows = Mathf.CeilToInt(path.Length / TexelLong);
            amount = new float[cols * rows];
            grain = new byte[cols * rows];
            bare = new bool[cols * rows];
            edgeLo = new int[rows];
            edgeHi = new int[rows];
            var rng = new System.Random(1234 + (int)s);
            for (int i = 0; i < grain.Length; i++) grain[i] = (byte)rng.Next(256);

            int nChunks = Mathf.CeilToInt(rows / (float)ChunkRows);
            chunks = new Chunk[nChunks];
            for (int c = 0; c < nChunks; c++) chunks[c] = BuildChunk(c);
            BuildDust();
            ResetPowder();
        }

        void BuildDust()
        {
            var go = new GameObject("Nube de polvo");
            go.transform.SetParent(transform, false);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 1500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = surface == TrackSurface.Nieve ? 0.08f : 0.15f; // la harina flota más
            main.startLifetime = 1f;
            main.startSize = 0.006f;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var col = dust.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));
            var limit = dust.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f; // el aire frena el polvo enseguida
            limit.limit = 0.05f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = MaterialLibrary.Ghost(Color.white);
            mat.name = "RR_Polvo_Nube";
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            dust.Play(); // sin emisión propia: solo las nubes que lanza Puff
        }

        void Puff(Vector3 worldPos, Vector3 worldVel, float amountMoved, float slide)
        {
            if (dust == null || amountMoved <= 0f) return;
            int n = Mathf.Min(6, Mathf.FloorToInt(amountMoved * (2f + 10f * slide) + Random.value));
            var col = (Color)baseColor;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + Random.insideUnitSphere * 0.004f,
                    velocity = worldVel * Random.Range(0.1f, 0.35f) + Vector3.up * Random.Range(0.03f, 0.12f) + Random.insideUnitSphere * 0.05f,
                    startSize = Random.Range(0.004f, 0.010f) * (surface == TrackSurface.Nieve ? 1.3f : 1f),
                    startLifetime = Random.Range(0.5f, 1.3f),
                    startColor = new Color(col.r * Random.Range(0.9f, 1.05f), col.g * Random.Range(0.9f, 1.05f), col.b * Random.Range(0.9f, 1.05f), 1f),
                };
                dust.Emit(ep, 1);
            }
        }

        /// <summary>
        /// Cuánto polvo se echa de partida en cada punto: más en el exterior de las curvas y junto a los bordes,
        /// menos por dentro, con manchas irregulares (como echado a mano).
        /// </summary>
        public static float InitialAmount(float curvature, float lateral, float halfWidth, float s, float grain01)
        {
            float x = Mathf.Clamp(lateral / Mathf.Max(1e-4f, halfWidth), -1f, 1f);
            float curve = Mathf.Clamp01(Mathf.Abs(curvature) * 0.3f);      // R 0,4 → 0,75; recta → 0
            float outward = x * Mathf.Sign(curvature);                     // +1 borde exterior, −1 borde interior
            float a = 0.75f;
            a += curve * (outward > 0f ? 0.95f * outward * outward + 0.2f * outward : 0.55f * outward);
            a += 0.22f * Mathf.Pow(Mathf.Abs(x), 4f);                      // se queda junto a los bordes
            a *= 0.75f + 0.5f * Mathf.PerlinNoise(s * 6.1f + 3.7f, lateral * 28f + 1.3f); // manchas
            a += 0.18f * (grain01 - 0.5f);
            return Mathf.Clamp(a, 0.15f, MaxAmount);
        }

        Chunk BuildChunk(int c)
        {
            var ch = new Chunk
            {
                tex = new Texture2D(cols, ChunkRows, TextureFormat.RGBA32, true)
                {
                    name = "Polvo_" + c,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 4,
                },
                px = new Color32[cols * ChunkRows],
            };

            // Malla del tramo: una tira a lo ancho de la pista, ligeramente por encima.
            float s0 = c * ChunkRows * TexelLong;
            float s1 = Mathf.Min(path.Length, (c + 1) * ChunkRows * TexelLong);
            int steps = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / 0.01f));
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float chunkLen = ChunkRows * TexelLong;
            for (int i = 0; i <= steps; i++)
            {
                float s = Mathf.Lerp(s0, s1, i / (float)steps);
                var smp = path.Evaluate(Mathf.Min(s, path.Length - 1e-4f));
                float hw = path.HalfWidth(smp);
                Vector3 up = smp.up * Height;
                verts.Add(smp.position + up - smp.right * hw);
                verts.Add(smp.position + up + smp.right * hw);
                norms.Add(smp.up); norms.Add(smp.up);
                float v = (s - s0) / chunkLen;
                uvs.Add(new Vector2(ColU(-hw), v));
                uvs.Add(new Vector2(ColU(hw), v));
                if (i > 0)
                {
                    int a = verts.Count - 4;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            var mesh = new Mesh { name = "Polvo_" + c };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("Tramo " + c);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mat = MaterialLibrary.Ghost(Color.white);
            mat.name = "RR_Polvo";
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", ch.tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", ch.tex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", surface == TrackSurface.Nieve ? 0.25f : 0.08f);
            // Encima de la pista y por debajo de los coches transparentes (fantasma).
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            mr.sharedMaterial = mat;
            return ch;
        }

        float ColU(float lateral) => (lateral + maxHalf) / (cols * TexelLat);

        /// <summary>Echa polvo nuevo en toda la pista (al empezar cada sesión).</summary>
        public void ResetPowder()
        {
            var layout = path.Layout;
            int nl = layout.LaneCount;
            float clear = TrackMeshBuilder.GrooveHalfWidth + TrackMeshBuilder.RailWidth + 0.0012f;
            for (int r = 0; r < rows; r++)
            {
                float s = (r + 0.5f) * TexelLong;
                var smp = path.Evaluate(Mathf.Min(s, path.Length - 1e-4f));
                float hw = path.HalfWidth(smp);
                var span = path.Pieces[Mathf.Clamp(smp.pieceIndex, 0, path.Pieces.Count - 1)];
                for (int c = 0; c < cols; c++)
                {
                    float lat = -maxHalf + (c + 0.5f) * TexelLat;
                    float g = grain[r * cols + c] / 255f;
                    float a = Mathf.Abs(lat) > hw - 0.002f ? 0f : InitialAmount(smp.curvature, lat, hw, s, g);
                    // Ranuras y pletinas limpias (también las cruzadas de los cambios de carril).
                    for (int i = 0; i < nl && a > 0f; i++)
                    {
                        float o = layout.LaneOffset(i);
                        if (Mathf.Abs(lat - path.LaneLateral(smp, o)) < clear) a = 0f;
                        if (span.piece.type == PieceType.LaneChange)
                        {
                            int j = layout.CrossLane(i);
                            if (j != i)
                            {
                                var (l, rr) = TrackMeshBuilder.CrossOffsets(smp, span, o, layout.LaneOffset(j));
                                if (Mathf.Abs(lat - (l + rr) * 0.5f) < clear) a = 0f;
                            }
                        }
                    }
                    amount[r * cols + c] = a;
                    bare[r * cols + c] = a <= 0f;
                }
                edgeLo[r] = Mathf.Clamp(Mathf.CeilToInt((-hw + 0.002f + maxHalf) / TexelLat), 0, cols - 1);
                edgeHi[r] = Mathf.Clamp(Mathf.FloorToInt((hw - 0.002f + maxHalf) / TexelLat) - 1, 0, cols - 1);
            }
            for (int c = 0; c < chunks.Length; c++) RepaintChunk(c);
            foreach (var t in cars) for (int w = 0; w < t.hasPrev.Length; w++) t.hasPrev[w] = false;
        }

        /// <summary>Sigue a un coche: sus ruedas abrirán surcos.</summary>
        public void Track(SlotCar car)
        {
            if (car == null) return;
            var wheels = car.Wheels;
            if (wheels == null || wheels.Count == 0) return;
            var arr = new Transform[wheels.Count];
            for (int i = 0; i < arr.Length; i++) arr[i] = wheels[i];
            // Ruedas traseras: las de detrás del centro (en ejes del coche, +z es hacia delante).
            var rear = new bool[arr.Length];
            float zMid = 0f;
            foreach (var w in arr) zMid += car.transform.InverseTransformPoint(w.position).z;
            zMid /= arr.Length;
            for (int i = 0; i < arr.Length; i++) rear[i] = car.transform.InverseTransformPoint(arr[i].position).z < zMid;
            cars.Add(new Tracked { car = car, wheels = arr, prev = new Vector2[arr.Length], hasPrev = new bool[arr.Length], rear = rear });
        }

        public void ClearCars() => cars.Clear();

        /// <summary>Polvo que queda en un punto de la pista (0 = limpio, 1 = capa entera).</summary>
        public float AmountAt(float s, float lateral)
        {
            s = Mathf.Repeat(s, path.Length);
            int r = Mathf.Clamp((int)(s / TexelLong), 0, rows - 1);
            int c = Mathf.Clamp((int)((lateral + maxHalf) / TexelLat), 0, cols - 1);
            return amount[r * cols + c];
        }

        void LateUpdate()
        {
            var root = transform.parent;
            for (int ci = cars.Count - 1; ci >= 0; ci--)
            {
                var t = cars[ci];
                if (t.car == null) { cars.RemoveAt(ci); continue; }
                bool active = t.car.State == CarState.OnTrack && Mathf.Abs(t.car.Speed) > 0.03f;
                float rearPowder = 0f;
                int rearCount = 0;
                // Cuanto más derrapa, más polvo aparta (en las curvas se ven los surcos).
                float slide = Mathf.Clamp01(Mathf.Abs(t.car.SlipAngle) / 14f);
                var carSmp = path.Evaluate(t.car.S);
                Vector3 carLocal = root.InverseTransformPoint(t.car.transform.position);
                for (int w = 0; w < t.wheels.Length; w++)
                {
                    if (!active || t.wheels[w] == null) { t.hasPrev[w] = false; continue; }
                    Vector3 p = root.InverseTransformPoint(t.wheels[w].position);
                    float s = t.car.S + Vector3.Dot(p - carLocal, carSmp.forward);
                    var smp = path.Evaluate(Mathf.Repeat(s, path.Length));
                    float lat = Vector3.Dot(p - smp.position, smp.right);
                    var cur = new Vector2(Mathf.Repeat(s, path.Length), lat);
                    if (t.rear[w]) { rearPowder += AmountAt(cur.x, cur.y); rearCount++; }
                    if (t.hasPrev[w])
                    {
                        float ds = cur.x - t.prev[w].x;
                        if (ds < -path.Length * 0.5f) ds += path.Length;
                        if (Mathf.Abs(ds) < 0.25f)
                        {
                            bool rear = t.rear[w];
                            float k = 0.10f + (rear ? 0.5f : 0.25f) * slide;
                            // La rueda se mueve de lado respecto a su carril cuando la cola se abre.
                            float laneNow = path.LaneLateral(smp, t.car.LaneOffset);
                            float lanePrev = path.LaneLateral(path.Evaluate(t.prev[w].x), t.car.LaneOffset);
                            float side = (cur.y - t.prev[w].y) - (laneNow - lanePrev);
                            // En curva el neumático empuja hacia fuera (más si derrapa): ahí se va amontonando.
                            float push = Mathf.Sign(smp.curvature) * Mathf.Clamp01(Mathf.Abs(smp.curvature) * 0.3f) * (0.35f + 0.65f * slide);
                            float moved = Sweep(t.prev[w].x, t.prev[w].y, ds, cur.y - t.prev[w].y, k, side, push, slide);
                            float speedFactor = Mathf.Clamp01((Mathf.Abs(t.car.Speed) - 0.8f) / 2.5f);
                            if (rear || slide > 0.3f)
                                Puff(t.wheels[w].position, root.TransformDirection(smp.forward * t.car.Speed + smp.right * Mathf.Sign(push + side) * slide * 0.6f),
                                     moved * (0.4f + speedFactor), slide);
                        }
                    }
                    t.prev[w] = cur;
                    t.hasPrev[w] = true;
                }
                // Física del polvo: agarre y arrastre según lo que pisan las ruedas traseras.
                if (rearCount > 0 && active)
                {
                    float a = rearPowder / rearCount;
                    t.car.SurfaceGripScale = Mathf.Max(MinGripScale, GripClean - GripPerAmount * a);
                    t.car.SurfaceDrag = DragPerAmount * a;
                }
                else if (t.car.State != CarState.OnTrack)
                {
                    t.car.SurfaceGripScale = 1f;
                    t.car.SurfaceDrag = 0f;
                }
            }

            uploadTimer += Time.deltaTime;
            if (uploadTimer < UploadInterval) return;
            uploadTimer = 0f;
            for (int c = 0; c < chunks.Length; c++)
            {
                if (!chunks[c].dirty) continue;
                chunks[c].tex.SetPixels32(chunks[c].px);
                chunks[c].tex.Apply(true);
                chunks[c].dirty = false;
            }
        }

        /// <summary>Barre el polvo bajo un neumático entre dos puntos y lo amontona a los lados.</summary>
        float Sweep(float s0, float lat0, float ds, float dlat, float strength, float sideMove, float curvePush, float slide)
        {
            float total = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(ds) / TexelLong));
            int halfCols = Mathf.CeilToInt(TireHalfWidth / TexelLat);
            int pileCols = halfCols + 2;
            // Hacia dónde va el polvo apartado: lo que se mueve la rueda de lado y el empuje hacia fuera de la curva.
            float bias = Mathf.Clamp(sideMove / 0.002f + curvePush * 1.6f, -1f, 1f);
            // Al derrapar parte del polvo sale despedido más lejos (se va acumulando en el exterior).
            int sprayCols = Mathf.RoundToInt(3 + 9 * slide);
            for (int i = 1; i <= steps; i++)
            {
                float u = i / (float)steps;
                float s = Mathf.Repeat(s0 + ds * u, path.Length);
                float lat = lat0 + dlat * u;
                int r = Mathf.Clamp((int)(s / TexelLong), 0, rows - 1);
                float cf = (lat + maxHalf) / TexelLat - 0.5f;
                int cc = Mathf.RoundToInt(cf);
                float removed = 0f;
                for (int dc = -halfCols; dc <= halfCols; dc++)
                {
                    int c = cc + dc;
                    if (c < 0 || c >= cols) continue;
                    float d = Mathf.Abs(c - cf) * TexelLat / TireHalfWidth;
                    if (d > 1f) continue;
                    int idx = r * cols + c;
                    float take = amount[idx] * strength * (1f - 0.4f * d * d);
                    amount[idx] -= take;
                    removed += take;
                    Paint(r, c);
                }
                if (removed <= 0f) continue;
                total += removed;
                // El polvo apartado se amontona en los bordes del surco (más del lado hacia el que empuja)...
                float left = removed * 0.5f * (1f - bias), right = removed * 0.5f * (1f + bias);
                float near = 0.55f - 0.25f * slide, far = 0.37f + 0.25f * slide; // ...y el resto, más lejos (8 % al aire)
                for (int k = halfCols + 1; k <= pileCols; k++)
                {
                    float share = near / (pileCols - halfCols);
                    Deposit(r, cc - k, left * share);
                    Deposit(r, cc + k, right * share);
                }
                for (int k = 1; k <= sprayCols; k++)
                {
                    float share = far * 2f * (sprayCols + 1 - k) / (sprayCols * (sprayCols + 1f));
                    Deposit(r, cc - pileCols - k, left * share);
                    Deposit(r, cc + pileCols + k, right * share);
                }
            }
            return total;
        }

        void Deposit(int r, int c, float add)
        {
            // El borde de la pista (bordillo, guardarraíl) para el polvo: se amontona ahí en vez de caerse.
            c = Mathf.Clamp(c, edgeLo[r], edgeHi[r]);
            int idx = r * cols + c;
            if (bare[idx]) return; // no se queda en la ranura ni fuera de la pista
            amount[idx] = Mathf.Min(MaxAmount, amount[idx] + add);
            Paint(r, c);
        }

        void Paint(int r, int c)
        {
            int chunk = r / ChunkRows;
            var ch = chunks[chunk];
            ch.px[(r - chunk * ChunkRows) * cols + c] = Shade(r * cols + c);
            ch.dirty = true;
        }

        void RepaintChunk(int chunk)
        {
            var ch = chunks[chunk];
            int r0 = chunk * ChunkRows;
            for (int lr = 0; lr < ChunkRows; lr++)
            {
                int r = r0 + lr;
                for (int c = 0; c < cols; c++)
                    ch.px[lr * cols + c] = r < rows ? Shade(r * cols + c) : new Color32(0, 0, 0, 0);
            }
            ch.dirty = true;
            ch.tex.SetPixels32(ch.px);
            ch.tex.Apply(true);
            ch.dirty = false;
        }

        Color32 Shade(int idx)
        {
            float a = amount[idx];
            float g = grain[idx] / 255f;
            // Opacidad: capa fina = granos sueltos; capa entera = cubre; montón = más oscuro (sombra del borde).
            float alpha = Mathf.Clamp01((a - 0.04f) / 0.5f);
            alpha = alpha * alpha * (3f - 2f * alpha);
            alpha *= 0.82f + 0.18f * g;
            if (a < 0.45f) alpha *= Mathf.Clamp01(g * 1.6f - (0.45f - a)); // polvo suelto, a puntos
            Color32 col;
            if (a > 1.15f) col = Color32.Lerp(baseColor, pileColor, Mathf.Clamp01((a - 1.15f) / 1.2f));
            else if (a < 0.6f) col = Color32.Lerp(thinColor, baseColor, a / 0.6f);
            else col = baseColor;
            // Grano: el Colacao es más irregular; la harina, más fina y uniforme.
            float j = surface == TrackSurface.Nieve ? 0.97f + 0.06f * g : 0.92f + 0.16f * g;
            col.r = (byte)Mathf.Min(255, col.r * j);
            col.g = (byte)Mathf.Min(255, col.g * j);
            col.b = (byte)Mathf.Min(255, col.b * j);
            col.a = (byte)(alpha * 255f);
            return col;
        }
    }
}
