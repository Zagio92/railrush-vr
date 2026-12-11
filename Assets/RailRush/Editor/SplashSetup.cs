using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Pantalla de inicio: la portada de RailRush VR sobre el fondo oscuro del estilo, sin el logo "Made with Unity"
    /// (en Unity 6 se puede quitar también con licencia Personal). Se aplica antes de cada build y desde el menú de
    /// configuración, para que no dependa de acordarse.
    /// </summary>
    public class SplashSetup : IPreprocessBuildWithReport
    {
        const string PortadaPath = "Assets/RailRush/Splash/Portada.jpg";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Apply();

        [MenuItem("RailRush/4. Pantalla de inicio (portada)", priority = 4)]
        public static void Apply()
        {
            var importer = AssetImporter.GetAtPath(PortadaPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[RailRush] Falta " + PortadaPath + " para la pantalla de inicio.");
                return;
            }
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PortadaPath);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PortadaPath);
            if (sprite == null) return;

            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.078f, 0.094f, 0.141f); // #141824
            PlayerSettings.SplashScreen.overlayOpacity = 0f;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(3f, sprite) };
            // En el visor, la imagen que muestra el sistema mientras carga.
            PlayerSettings.virtualRealitySplashScreen = texture;
            AssetDatabase.SaveAssets();
            Debug.Log("[RailRush] Pantalla de inicio: portada de RailRush VR, sin el logo de Unity.");
        }
    }
}
