using System.Collections.Generic;
using RailRush.Util;
using RailRush.Cars;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Ambientación del rally: un diorama de montaña como los de las maquetas de slot. Terreno con relieve que se
    /// adapta a la pista (terraplenes donde la pista va alta, desmontes donde pasa por debajo del puente), rocas,
    /// bosque, balas de paja por fuera de las horquillas, cinta de balizamiento, arco de salida y el corte del
    /// diorama con sus capas de tierra. Cambia con la superficie: verde en asfalto, seco y ocre en tierra, nevado
    /// en nieve (rocas y árboles con nieve encima y nieve apartada en las cunetas).
    /// </summary>
    public static partial class TrackScenery
    {
        const float TerrainCell = 0.02f;
        const float TerrainBelowDeck = 0.004f;  // el terreno queda justo por debajo del tablero de la pista
        // Altura mínima del monte sobre la mesa: a ras (y = 0) se peleaba con el tablero en el visor y parpadeaba,
        // sobre todo en el llano del helipuerto y en la nieve.
        const float TerrainMinLift = 0.003f;
        const float FillSlope = 0.85f;          // terraplén (cae al alejarse de la pista)
        const float CutSlope = 1.6f;            // desmonte (sube al alejarse de la pista; solo aprieta junto a la pista de abajo del puente)
        const float Shoulder = 0.03f;           // arcén llano a la altura de la pista antes del talud

        /// <summary>Altura del terreno del último diorama de rally (para colocar cosas encima).</summary>
        sealed class RallyTerrain
        {
            public Rect area;
            public int nx, nz;
            public float[] h;

            public float Height(Vector2 p)
            {
                float fx = Mathf.Clamp((p.x - area.xMin) / TerrainCell, 0f, nx - 1.001f);
                float fz = Mathf.Clamp((p.y - area.yMin) / TerrainCell, 0f, nz - 1.001f);
                int ix = (int)fx, iz = (int)fz;
                float u = fx - ix, v = fz - iz;
                float a = h[iz * nx + ix], b = h[iz * nx + ix + 1];
                float c = h[(iz + 1) * nx + ix], d = h[(iz + 1) * nx + ix + 1];
                return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            }

            public float Slope(Vector2 p)
            {
                const float e = TerrainCell * 1.5f; // algo más ancho que la celda: pendiente sin dibujo de rejilla
                float dx = Height(p + new Vector2(e, 0f)) - Height(p - new Vector2(e, 0f));
                float dz = Height(p + new Vector2(0f, e)) - Height(p - new Vector2(0f, e));
                return new Vector2(dx, dz).magnitude / (2f * e);
            }
        }

        struct RallyPalette
        {
            public Color grassA, grassB, dirt, rock, rockDark, verge, soil, soilDark, foliageA, foliageB, foliageC, trunk;
            public bool snow;
        }

        static RallyPalette PaletteFor(TrackSurface s)
        {
            switch (s)
            {
                case TrackSurface.Tierra:
                    return new RallyPalette
                    {
                        grassA = new Color(0.62f, 0.55f, 0.31f), grassB = new Color(0.50f, 0.47f, 0.25f),
                        dirt = new Color(0.58f, 0.39f, 0.22f), rock = new Color(0.60f, 0.50f, 0.42f), rockDark = new Color(0.42f, 0.35f, 0.29f),
                        verge = new Color(0.55f, 0.36f, 0.20f), soil = new Color(0.46f, 0.30f, 0.17f), soilDark = new Color(0.30f, 0.19f, 0.11f),
                        foliageA = new Color(0.20f, 0.30f, 0.14f), foliageB = new Color(0.27f, 0.34f, 0.16f), foliageC = new Color(0.33f, 0.38f, 0.20f),
                        trunk = new Color(0.36f, 0.24f, 0.14f),
                    };
                case TrackSurface.Nieve:
                    return new RallyPalette
                    {
                        grassA = new Color(0.94f, 0.96f, 0.99f), grassB = new Color(0.86f, 0.90f, 0.96f),
                        dirt = new Color(0.72f, 0.74f, 0.78f), rock = new Color(0.45f, 0.46f, 0.50f), rockDark = new Color(0.30f, 0.31f, 0.35f),
                        verge = new Color(0.80f, 0.82f, 0.86f), soil = new Color(0.40f, 0.30f, 0.22f), soilDark = new Color(0.26f, 0.19f, 0.14f),
                        foliageA = new Color(0.07f, 0.22f, 0.13f), foliageB = new Color(0.10f, 0.27f, 0.16f), foliageC = new Color(0.06f, 0.18f, 0.12f),
                        trunk = new Color(0.30f, 0.21f, 0.14f), snow = true,
                    };
                default:
                    return new RallyPalette
                    {
                        grassA = new Color(0.31f, 0.52f, 0.21f), grassB = new Color(0.22f, 0.42f, 0.16f),
                        dirt = new Color(0.47f, 0.36f, 0.24f), rock = new Color(0.55f, 0.54f, 0.52f), rockDark = new Color(0.38f, 0.37f, 0.36f),
                        verge = new Color(0.44f, 0.38f, 0.27f), soil = new Color(0.42f, 0.29f, 0.18f), soilDark = new Color(0.27f, 0.18f, 0.11f),
                        foliageA = new Color(0.09f, 0.30f, 0.13f), foliageB = new Color(0.13f, 0.38f, 0.15f), foliageC = new Color(0.07f, 0.24f, 0.12f),
                        trunk = new Color(0.36f, 0.24f, 0.14f),
                    };
            }
        }

        static void BuildRallyDiorama(Context ctx, Transform parent)
        {
            var pal = PaletteFor(ctx.Path.Layout.surface);
            Helipad = FindHelipad(ctx);
            if (Helipad.HasValue)
            {
                ctx.Occupy(Helipad.Value, HelipadRadius + 0.03f);
                ctx.NoGrass(Helipad.Value, HelipadRadius + 0.06f);
            }

            var terrain = BuildTerrain(ctx, parent, pal);
            BuildStartArch(ctx, terrain);
            BuildHayBales(ctx, terrain);
            BuildTape(ctx, terrain);
            if (pal.snow) BuildSnowBanks(ctx, terrain);
            BuildRocks(ctx, terrain, pal);
            BuildRallyTrees(ctx, terrain, pal);
            // Hierba (no en la nieve): verde en asfalto, seca en tierra; no en la roca ni en las laderas fuertes.
            if (!pal.snow)
                BuildGrass(ctx, p => terrain.Height(p),
                    ctx.Path.Layout.surface == TrackSurface.Tierra ? GrassField.Palette.Dry : GrassField.Palette.Green,
                    p => terrain.Slope(p) < 0.8f && terrain.Height(p) < 0.17f);
        }

        // ------------------------------------------------------------------ terreno

        static float Fbm(float x, float z, float ox, float oz)
        {
            float n = Mathf.PerlinNoise(ox + x * 1.1f, oz + z * 1.1f)
                      + 0.5f * Mathf.PerlinNoise(ox * 1.7f + x * 2.6f, oz * 1.3f + z * 2.6f)
                      + 0.25f * Mathf.PerlinNoise(ox * 0.6f + x * 6.0f, oz * 0.9f + z * 6.0f);
            return n / 1.75f;
        }

        /// <summary>Monte "natural" (sin pista): lomas y picos, más altos hacia el fondo del tablero.</summary>
        static float NaturalHeight(Vector2 p, Rect area, float ox, float oz)
        {
            float n = Fbm(p.x, p.y, ox, oz);
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(oz + p.x * 0.9f, ox + p.y * 0.9f) - 1f); // crestas
            float edge = Mathf.Min(Mathf.Min(p.x - area.xMin, area.xMax - p.x), Mathf.Min(p.y - area.yMin, area.yMax - p.y));
            float rim = 1f - Mathf.Clamp01(edge / 0.5f); // sube un poco hacia el borde del diorama
            float h = 0.015f + 0.16f * Mathf.Pow(n, 1.8f) + 0.06f * ridge * n + 0.05f * rim * n;
            return Mathf.Max(0f, h);
        }

        static RallyTerrain BuildTerrain(Context ctx, Transform parent, RallyPalette pal)
        {
            var area = ctx.Area;
            var t = new RallyTerrain { area = area };
            t.nx = Mathf.Max(2, Mathf.CeilToInt(area.width / TerrainCell) + 1);
            t.nz = Mathf.Max(2, Mathf.CeilToInt(area.height / TerrainCell) + 1);
            t.h = new float[t.nx * t.nz];
            var caps = new float[t.h.Length];
            var floors = new float[t.h.Length];
            float ox = ctx.Range(0f, 50f), oz = ctx.Range(0f, 50f);
            float footprint = EdgeHalf + 0.01f;
            var near = new List<(float d, float y)>();
            for (int iz = 0; iz < t.nz; iz++)
            for (int ix = 0; ix < t.nx; ix++)
            {
                var p = new Vector2(area.xMin + ix * TerrainCell, area.yMin + iz * TerrainCell);
                float natural = NaturalHeight(p, area, ox, oz);
                ctx.Nearby(p, 0.45f, near);
                // Junto a la pista el monte se allana (la carretera va por el fondo del valle y a media ladera,
                // no metida en una trinchera); las lomas crecen en los huecos grandes.
                float dMin = 0.45f;
                foreach (var (d, _) in near) dMin = Mathf.Min(dMin, d);
                float away = Mathf.Clamp01((dMin - footprint - Shoulder) / 0.4f);
                natural *= away * away * (3f - 2f * away);
                // Terraplén: donde la pista va alta, el terreno la sostiene y cae hacia fuera.
                float fill = 0f;
                // Desmonte: el terreno nunca tapa la pista (tampoco la que pasa por debajo del puente).
                float cap = float.MaxValue;
                // Apoyo firme bajo el tablero, con caída continua (sin escalones) para el suavizado.
                float core = 0f;
                foreach (var (d, y) in near)
                {
                    core = Mathf.Max(core, y - TerrainBelowDeck - 2.5f * Mathf.Max(0f, d - (EdgeHalf - 0.02f)));
                    float out_ = Mathf.Max(0f, d - footprint - Shoulder);
                    fill = Mathf.Max(fill, y - TerrainBelowDeck - FillSlope * out_);
                    cap = Mathf.Min(cap, y - TerrainBelowDeck + CutSlope * out_);
                }
                if (Helipad.HasValue)
                {
                    float dh = Vector2.Distance(p, Helipad.Value) - (HelipadRadius + 0.04f);
                    cap = Mathf.Min(cap, TerrainMinLift + Mathf.Max(0f, dh) * CutSlope);
                }
                float hgt = Mathf.Min(Mathf.Max(natural, fill), cap);
                int idx = iz * t.nx + ix;
                t.h[idx] = Mathf.Max(TerrainMinLift, hgt);
                caps[idx] = Mathf.Max(TerrainMinLift, cap);
                // Bajo el tablero el terreno sostiene la pista (no se suaviza por debajo de eso).
                floors[idx] = Mathf.Max(TerrainMinLift, Mathf.Min(core, cap));
            }

            // Suavizado: quita los dientes de sierra de la rejilla en terraplenes y desmontes, sin dejar que el
            // terreno suba por encima de la pista ni baje por debajo del arcén.
            var tmp = new float[t.h.Length];
            for (int pass = 0; pass < 3; pass++)
            {
                for (int iz = 0; iz < t.nz; iz++)
                for (int ix = 0; ix < t.nx; ix++)
                {
                    float sum = 0f, wsum = 0f;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = ix + dx, z = iz + dz;
                        if (x < 0 || z < 0 || x >= t.nx || z >= t.nz) continue;
                        float w = (dx == 0 ? 2f : 1f) * (dz == 0 ? 2f : 1f);
                        sum += t.h[z * t.nx + x] * w;
                        wsum += w;
                    }
                    int i = iz * t.nx + ix;
                    tmp[i] = Mathf.Clamp(sum / wsum, floors[i], caps[i]);
                }
                System.Array.Copy(tmp, t.h, tmp.Length);
            }

            // Malla del terreno (UV en planta) con su textura pintada según altura, pendiente y superficie.
            var verts = new Vector3[t.nx * t.nz];
            var uvs = new Vector2[verts.Length];
            for (int iz = 0; iz < t.nz; iz++)
            for (int ix = 0; ix < t.nx; ix++)
            {
                int i = iz * t.nx + ix;
                verts[i] = new Vector3(area.xMin + ix * TerrainCell, t.h[i], area.yMin + iz * TerrainCell);
                uvs[i] = new Vector2(ix / (float)(t.nx - 1), iz / (float)(t.nz - 1));
            }
            var tris = new List<int>((t.nx - 1) * (t.nz - 1) * 6);
            for (int iz = 0; iz < t.nz - 1; iz++)
            for (int ix = 0; ix < t.nx - 1; ix++)
            {
                int a = iz * t.nx + ix, b = a + 1, c = a + t.nx, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var mesh = new Mesh { name = "Terreno rally", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Terreno");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var baked = TerrainTexture(ctx, t, pal, ox, oz);
            // De cerca, el grano real de Poly Haven (hierba, hierba seca o monte) sobre el horneado.
            string detail = pal.snow ? null : ctx.Path.Layout.surface == TrackSurface.Tierra ? GroundTextures.Monte : GroundTextures.Hierba;
            mr.sharedMaterial = (detail != null ? GroundTextures.TerrainMaterial(baked, detail, area.size, 0.3f, 0.05f) : null)
                                ?? MaterialLibrary.LitTextured(baked, pal.snow ? 0.35f : 0.05f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // Los coches que se salen caen sobre el monte, no lo atraviesan.
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.sharedMaterial = new PhysicsMaterial("Monte") { dynamicFriction = 0.7f, staticFriction = 0.8f, bounciness = 0.1f };

            BuildDioramaSides(ctx, t, pal);
            return t;
        }

        static Texture2D TerrainTexture(Context ctx, RallyTerrain t, RallyPalette pal, float ox, float oz)
        {
            float aspect = t.area.width / Mathf.Max(0.01f, t.area.height);
            // Con texturas realistas (Poly Haven) se hornea a más resolución para que se vea su grano.
            int res = pal.snow ? 1024 : 1536;
            int w = aspect >= 1f ? res : Mathf.Max(256, Mathf.RoundToInt(res * aspect));
            int hgt = aspect >= 1f ? Mathf.Max(256, Mathf.RoundToInt(res / aspect)) : res;
            // Hierba (verde o seca en la versión de tierra) y tierra reales; se usa su dibujo y se conserva el tono de la
            // paleta (color / color medio de la textura). Sin texturas legibles, se queda la paleta de siempre.
            // Se leen aunque no se hayan importado legibles (copia por la GPU). La tierra es "Brown Mud Dry" de Poly Haven.
            var grassTex = pal.snow ? null : GroundTextures.ReadableAlbedo(ctx.Path.Layout.surface == TrackSurface.Tierra ? GroundTextures.Seca : GroundTextures.Hierba);
            var dirtTex = pal.snow ? null : GroundTextures.ReadableAlbedo(GroundTextures.Monte) ?? GroundTextures.ReadableAlbedo(GroundTextures.Tierra);
            Color grassMean = grassTex != null ? grassTex.GetPixel(0, 0, grassTex.mipmapCount - 1) : Color.white;
            Color dirtMean = dirtTex != null ? dirtTex.GetPixel(0, 0, dirtTex.mipmapCount - 1) : Color.white;
            const float tile = 0.45f;
            int mip = 2;
            var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, true)
            {
                name = "Terreno_" + ctx.Path.Layout.surface,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var px = new Color32[w * hgt];
            var rng = new System.Random(77);
            for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(t.area.xMin + (x + 0.5f) / w * t.area.width, t.area.yMin + (y + 0.5f) / hgt * t.area.height);
                float h = t.Height(p);
                float slope = t.Slope(p);
                float clear = ctx.Clearance(p, 0.12f);
                float n1 = Mathf.PerlinNoise(ox + p.x * 9f, oz + p.y * 9f);
                float n2 = Mathf.PerlinNoise(oz + p.x * 31f, ox + p.y * 31f);
                float grain = (float)rng.NextDouble();

                Color c = Color.Lerp(pal.grassA, pal.grassB, Mathf.Clamp01(n1 * 1.3f - 0.15f));
                if (grassTex != null) c = Detail(c, GroundTextures.Sample(grassTex, p, tile, mip), grassMean);
                // Calvas de tierra en las lomas.
                float bare = Mathf.Clamp01((Mathf.PerlinNoise(ox * 0.5f + p.x * 4f, oz * 0.5f + p.y * 4f) - 0.62f) * 5f);
                var dirt = dirtTex != null ? Detail(pal.dirt, GroundTextures.Sample(dirtTex, p * 1.3f, tile, mip), dirtMean) : pal.dirt;
                c = Color.Lerp(c, dirt, bare * 0.8f);
                // Roca en las pendientes fuertes y en lo alto.
                float rock = Mathf.Clamp01((slope - (pal.snow ? 1.15f : 0.85f)) * 2.5f) + Mathf.Clamp01((h - 0.17f) * 18f) * 0.6f;
                c = Color.Lerp(c, Color.Lerp(pal.rock, pal.rockDark, n2), Mathf.Clamp01(rock));
                // Cuneta pisada junto a la pista.
                float verge = 1f - Mathf.Clamp01((clear - EdgeHalf) / 0.03f);
                c = Color.Lerp(c, pal.verge, verge * 0.85f);
                // Grano fino (hierba, gravilla o cristales de nieve); con textura real, casi no hace falta.
                float j = pal.snow ? 0.97f + 0.06f * grain : grassTex != null ? 0.96f + 0.08f * grain : 0.9f + 0.2f * grain;
                c *= j * (0.92f + 0.16f * n2);
                if (pal.snow) c = Color.Lerp(c, new Color(0.80f, 0.86f, 0.97f), Mathf.Clamp01(slope * 0.25f)); // sombra azulada
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Tono de la paleta con el dibujo de una textura real (su color dividido por el color medio).</summary>
        static Color Detail(Color tone, Color texel, Color mean)
        {
            float k = 0.85f; // cuánto se respeta el color propio de la textura frente al tono de la paleta
            var ratio = new Color(texel.r / Mathf.Max(0.02f, mean.r), texel.g / Mathf.Max(0.02f, mean.g), texel.b / Mathf.Max(0.02f, mean.b));
            float lum = (ratio.r * 0.3f + ratio.g * 0.59f + ratio.b * 0.11f);
            var mono = new Color(lum, lum, lum);
            var r = Color.Lerp(mono, ratio, k);
            return new Color(Mathf.Clamp01(tone.r * r.r), Mathf.Clamp01(tone.g * r.g), Mathf.Clamp01(tone.b * r.b), 1f);
        }

        /// <summary>Cantos del diorama: el corte del terreno con sus capas de tierra y un marco de madera.</summary>
        static void BuildDioramaSides(Context ctx, RallyTerrain t, RallyPalette pal)
        {
            var soil = ctx.Mesh.Get("rally_tierra_corte", pal.soil, 0.05f);
            var soilDark = ctx.Mesh.Get("rally_tierra_corte_oscura", pal.soilDark, 0.05f);
            var grass = ctx.Mesh.Get("rally_corte_cesped", Color.Lerp(pal.grassA, pal.grassB, 0.5f), pal.snow ? 0.3f : 0.05f);
            var wood = ctx.Mesh.Get("rally_marco", new Color(0.30f, 0.19f, 0.10f), 0.35f);
            var a = t.area;
            void Edge(Vector2 from, Vector2 to, Vector3 outward)
            {
                float len = Vector2.Distance(from, to);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / TerrainCell));
                for (int i = 0; i < n; i++)
                {
                    var p0 = Vector2.Lerp(from, to, i / (float)n);
                    var p1 = Vector2.Lerp(from, to, (i + 1) / (float)n);
                    float h0 = t.Height(p0), h1 = t.Height(p1);
                    var b0 = new Vector3(p0.x, 0f, p0.y) + outward * 0.0005f;
                    var b1 = new Vector3(p1.x, 0f, p1.y) + outward * 0.0005f;
                    // Capa de césped/nieve arriba, tierra y una veta oscura abajo.
                    float g0 = Mathf.Min(h0, 0.006f), g1 = Mathf.Min(h1, 0.006f);
                    float m0 = h0 * 0.45f, m1 = h1 * 0.45f;
                    if (h0 + h1 < 0.001f) continue;
                    soilDark.Quad(b0, b1, b1 + Vector3.up * m1, b0 + Vector3.up * m0, outward);
                    soil.Quad(b0 + Vector3.up * m0, b1 + Vector3.up * m1, b1 + Vector3.up * (h1 - g1), b0 + Vector3.up * (h0 - g0), outward);
                    grass.Quad(b0 + Vector3.up * (h0 - g0), b1 + Vector3.up * (h1 - g1), b1 + Vector3.up * h1, b0 + Vector3.up * h0, outward);
                }
                // Listón del marco, al ras del tablero.
                var c0 = new Vector3(from.x, 0f, from.y) + outward * 0.006f;
                var c1 = new Vector3(to.x, 0f, to.y) + outward * 0.006f;
                var mid = (c0 + c1) * 0.5f + Vector3.up * 0.009f;
                var dir = (c1 - c0);
                wood.Box(mid, new Vector3(0.012f, 0.018f, dir.magnitude + 0.024f), Quaternion.LookRotation(dir.normalized));
            }
            Edge(new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), Vector3.back);
            Edge(new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMax), Vector3.right);
            Edge(new Vector2(a.xMax, a.yMax), new Vector2(a.xMin, a.yMax), Vector3.forward);
            Edge(new Vector2(a.xMin, a.yMax), new Vector2(a.xMin, a.yMin), Vector3.left);
        }

        // ------------------------------------------------------------------ atrezo de rally

        static Vector3 OnTerrain(RallyTerrain t, Vector2 p, float lift = 0f) => new Vector3(p.x, t.Height(p) + lift, p.y);

        /// <summary>Arco de salida del tramo, pasado el semáforo, con los colores de RailRush.</summary>
        static void BuildStartArch(Context ctx, RallyTerrain t)
        {
            var blue = ctx.Mesh.Get("rally_azul", new Color(0.16f, 0.66f, 1f), 0.4f);
            var amber = ctx.Mesh.Get("rally_ambar", new Color(1f, 0.70f, 0.10f), 0.4f);
            var dark = ctx.Mesh.Get("rally_oscuro", new Color(0.08f, 0.09f, 0.14f), 0.3f);
            var smp = ctx.Path.Evaluate(Mathf.Min(0.26f, ctx.Path.Length * 0.05f));
            var fwd = new Vector3(smp.forward.x, 0f, smp.forward.z).normalized;
            var right = new Vector3(smp.right.x, 0f, smp.right.z).normalized;
            float half = ctx.Path.HalfWidth(smp) + 0.035f;
            float top = smp.position.y + 0.115f;
            var rot = Quaternion.LookRotation(fwd);
            for (int side = -1; side <= 1; side += 2)
            {
                var basePos = smp.position + right * side * half;
                float ground = t.Height(new Vector2(basePos.x, basePos.z));
                float hh = top - ground;
                var center = new Vector3(basePos.x, ground + hh * 0.5f, basePos.z);
                blue.Box(center, new Vector3(0.016f, hh, 0.016f), rot);
                dark.Box(new Vector3(basePos.x, ground + 0.004f, basePos.z), new Vector3(0.03f, 0.008f, 0.03f), rot);
                ctx.Solid(center, new Vector3(0.016f, hh, 0.016f), rot);
                ctx.Occupy(new Vector2(basePos.x, basePos.z), 0.03f);
            }
            var mid = new Vector3(smp.position.x, top + 0.012f, smp.position.z);
            float span = 2f * half + 0.016f;
            amber.Box(mid, new Vector3(span, 0.028f, 0.006f), rot * Quaternion.identity);
            dark.Box(mid + Vector3.up * 0.016f, new Vector3(span, 0.004f, 0.008f), rot);
            dark.Box(mid - Vector3.up * 0.016f, new Vector3(span, 0.004f, 0.008f), rot);
        }

        /// <summary>Balas de paja por fuera de las curvas cerradas (protegen como en los tramos de verdad).</summary>
        static void BuildHayBales(Context ctx, RallyTerrain t)
        {
            var straw = ctx.Mesh.Get("rally_paja", new Color(0.86f, 0.74f, 0.42f), 0.05f);
            var strawDark = ctx.Mesh.Get("rally_paja_oscura", new Color(0.74f, 0.62f, 0.33f), 0.05f);
            int k = 0;
            foreach (var c in FindCorners(ctx.Path))
            {
                float side = Mathf.Sign(c.angle); // exterior de la curva
                for (float s = c.start + 0.05f; s < c.end - 0.03f; s += 0.034f)
                {
                    var smp = ctx.Path.Evaluate(s);
                    var right = new Vector3(smp.right.x, 0f, smp.right.z).normalized;
                    var pos = smp.position + right * side * (ctx.Path.HalfWidth(smp) + 0.022f);
                    var p2 = new Vector2(pos.x, pos.z);
                    if (ctx.Clearance(p2, 0.3f, s, 0.3f) < EdgeHalf + 0.03f) continue; // no invadir otra parte de la pista
                    if (!ctx.InArea(p2, 0.02f)) continue;
                    var fwd = new Vector3(smp.forward.x, 0f, smp.forward.z).normalized;
                    var rot = Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, ctx.Range(-6f, 6f), 0f);
                    var size = new Vector3(0.016f, 0.012f, 0.03f);
                    var center = OnTerrain(t, p2, size.y * 0.5f - 0.001f);
                    ((k++ & 1) == 0 ? straw : strawDark).Box(center, size, rot);
                    ctx.Solid(center, size, rot);
                    ctx.Occupy(p2, 0.02f);
                }
            }
        }

        /// <summary>Cinta de balizamiento roja y blanca en las rectas, a distancia de seguridad.</summary>
        static void BuildTape(Context ctx, RallyTerrain t)
        {
            var red = ctx.Mesh.Get("rally_cinta_roja", new Color(0.85f, 0.10f, 0.08f), 0.3f);
            var white = ctx.Mesh.Get("rally_cinta_blanca", new Color(0.95f, 0.95f, 0.95f), 0.3f);
            var post = ctx.Mesh.Get("rally_poste", new Color(0.55f, 0.40f, 0.24f), 0.2f);
            var path = ctx.Path;
            int side = 1;
            foreach (var span in path.Pieces)
            {
                if (span.piece.type != PieceType.Straight || span.Length < 0.3f) continue;
                side = -side;
                Vector3? prevTop = null;
                int seg = 0;
                for (float s = span.start + 0.06f; s <= span.end - 0.06f; s += 0.09f)
                {
                    var smp = path.Evaluate(s);
                    var right = new Vector3(smp.right.x, 0f, smp.right.z).normalized;
                    var pos = smp.position + right * side * (path.HalfWidth(smp) + 0.07f);
                    var p2 = new Vector2(pos.x, pos.z);
                    if (!ctx.InArea(p2, 0.02f) || ctx.Clearance(p2, 0.3f, s, 0.25f) < EdgeHalf + 0.05f || !ctx.FreeOfDecor(p2, 0.01f))
                    {
                        prevTop = null;
                        continue;
                    }
                    var ground = OnTerrain(t, p2);
                    post.Cylinder(ground, 0.0012f, 0.034f, 5, 0f);
                    var topPos = ground + Vector3.up * 0.03f;
                    if (prevTop.HasValue)
                    {
                        // Tramos alternos rojo y blanco, en dos tiras para que se vean a rayas.
                        var a = prevTop.Value; var b = topPos;
                        var mid = Vector3.Lerp(a, b, 0.5f);
                        Rail((seg & 1) == 0 ? red : white, a, mid, -0.003f, 0f);
                        Rail((seg & 1) == 0 ? white : red, mid, b, -0.003f, 0f);
                        seg++;
                    }
                    prevTop = topPos;
                }
            }
        }

        /// <summary>Nieve apartada por la quitanieves en las cunetas.</summary>
        static void BuildSnowBanks(Context ctx, RallyTerrain t)
        {
            var snow = ctx.Mesh.Get("rally_nieve_cuneta", new Color(0.95f, 0.97f, 1f), 0.35f);
            var path = ctx.Path;
            for (float s = 0f; s < path.Length; s += 0.02f)
            {
                var smp = path.Evaluate(s);
                var right = new Vector3(smp.right.x, 0f, smp.right.z).normalized;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (ctx.Rng.NextDouble() < 0.1) continue;
                    var pos = smp.position + right * side * (path.HalfWidth(smp) + ctx.Range(0.016f, 0.026f));
                    var p2 = new Vector2(pos.x, pos.z);
                    if (!ctx.InArea(p2, 0.01f) || ctx.Clearance(p2, 0.3f, s, 0.25f) < EdgeHalf + 0.02f) continue;
                    if (!ctx.FreeOfDecor(p2, 0.008f)) continue;
                    float r = ctx.Range(0.012f, 0.02f);
                    Blob(snow, OnTerrain(t, p2, -r * 0.25f), r, new Vector3(1.2f, 0.38f, 2.2f), ctx.Rng, Quaternion.LookRotation(new Vector3(smp.forward.x, 0f, smp.forward.z)), smooth: true);
                }
            }
        }

        /// <summary>Rocas de Poly Haven (boulder_01, namaqualand_boulder_03, rock_09; CC0) en Resources/RailRush/Rocks.</summary>
        static readonly string[] RockModels = { "roca_a", "roca_b", "roca_c" };
        const string RockFolder = "RailRush/Rocks/";

        static void BuildRocks(Context ctx, RallyTerrain t, RallyPalette pal)
        {
            // Modelos reales con textura y normales; si faltan, las rocas facetadas de antes.
            var models = new List<CarModelLibrary.Model>();
            foreach (var n in RockModels)
            {
                var m = CarModelLibrary.Load(n, RockFolder);
                if (m != null && m.mesh != null) models.Add(m);
            }
            var instances = new List<CombineInstance>[models.Count];
            for (int i = 0; i < instances.Length; i++) instances[i] = new List<CombineInstance>();
            var rockA = ctx.Mesh.Get("rally_roca_a", pal.rock, 0.15f);
            var rockB = ctx.Mesh.Get("rally_roca_b", pal.rockDark, 0.15f);
            var snowCap = pal.snow ? ctx.Mesh.Get("rally_roca_nieve", new Color(0.95f, 0.97f, 1f), 0.35f) : null;
            int count = 0;
            for (int tries = 0; tries < 3000 && count < 110; tries++)
            {
                var p = new Vector2(ctx.Range(ctx.Area.xMin, ctx.Area.xMax), ctx.Range(ctx.Area.yMin, ctx.Area.yMax));
                if (!ctx.InArea(p, 0.04f)) continue;
                float slope = t.Slope(p), h = t.Height(p);
                // Más rocas en las laderas y en lo alto; alguna suelta en el llano.
                float want = Mathf.Clamp01(slope * 0.8f + h * 4f);
                if (ctx.Rng.NextDouble() > want + 0.05f) continue;
                float r = ctx.Range(0.012f, 0.04f) * (0.6f + want);
                if (ctx.Clearance(p, 0.4f) < EdgeHalf + 0.03f + r) continue;
                if (!ctx.FreeOfDecor(p, r)) continue;
                var rot = Quaternion.Euler(ctx.Range(-15f, 15f), ctx.Range(0f, 360f), ctx.Range(-15f, 15f));
                var scale = new Vector3(ctx.Range(0.9f, 1.4f), ctx.Range(0.55f, 0.9f), ctx.Range(0.8f, 1.2f));
                Vector3 center;
                float top;
                if (models.Count > 0)
                {
                    int mi = ctx.Rng.Next(models.Count);
                    var mesh = models[mi].mesh;
                    // Ancho 1 en el modelo: 2r de ancho, algo hundida en el terreno (sin bordes flotando en la ladera).
                    float k = 2f * r;
                    var s3 = new Vector3(k * scale.x, k * (0.8f + 0.5f * scale.y), k * scale.z);
                    float height = mesh.bounds.size.y * s3.y;
                    var basePos = OnTerrain(t, p, -height * 0.22f - slope * r * 0.35f);
                    instances[mi].Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(basePos, rot, s3) });
                    center = basePos + Vector3.up * height * 0.5f;
                    top = basePos.y + height;
                    scale = new Vector3(scale.x, height / (2f * r), scale.z);
                }
                else
                {
                    center = OnTerrain(t, p, r * scale.y * 0.25f);
                    Blob(ctx.Rng.NextDouble() < 0.5 ? rockA : rockB, center, r, scale, ctx.Rng, rot);
                    top = center.y + r * scale.y;
                }
                if (snowCap != null)
                    Blob(snowCap, new Vector3(center.x, top - r * scale.y * 0.2f, center.z), r * 0.85f, new Vector3(scale.x, Mathf.Min(scale.y, 0.9f) * 0.4f, scale.z), ctx.Rng, rot, smooth: true);
                ctx.Solid(center, new Vector3(r * scale.x * 1.5f, r * scale.y * 1.5f, r * scale.z * 1.5f), rot);
                ctx.Occupy(p, r);
                count++;
            }

            // Una malla por modelo de roca (pocas llamadas de dibujo).
            for (int i = 0; i < models.Count; i++)
            {
                if (instances[i].Count == 0) continue;
                var mesh = new Mesh { name = "Rocas " + RockModels[i], indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(instances[i].ToArray(), true, true);
                var go = new GameObject("Rocas");
                go.transform.SetParent(ctx.Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var d = models[i].data;
                var mat = CarModelLibrary.TexturedMaterial(d.texture, null, d.normalMap, RockFolder);
                if (mat != null)
                {
                    // Tono según el decorado: más gris y frío en la nieve, algo más cálido en la tierra.
                    var tint = pal.snow ? new Color(0.82f, 0.85f, 0.92f) : ctx.Path.Layout.surface == TrackSurface.Tierra ? new Color(1f, 0.93f, 0.85f) : Color.white;
                    mat = new Material(mat) { name = mat.name + "_" + ctx.Path.Layout.surface };
                    MaterialLibrary.SetColor(mat, tint);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", pal.snow ? 0.3f : 0.12f);
                }
                mr.sharedMaterial = mat != null ? mat : MaterialLibrary.Lit(pal.rock, 0.15f);
            }
        }

        static void BuildRallyTrees(Context ctx, RallyTerrain t, RallyPalette pal)
        {
            var foliage = new[]
            {
                ctx.Mesh.Get("rally_hoja_a", pal.foliageA, 0.1f),
                ctx.Mesh.Get("rally_hoja_b", pal.foliageB, 0.1f),
                ctx.Mesh.Get("rally_hoja_c", pal.foliageC, 0.1f),
            };
            var trunk = ctx.Mesh.Get("rally_tronco", pal.trunk, 0.1f);
            var snow = pal.snow ? ctx.Mesh.Get("rally_arbol_nieve", new Color(0.95f, 0.97f, 1f), 0.35f) : null;
            bool dry = ctx.Path.Layout.surface == TrackSurface.Tierra;
            var bush = ctx.Mesh.Get("rally_matorral", Color.Lerp(pal.foliageB, pal.grassB, 0.35f), 0.1f);
            float ox = ctx.Range(0f, 100f), oz = ctx.Range(0f, 100f);
            const float spacing = 0.07f;
            int count = 0;
            for (float x = ctx.Area.xMin + 0.05f; x < ctx.Area.xMax - 0.05f; x += spacing)
            for (float z = ctx.Area.yMin + 0.05f; z < ctx.Area.yMax - 0.05f; z += spacing)
            {
                var p = new Vector2(x + ctx.Range(-0.03f, 0.03f), z + ctx.Range(-0.03f, 0.03f));
                float density = Mathf.PerlinNoise(ox + p.x * 1.8f, oz + p.y * 1.8f);
                float slope = t.Slope(p);
                if (slope > 1.4f) continue; // en la roca no crecen
                bool isBush = dry && density < 0.55f;
                if (density < (dry ? 0.42f : 0.5f)) continue;
                float clearNeed = EdgeHalf + (isBush ? 0.04f : 0.11f);
                if (ctx.Clearance(p, 0.5f) < clearNeed) continue;
                if (!ctx.FreeOfDecor(p, isBush ? 0.02f : 0.05f)) continue;
                if (count >= 520) return;
                var ground = OnTerrain(t, p, -0.002f);
                if (isBush)
                {
                    float r = ctx.Range(0.012f, 0.024f);
                    Blob(bush, ground + Vector3.up * r * 0.4f, r, new Vector3(1.2f, 0.8f, 1.1f), ctx.Rng, Quaternion.Euler(0f, ctx.Range(0f, 360f), 0f));
                    ctx.Occupy(p, r);
                }
                else
                {
                    float height = ctx.Range(0.10f, 0.22f) * (0.8f + 0.4f * density);
                    float yaw = ctx.Range(0f, 360f);
                    if (!ctx.Pine(ground, height, yaw, pal.snow))
                    {
                        Conifer(foliage[ctx.Rng.Next(foliage.Length)], trunk, ground, height, yaw);
                        if (snow != null) SnowOnConifer(snow, ground, height, yaw);
                    }
                    ctx.SolidCapsule(ground, height * 0.27f * 0.7f, height);
                    ctx.Occupy(p, height * 0.22f);
                }
                count++;
            }
        }

        /// <summary>Nieve sobre las ramas: un cono blanco algo más pequeño encima de cada piso.</summary>
        static void SnowOnConifer(MeshPart snow, Vector3 pos, float height, float yaw)
        {
            float trunkH = height * 0.18f;
            float baseR = height * 0.27f;
            float y = trunkH * 0.7f;
            float remaining = height - y;
            for (int i = 0; i < 3; i++)
            {
                float h = remaining * (i == 2 ? 0.55f : 0.45f);
                float r = baseR * (1f - i * 0.25f);
                // Empieza a media altura del piso y cubre la parte de arriba, sin tapar el verde de abajo.
                snow.Cone(pos + Vector3.up * (y + h * 0.5f + 0.0008f), r * 0.52f, h * 0.52f, 7, yaw + i * 20f + 25f);
                y += h * 0.55f;
            }
        }

        /// <summary>Roca o mata de pocos polígonos: icosaedro subdividido con bultos, de caras planas.</summary>
        /// <param name="smooth">Normales suaves (nieve): sin aristas marcadas.</param>
        static void Blob(MeshPart part, Vector3 center, float radius, Vector3 scale, System.Random rng, Quaternion rot, bool smooth = false)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var baseV = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            // Bulto aleatorio por vértice (compartido entre caras, para que la forma sea cerrada).
            var bump = new float[baseV.Count];
            for (int i = 0; i < bump.Length; i++) bump[i] = 0.78f + 0.4f * (float)rng.NextDouble();
            Vector3 P(int i)
            {
                var d = baseV[i].normalized * bump[i];
                return center + rot * Vector3.Scale(d * radius, scale);
            }
            for (int i = 0; i < f.Length; i += 3)
            {
                var a = P(f[i]); var b = P(f[i + 1]); var c = P(f[i + 2]);
                var nrm = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(nrm, (a + b + c) / 3f - center) < 0f) nrm = -nrm;
                int k = part.v.Count;
                part.v.Add(a); part.v.Add(b); part.v.Add(c);
                if (smooth)
                {
                    // Normal del elipsoide en cada vértice.
                    Vector3 N(int vi) => (rot * new Vector3(baseV[vi].x / scale.x, baseV[vi].y / scale.y, baseV[vi].z / scale.z)).normalized;
                    part.n.Add(N(f[i])); part.n.Add(N(f[i + 1])); part.n.Add(N(f[i + 2]));
                }
                else { part.n.Add(nrm); part.n.Add(nrm); part.n.Add(nrm); }
                // Cara visible hacia fuera (Unity: Cross(b - a, c - a) es la cara visible).
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { part.t.Add(k); part.t.Add(k + 1); part.t.Add(k + 2); }
                else { part.t.Add(k); part.t.Add(k + 2); part.t.Add(k + 1); }
            }
        }
    }
}
