using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Bosque de pinos (modelo de Pixabay, ver Docs/CREDITOS.md) dibujado con instanciado por GPU y tres niveles de
    /// detalle según la distancia a la cámara: de cerca el pino con ramas y hojas, a media distancia uno más simple
    /// y de lejos dos planos cruzados con su foto. Así caben cientos de árboles en Quest con pocas llamadas de dibujo.
    /// En el rally de nieve las hojas más horizontales y el impostor llevan la textura nevada.
    /// Las colisiones de los árboles las pone la ambientación (cápsulas), no este componente.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TreeField : MonoBehaviour
    {
        const string Folder = "RailRush/Trees/";
        /// <summary>Distancias (en alturas de árbol) a las que se pasa al LOD1 y al impostor.</summary>
        // En VR la mesa está a 1-3 m: con los umbrales cortos de antes, los pinos cambiaban de nivel (y las tarjetas
        // del nivel 2 se veían planas) con solo mover la cabeza. Ahora la tarjeta solo se usa muy lejos y cada pino
        // cambia de nivel con histéresis (no vuelve atrás por unos centímetros de movimiento).
        public const float Lod1Distance = 7f, Lod2Distance = 40f, Hysteresis = 0.15f;

        static Mesh[] lodMeshes;
        static string[][] lodSubmeshes;
        static Material bark, leaves, leavesSnow, impostor, impostorSnow;
        static bool loaded, available;

        struct Tree { public Vector3 localPos; public float height; public float yaw; }

        readonly List<Tree> trees = new List<Tree>();
        Matrix4x4[] world;
        Vector3[] worldPos;
        float[] worldHeight;
        readonly List<Matrix4x4>[] buckets = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        Matrix4x4[] batch = new Matrix4x4[256];
        bool snow;
        Bounds bounds;
        Matrix4x4 lastParent;

        /// <summary>¿Están el modelo y sus texturas en Resources? Si no, la ambientación usa sus abetos de conos.</summary>
        public static bool Available
        {
            get
            {
                // Tras salir del modo Play los recursos pueden haberse descargado: se vuelven a cargar.
                if (!loaded || (available && (lodMeshes[0] == null || leaves == null))) Load();
                return available;
            }
        }

        static void Load()
        {
            loaded = true;
            lodMeshes = new Mesh[3];
            lodSubmeshes = new string[3][];
            for (int i = 0; i < 3; i++)
            {
                var m = CarModelLibrary.Load("pine_lod" + i, Folder);
                if (m == null) { available = false; return; }
                lodMeshes[i] = m.mesh;
                lodSubmeshes[i] = m.materialNames;
            }
            var barkTex = Resources.Load<Texture2D>(Folder + "pine_bark");
            var leafTex = Resources.Load<Texture2D>(Folder + "pine_leaves");
            var leafSnowTex = Resources.Load<Texture2D>(Folder + "pine_leaves_snow");
            var impTex = Resources.Load<Texture2D>(Folder + "pine_impostor");
            var impSnowTex = Resources.Load<Texture2D>(Folder + "pine_impostor_snow");
            if (barkTex == null || leafTex == null || impTex == null) { available = false; return; }
            bark = MaterialLibrary.LitTextured(barkTex, 0.1f);
            bark.enableInstancing = true;
            leaves = MaterialLibrary.LitCutout(leafTex, 0.5f, 0.12f);
            leavesSnow = leafSnowTex != null ? MaterialLibrary.LitCutout(leafSnowTex, 0.5f, 0.3f) : leaves;
            impostor = MaterialLibrary.LitCutout(impTex, 0.5f, 0.05f);
            impostorSnow = impSnowTex != null ? MaterialLibrary.LitCutout(impSnowTex, 0.5f, 0.2f) : impostor;
            available = true;
        }

        /// <summary>Crea el bosque bajo <paramref name="parent"/> (posiciones en su espacio local).</summary>
        public static TreeField Create(Transform parent, bool snowy)
        {
            var go = new GameObject(snowy ? "Pinos nevados" : "Pinos");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<TreeField>();
            f.snow = snowy;
            return f;
        }

        /// <summary>
        /// Un pino suelto con su propio objeto (decorados del creador de pistas, que se colocan y se quitan uno a uno):
        /// malla de máximo detalle, altura <paramref name="height"/> en metros. null si falta el modelo.
        /// </summary>
        public static GameObject Single(Transform parent, float height)
        {
            if (!Available) return null;
            var go = new GameObject("Pino");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * height;
            go.AddComponent<MeshFilter>().sharedMesh = lodMeshes[0];
            var mats = new Material[lodSubmeshes[0].Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = lodSubmeshes[0][i] switch { "bark" => bark, "leavesSnow" => leaves, _ => leaves };
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        public void Add(Vector3 localPos, float height, float yawDeg) =>
            trees.Add(new Tree { localPos = localPos, height = height, yaw = yawDeg });

        public int Count => trees.Count;

        void RebuildWorld()
        {
            var parent = transform.parent != null ? transform.parent : transform;
            lastParent = parent.localToWorldMatrix;
            int n = trees.Count;
            world = new Matrix4x4[n];
            worldPos = new Vector3[n];
            worldHeight = new float[n];
            float scale = parent.lossyScale.y;
            bounds = new Bounds(parent.position, Vector3.zero);
            for (int i = 0; i < n; i++)
            {
                var t = trees[i];
                var p = parent.TransformPoint(t.localPos);
                float h = t.height * scale;
                world[i] = Matrix4x4.TRS(p, parent.rotation * Quaternion.Euler(0f, t.yaw, 0f), Vector3.one * h);
                worldPos[i] = p;
                worldHeight[i] = h;
                bounds.Encapsulate(new Bounds(p + Vector3.up * h * 0.5f, new Vector3(h * 0.6f, h, h * 0.6f)));
            }
        }

        void LateUpdate()
        {
            if (trees.Count == 0 || !Available) return;
            var parent = transform.parent != null ? transform.parent : transform;
            if (world == null || world.Length != trees.Count || parent.localToWorldMatrix != lastParent) RebuildWorld();

            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : bounds.center + Vector3.up * 2f;
            foreach (var b in buckets) b.Clear();
            if (lodOf == null || lodOf.Length != world.Length) lodOf = new byte[world.Length];
            for (int i = 0; i < world.Length; i++)
            {
                float d = Vector3.Distance(eye, worldPos[i] + Vector3.up * worldHeight[i] * 0.5f) / Mathf.Max(1e-4f, worldHeight[i]);
                int lod = StickyLod(lodOf[i], d, Lod1Distance, Lod2Distance);
                lodOf[i] = (byte)lod;
                buckets[lod].Add(world[i]);
            }
            for (int lod = 0; lod < 3; lod++)
            {
                var list = buckets[lod];
                if (list.Count == 0) continue;
                var mesh = lodMeshes[lod];
                var names = lodSubmeshes[lod];
                for (int sub = 0; sub < names.Length; sub++)
                {
                    var mat = MaterialFor(names[sub]);
                    if (mat == null) continue;
                    var rp = new RenderParams(mat)
                    {
                        worldBounds = bounds,
                        shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                        receiveShadows = true,
                        layer = gameObject.layer,
                    };
                    for (int start = 0; start < list.Count; start += batch.Length)
                    {
                        int count = Mathf.Min(batch.Length, list.Count - start);
                        list.CopyTo(start, batch, 0, count);
                        Graphics.RenderMeshInstanced(rp, mesh, sub, batch, count);
                    }
                }
            }
        }

        byte[] lodOf;

        /// <summary>Nivel de detalle con histéresis: para cambiar hay que pasar el umbral un 15 % de largo.</summary>
        public static int StickyLod(int current, float d, float t1, float t2)
        {
            float up = 1f + Hysteresis, down = 1f - Hysteresis;
            int target = d < t1 ? 0 : d < t2 ? 1 : 2;
            if (target == current) return current;
            if (target > current)
                return d > (current == 0 ? t1 : t2) * up ? target : current;
            return d < (current == 2 ? t2 : t1) * down ? target : current;
        }

        Material MaterialFor(string name) => name switch
        {
            "bark" => bark,
            "leaves" => leaves,
            "leavesSnow" => snow ? leavesSnow : leaves,
            "impostor" => snow ? impostorSnow : impostor,
            _ => null,
        };
    }
}
