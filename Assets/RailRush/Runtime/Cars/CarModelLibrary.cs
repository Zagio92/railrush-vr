using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Carga los modelos de coche guardados como JSON de malla en Resources/RailRush/Cars.
    /// Los genera Tools/car_model/generate_gt.py; así no dependemos de importadores de modelos
    /// y el mismo archivo se puede previsualizar fuera de Unity.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CarModelLibrary
    {
        [Serializable]
        public class SubmeshData
        {
            public string material;
            public int[] triangles;
        }

        [Serializable]
        public class WheelData
        {
            public float x, y, z, width;
            public string mesh;
        }

        [Serializable]
        public class ModelData
        {
            public string name;
            public float[] vertices;
            public float[] normals;
            public float[] uvs;
            public SubmeshData[] submeshes;
            /// <summary>Textura (PNG en la misma carpeta) para el material "texture".</summary>
            public string texture;
            /// <summary>Las ruedas ya vienen orientadas (modelos importados): no se giran las del lado izquierdo.</summary>
            public bool wheelsOriented;
            public WheelData[] wheels;
            public float guideZ;
            public float wheelRadius;
            public float length;
        }

        public class Model
        {
            public Mesh mesh;
            public string[] materialNames;
            public ModelData data;
        }

        const string Folder = "RailRush/Cars/";
        static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();

        static readonly Dictionary<string, Material> textured = new Dictionary<string, Material>();

        /// <summary>Material con la textura de un modelo importado (Resources/RailRush/Cars/&lt;nombre&gt;.png).</summary>
        public static Material TexturedMaterial(string texture)
        {
            if (string.IsNullOrEmpty(texture)) return null;
            if (textured.TryGetValue(texture, out var mat) && mat != null) return mat;
            var tex = Resources.Load<Texture2D>(Folder + texture);
            if (tex == null) return null;
            mat = RailRush.Util.MaterialLibrary.LitTextured(tex, 0.45f);
            textured[texture] = mat;
            return mat;
        }

        /// <param name="folder">Carpeta dentro de Resources (por defecto la de los coches).</param>
        public static Model Load(string name, string folder = Folder)
        {
            if (cache.TryGetValue(folder + name, out var m) && m != null && m.mesh != null) return m;
            var text = Resources.Load<TextAsset>(folder + name);
            if (text == null) return null;
            ModelData data;
            try
            {
                data = JsonUtility.FromJson<ModelData>(text.text);
            }
            catch (Exception e)
            {
                Debug.LogError("[RailRush] Modelo de coche no válido: " + name + " (" + e.Message + ")");
                return null;
            }
            if (data?.vertices == null || data.submeshes == null) return null;

            int n = data.vertices.Length / 3;
            var verts = new Vector3[n];
            var norms = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(data.vertices[i * 3], data.vertices[i * 3 + 1], data.vertices[i * 3 + 2]);
                if (data.normals != null && data.normals.Length >= (i + 1) * 3)
                    norms[i] = new Vector3(data.normals[i * 3], data.normals[i * 3 + 1], data.normals[i * 3 + 2]);
            }
            var mesh = new Mesh { name = data.name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = norms;
            if (data.uvs != null && data.uvs.Length >= n * 2)
            {
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = new Vector2(data.uvs[i * 2], data.uvs[i * 2 + 1]);
                mesh.uv = uv;
            }
            mesh.subMeshCount = data.submeshes.Length;
            var names = new string[data.submeshes.Length];
            for (int s = 0; s < data.submeshes.Length; s++)
            {
                mesh.SetTriangles(data.submeshes[s].triangles, s);
                names[s] = data.submeshes[s].material;
            }
            mesh.RecalculateBounds();
            m = new Model { mesh = mesh, materialNames = names, data = data };
            cache[folder + name] = m;
            return m;
        }
    }
}
