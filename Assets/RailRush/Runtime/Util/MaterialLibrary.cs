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
        /// <summary>Material base Lit transparente (fantasma de la contrarreloj).</summary>
        public const string GhostResource = "RailRush/RR_Ghost";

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

        /// <summary>
        /// Material translúcido nuevo (no compartido) para el coche fantasma. Escribe profundidad para que
        /// se vea la carrocería por fuera y no las piezas de dentro a través de ella.
        /// </summary>
        public static Material Ghost(Color color)
        {
            var baseMat = Resources.Load<Material>(GhostResource);
            Material m;
            if (baseMat != null) m = new Material(baseMat);
            else
            {
                m = new Material(LitBase);
                MakeTransparent(m);
            }
            m.name = "RR_Fantasma";
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.7f);
            return m;
        }

        public const string CutoutResource = "RailRush/RR_LitCutout";

        /// <summary>Material con recorte por alfa, de doble cara e instanciable (hojas de los pinos, impostores).</summary>
        public static Material LitCutout(Texture texture, float cutoff = 0.5f, float smoothness = 0.1f)
        {
            var baseMat = Resources.Load<Material>(CutoutResource);
            Material m;
            if (baseMat != null) m = new Material(baseMat);
            else
            {
                m = new Material(LitBase);
                MakeCutout(m, cutoff);
            }
            m.name = "RR_Recorte_" + (texture != null ? texture.name : "sin_textura");
            SetColor(m, Color.white);
            if (texture != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
            }
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutoff);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Pasa un material URP Lit a recorte por alfa, de doble cara e instanciable.</summary>
        public static void MakeCutout(Material m, float cutoff)
        {
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutoff);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.enableInstancing = true;
        }

        /// <summary>Pasa un material URP Lit a transparente (mezcla alfa) con escritura de profundidad.</summary>
        public static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        public static void SetColor(Material m, Color c)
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
