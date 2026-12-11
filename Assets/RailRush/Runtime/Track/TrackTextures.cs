using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Texturas de la pista generadas por código: asfalto rugoso de grano fino como el de las pistas
    /// de Scalextric (color con árido claro y oscuro + mapa de normales para el relieve).
    /// </summary>
    // Cachés que siguen siendo válidas entre sesiones de Play (se revalidan al usarlas).
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrackTextures
    {
        /// <summary>Metros que cubre una repetición de la textura.</summary>
        public const float AsphaltTile = 0.2f;
        const int Size = 512;

        static Texture2D albedo, normal;
        static Material material;

        public static Material AsphaltMaterial()
        {
            if (material != null) return material;
            Generate();
            material = MaterialLibrary.LitTexturedBump(albedo, normal, 0.18f, 0.8f);
            material.name = "RR_Asfalto";
            return material;
        }

        static void Generate()
        {
            var rng = new System.Random(2024);
            // Altura: ruido fino + granos de árido (relieve del plástico granulado).
            var height = new float[Size * Size];
            for (int i = 0; i < height.Length; i++) height[i] = (float)rng.NextDouble() * 0.35f;
            Blur(height, 1);
            var tint = new float[Size * Size];
            int grains = Size * Size / 9;
            for (int g = 0; g < grains; g++)
            {
                int cx = rng.Next(Size), cy = rng.Next(Size);
                float r = 0.8f + (float)rng.NextDouble() * 1.6f;
                float h = 0.4f + (float)rng.NextDouble() * 0.6f;
                // Unos granos más claros y otros más oscuros que el fondo.
                float t = rng.NextDouble() < 0.35 ? 0.10f + (float)rng.NextDouble() * 0.12f : -(float)rng.NextDouble() * 0.06f;
                int ir = Mathf.CeilToInt(r);
                for (int dy = -ir; dy <= ir; dy++)
                for (int dx = -ir; dx <= ir; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                    if (d > 1f) continue;
                    int x = (cx + dx + Size) % Size, y = (cy + dy + Size) % Size;
                    float k = 1f - d * d;
                    int idx = y * Size + x;
                    height[idx] = Mathf.Max(height[idx], h * k);
                    tint[idx] += t * k;
                }
            }

            albedo = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "Asfalto", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear };
            normal = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = "AsfaltoNormal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear };
            var ca = new Color32[Size * Size];
            var cn = new Color32[Size * Size];
            const float strength = 2.2f;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float v = 0.16f + tint[i] + (height[i] - 0.3f) * 0.05f;
                v = Mathf.Clamp01(v);
                byte b = (byte)(v * 255f); // valores en espacio de color (sRGB), como los colores del resto de materiales
                ca[i] = new Color32(b, b, (byte)Mathf.Min(255, b + 3), 255);

                float hx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                float hy = height[((y + 1) % Size) * Size + x] - height[((y + Size - 1) % Size) * Size + x];
                var n = new Vector3(-hx * strength, -hy * strength, 1f).normalized;
                cn[i] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
            }
            albedo.SetPixels32(ca);
            albedo.Apply(true, true);
            normal.SetPixels32(cn);
            normal.Apply(true, true);
        }

        static void Blur(float[] a, int r)
        {
            var tmp = new float[a.Length];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float s = 0f; int c = 0;
                for (int d = -r; d <= r; d++) { s += a[y * Size + (x + d + Size) % Size]; c++; }
                tmp[y * Size + x] = s / c;
            }
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float s = 0f; int c = 0;
                for (int d = -r; d <= r; d++) { s += tmp[((y + d + Size) % Size) * Size + x]; c++; }
                a[y * Size + x] = s / c;
            }
        }
    }
}
