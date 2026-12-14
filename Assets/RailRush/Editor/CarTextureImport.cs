using UnityEditor;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Texturas de coches, dron y matas de hierba importados: los mapas de normales (*_normal.png) se importan como Normal Map;
    /// las texturas de color y las máscaras de pintura, legibles para el taller de pintura;
    /// el resto, con anisotropía para que se vean nítidos de cerca y en ángulo (en VR se miran desde muy cerca).
    /// </summary>
    public class CarTextureImport : AssetPostprocessor
    {
        /// <summary>Al cambiar las reglas se sube la versión para que Unity reimporte las texturas afectadas.</summary>
        public override uint GetVersion() => 6;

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
            if (path.Contains("/Resources/RailRush/UI/"))
            {
                // Iconos blancos del menú (se tiñen en el juego): bordes suaves de lejos y sin repetir.
                var ui = (TextureImporter)assetImporter;
                ui.alphaIsTransparency = true;
                ui.mipmapEnabled = true;
                ui.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                ui.anisoLevel = 2;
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
                else if (path.EndsWith("_det.png")) gt.sRGBTexture = false;   // detalle ×2 del terreno: valores lineales
                else if (path.EndsWith("/hierba.jpg") || path.EndsWith("/seca.jpg") || path.EndsWith("/tierra.jpg") || path.EndsWith("/monte.jpg"))
                {
                    // Se leen en la CPU: sin comprimir (GetPixel no lee todos los formatos comprimidos).
                    gt.isReadable = true;
                    gt.textureCompression = TextureImporterCompression.Uncompressed;
                }
                return;
            }
            if (path.Contains("/Resources/RailRush/Forest/"))
            {
                // Escenario del bosque (Circuito del Lago): un atlas de 4096 para todo el diorama (≈1 mm por píxel),
                // sin repetir; el de normales como Normal Map.
                var ft = (TextureImporter)assetImporter;
                ft.mipmapEnabled = true;
                ft.maxTextureSize = 4096;
                ft.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                ft.anisoLevel = 4;
                if (path.EndsWith("_normal.png")) ft.textureType = TextureImporterType.NormalMap;
                return;
            }
            if (path.Contains("/Resources/RailRush/Props/"))
            {
                // Decorados del creador de pistas: yeso, tejas y maderas se repiten en mosaico por la fachada.
                var pt = (TextureImporter)assetImporter;
                pt.mipmapEnabled = true;
                pt.wrapMode = path.Contains("/cartel_") || path.EndsWith("/pancarta.png")
                    ? UnityEngine.TextureWrapMode.Clamp : UnityEngine.TextureWrapMode.Repeat;
                pt.anisoLevel = 8;
                if (path.EndsWith("_normal.png")) pt.textureType = TextureImporterType.NormalMap;
                return;
            }
            if (!path.Contains("/Resources/RailRush/Cars/") && !path.Contains("/Resources/RailRush/Drone/") && !path.Contains("/Resources/RailRush/Rocks/")
                && !path.Contains("/Resources/RailRush/Controllers/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            if (path.EndsWith("_normal.png")) ti.textureType = TextureImporterType.NormalMap;
            // Taller de pintura (Runtime/Cars/CarPaint): la textura y su máscara de chapa se leen en la CPU.
            if (path.Contains("/Cars/") && (path.EndsWith("_atlas.png") || path.EndsWith("_paint.png")))
            {
                ti.isReadable = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
            if (path.EndsWith("_paint.png")) { ti.sRGBTexture = false; ti.mipmapEnabled = false; }
        }
    }
}
