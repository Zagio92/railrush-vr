using UnityEditor;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Texturas de los pinos (Resources/RailRush/Trees): las hojas y los impostores se recortan por alfa, así que sus
    /// mipmaps conservan la cobertura (si no, de lejos los árboles se "deshojan"). La corteza se repite.
    /// </summary>
    public class TreeTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/RailRush/Trees/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            if (assetPath.EndsWith("_bark.png"))
            {
                ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                return;
            }
            ti.alphaIsTransparency = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.5f;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        }
    }
}
