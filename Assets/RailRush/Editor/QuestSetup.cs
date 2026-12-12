using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
#if RAILRUSH_XR_MANAGEMENT
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
#endif
#if RAILRUSH_OPENXR
using UnityEditor.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR;
#endif

namespace RailRush.EditorTools
{
    /// <summary>
    /// Menú "RailRush > 3. Preparar para Meta Quest": deja el proyecto listo para probar en las Quest 3,
    /// tanto con Quest Link desde el editor (Windows) como instalando el APK (Android).
    /// - Android: IL2CPP, solo ARM64, API mínima 32, Vulkan, espacio de color lineal y texturas ASTC.
    /// - Windows: Direct3D 11 (lo que pide Quest Link).
    /// - XR Plug-in Management: OpenXR en Android y en Windows.
    /// - OpenXR: soporte de Meta Quest, perfiles de mando Touch / Touch Plus y render en una pasada (multiview).
    /// - Meta (OVRProjectConfig): passthrough y datos espaciales (escena y anclas) para la realidad mixta.
    /// Se puede repetir sin romper nada. Al final conviene pasar el Project Setup Tool de Meta (Fix All).
    /// </summary>
    public static class QuestSetup
    {
        const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";

        // Funciones de OpenXR que hay que activar, por nombre de clase (así no dependemos de qué SDK las trae).
        static readonly string[] AndroidFeatures =
        {
            "MetaQuestFeature",                    // OpenXR: soporte de Meta Quest (Android)
            "OculusTouchControllerProfile",        // mandos Touch (Quest 2 y Pro)
            "MetaQuestTouchPlusControllerProfile", // mandos Touch Plus (Quest 3)
            "MetaXRFeature",                       // grupo Meta XR del SDK de Meta
        };
        static readonly string[] WindowsFeatures =
        {
            "OculusTouchControllerProfile",
            "MetaQuestTouchPlusControllerProfile",
            "MetaXRFeature",
        };

        [MenuItem("RailRush/3. Preparar para Meta Quest (Link y APK)", priority = 3)]
        public static void SetupQuestMenu()
        {
            string report = Apply();
            Debug.Log("[RailRush] Preparar para Meta Quest:\n" + report);
            EditorUtility.DisplayDialog("RailRush · Meta Quest", report +
                "\n\nÚltimo paso: Meta > Tools > Project Setup Tool > Fix All (pestañas Android y Windows).", "Vale");
        }

        /// <summary>Aplica todos los ajustes y devuelve un resumen legible.</summary>
        public static string Apply()
        {
            var sb = new StringBuilder();
            ApplyAndroidPlayer(sb);
            ApplyWindowsPlayer(sb);
            ApplyXRManagement(sb, BuildTargetGroup.Android);
            ApplyXRManagement(sb, BuildTargetGroup.Standalone);
            ApplyOpenXR(sb, BuildTargetGroup.Android, AndroidFeatures);
            ApplyOpenXR(sb, BuildTargetGroup.Standalone, WindowsFeatures);
            ApplyMixedReality(sb);
            CheckWindowsRuntime(sb);
            CheckAudio(sb);
            AssetDatabase.SaveAssets();
            return sb.ToString().TrimEnd();
        }

        static void ApplyAndroidPlayer(StringBuilder sb)
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if ((int)PlayerSettings.Android.minSdkVersion < 32)
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            sb.AppendLine("✓ Android: IL2CPP, ARM64, API mínima 32, Vulkan, color lineal, texturas ASTC.");
        }

        static void ApplyWindowsPlayer(StringBuilder sb)
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            sb.AppendLine("✓ Windows (Quest Link): Direct3D 11. Si Unity pide reiniciar el editor, acepta.");
        }

        static void ApplyXRManagement(StringBuilder sb, BuildTargetGroup group)
        {
            string label = group == BuildTargetGroup.Android ? "Android" : "Windows";
#if RAILRUSH_XR_MANAGEMENT
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            if (general == null || general.AssignedSettings == null)
            {
                sb.AppendLine($"✗ XR Plug-in Management ({label}): aún no está creado. Abre una vez Edit > Project Settings > " +
                              "XR Plug-in Management (se crea solo) y vuelve a ejecutar este menú.");
                return;
            }
            bool ok = XRPackageMetadataStore.AssignLoader(general.AssignedSettings, OpenXRLoader, group);
            general.InitManagerOnStart = true;
            EditorUtility.SetDirty(general);
            sb.AppendLine(ok || HasLoader(general) ? $"✓ XR Plug-in Management ({label}): OpenXR activado e «Initialize XR on Startup» marcado."
                                                   : $"✗ XR Plug-in Management ({label}): no se pudo activar OpenXR; márcalo a mano.");
#else
            sb.AppendLine($"✗ XR Plug-in Management ({label}): falta el paquete. Instala XR Plugin Management desde el Package Manager.");
#endif
        }

#if RAILRUSH_XR_MANAGEMENT
        static bool HasLoader(UnityEngine.XR.Management.XRGeneralSettings general)
        {
            foreach (var l in general.AssignedSettings.activeLoaders)
                if (l != null && l.GetType().FullName == OpenXRLoader) return true;
            return false;
        }
