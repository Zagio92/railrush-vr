using UnityEditor;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Texturas de coches, dron y matas de hierba importados: los mapas de normales (*_normal.png) se importan como Normal Map;
    /// el resto, con anisotropía para que se vean nítidos de cerca y en ángulo (en VR se miran desde muy cerca).
    /// </summary>
    public class CarTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (path.Contains("/Resources/RailRush/Grass/"))
            {
                // Hojas de bermuda recortadas por alfa: los mipmaps conservan la cobertura (si no, de lejos se "pelan").
                var gi = (TextureImporter)assetImporter;
                gi.mipmapEnabled = true;
                gi.alphaIsTransparency = true;
                gi.mipMapsPreserveCoverage = true;
                gi.alphaTestReferenceValue = 0.5f;
                gi.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                gi.anisoLevel = 2;
                return;
            }
            if (path.Contains("/Resources/RailRush/Ground/"))
            {
                // Texturas de suelo de Poly Haven (CC0): se repiten en mosaico; el albedo es legible porque el diorama de rally
                // las muestrea al hornear su textura de terreno.
                var gt = (TextureImporter)assetImporter;
                gt.mipmapEnabled = true;
                gt.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                gt.anisoLevel = 8;
                if (path.EndsWith("_nor.jpg")) gt.textureType = TextureImporterType.NormalMap;
                else gt.isReadable = true;
                return;
            }
            if (!path.Contains("/Resources/RailRush/Cars/") && !path.Contains("/Resources/RailRush/Drone/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            if (path.EndsWith("_normal.png")) ti.textureType = TextureImporterType.NormalMap;
        }
    }
}
