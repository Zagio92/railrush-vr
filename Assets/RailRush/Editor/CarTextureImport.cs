using UnityEditor;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Texturas de coches y dron importados: los mapas de normales (*_normal.png) se importan como Normal Map;
    /// el resto, con anisotropía para que se vean nítidos de cerca y en ángulo (en VR se miran desde muy cerca).
    /// </summary>
    public class CarTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/RailRush/Cars/") && !path.Contains("/Resources/RailRush/Drone/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            if (path.EndsWith("_normal.png")) ti.textureType = TextureImporterType.NormalMap;
        }
    }
}