#endif

        /// <summary>
        /// Con Quest Link, el runtime de OpenXR activo del PC tiene que ser el de Meta (si es SteamVR u otro,
        /// el juego se queda en el monitor). Se lee del registro de Windows, donde lo apunta el cargador de Khronos.
        /// </summary>
        static void CheckWindowsRuntime(StringBuilder sb)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            string runtime = null;
            try
            {
                // Por reflexión: así compila aunque el perfil de .NET no traiga Microsoft.Win32.Registry.
                var reg = System.Type.GetType("Microsoft.Win32.Registry, mscorlib")
                          ?? System.Type.GetType("Microsoft.Win32.Registry, Microsoft.Win32.Registry");
                var get = reg?.GetMethod("GetValue", new[] { typeof(string), typeof(string), typeof(object) });
                runtime = get?.Invoke(null, new object[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\Khronos\OpenXR\1", "ActiveRuntime", null }) as string;
                if (get == null) { sb.AppendLine("? No he podido leer el runtime de OpenXR del PC."); return; }
            }
            catch (System.Exception e)
            {
                sb.AppendLine("? No he podido leer el runtime de OpenXR del PC (" + e.GetType().Name + ").");
                return;
            }
            if (string.IsNullOrEmpty(runtime))
                sb.AppendLine("✗ Este PC no tiene runtime de OpenXR activo. Instala la app Meta Quest Link y, en Ajustes > General, " +
                              "pulsa «Establecer Meta Quest Link como activo» en OpenXR Runtime.");
            else if (runtime.ToLowerInvariant().Contains("oculus") || runtime.ToLowerInvariant().Contains("meta"))
                sb.AppendLine("✓ Runtime de OpenXR del PC: Meta Quest Link.");
            else
                sb.AppendLine("✗ El runtime de OpenXR del PC no es Meta Quest Link (" + System.IO.Path.GetFileName(runtime) + "). " +
                              "Con él, Play se queda en el monitor. En la app Meta Quest Link: Ajustes > General > OpenXR Runtime > " +
                              "«Establecer Meta Quest Link como activo».");
        }

        /// <summary>
        /// Realidad mixta: passthrough y escena (mesas y suelo de la configuración del espacio) como «Supported», no
        /// «Required», para que el juego siga funcionando en modo inmersivo si el visor no los tiene. Esto añade al
        /// manifiesto de Android com.oculus.feature.PASSTHROUGH y el permiso com.oculus.permission.USE_SCENE.
        /// </summary>
        static void ApplyMixedReality(StringBuilder sb)
        {
#if RAILRUSH_META_CORE
            var cfg = OVRProjectConfig.CachedProjectConfig;
            if (cfg == null)
            {
                sb.AppendLine("✗ Realidad mixta: la configuración de Meta aún no está lista. Repite este menú en unos segundos.");
                return;
            }
            if (cfg.insightPassthroughSupport == OVRProjectConfig.FeatureSupport.None)
                cfg.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Supported;
            if (cfg.sceneSupport == OVRProjectConfig.FeatureSupport.None)
                cfg.sceneSupport = OVRProjectConfig.FeatureSupport.Supported;
            cfg.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;
            OVRProjectConfig.CommitProjectConfig(cfg);
            sb.AppendLine("✓ Realidad mixta: passthrough y datos espaciales (escena y anclas) activados en la configuración de Meta.");
#else
            sb.AppendLine("✗ Realidad mixta: falta el SDK de Meta (com.meta.xr.sdk.core); sin él no hay passthrough.");
#endif
        }

        /// <summary>Antes de cada APK de Android se asegura de que passthrough y escena estén en el manifiesto.</summary>
        internal class MixedRealityPreBuild : IPreprocessBuildWithReport
        {
            public int callbackOrder => -1000;

            public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
            {
                if (report.summary.platform != BuildTarget.Android) return;
                var sb = new StringBuilder();
                ApplyMixedReality(sb);
                AssetDatabase.SaveAssets();
                Debug.Log("[RailRush] " + sb.ToString().TrimEnd());
            }
        }

        /// <summary>El audio de Unity tiene que estar activado (si "Disable Unity Audio" está marcado, no suena nada).</summary>
        static void CheckAudio(StringBuilder sb)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (assets == null || assets.Length == 0) { sb.AppendLine("? No he podido leer los ajustes de audio."); return; }
            var so = new SerializedObject(assets[0]);
            var disable = so.FindProperty("m_DisableAudio");
            bool wasDisabled = disable != null && disable.boolValue;
            if (wasDisabled) { disable.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            var spat = so.FindProperty("m_SpatializerPlugin");
            string plugin = spat != null && !string.IsNullOrEmpty(spat.stringValue) ? spat.stringValue : "ninguno";
            sb.AppendLine((wasDisabled ? "✓ Audio: estaba desactivado (Disable Unity Audio) y lo he activado." : "✓ Audio de Unity activado.") +
                          " Espacializador: " + plugin + ".");
        }

        static void ApplyOpenXR(StringBuilder sb, BuildTargetGroup group, string[] wanted)
        {
            string label = group == BuildTargetGroup.Android ? "Android" : "Windows";
#if RAILRUSH_OPENXR
            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (settings == null)
            {
                sb.AppendLine($"✗ OpenXR ({label}): sin ajustes todavía. Activa OpenXR en XR Plug-in Management y repite.");
                return;
            }
            var on = new List<string>();
            var want = new HashSet<string>(wanted);
            foreach (var f in settings.GetFeatures())
            {
                if (f == null || !want.Contains(f.GetType().Name)) continue;
                f.enabled = true;
                EditorUtility.SetDirty(f);
                on.Add(string.IsNullOrEmpty(f.name) ? f.GetType().Name : f.name);
            }
            // Una sola pasada para los dos ojos (multiview en Quest): mucho más rápido.
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(settings);
            bool hasControllers = on.Exists(n => n.Contains("Touch"));
            sb.AppendLine($"{(hasControllers ? "✓" : "✗")} OpenXR ({label}): " +
                          (on.Count > 0 ? string.Join(", ", on) : "no encontré las funciones de Meta ni los perfiles de mando") +
                          "; render en una pasada.");
#else
            sb.AppendLine($"✗ OpenXR ({label}): falta el paquete OpenXR Plugin. Instálalo desde el Package Manager.");
#endif
        }
    }
}
