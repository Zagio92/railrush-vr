using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Util
{
    /// <summary>
    /// Crea y cachea materiales de color en tiempo de ejecución.
    /// Parte de dos materiales base de URP (Lit y Unlit) que el menú
    /// "RailRush > Configurar proyecto" guarda en Resources/RailRush, para que sus shaders
    /// entren en la build de Quest. En el editor funciona aunque no existan.
    /// </summary>
    // Cachés que siguen siendo válidas entre sesiones de Play (se revalidan al usarlas).
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MaterialLibrary
    {
        public const string LitResource = "RailRush/RR_Lit";
        public const string UnlitResource = "RailRush/RR_Unlit";
        /// <summary>Material base Lit con mapa de normales activado (para que la variante entre en la build).</summary>
        public const string LitBumpResource = "RailRush/RR_LitBump";

        static Material litBase, unlitBase;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Material LitBase
        {
            get
            {
                if (litBase == null)
                {
                    litBase = Resources.Load<Material>(LitResource);
                    if (litBase == null)
                    {
                        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        litBase = new Material(shader);
                        Debug.LogWarning("[RailRush] No se encontró " + LitResource + ". Ejecuta 'RailRush > Configurar proyecto' antes de compilar para Quest.");
                    }
                }
                return litBase;
            }
        }

        static Material UnlitBase
        {
            get
            {
                if (unlitBase == null)
                {
                    unlitBase = Resources.Load<Material>(UnlitResource);
                    if (unlitBase == null)
                    {
                        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                        unlitBase = new Material(shader);
                    }
                }
                return unlitBase;
            }
        }

        public static Material Lit(Color color, float smoothness = 0.4f, float metallic = 0f)
        {
            string key = "L" + ColorUtility.ToHtmlStringRGBA(color) + smoothness.ToString("0.00") + metallic.ToString("0.00");
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitBase) { name = "RR_Lit_" + ColorUtility.ToHtmlStringRGB(color) };
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            cache[key] = m;
            return m;
        }

        public static Material Unlit(Color color)
        {
            string key = "U" + ColorUtility.ToHtmlStringRGBA(color);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(UnlitBase) { name = "RR_Unlit_" + ColorUtility.ToHtmlStringRGB(color) };
            SetColor(m, color);
            cache[key] = m;
            return m;
        }

        /// <summary>Material iluminado con una textura (carteles, portada).</summary>
        public static Material LitTextured(Texture texture, float smoothness = 0.2f)
        {
            var m = new Material(LitBase) { name = "RR_Lit_" + (texture != null ? texture.name : "sin_textura") };
            SetColor(m, Color.white);
            if (texture != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        /// <summary>Material iluminado con textura de color y mapa de normales (relieve fino).</summary>
        public static Material LitTexturedBump(Texture albedo, Texture normalMap, float smoothness, float bumpScale = 1f)
        {
            var bumpBase = Resources.Load<Material>(LitBumpResource);
            var m = LitTextured(albedo, smoothness);
            if (bumpBase != null) { m.shader = bumpBase.shader; m.CopyPropertiesFromMaterial(bumpBase); SetColor(m, Color.white); }
            if (albedo != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (normalMap != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normalMap);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        /// <summary>Crea una primitiva sin colisionador y con un material de color.</summary>
        public static GameObject Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
