using RailRush.Util;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Texturas realistas de suelo de Poly Haven (CC0, ver Docs/CREDITOS.md) en Resources/RailRush/Ground:
    /// césped del tablero (leafy_grass, más verde), hierba silvestre del rally (sparse_grass), hierba seca del rally de
    /// tierra (grass_ground) y tierra (forest_ground_05). Cada una con su mapa de normales (*_nor).
    /// Las albedo se importan legibles (Editor/CarTextureImport) para poder mezclarlas en el terreno del rally.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GroundTextures
    {
        const string Folder = "RailRush/Ground/";
        public const string Cesped = "cesped", Hierba = "hierba", Seca = "seca", Tierra = "tierra";

        /// <summary>Metros de tablero que cubre una repetición de la textura (a escala de maqueta).</summary>
        public const float BoardTile = 0.35f;

        public static Texture2D Albedo(string name) => Resources.Load<Texture2D>(Folder + name);
        public static Texture2D Normal(string name) => Resources.Load<Texture2D>(Folder + name + "_nor");

        /// <summary>
        /// Material del césped del tablero para una superficie de <paramref name="size"/> metros (UV de 0 a 1 en toda
        /// la superficie, como la cara de arriba de un cubo). null si faltan las texturas.
        /// </summary>
        public static Material Board(Vector2 size)
        {
            var albedo = Albedo(Cesped);
            if (albedo == null) return null;
            var m = MaterialLibrary.LitTexturedBump(albedo, Normal(Cesped), 0.08f, 0.9f);
            var tiling = new Vector2(Mathf.Max(1f, size.x / BoardTile), Mathf.Max(1f, size.y / BoardTile));
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
            if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
            return m;
        }

        /// <summary>
        /// Color de una textura en un punto del mundo (x, z en metros), repetida cada <paramref name="tile"/> metros, del
        /// nivel de mip <paramref name="mip"/> (para hornear el terreno del rally sin parpadeo). Blanco si no se puede leer.
        /// </summary>
        public static Color Sample(Texture2D tex, Vector2 p, float tile, int mip)
        {
            if (tex == null || !tex.isReadable) return Color.white;
            mip = Mathf.Clamp(mip, 0, tex.mipmapCount - 1);
            float u = p.x / tile, v = p.y / tile;
            u -= Mathf.Floor(u);
            v -= Mathf.Floor(v);
            return tex.GetPixelBilinear(u, v, mip);
        }
    }
}
