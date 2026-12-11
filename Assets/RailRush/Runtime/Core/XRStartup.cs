using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if RAILRUSH_XR_MANAGEMENT
using UnityEngine.XR.Management;
#endif

namespace RailRush.Core
{
    /// <summary>
    /// Arranque del visor. Si al dar a Play el visor no está funcionando (típico con Quest Link: Link no estaba
    /// activo, o Link no es el runtime de OpenXR del PC), lo reintenta unas veces y, si no hay manera, explica en la
    /// consola qué revisar. Mientras tanto el juego sigue en modo monitor (cámara del editor).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class XRStartup : MonoBehaviour
    {
        static readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();

        /// <summary>Último diagnóstico (también se escribe en la consola).</summary>
        public static string Status { get; private set; } = "";

        public static void Ensure(GameObject host)
        {
            if (host.GetComponent<XRStartup>() == null) host.AddComponent<XRStartup>();
        }

        IEnumerator Start()
        {
            // Dar tiempo a que el runtime arranque solo (Initialize XR on Startup).
            yield return new WaitForSecondsRealtime(1.5f);
            if (DisplayRunning()) { Report(true, null); yield break; }

#if RAILRUSH_XR_MANAGEMENT
            var general = XRGeneralSettings.Instance;
            var manager = general != null ? general.Manager : null;
            if (manager == null)
            {
                Report(false, "XR Plug-in Management no está configurado para esta plataforma. Ejecuta RailRush > 3. Preparar para Meta Quest.");
                yield break;
            }
            if (manager.activeLoaders == null || manager.activeLoaders.Count == 0)
            {
                Report(false, "No hay ningún proveedor XR marcado para " + (Application.isMobilePlatform ? "Android" : "Windows") +
                              ". Marca OpenXR en Project Settings > XR Plug-in Management (o ejecuta RailRush > 3).");
                yield break;
            }
            // Reintentos: si Link se ha activado después de dar a Play, aquí se engancha.
            for (int attempt = 0; attempt < 3 && !DisplayRunning(); attempt++)
            {
                if (manager.isInitializationComplete)
                {
                    manager.StopSubsystems();
                    manager.DeinitializeLoader();
                }
                yield return manager.InitializeLoader();
                if (manager.activeLoader != null) manager.StartSubsystems();
                yield return new WaitForSecondsRealtime(1f);
            }
            if (DisplayRunning()) { Report(true, null); yield break; }
            Report(false, manager.activeLoader == null
                ? "OpenXR no ha podido arrancar. " + Hint()
                : "OpenXR ha arrancado pero el visor no muestra imagen. " + Hint());
#else
            Report(false, "Falta el paquete XR Plugin Management. " + Hint());
#endif
        }

        // En Quest el sistema puede pausar el audio al perder el foco (menú del sistema, quitarse el visor).
        void OnApplicationFocus(bool focus)
        {
            if (focus) AudioListener.pause = false;
        }

        static string Hint() =>
            "Revisa: 1) Quest Link activo en el visor ANTES de dar a Play. " +
            "2) En la app Meta Quest Link del PC: Ajustes > General > OpenXR Runtime > 'Establecer Meta Quest Link como activo'. " +
            "3) Project Settings > XR Plug-in Management, pestaña Windows: OpenXR marcado e 'Initialize XR on Startup' activado. " +
            "4) En OpenXR (pestaña Windows), el perfil de mandos Oculus Touch o Meta Quest Touch Plus.";

        static bool DisplayRunning()
        {
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays)
                if (d.running) return true;
            return XRSettings.isDeviceActive;
        }

        static void Report(bool ok, string problem)
        {
            var ac = AudioSettings.GetConfiguration();
            int listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length;
            Debug.Log($"[RailRush] Audio: {ac.sampleRate} Hz, {ac.speakerMode}, búfer {ac.dspBufferSize}, " +
                      $"escuchas activas {listeners}, volumen {AudioListener.volume:0.##}, pausa {AudioListener.pause}.");
            if (listeners == 0) Debug.LogWarning("[RailRush] No hay ningún AudioListener activo: no se oirá nada.");
            AudioListener.pause = false;
            if (AudioListener.volume <= 0.01f) AudioListener.volume = 1f;

            if (ok)
            {
                Status = "Visor activo: " + XRSettings.loadedDeviceName;
                Debug.Log("[RailRush] " + Status);
            }
            else
            {
                Status = problem;
                Debug.LogWarning("[RailRush] El juego sigue en modo monitor. " + problem);
            }
        }
    }
}
