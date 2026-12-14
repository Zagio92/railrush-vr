using UnityEngine;

namespace RailRush.Util
{
    /// <summary>
    /// Leer los píxeles de una textura en la CPU aunque no se haya importado legible o esté comprimida (ASTC en Quest):
    /// si hace falta, se copia en la GPU a una textura temporal y se lee de vuelta.
    /// </summary>
    public static class TextureRead
    {
        /// <summary>Píxeles del nivel 0 (null si no se puede).</summary>
        public static Color32[] Pixels(Texture2D tex, bool linear = false)
        {
            if (tex == null) return null;
            if (tex.isReadable)
            {
                try { return tex.GetPixels32(); }
                catch (System.Exception) { /* formato comprimido no legible en CPU: por la GPU */ }
            }
            return Readable(tex, linear)?.GetPixels32();
        }

        /// <summary>Copia legible RGBA32 (con mipmaps) de la textura, o la misma si ya es legible sin comprimir.</summary>
        public static Texture2D Readable(Texture2D tex, bool linear = false)
        {
            if (tex == null) return null;
            if (tex.isReadable && tex.format == TextureFormat.RGBA32) return tex;
            var rw = linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, rw);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, true, linear)
                {
                    name = tex.name + "_legible",
                    wrapMode = tex.wrapMode,
                };
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, true);
                copy.Apply(true, false);
                return copy;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
