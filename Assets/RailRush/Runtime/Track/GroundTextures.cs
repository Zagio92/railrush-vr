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
        public const string Cesped = "cesped", Hierba = "hierba", Seca = "seca", Tierra = "tierra", Monte = "monte", Hormigon = "hormigon";
        const string DetailResource = "RailRush/RR_LitDetail";

        /// <summary>Metros de tablero que cubre una repetición de la textura (a escala de maqueta).</summary>
        public const float BoardTile = 0.35f;

        public static Texture2D Albedo(string name) => Resources.Load<Texture2D>(Folder + name);

        /// <summary>Albedo legible en la CPU (copia por la GPU si no se importó legible).</summary>
        public static Texture2D ReadableAlbedo(string name) => RailRush.Util.TextureRead.Readable(Albedo(name));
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
        /// Hormigón (concrete_wall_008 de Poly Haven) para los muros de los puentes. Las UV de la pista van en metros /
        /// TrackTextures.AsphaltTile: una repetición cada 25 cm. null si falta la textura.
        /// </summary>
        public static Material Concrete()
        {
            var albedo = Albedo(Hormigon);
            if (albedo == null) return null;
            var m = MaterialLibrary.LitTexturedBump(albedo, Normal(Hormigon), 0.15f, 1f);
            var tiling = Vector2.one * (TrackTextures.AsphaltTile / 0.25f);
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
            if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
            return m;
        }

        /// <summary>
        /// Material del terreno: la textura horneada (colores, calvas, roca) y encima el grano de una textura real
        /// (&lt;name&gt;_det, gris lineal con media 0,5, multiplicado ×2) con sus normales, repetido cada
        /// <paramref name="tile"/> metros. Así de cerca se ve el detalle de Poly Haven aunque el horneado sea de baja
        /// resolución. Sin el material de detalle (menú de configuración sin pasar) devuelve null.
        /// </summary>
        public static Material TerrainMaterial(Texture2D baked, string name, Vector2 areaSize, float tile, float smoothness)
        {
            var baseMat = Resources.Load<Material>(DetailResource);
            var detail = Resources.Load<Texture2D>(Folder + name + "_det");
            if (baseMat == null || detail == null || baked == null) return null;
            var m = new Material(baseMat) { name = "RR_Terreno_" + name };
            MaterialLibrary.SetColor(m, Color.white);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", baked);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baked);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            var tiling = new Vector2(areaSize.x / tile, areaSize.y / tile);
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTextureScale("_DetailAlbedoMap", tiling);
            if (m.HasProperty("_DetailAlbedoMapScale")) m.SetFloat("_DetailAlbedoMapScale", 1f);
            var nrm = Normal(name);
            if (nrm != null && m.HasProperty("_DetailNormalMap"))
            {
                m.SetTexture("_DetailNormalMap", nrm);
                m.SetTextureScale("_DetailNormalMap", tiling);
                if (m.HasProperty("_DetailNormalMapScale")) m.SetFloat("_DetailNormalMapScale", 0.9f);
            }
            m.EnableKeyword("_DETAIL_MULX2");
            m.EnableKeyword("_NORMALMAP");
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
