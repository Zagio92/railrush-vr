using System.IO;
using System.Linq;
using RailRush.Core;
using RailRush.Util;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RailRush.EditorTools
{
    /// <summary>
    /// Menú "RailRush" del editor. Deja el proyecto listo en un clic:
    /// URP configurado para Quest, materiales base en Resources y la escena del prototipo.
    /// Se puede ejecutar varias veces sin romper nada.
    /// </summary>
    public static class RailRushProjectSetup
    {
        const string Root = "Assets/RailRush";
        const string SettingsFolder = Root + "/Settings";
        const string ResourcesFolder = Root + "/Resources/RailRush";
        const string ScenesFolder = Root + "/Scenes";
        const string ScenePath = ScenesFolder + "/Prototipo.unity";

        [MenuItem("RailRush/1. Configurar proyecto y crear escena", priority = 1)]
        public static void SetupAll()
        {
            bool urpOk = EnsureUrp(out string urpReport);
            EnsureMaterials();
            SplashSetup.Apply();
            EnsurePlayerSettings();
            string questReport = QuestSetup.Apply();
            CreateScene();

            EditorUtility.DisplayDialog("RailRush",
                "Proyecto configurado.\n\n" + urpReport +
                "\nMateriales base creados en " + ResourcesFolder +
                "\nEscena creada y abierta: " + ScenePath +
                "\n\nMeta Quest:\n" + questReport +
                "\n\nSiguiente paso: Meta > Tools > Project Setup Tool > Fix All (pestañas Android y Windows)." +
                (urpOk ? "" : "\n\nAVISO: revisa el mensaje de URP de arriba."),
                "Vale");
        }

        [MenuItem("RailRush/2. Abrir escena del prototipo", priority = 2)]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                SetupAll();
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Busca o crea un asset de URP y lo asigna como pipeline por defecto y en todos los niveles de calidad.</summary>
        static bool EnsureUrp(out string report)
        {
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            string origin = "ya estaba asignado";
            if (asset == null)
            {
                // ¿Hay alguno en el proyecto (por ejemplo, el del SDK de Meta o una plantilla)?
                string guid = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }).FirstOrDefault();
                if (guid != null)
                {
                    asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                    origin = "se reutilizó " + AssetDatabase.GUIDToAssetPath(guid);
                }
            }
            if (asset == null)
            {
                try
                {
                    EnsureFolder(SettingsFolder);
                    var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, SettingsFolder + "/RailRush_Quest_Renderer.asset");
                    asset = UniversalRenderPipelineAsset.Create(rendererData);
                    AssetDatabase.CreateAsset(asset, SettingsFolder + "/RailRush_Quest_URP.asset");
                    origin = "se creó " + SettingsFolder + "/RailRush_Quest_URP.asset";
                }
                catch (System.Exception e)
                {
                    report = "No se pudo crear el asset de URP automáticamente (" + e.Message + ").\n" +
                             "Créalo a mano: Assets > Create > Rendering > URP Asset (with Universal Renderer), " +
                             "asígnalo en Project Settings > Graphics y en Project Settings > Quality, y vuelve a ejecutar este menú.\n";
                    return false;
                }
            }

            // Ajustes pensados para Quest 3: MSAA 4x, sin HDR, sombras cercanas.
            asset.msaaSampleCount = 4;
            asset.supportsHDR = false;
            asset.renderScale = 1f;
            asset.shadowDistance = 6f;
            asset.shadowCascadeCount = 1;
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();

            report = "URP: " + origin + " y asignado en Graphics y en todos los niveles de Quality.\n";
            return true;
        }

        static void EnsureMaterials()
        {
            EnsureFolder(ResourcesFolder);
            CreateMaterialIfMissing(ResourcesFolder + "/RR_Lit.mat", "Universal Render Pipeline/Lit");
            CreateMaterialIfMissing(ResourcesFolder + "/RR_Unlit.mat", "Universal Render Pipeline/Unlit");
            CreateMaterialIfMissing(ResourcesFolder + "/RR_LitBump.mat", "Universal Render Pipeline/Lit");
            // Variante con mapa de normales (asfalto rugoso): sin un material que la use, la build de Quest la quitaría.
            var bump = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_LitBump.mat");
            if (bump != null && !bump.IsKeywordEnabled("_NORMALMAP"))
            {
                bump.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(bump);
            }
            // Variante con mapa de metal y brillo (cromados del Chispa); también para que la build no la quite.
            CreateMaterialIfMissing(ResourcesFolder + "/RR_LitMetal.mat", "Universal Render Pipeline/Lit");
            var metalMat = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_LitMetal.mat");
            if (metalMat != null && !metalMat.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
            {
                metalMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                EditorUtility.SetDirty(metalMat);
            }
            // Coches con textura completa (Filigrana GT): normales + metal, y la misma con emisión (faros encendidos).
            foreach (var (file, glow) in new[] { ("RR_LitCar", false), ("RR_LitCarGlow", true) })
            {
                CreateMaterialIfMissing(ResourcesFolder + "/" + file + ".mat", "Universal Render Pipeline/Lit");
                var carMat = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/" + file + ".mat");
                if (carMat == null) continue;
                carMat.EnableKeyword("_NORMALMAP");
                carMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (glow) carMat.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(carMat);
            }
            // Terreno del rally: textura horneada + detalle ×2 y normales de detalle (texturas de Poly Haven de cerca).
            CreateMaterialIfMissing(ResourcesFolder + "/RR_LitDetail.mat", "Universal Render Pipeline/Lit");
            var detailMat = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_LitDetail.mat");
            if (detailMat != null && (!detailMat.IsKeywordEnabled("_DETAIL_MULX2") || !detailMat.IsKeywordEnabled("_NORMALMAP")))
            {
                detailMat.EnableKeyword("_NORMALMAP");
                detailMat.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(detailMat);
            }
            // Variante transparente para el coche fantasma de la contrarreloj.
            CreateMaterialIfMissing(ResourcesFolder + "/RR_Ghost.mat", "Universal Render Pipeline/Lit");
            var ghost = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_Ghost.mat");
            if (ghost != null && !ghost.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))
            {
                RailRush.Util.MaterialLibrary.MakeTransparent(ghost);
                EditorUtility.SetDirty(ghost);
            }
            // Recorte por alfa de doble cara e instanciado (hojas e impostores de los pinos).
            CreateMaterialIfMissing(ResourcesFolder + "/RR_LitCutout.mat", "Universal Render Pipeline/Lit");
            var cutout = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_LitCutout.mat");
            if (cutout != null && (!cutout.IsKeywordEnabled("_ALPHATEST_ON") || !cutout.enableInstancing))
            {
                RailRush.Util.MaterialLibrary.MakeCutout(cutout, 0.5f);
                EditorUtility.SetDirty(cutout);
            }
            // Los troncos de los pinos se dibujan instanciados: la variante tiene que entrar en la build.
            var lit = AssetDatabase.LoadAssetAtPath<Material>(ResourcesFolder + "/RR_Lit.mat");
            if (lit != null && !lit.enableInstancing)
            {
                lit.enableInstancing = true;
                EditorUtility.SetDirty(lit);
            }
            AssetDatabase.SaveAssets();
        }

        static void CreateMaterialIfMissing(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[RailRush] No se encontró el shader " + shaderName + ". ¿Está instalado URP?");
                return;
            }
            AssetDatabase.CreateAsset(new Material(shader), path);
        }

        static void EnsurePlayerSettings()
        {
            PlayerSettings.productName = "RailRush VR";
            if (PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android).StartsWith("com.DefaultCompany")
                || string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)))
            {
                // Identificador provisional; cámbialo antes de publicar en la tienda.
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.railrush.vr");
            }
        }

        static void CreateScene()
        {
            EnsureFolder(ScenesFolder);
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene;
            if (File.Exists(ScenePath))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            if (Object.FindAnyObjectByType<RailRushGame>() == null)
            {
                var go = new GameObject("RailRush");
                go.AddComponent<RailRushGame>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            // Primera escena de la build.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            // Aviso si faltan los materiales (p. ej. URP no instalado aún).
            if (Resources.Load<Material>(MaterialLibrary.LitResource) == null)
                Debug.LogWarning("[RailRush] Falta " + MaterialLibrary.LitResource + ". Vuelve a ejecutar el menú cuando URP esté instalado.");
        }
    }
}
