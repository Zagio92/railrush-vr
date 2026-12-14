using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Taller de pintura: color de chapa elegido por el jugador para cada coche (PlayerPrefs railrush_pintura_&lt;coche&gt;,
    /// en hexadecimal). Los coches con textura llevan una máscara &lt;modelo&gt;_paint.png (Tools/car_model/make_paint_masks.py)
    /// que marca la chapa: esos píxeles se repintan con el color nuevo conservando su sombreado (luminancia del píxel
    /// entre la luminancia media de la chapa). Los coches de colores planos (Saeta 57) se pintan con spec.bodyColor.
    /// Solo hay una variante pintada por modelo a la vez (la del coche del jugador): se repinta la misma textura.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CarPaint
    {
        const string Folder = "RailRush/Cars/";
        public const string PrefPrefix = "railrush_pintura_";

        /// <summary>Colores rápidos del taller (paleta RailRush VR Look y clásicos).</summary>
        public static readonly Color[] Presets =
        {
            new Color(0.161f, 0.659f, 1f),    // #29A8FF
            new Color(1f, 0.702f, 0.102f),    // #FFB31A
            new Color(0.78f, 0.06f, 0.08f),   // rojo
            new Color(0.05f, 0.36f, 0.18f),   // verde carreras
            new Color(0.93f, 0.93f, 0.9f),    // blanco
            new Color(0.06f, 0.06f, 0.07f),   // negro
        };

        class Prep
        {
            public Texture2D source;
            public Color32[] pixels;
            public int[] index;      // píxeles con algo de chapa
            public float[] weight;   // cuánto de chapa (0-1)
            public float[] ratio;    // luminancia del píxel / luminancia media de la chapa
            public Color key;        // color medio de la chapa de serie
            public Texture2D painted;
            public Color32[] work;
            public Material material;
            public Color current = new Color(-1f, 0f, 0f);
        }

        static readonly Dictionary<string, Prep> preps = new Dictionary<string, Prep>();

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static bool TryGetSaved(CarModelChoice car, out Color c)
        {
            c = default;
            string hex = PlayerPrefs.GetString(PrefPrefix + (int)car, "");
            return hex.Length > 0 && ColorUtility.TryParseHtmlString(hex, out c);
        }

        public static void Save(CarModelChoice car, Color c) => PlayerPrefs.SetString(PrefPrefix + (int)car, Hex(c));

        /// <summary>Vuelve al color de serie.</summary>
        public static void Clear(CarModelChoice car) => PlayerPrefs.DeleteKey(PrefPrefix + (int)car);

        /// <summary>¿El modelo se pinta por textura (tiene máscara de chapa legible)?</summary>
        public static bool HasMask(string model) => Get(model) != null;

        /// <summary>Color de serie de la chapa del coche (el que se ve sin pintar).</summary>
        public static Color Stock(CarModelChoice car)
        {
            var spec = new CarSpec();
            CarCatalog.Apply(spec, car);
            var p = Get(spec.model);
            return p != null ? p.key : spec.bodyColor;
        }

        /// <summary>Color actual (guardado o de serie).</summary>
        public static Color Current(CarModelChoice car) => TryGetSaved(car, out var c) ? c : Stock(car);

        /// <summary>Pone en el spec el color guardado para ese coche (si lo hay).</summary>
        public static void Apply(CarSpec spec, CarModelChoice car)
        {
            if (!TryGetSaved(car, out var c)) return;
            spec.customPaint = true;
            spec.paintColor = c;
            if (!HasMask(spec.model)) spec.bodyColor = c;
        }

        /// <summary>
        /// Material de la textura del modelo con la chapa pintada de <paramref name="color"/> (null si el modelo no tiene
        /// máscara). Siempre devuelve el mismo material para un modelo: cambiar de color repinta su textura.
        /// </summary>
        public static Material Material(CarModelLibrary.ModelData data, Color color)
        {
            if (data == null || string.IsNullOrEmpty(data.texture)) return null;
            var p = Get(ModelName(data.texture));
            if (p == null) return null;
            if (p.material == null)
            {
                var stock = CarModelLibrary.TexturedMaterial(data.texture, data.metallicMap, data.normalMap);
                if (stock == null) return null;
                p.painted = new Texture2D(p.source.width, p.source.height, TextureFormat.RGBA32, true)
                {
                    name = data.texture + "_pintada",
                    wrapMode = p.source.wrapMode,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 4,
                };
                p.material = new Material(stock) { name = "RR_" + data.texture + "_pintada" };
                if (p.material.HasProperty("_BaseMap")) p.material.SetTexture("_BaseMap", p.painted);
                if (p.material.HasProperty("_MainTex")) p.material.SetTexture("_MainTex", p.painted);
            }
            Repaint(p, color);
            return p.material;
        }

        /// <summary>La textura pintada del modelo (para los materiales de faros con emisión), o null.</summary>
        public static Texture2D PaintedTexture(CarModelLibrary.ModelData data)
        {
            if (data == null || string.IsNullOrEmpty(data.texture)) return null;
            return preps.TryGetValue(ModelName(data.texture), out var p) && p != null ? p.painted : null;
        }

        static string ModelName(string texture) => texture.EndsWith("_atlas") ? texture.Substring(0, texture.Length - 6) : texture;

        static void Repaint(Prep p, Color color)
        {
            if (p.current == color) return;
            p.current = color;
            if (p.work == null) p.work = new Color32[p.pixels.Length];
            var outPx = p.work;
            System.Array.Copy(p.pixels, outPx, outPx.Length);
            Color lin = color;
            for (int k = 0; k < p.index.Length; k++)
            {
                int i = p.index[k];
                float w = p.weight[k], r = p.ratio[k];
                var src = p.pixels[i];
                byte R = (byte)Mathf.Clamp(Mathf.Lerp(src.r, lin.r * r * 255f, w), 0f, 255f);
                byte G = (byte)Mathf.Clamp(Mathf.Lerp(src.g, lin.g * r * 255f, w), 0f, 255f);
                byte B = (byte)Mathf.Clamp(Mathf.Lerp(src.b, lin.b * r * 255f, w), 0f, 255f);
                outPx[i] = new Color32(R, G, B, src.a);
            }
            p.painted.SetPixels32(outPx);
            p.painted.Apply(true);
        }

        static Prep Get(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (preps.TryGetValue(model, out var p)) return p;
            preps[model] = null;
            var atlas = Resources.Load<Texture2D>(Folder + model + "_atlas");
            var mask = Resources.Load<Texture2D>(Folder + model + "_paint");
            if (atlas == null || mask == null) return null;
            if (atlas.width != mask.width || atlas.height != mask.height)
            {
                Debug.LogWarning($"[RailRush] La máscara de pintura de {model} no mide lo mismo que su textura.");
                return null;
            }
            // Se leen aunque estén importadas sin "legible" o comprimidas (antes, en el visor, solo se pintaba el Saeta 57).
            var px = RailRush.Util.TextureRead.Pixels(atlas);
            var mk = RailRush.Util.TextureRead.Pixels(mask, true);
            if (px == null || mk == null || px.Length != mk.Length)
            {
                Debug.LogWarning($"[RailRush] No se pudo leer la textura o la máscara de pintura de {model}.");
                return null;
            }
            var index = new List<int>();
            var weight = new List<float>();
            var lums = new List<float>();
            double sumL = 0, sumW = 0, sr = 0, sg = 0, sb = 0;
            for (int i = 0; i < px.Length; i++)
            {
                float w = mk[i].r / 255f;
                if (w < 0.02f) continue;
                var c = px[i];
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                index.Add(i);
                weight.Add(w);
                lums.Add(l);
                sumL += l * w; sumW += w;
                sr += c.r * w; sg += c.g * w; sb += c.b * w;
            }
            if (sumW < 1) return null;
            float key = Mathf.Max(0.02f, (float)(sumL / sumW));
            var ratio = new float[lums.Count];
            for (int k = 0; k < ratio.Length; k++) ratio[k] = Mathf.Min(3f, lums[k] / key);
            p = new Prep
            {
                source = atlas,
                pixels = px,
                index = index.ToArray(),
                weight = weight.ToArray(),
                ratio = ratio,
                key = new Color((float)(sr / sumW / 255), (float)(sg / sumW / 255), (float)(sb / sumW / 255)),
            };
            preps[model] = p;
            return p;
        }
    }
}
