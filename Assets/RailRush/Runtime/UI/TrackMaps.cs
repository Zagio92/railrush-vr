using System.Collections.Generic;
using RailRush.Track;
using UnityEngine;

namespace RailRush.UI
{
    /// <summary>
    /// Planos de los circuitos para el menú (texturas transparentes dibujadas desde el trazado): pista clara con borde
    /// oscuro, los tramos elevados (puentes, rizo) por encima y la línea de salida en ámbar. Se generan una vez.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrackMaps
    {
        const int W = 480, H = 280, Margin = 18;
        static readonly Dictionary<TrackChoice, Texture2D> maps = new Dictionary<TrackChoice, Texture2D>();
        static readonly Dictionary<TrackChoice, float> lengths = new Dictionary<TrackChoice, float>();

        public static Texture2D Get(TrackChoice c)
        {
            if (maps.TryGetValue(c, out var t) && t != null) return t;
            Build(c);
            return maps[c];
        }

        /// <summary>Metros por vuelta.</summary>
        public static float Length(TrackChoice c)
        {
            if (!lengths.ContainsKey(c)) Build(c);
            return lengths[c];
        }

        /// <summary>Olvida el plano guardado (la pista propia cambia al editarla).</summary>
        public static void Forget(TrackChoice c)
        {
            if (maps.TryGetValue(c, out var t) && t != null) Object.Destroy(t);
            maps.Remove(c);
            lengths.Remove(c);
        }

        static void Build(TrackChoice c)
        {
            var layout = TrackLibrary.Get(c);
            maps[c] = Draw(layout, out float length, "RR_Plano_" + c);
            lengths[c] = length;
            if (Application.isPlaying) Object.Destroy(layout); else Object.DestroyImmediate(layout);
        }

        /// <summary>Plano de un circuito cualquiera (textura nueva: quien la pide la destruye).</summary>
        public static Texture2D Draw(TrackLayout layout, out float length, string name = "RR_Plano")
        {
            var path = new TrackPath(layout, 0.02f);
            float width = layout.trackWidth;
            length = path.Length;
            var pts = new List<Vector3>();
            foreach (var s in path.Samples) pts.Add(s.position);

            // Encaje: el lado largo del circuito a lo ancho de la textura.
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            float minY = float.MaxValue;
            foreach (var p in pts)
            {
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x, p.z));
                minY = Mathf.Min(minY, p.y);
            }
            bool rotate = (max.y - min.y) > (max.x - min.x);
            Vector2 size = max - min;
            if (rotate) size = new Vector2(size.y, size.x);
            float pad = width * 0.6f;
            float scale = Mathf.Min((W - 2 * Margin) / (size.x + 2 * pad), (H - 2 * Margin) / (size.y + 2 * pad));
            Vector2 offset = new Vector2(W, H) * 0.5f - size * 0.5f * scale;
            Vector2 ToPx(Vector3 p)
            {
                var q = new Vector2(p.x - min.x, p.z - min.y);
                if (rotate) q = new Vector2(q.y, (max.x - min.x) - q.x);
                return offset + q * scale;
            }

            var groundOut = new float[W * H];
            var groundIn = new float[W * H];
            var highOut = new float[W * H];
            var highIn = new float[W * H];
            float rIn = Mathf.Max(2.5f, width * 0.5f * scale);
            float rOut = rIn + 2.5f;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                bool high = (a.y + b.y) * 0.5f - minY > 0.03f;
                Segment(high ? highOut : groundOut, ToPx(a), ToPx(b), rOut);
                Segment(high ? highIn : groundIn, ToPx(a), ToPx(b), rIn);
            }

            var outline = new Color(0.03f, 0.04f, 0.07f);
            var road = new Color(0.82f, 0.86f, 0.93f);
            var px = new Color[W * H];
            for (int i = 0; i < px.Length; i++)
            {
                var col = new Color(0f, 0f, 0f, 0f);
                col = Over(col, outline, groundOut[i]);
                col = Over(col, road, groundIn[i]);
                col = Over(col, outline, highOut[i]);
                col = Over(col, road, highIn[i]);
                px[i] = col;
            }
            // Línea de salida: una raya ámbar atravesando la pista en el primer punto.
            if (pts.Count > 2)
            {
                var p0 = ToPx(pts[0]);
                var dir = (ToPx(pts[2]) - p0).normalized;
                var n = new Vector2(-dir.y, dir.x);
                var amber = new Color(1f, 0.702f, 0.102f);
                var line = new float[W * H];
                Segment(line, p0 - n * (rOut + 2f), p0 + n * (rOut + 2f), 2.6f);
                for (int i = 0; i < px.Length; i++) px[i] = Over(px[i], amber, line[i]);
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        static Color Over(Color dst, Color src, float a)
        {
            if (a <= 0f) return dst;
            float outA = a + dst.a * (1f - a);
            if (outA <= 0f) return dst;
            var rgb = ((Vector4)src * a + (Vector4)dst * dst.a * (1f - a)) / outA;
            return new Color(rgb.x, rgb.y, rgb.z, outA);
        }

        /// <summary>Trazo redondeado de radio <paramref name="r"/> píxeles entre dos puntos (cobertura máxima).</summary>
        static void Segment(float[] buf, Vector2 a, Vector2 b, float r)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1));
            int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1));
            int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1));
            var ab = b - a;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float d = Vector2.Distance(p, a + ab * t);
                float cov = Mathf.Clamp01(r - d + 0.5f);
                int i = y * W + x;
                if (cov > buf[i]) buf[i] = cov;
            }
        }
    }
}
