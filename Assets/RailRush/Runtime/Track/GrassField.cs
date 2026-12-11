using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Césped de matas de hierba (modelos de Pixabay que pasó Sergio, ver Docs/CREDITOS.md) dibujado con instanciado
    /// por GPU. Hay dos modelos (hojas rectas y espiga), tres tonos y escala y giro al azar para que no se vea
    /// repetido. Solo se dibujan las matas cercanas a la cámara (de lejos basta la textura del tablero) y con dos
    /// niveles de detalle, así que aguanta en Quest. No proyectan sombra.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class GrassField : MonoBehaviour
    {
        const string Folder = "RailRush/Grass/";
        static readonly string[] Models = { "grass1", "grass2", "bermuda1", "bermuda2" };
        /// <summary>Índices de modelo para <see cref="Add"/>.</summary>
        public const int Straight = 0, Spike = 1, Bermuda = 2, BermudaStems = 3;
        /// <summary>Distancias (en alturas de mata) a las que se pasa al LOD1 y se deja de dibujar.</summary>
        // Con histéresis y desvanecido (encogiendo) cerca del límite: así nada salta al mover la cabeza en VR.
        public const float Lod1Distance = 40f, CullDistance = 110f, FadeStart = 0.75f;
        const int Tones = 3;

        static Mesh[,] meshes;          // [modelo, lod]
        static string[,][] submeshes;
        static bool loaded, available;
        static Texture2D cardTexture;

        /// <summary>Colores de las hojas y de las espigas para cada tono (de oscuro a claro).</summary>
        public struct Palette
        {
            public Color[] blades, tips;
            /// <summary>Tinte de las matas de tarjetas con textura (bermuda) para cada tono.</summary>
            public Color[] cards;

            public static Palette Green => new Palette
            {
                blades = new[] { new Color(0.10f, 0.20f, 0.07f), new Color(0.16f, 0.30f, 0.09f), new Color(0.24f, 0.40f, 0.12f) },
                tips = new[] { new Color(0.42f, 0.52f, 0.18f), new Color(0.53f, 0.62f, 0.20f), new Color(0.64f, 0.68f, 0.28f) },
                cards = new[] { new Color(0.66f, 0.74f, 0.62f), new Color(0.84f, 0.9f, 0.8f), new Color(1f, 1f, 0.94f) },
            };

            public static Palette Dry => new Palette
            {
                blades = new[] { new Color(0.36f, 0.34f, 0.15f), new Color(0.50f, 0.45f, 0.22f), new Color(0.62f, 0.54f, 0.30f) },
                tips = new[] { new Color(0.70f, 0.60f, 0.34f), new Color(0.78f, 0.68f, 0.40f), new Color(0.86f, 0.76f, 0.48f) },
                cards = new[] { new Color(0.86f, 0.72f, 0.40f), new Color(0.96f, 0.82f, 0.48f), new Color(1f, 0.9f, 0.6f) },
            };
        }

        struct Tuft { public Vector3 localPos; public float height, yaw; public int model, tone; }

        readonly List<Tuft> tufts = new List<Tuft>();
        Material[,] blades, tips, cards; // [tono]
        Matrix4x4[] world;
        Vector3[] worldPos;
        float[] worldHeight;
        List<Matrix4x4>[,,] buckets; // [modelo, lod, tono]
        readonly Matrix4x4[] batch = new Matrix4x4[512];
        Bounds bounds;
        Matrix4x4 lastParent;

        public static bool Available
        {
            get
            {
                if (!loaded || (available && meshes[0, 0] == null)) Load();
                return available;
            }
        }

        static void Load()
        {
            loaded = true;
            meshes = new Mesh[Models.Length, 2];
            submeshes = new string[Models.Length, 2][];
            for (int m = 0; m < Models.Length; m++)
            for (int lod = 0; lod < 2; lod++)
            {
                var model = CarModelLibrary.Load(Models[m] + "_lod" + lod, Folder);
                if (model == null) { available = false; return; }
                meshes[m, lod] = model.mesh;
                submeshes[m, lod] = model.materialNames;
                if (cardTexture == null && !string.IsNullOrEmpty(model.data.texture))
                    cardTexture = Resources.Load<Texture2D>(Folder + model.data.texture);
            }
            available = true;
        }

        public static GrassField Create(Transform parent, Palette palette)
        {
            var go = new GameObject("Césped");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<GrassField>();
            f.blades = new Material[1, Tones];
            f.tips = new Material[1, Tones];
            f.cards = new Material[1, Tones];
            for (int t = 0; t < Tones; t++)
            {
                f.blades[0, t] = DoubleSided(palette.blades[t], 0.25f);
                f.tips[0, t] = DoubleSided(palette.tips[t], 0.3f);
                // Hojas de bermuda con recorte por alfa (Poly Haven, CC0), teñidas según el tono.
                var card = MaterialLibrary.LitCutout(cardTexture, 0.5f, 0.15f);
                MaterialLibrary.SetColor(card, palette.cards != null ? palette.cards[t] : Color.white);
                f.cards[0, t] = card;
            }
            f.buckets = new List<Matrix4x4>[Models.Length, 2, Tones];
            for (int m = 0; m < Models.Length; m++)
                for (int lod = 0; lod < 2; lod++)
                    for (int t = 0; t < Tones; t++)
                        f.buckets[m, lod, t] = new List<Matrix4x4>();
            return f;
        }

        static Material DoubleSided(Color c, float smoothness)
        {
            var m = new Material(MaterialLibrary.Lit(c, smoothness)) { name = "RR_Hierba" };
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.enableInstancing = true;
            return m;
        }

        /// <param name="model">Straight (hojas rectas), Spike (espiga), Bermuda (mata frondosa de tarjetas) o BermudaStems (tallos altos).</param>
        public void Add(Vector3 localPos, float height, float yawDeg, int model, int tone) =>
            tufts.Add(new Tuft { localPos = localPos, height = height, yaw = yawDeg, model = Mathf.Clamp(model, 0, Models.Length - 1), tone = Mathf.Clamp(tone, 0, Tones - 1) });

        public int Count => tufts.Count;

        void RebuildWorld()
        {
            var parent = transform.parent != null ? transform.parent : transform;
            lastParent = parent.localToWorldMatrix;
            int n = tufts.Count;
            world = new Matrix4x4[n];
            worldPos = new Vector3[n];
            worldHeight = new float[n];
            float scale = parent.lossyScale.y;
            bounds = new Bounds(parent.position, Vector3.zero);
            for (int i = 0; i < n; i++)
            {
                var t = tufts[i];
                var p = parent.TransformPoint(t.localPos);
                float h = t.height * scale;
                world[i] = Matrix4x4.TRS(p, parent.rotation * Quaternion.Euler(0f, t.yaw, 0f), Vector3.one * h);
                worldPos[i] = p;
                worldHeight[i] = h;
                bounds.Encapsulate(p);
            }
            bounds.Expand(0.1f);
        }

        byte[] lodOf;

        void LateUpdate()
        {
            if (tufts.Count == 0 || !Available) return;
            var parent = transform.parent != null ? transform.parent : transform;
            if (world == null || world.Length != tufts.Count || parent.localToWorldMatrix != lastParent) RebuildWorld();
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            foreach (var b in buckets) b.Clear();
            if (lodOf == null || lodOf.Length != world.Length) lodOf = new byte[world.Length];
            for (int i = 0; i < world.Length; i++)
            {
                float d = (eye - worldPos[i]).magnitude / Mathf.Max(1e-4f, worldHeight[i]);
                if (d > CullDistance) continue;
                var t = tufts[i];
                int lod = lodOf[i] == 0 ? (d > Lod1Distance * (1f + TreeField.Hysteresis) ? 1 : 0)
                                        : (d < Lod1Distance * (1f - TreeField.Hysteresis) ? 0 : 1);
                lodOf[i] = (byte)lod;
                var m = world[i];
                float fade = Mathf.InverseLerp(CullDistance, CullDistance * FadeStart, d);
                if (fade < 1f)
                {
                    // Encoger hacia el suelo en vez de desaparecer de golpe.
                    m.m00 *= fade; m.m10 *= fade; m.m20 *= fade;
                    m.m01 *= fade; m.m11 *= fade; m.m21 *= fade;
                    m.m02 *= fade; m.m12 *= fade; m.m22 *= fade;
                }
                buckets[t.model, lod, t.tone].Add(m);
            }
            for (int m = 0; m < Models.Length; m++)
            for (int lod = 0; lod < 2; lod++)
            {
                var names = submeshes[m, lod];
                for (int tone = 0; tone < Tones; tone++)
                {
                    var list = buckets[m, lod, tone];
                    if (list.Count == 0) continue;
                    for (int sub = 0; sub < names.Length; sub++)
                    {
                        var mat = names[sub] == "tips" ? tips[0, tone] : names[sub] == "cards" ? cards[0, tone] : blades[0, tone];
                        var rp = new RenderParams(mat)
                        {
                            worldBounds = bounds,
                            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                            receiveShadows = true,
                            layer = gameObject.layer,
                        };
                        for (int start = 0; start < list.Count; start += batch.Length)
                        {
                            int count = Mathf.Min(batch.Length, list.Count - start);
                            list.CopyTo(start, batch, 0, count);
                            Graphics.RenderMeshInstanced(rp, meshes[m, lod], sub, batch, count);
                        }
                    }
                }
            }
        }
    }
}
