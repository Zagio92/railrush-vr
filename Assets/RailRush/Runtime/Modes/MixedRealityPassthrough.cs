using UnityEngine;

namespace RailRush.Modes
{
    /// <summary>
    /// Passthrough (ver la habitación real a través de las cámaras de las Quest) con el SDK de Meta (OVRManager +
    /// OVRPassthroughLayer). Se añade en tiempo de ejecución al objeto del juego solo cuando se usa la realidad mixta;
    /// en el modo inmersivo se apaga. Para que se vea, la cámara tiene que borrar con color transparente (PlayerRig lo hace).
    /// Sin el SDK de Meta (o en el editor sin visor) no hace nada.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MixedRealityPassthrough
    {
        /// <summary>Hay SDK de Meta compilado (si no, la realidad mixta se ve sobre fondo negro).</summary>
        public static bool Available
        {
            get
            {
#if RAILRUSH_META_CORE
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Enciende o apaga el passthrough. host = objeto que sobrevive a los cambios de circuito.</summary>
        public static void Set(GameObject host, bool on)
        {
#if RAILRUSH_META_CORE
            var manager = OVRManager.instance != null ? OVRManager.instance : Object.FindAnyObjectByType<OVRManager>();
            if (manager == null)
            {
                if (!on) return;
                // OVRManager se inicializa solo cuando OpenXR y OVRPlugin están listos (en su Update).
                manager = host.AddComponent<OVRManager>();
            }
            manager.isInsightPassthroughEnabled = on;

            var layer = manager.GetComponent<OVRPassthroughLayer>();
            if (layer == null && on) layer = manager.gameObject.AddComponent<OVRPassthroughLayer>();
            if (layer != null) layer.hidden = !on;
            Debug.Log("[RailRush] Passthrough " + (on ? "encendido" : "apagado") + ".");
#else
            if (on) Debug.LogWarning("[RailRush] Realidad mixta sin el SDK de Meta (com.meta.xr.sdk.core): no hay passthrough.");
#endif
        }
    }
}
