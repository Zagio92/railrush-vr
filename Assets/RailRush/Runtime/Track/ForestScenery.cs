using System;
using System.IO;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Escenario modelado del bosque (Circuito del Lago): el diorama que pasó Sergio (modelo de Meshy), esculpido a lo
    /// largo del trazado y reducido para Quest con Tools/forest_scene (build_forest.py + bake_forest.py).
    /// Archivos en Resources/RailRush/Forest:
    /// - bosque_malla.bytes: malla en trozos (para que Unity descarte los que no se ven), en ejes de la pista;
    /// - bosque_color.png / bosque_normal.png: color pintado por zonas (con oclusión) y relieve fino del modelo original;
    /// - bosque_colision.bytes: malla ligera de colisión (los coches que salen volando caen sobre el terreno);
    /// - bosque_suelo.bytes: alturas del suelo cada centímetro (pilares del puente, helipuerto) y nivel del agua.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ForestScenery
    {
        public const string Folder = "RailRush/Forest/";
        public const string ModelName = "Bosque";

        // ---------- Suelo ----------

        static float[] ground;
        static int gnx, gnz;
        static float gx0, gz0, gres = 0.01f;
        static float water = -0.07f, baseDepth = 0.22f;
        static Rect bounds = new Rect(-1.9f, -1.7f, 3.8f, 3.4f);
        static bool groundLoaded;
        static Rect waterRect;

        /// <summary>Nivel del agua del lago (y local de la pista).</summary>
        public static float WaterLevel { get { LoadGround(); return water; } }

        /// <summary>Cuánto baja el bloque del diorama por debajo de la pradera (y = 0): se apoya en la mesa.</summary>
        public static float BaseDepth { get { LoadGround(); return baseDepth; } }

        /// <summary>Planta del diorama (x, z locales de la pista).</summary>
        public static Rect Bounds { get { LoadGround(); return bounds; } }

        static void LoadGround()
        {
            if (groundLoaded) return;
            groundLoaded = true;
            var asset = Resources.Load<TextAsset>(Folder + "bosque_suelo");
            if (asset == null)
            {
                Debug.LogWarning("[RailRush] Falta " + Folder + "bosque_suelo.bytes: el puente del lago apoyará en y = 0.");
                return;
            }
            using var r = new BinaryReader(new MemoryStream(asset.bytes));
            if (new string(r.ReadChars(4)) != "RRGH") { Debug.LogError("[RailRush] bosque_suelo.bytes no válido"); return; }
            int version = r.ReadInt32();
            gnx = r.ReadInt32(); gnz = r.ReadInt32();
            gx0 = r.ReadSingle(); gz0 = r.ReadSingle(); gres = r.ReadSingle();
            water = r.ReadSingle(); baseDepth = r.ReadSingle();
            bounds = new Rect(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (version >= 2)
            {
                float wx0 = r.ReadSingle(), wz0 = r.ReadSingle(), wx1 = r.ReadSingle(), wz1 = r.ReadSingle();
                waterRect = Rect.MinMaxRect(wx0, wz0, wx1, wz1);
            }
            ground = new float[gnx * gnz];
            for (int i = 0; i < ground.Length; i++) ground[i] = r.ReadSingle();
        }

        /// <summary>Altura del suelo (sin árboles) en (x, z) locales de la pista; bilineal, 0 fuera del diorama.</summary>
        public static float GroundHeight(float x, float z)
        {
            LoadGround();
            if (ground == null) return 0f;
            float fx = (x - gx0) / gres, fz = (z - gz0) / gres;
            int ix = Mathf.Clamp(Mathf.FloorToInt(fx), 0, gnx - 2), iz = Mathf.Clamp(Mathf.FloorToInt(fz), 0, gnz - 2);
            float tx = Mathf.Clamp01(fx - ix), tz = Mathf.Clamp01(fz - iz);
            int i = iz * gnx + ix;
            float a = Mathf.Lerp(ground[i], ground[i + 1], tx);
            float b = Mathf.Lerp(ground[i + gnx], ground[i + gnx + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        // ---------- Malla ----------

        /// <summary>Proyecta sombras el terreno (árboles y rocas sobre la pradera). Apagar si en Quest va justo.</summary>
        public static bool CastShadows = true;

        static Mesh[] ReadMeshes(string name, bool withUv)
        {
            var asset = Resources.Load<TextAsset>(Folder + name);
            if (asset == null) return null;
            using var r = new BinaryReader(new MemoryStream(asset.bytes));
            if (new string(r.ReadChars(4)) != "RRFM") { Debug.LogError("[RailRush] " + name + ".bytes no válido"); return null; }
            r.ReadInt32(); // versión
            int chunks = r.ReadInt32();
            var meshes = new Mesh[chunks];
            for (int c = 0; c < chunks; c++)
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32();
                var pos = new Vector3[nv];
                for (int i = 0; i < nv; i++) pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                Vector3[] nor = null; Vector2[] uv = null;
                if (withUv)
                {
                    nor = new Vector3[nv];
                    for (int i = 0; i < nv; i++) nor[i] = new Vector3(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
                    uv = new Vector2[nv];
                    for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f);
                }
                var idx = new int[ni];
                for (int i = 0; i < ni; i++) idx[i] = (int)r.ReadUInt32();
                var m = new Mesh { name = "Bosque_" + name + "_" + c };
                if (nv > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = pos;
                if (nor != null) m.normals = nor;
                if (uv != null) m.uv = uv;
                m.triangles = idx;
                if (nor == null) m.RecalculateNormals();
                m.RecalculateBounds();
                if (uv != null) m.RecalculateTangents();
                meshes[c] = m;
            }
            return meshes;
        }

        static Material terrainMat, waterMat;

        static Material TerrainMaterial()
        {
            if (terrainMat != null) return terrainMat;
            var albedo = Resources.Load<Texture2D>(Folder + "bosque_color");
            var normal = Resources.Load<Texture2D>(Folder + "bosque_normal");
            terrainMat = albedo != null
                ? new Material(MaterialLibrary.LitTexturedBump(albedo, normal, 0.08f, 1f)) { name = "RR_Bosque" }
                : MaterialLibrary.Lit(new Color(0.35f, 0.5f, 0.25f), 0.1f);
            terrainMat.enableInstancing = false;
            return terrainMat;
        }

        static Material WaterMaterial()
        {
            if (waterMat != null) return waterMat;
            waterMat = new Material(MaterialLibrary.Lit(new Color(0.16f, 0.32f, 0.34f), 0.93f)) { name = "RR_Lago" };
            MaterialLibrary.MakeTransparent(waterMat);
            MaterialLibrary.SetColor(waterMat, new Color(0.14f, 0.30f, 0.33f, 0.78f));
            if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.93f);
            return waterMat;
        }

        /// <summary>Monta el escenario bajo <paramref name="trackRoot"/> (ejes de la pista). Devuelve su raíz, o null si faltan los archivos.</summary>
        public static GameObject Build(Transform trackRoot)
        {
            var meshes = ReadMeshes("bosque_malla", true);
            if (meshes == null)
            {
                Debug.LogWarning("[RailRush] Falta " + Folder + "bosque_malla.bytes (ejecuta Tools/forest_scene).");
                return null;
            }
            var root = new GameObject("Escenario del bosque");
            root.transform.SetParent(trackRoot, false);
            var mat = TerrainMaterial();
            for (int i = 0; i < meshes.Length; i++)
            {
                var go = new GameObject("Terreno " + i);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = CastShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            var col = ReadMeshes("bosque_colision", false);
            if (col != null)
            {
                var cg = new GameObject("Colision terreno");
                cg.transform.SetParent(root.transform, false);
                foreach (var m in col) cg.AddComponent<MeshCollider>().sharedMesh = m;
            }

            BuildWater(root.transform);
            return root;
        }

        /// <summary>Lámina de agua del lago: un plano a su nivel (el terreno la tapa fuera del lago).</summary>
        static void BuildWater(Transform parent)
        {
            LoadGround();
            if (ground == null) return;
            // Rectángulo del lago (lo calcula build_forest.py); fuera del lago el terreno queda por encima y lo tapa.
            if (waterRect.width <= 0f) return;
            float x0 = waterRect.xMin, x1 = waterRect.xMax, z0 = waterRect.yMin, z1 = waterRect.yMax;
            var m = new Mesh { name = "Lago" };
            m.vertices = new[] { new Vector3(x0, water, z0), new Vector3(x0, water, z1), new Vector3(x1, water, z1), new Vector3(x1, water, z0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            var go = new GameObject("Agua del lago");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = WaterMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
