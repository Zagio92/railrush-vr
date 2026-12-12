using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if RAILRUSH_MRUK
using Meta.XR.MRUtilityKit;
#endif

namespace RailRush.Modes
{
    /// <summary>Superficie horizontal real (tablero de una mesa) en coordenadas del mundo (= espacio de seguimiento).</summary>
    public struct RealSurface
    {
        public Vector3 center;
        /// <summary>Ejes horizontales del rectángulo (unitarios) y medida a lo largo de cada uno.</summary>
        public Vector3 axisA, axisB;
        public float sizeA, sizeB;
        public float Area => sizeA * sizeB;
    }

    /// <summary>
    /// Lee las mesas y el suelo que el jugador marcó en la configuración del espacio de las Quest, con MR Utility Kit.
    /// Pide el permiso de escena (com.oculus.permission.USE_SCENE) la primera vez. Sin MRUK no encuentra nada.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SceneSurfaces
    {
        const string ScenePermission = "com.oculus.permission.USE_SCENE";

        /// <summary>Qué pasó en la última búsqueda (para el registro y el aviso al jugador).</summary>
        public static string LastStatus { get; private set; } = "";

        /// <summary>
        /// Busca las mesas del espacio. Rellena <paramref name="tables"/> (de mayor a menor) y, si lo hay, la altura del
        /// suelo real en <paramref name="floorY"/>[0]. Espera como mucho <paramref name="timeout"/> segundos.
        /// </summary>
        public static IEnumerator Find(GameObject host, List<RealSurface> tables, float[] floorY, float timeout)
        {
            tables.Clear();
#if RAILRUSH_MRUK && UNITY_ANDROID && !UNITY_EDITOR
            // 1) Permiso de escena.
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(ScenePermission))
            {
                bool answered = false;
                var cb = new UnityEngine.Android.PermissionCallbacks();
                cb.PermissionGranted += _ => answered = true;
                cb.PermissionDenied += _ => answered = true;
                UnityEngine.Android.Permission.RequestUserPermission(ScenePermission, cb);
                float wait = 0f;
                while (!answered && wait < 60f) { wait += Time.unscaledDeltaTime; yield return null; }
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(ScenePermission))
                {
                    LastStatus = "Sin permiso de datos espaciales";
                    yield break;
                }
            }
#endif
#if RAILRUSH_MRUK
            // 2) MR Utility Kit sin carga automática (la pedimos nosotros). SceneSettings tiene que existir antes de su Awake.
            var mruk = MRUK.Instance;
            if (mruk == null)
            {
                var go = new GameObject("MR Utility Kit");
                go.SetActive(false);
                go.transform.SetParent(host.transform, false);
                mruk = go.AddComponent<MRUK>();
                mruk.SceneSettings = new MRUK.MRUKSettings { LoadSceneOnStartup = false };
                go.SetActive(true);
            }

            var task = mruk.LoadSceneFromDevice(true);
            float t = 0f;
            while (!task.IsCompleted && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            if (!task.IsCompleted) { LastStatus = "La carga del espacio tarda demasiado"; yield break; }
            if (task.IsFaulted) { LastStatus = "Error al cargar el espacio: " + task.Exception?.GetBaseException().Message; yield break; }
            if (task.Result != MRUK.LoadDeviceResult.Success) { LastStatus = "Espacio sin cargar (" + task.Result + ")"; yield break; }

            float bestFloor = float.NaN;
            foreach (var room in mruk.Rooms)
            {
                if (room == null) continue;
                var floor = room.FloorAnchor;
                if (floor != null && float.IsNaN(bestFloor)) bestFloor = floor.transform.position.y;
                foreach (var a in room.Anchors)
                {
                    if (a == null || !a.HasAnyLabel(MRUKAnchor.SceneLabels.TABLE) || !a.PlaneRect.HasValue) continue;
                    // Planos de MRUK: Z local = normal; el rectángulo está en X/Y locales.
                    if (Mathf.Abs(a.transform.forward.y) < 0.8f) continue;
                    var rect = a.PlaneRect.Value;
                    var s = new RealSurface
                    {
                        center = a.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f)),
                        axisA = Flat(a.transform.right),
                        axisB = Flat(a.transform.up),
                        sizeA = rect.width * a.transform.lossyScale.x,
                        sizeB = rect.height * a.transform.lossyScale.y,
                    };
                    if (s.sizeA < 0.25f || s.sizeB < 0.25f) continue; // mesitas pequeñas: no sirven
                    tables.Add(s);
                }
            }
            tables.Sort((x, y) => y.Area.CompareTo(x.Area));
            if (floorY != null && floorY.Length > 0 && !float.IsNaN(bestFloor)) floorY[0] = bestFloor;
            LastStatus = tables.Count > 0 ? $"{tables.Count} mesa(s) en el espacio" : "No hay ninguna mesa marcada en el espacio";
#else
            LastStatus = "Sin MR Utility Kit";
            yield break;
#endif
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.right;
        }
    }
}
