using System;
using System.Collections.Generic;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Modelos de los decorados del creador de pistas (Resources/RailRush/Props/&lt;nombre&gt;.json, los genera
    /// Tools/props/build_props.py): malla en metros del juego con una submalla por material y la lista de materiales
    /// (textura, mapa de normales, color, suavidad, metal y emisión).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PropLibrary
    {
        public const string Folder = "RailRush/Props/";

        [Serializable]
        public class MaterialData
        {
            public string name;
            public string texture;
            public string normal;
            public float[] color;
            public float smoothness = 0.4f;
            public float metallic;
            public float[] emission;
        }

        [Serializable]
        class SubmeshData
        {
            public string material;
            public int[] triangles;
        }

        [Serializable]
        class PropData
        {
            public string name;
            public float[] vertices;
            public float[] normals;
            public float[] uvs;
            public SubmeshData[] submeshes;
            public MaterialData[] materials;
            public float[] size;
            public float[] anchor;
        }

        public class Prop
        {
            public Mesh mesh;
            public Material[] materials;
            public string[] materialNames;
            /// <summary>Tamaño en metros del juego (x ancho, y alto, z fondo).</summary>
            public Vector3 size;
            /// <summary>Punto de enganche (molino: centro de las aspas), en ejes del modelo.</summary>
            public Vector3? anchor;
        }

        static readonly Dictionary<string, Prop> cache = new Dictionary<string, Prop>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        /// <summary>Carga un decorado (null si falta el archivo).</summary>
        public static Prop Get(string name)
        {
            if (cache.TryGetValue(name, out var p) && p != null && p.mesh != null) return p;
            var text = Resources.Load<TextAsset>(Folder + name);
            if (text == null) return null;
            PropData d;
            try { d = JsonUtility.FromJson<PropData>(text.text); }
            catch (Exception e)
            {
                Debug.LogError("[RailRush] Decorado no válido: " + name + " (" + e.Message + ")");
                return null;
            }
            if (d?.vertices == null || d.submeshes == null) return null;
            int n = d.vertices.Length / 3;
            var verts = new Vector3[n];
            var norms = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(d.vertices[i * 3], d.vertices[i * 3 + 1], d.vertices[i * 3 + 2]);
                if (d.normals != null && d.normals.Length >= (i + 1) * 3)
                    norms[i] = new Vector3(d.normals[i * 3], d.normals[i * 3 + 1], d.normals[i * 3 + 2]);
                if (d.uvs != null && d.uvs.Length >= (i + 1) * 2) uv[i] = new Vector2(d.uvs[i * 2], d.uvs[i * 2 + 1]);
            }
            var mesh = new Mesh { name = "Decorado_" + name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uv;
            mesh.subMeshCount = d.submeshes.Length;
            var mats = new Material[d.submeshes.Length];
            var names = new string[d.submeshes.Length];
            for (int s = 0; s < d.submeshes.Length; s++)
            {
                mesh.SetTriangles(d.submeshes[s].triangles, s);
                names[s] = d.submeshes[s].material;
                MaterialData md = null;
                if (d.materials != null) foreach (var m in d.materials) if (m.name == names[s]) md = m;
                mats[s] = MaterialFor(md);
            }
            mesh.RecalculateBounds();
            // Las texturas de pared y tejado tienen relieve: tangentes para el mapa de normales.
            mesh.RecalculateTangents();
            p = new Prop
            {
                mesh = mesh,
                materials = mats,
                materialNames = names,
                size = d.size != null && d.size.Length == 3 ? new Vector3(d.size[0], d.size[1], d.size[2]) : mesh.bounds.size,
                anchor = d.anchor != null && d.anchor.Length == 3 ? new Vector3(d.anchor[0], d.anchor[1], d.anchor[2]) : (Vector3?)null,
            };
            cache[name] = p;
            return p;
        }

        /// <summary>Material de un decorado (compartido entre todos los que usan el mismo).</summary>
        public static Material MaterialFor(MaterialData md)
        {
            if (md == null) return MaterialLibrary.Lit(new Color(0.6f, 0.6f, 0.6f), 0.3f);
            string key = md.name + "|" + md.texture;
            if (materials.TryGetValue(key, out var mat) && mat != null) return mat;
            var color = md.color != null && md.color.Length >= 3 ? new Color(md.color[0], md.color[1], md.color[2], 1f) : Color.white;
            var tex = string.IsNullOrEmpty(md.texture) ? null : Resources.Load<Texture2D>(Folder + md.texture);
            var nor = string.IsNullOrEmpty(md.normal) ? null : Resources.Load<Texture2D>(Folder + md.normal);
            if (tex != null)
            {
                mat = nor != null ? MaterialLibrary.LitTexturedBump(tex, nor, md.smoothness) : MaterialLibrary.LitTextured(tex, md.smoothness);
                mat = new Material(mat) { name = "RR_Deco_" + md.name };
                MaterialLibrary.SetColor(mat, color);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", md.smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", md.metallic);
            }
            else
            {
                mat = new Material(MaterialLibrary.Lit(color, md.smoothness, md.metallic)) { name = "RR_Deco_" + md.name };
            }
            if (md.emission != null && md.emission.Length >= 3)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(md.emission[0], md.emission[1], md.emission[2]) * 0.6f);
            }
            mat.enableInstancing = true;
            materials[key] = mat;
            return mat;
        }

        /// <summary>Material con otra textura (los anuncios de los carteles), basado en el del modelo.</summary>
        public static Material WithTexture(Material baseMat, string texture)
        {
            string key = "tex|" + baseMat.name + "|" + texture;
            if (materials.TryGetValue(key, out var mat) && mat != null) return mat;
            var tex = Resources.Load<Texture2D>(Folder + texture);
            mat = new Material(baseMat) { name = baseMat.name + "_" + texture };
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            materials[key] = mat;
            return mat;
        }
    }
}
