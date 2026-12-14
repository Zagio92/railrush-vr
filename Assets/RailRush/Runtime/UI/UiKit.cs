using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RailRush.UI
{
    /// <summary>
    /// Piezas del estilo "RailRush VR Look" para los paneles en el mundo: paleta, fuentes (Rajdhani para títulos, Inter
    /// para textos, en Resources/RailRush/Fonts) y sprites generados al vuelo (rectángulos redondeados de 9 trozos,
    /// círculos, aros e iconos de Resources/RailRush/UI).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class UiKit
    {
        public static readonly Color Bg = new Color(0.078f, 0.094f, 0.141f, 0.96f);      // #141824
        public static readonly Color Card = new Color(0.106f, 0.129f, 0.2f, 1f);          // #1B2133
        public static readonly Color Blue = new Color(0.161f, 0.659f, 1f);                // #29A8FF
        public static readonly Color Amber = new Color(1f, 0.702f, 0.102f);               // #FFB31A
        public static readonly Color Ink = new Color(0.05f, 0.06f, 0.1f);                 // texto sobre azul o ámbar
        public static readonly Color Soft = new Color(0.78f, 0.82f, 0.9f);                // texto secundario
        public static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);              // migas de pan, pistas
        public static readonly Color ButtonIdle = new Color(0.15f, 0.18f, 0.27f, 1f);
        public static readonly Color ButtonHover = new Color(0.2f, 0.25f, 0.37f, 1f);
        public static readonly Color ButtonOff = new Color(0.11f, 0.12f, 0.17f, 1f);
        public static readonly Color TextOff = new Color(0.42f, 0.46f, 0.54f);

        const int RoundTex = 128, RoundRadius = 48;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font Title => LoadFont("Rajdhani-Bold");
        public static Font TitleSemi => LoadFont("Rajdhani-SemiBold");
        public static Font Body => LoadFont("Inter-Regular");
        public static Font BodySemi => LoadFont("Inter-SemiBold");

        static Font LoadFont(string name)
        {
            if (fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.Load<Font>("RailRush/Fonts/" + name);
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fonts[name] = f;
            return f;
        }

        /// <summary>Rectángulo redondeado blanco (se tiñe con Image.color), de 9 trozos.</summary>
        public static Sprite Rounded => RoundedSprite("redondo", 0, Color.white, Color.white);

        /// <summary>Solo el borde de un rectángulo redondeado (marcos de foco y selección).</summary>
        public static Sprite RoundedOutline => RoundedSprite("marco", 7, Color.white, Color.white);

        /// <summary>Rectángulo redondeado con degradado vertical (ventanas de vista previa).</summary>
        public static Sprite RoundedGradient(Color top, Color bottom) =>
            RoundedSprite("degradado" + ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom), 0, top, bottom);

        static Sprite RoundedSprite(string key, int ring, Color top, Color bottom)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(RoundTex, RoundTex, TextureFormat.RGBA32, false) { name = "RR_UI_" + key, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[RoundTex * RoundTex];
            float r = RoundRadius;
            for (int y = 0; y < RoundTex; y++)
            for (int x = 0; x < RoundTex; x++)
            {
                // Distancia con signo a la esquina redondeada (negativa dentro).
                float cx = Mathf.Clamp(x + 0.5f, r, RoundTex - r), cy = Mathf.Clamp(y + 0.5f, r, RoundTex - r);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
                float a = Mathf.Clamp01(0.5f - d);
                if (ring > 0) a *= Mathf.Clamp01(d + ring + 0.5f);
                var c = Color.Lerp(bottom, top, y / (RoundTex - 1f));
                c.a *= a;
                px[y * RoundTex + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, RoundTex, RoundTex), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                              new Vector4(RoundRadius, RoundRadius, RoundRadius, RoundRadius));
            s.name = tex.name;
            sprites[key] = s;
            return s;
        }

        /// <summary>Círculo blanco relleno (o un aro si <paramref name="ring"/> &gt; 0, en tanto por uno del radio).</summary>
        public static Sprite Circle(float ring = 0f)
        {
            string key = "circulo" + ring.ToString("0.00");
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "RR_UI_" + key, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            float R = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                float a = Mathf.Clamp01(R - d + 0.5f);
                if (ring > 0f) a *= Mathf.Clamp01(d - R * (1f - ring) + 0.5f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            sprites[key] = s;
            return s;
        }

        /// <summary>Icono blanco de Resources/RailRush/UI/icon_&lt;nombre&gt;.png (null si falta).</summary>
        public static Sprite Icon(string name)
        {
            string key = "icono_" + name;
            if (sprites.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("RailRush/UI/icon_" + name);
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            sprites[key] = s;
            return s;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Caja redondeada de <paramref name="radius"/> unidades de lienzo.</summary>
        /// <summary>
        /// Esquinas del estilo propio del menú: casi rectas (el radio pedido se multiplica por esto). Las tarjetas
        /// (color <see cref="Card"/>) llevan además una franja ámbar a la izquierda, como las placas de un box.
        /// </summary>
        public static float RadiusScale = 0.25f;

        public static Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color, float radius, Sprite sprite = null)
        {
            var img = Rect(name, parent, pos, size).gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = RoundRadius / Mathf.Max(1f, radius * RadiusScale);
            img.color = color;
            img.raycastTarget = false;
            if (sprite == null && color == Card && size.y >= 60f)
            {
                var accent = Rect("Franja", img.transform, new Vector2(-size.x * 0.5f + 3f, 0f), new Vector2(6f, size.y)).gameObject.AddComponent<Image>();
                accent.color = Amber;
                accent.raycastTarget = false;
            }
            return img;
        }

        public static Image Disc(string name, Transform parent, Vector2 pos, float diameter, Color color, float ring = 0f)
        {
            var img = Rect(name, parent, pos, new Vector2(diameter, diameter)).gameObject.AddComponent<Image>();
            img.sprite = Circle(ring);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image IconImage(string icon, Transform parent, Vector2 pos, float size, Color color)
        {
            var sprite = Icon(icon);
            if (sprite == null) return null;
            var img = Rect("Icono", parent, pos, new Vector2(size, size)).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, Font font, int size, Vector2 pos, Vector2 box, Color color,
                                 TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Rect("Texto", parent, pos, box).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.text = text;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;   // si no cabe, reduce la letra en vez de salirse
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = size;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Textura horizontal de 256×1 para las pistas de los deslizadores de color.</summary>
        public static Texture2D Ramp(string name)
        {
            return new Texture2D(256, 1, TextureFormat.RGBA32, false) { name = "RR_UI_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        public static void FillRamp(Texture2D tex, System.Func<float, Color> f)
        {
            var px = new Color[tex.width];
            for (int i = 0; i < px.Length; i++) px[i] = f(i / (px.Length - 1f));
            tex.SetPixels(px);
            tex.Apply(false);
        }
    }
}
