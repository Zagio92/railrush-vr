using System.Collections;
using System.Collections.Generic;
using RailRush.Input;
using RailRush.Track;
using RailRush.Util;
using UnityEngine;
using UnityEngine.XR;

namespace RailRush.Modes
{
    /// <summary>
    /// Modo realidad mixta: la pista va sobre una superficie real que se ve con passthrough, sin sala ni mesa virtuales.
    /// - Mesa: la mesa más grande marcada en la configuración del espacio de las Quest (MR Utility Kit). La pista se
    ///   escala para que quepa en el tablero, como una maqueta. Si no hay ninguna mesa, se usa el suelo.
    /// - Suelo: la pista a tamaño real (1:32) en el suelo, delante del jugador, sobre una alfombra de césped.
    /// El objeto raíz está en el origen del mundo, que coincide con el del seguimiento: el jugador NO se teletransporta
    /// (si no, la pista dejaría de estar quieta sobre la habitación real). Sin visor (editor) simula una mesa delante.
    /// </summary>
    public class MixedRealityArea : MonoBehaviour, IPlayArea
    {
        public GameMode Mode => GameMode.RealidadMixta;
        public Transform Surface { get; private set; }
        public Vector2 SurfaceSize { get; private set; }
        public IReadOnlyList<ViewSpot> ViewSpots => spots;

        /// <summary>La superficie ya está colocada (la detección es asíncrona).</summary>
        public bool Ready { get; private set; }
        /// <summary>La pista está sobre una mesa real (false = suelo).</summary>
        public bool OnTable { get; private set; }
        /// <summary>Aviso para el jugador (p. ej. "no hay ninguna mesa marcada"), o vacío.</summary>
        public string Notice { get; private set; } = "";

        /// <summary>Hueco entre el borde de la mesa real y la pista (que no cuelgue nada).</summary>
        const float TableInset = 0.03f;
        /// <summary>En el suelo: distancia de los pies del jugador al borde cercano de la pista.</summary>
        const float FloorGap = 0.45f;
        /// <summary>Margen de ajuste fino de la altura con el joystick (corrige errores de la detección).</summary>
        const float MaxHeightTweak = 0.08f;

        readonly List<ViewSpot> spots = new List<ViewSpot>();
        Vector2 trackSize;
        float margin;
        MixedRealityChoice choice;
        float floorY;
        float baseHeight, heightTweak;

        public static MixedRealityArea Build(Vector2 trackSize, MixedRealityChoice choice, float margin = 0.3f)
        {
            var go = new GameObject("Realidad mixta");
            var area = go.AddComponent<MixedRealityArea>();
            area.trackSize = trackSize;
            area.margin = margin;
            area.choice = choice == MixedRealityChoice.Apagada ? MixedRealityChoice.Mesa : choice;
            return area;
        }

        /// <summary>Coloca la superficie: espera al visor, busca la mesa y prepara luces y colisiones.</summary>
        /// <param name="persistentHost">Objeto que sobrevive a los cambios de circuito (ahí se queda MR Utility Kit).</param>
        public IEnumerator Detect(GameObject persistentHost)
        {
            Surface = new GameObject("SuperficieReal").transform;
            Surface.SetParent(transform, false);

            // 1) Visor: suelo como origen y una pose de la cabeza válida (hasta 4 s; sin visor, el editor).
            bool xr = false;
            Vector3 head = Vector3.zero;
            Quaternion headRot = Quaternion.identity;
            float t = 0f;
            while (t < 4f)
            {
                if (XRControllers.XRActive)
                {
                    XRControllers.TrySetFloorOrigin();
                    if (XRControllers.TryGetPose(XRNode.CenterEye, out head, out headRot) && head.y > 0.3f) { xr = true; break; }
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            // 2) Mesas del espacio (MR Utility Kit).
            var tables = new List<RealSurface>();
            var floor = new[] { 0f };
            if (xr)
            {
                yield return SceneSurfaces.Find(persistentHost != null ? persistentHost : gameObject, tables, floor, 15f);
                Debug.Log("[RailRush] Realidad mixta: " + SceneSurfaces.LastStatus + ".");
            }
            floorY = floor[0];

            if (!xr)
            {
                // Editor sin visor: una mesa de 1,2 × 0,8 m a 75 cm, delante del origen.
                var fake = new RealSurface { center = new Vector3(0f, 0.75f, 0.8f), axisA = Vector3.right, axisB = Vector3.forward, sizeA = 1.2f, sizeB = 0.8f };
                PlaceOnTable(fake, Vector3.zero);
                Notice = Loc.T("Sin visor: mesa simulada");
            }
            else if (choice == MixedRealityChoice.Mesa && tables.Count > 0)
            {
                PlaceOnTable(tables[0], head);
            }
            else
            {
                if (choice == MixedRealityChoice.Mesa)
                    Notice = Loc.T("No hay mesa marcada en tu espacio de Quest: pista en el suelo.");
                PlaceOnFloor(head, headRot);
            }

            BuildSupport();
            Ready = true;
        }

        void PlaceOnTable(RealSurface table, Vector3 viewer)
        {
            OnTable = true;
            var rot = FacingFrame(table, viewer, out var size);
            size -= Vector2.one * TableInset * 2f;
            SurfaceSize = Vector2.Max(size, Vector2.one * 0.2f);
            baseHeight = table.center.y;
            Surface.SetPositionAndRotation(table.center, rot);
            BuildSpots(0.35f);
        }

        void PlaceOnFloor(Vector3 head, Quaternion headRot)
        {
            OnTable = false;
            SurfaceSize = trackSize + Vector2.one * margin * 2f;
            var fwd = headRot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            var feet = new Vector3(head.x, floorY, head.z);
            baseHeight = floorY;
            Surface.SetPositionAndRotation(feet + fwd * (FloorGap + SurfaceSize.y * 0.5f), Quaternion.LookRotation(fwd, Vector3.up));
            BuildSpots(FloorGap);

            // Alfombra de césped: marca la zona de juego para no pisar la pista.
            var mat = GroundTextures.Board(SurfaceSize)
                      ?? MaterialLibrary.LitTextured(TrackScenery.GrassTexture(Mathf.Max(6, Mathf.RoundToInt(SurfaceSize.x / 0.3f))), 0.05f);
            MaterialLibrary.Primitive(PrimitiveType.Cube, Surface, new Vector3(0f, -0.002f, 0f), new Vector3(SurfaceSize.x, 0.004f, SurfaceSize.y), mat, "Alfombra");
        }

        /// <summary>
        /// Orientación de la superficie para un rectángulo real visto desde <paramref name="viewer"/>: el eje Z local
        /// (fondo) apunta desde el jugador hacia el otro lado, así el jugador queda en el lado -Z (punto de vista 0).
        /// Devuelve el tamaño (X = ancho, Y = fondo).
        /// </summary>
        public static Quaternion FacingFrame(RealSurface s, Vector3 viewer, out Vector2 size)
        {
            Vector3 toTable = s.center - viewer;
            toTable.y = 0f;
            if (toTable.sqrMagnitude < 1e-4f) toTable = s.axisB;
            float da = Vector3.Dot(toTable, s.axisA), db = Vector3.Dot(toTable, s.axisB);
            Vector3 fwd;
            if (Mathf.Abs(db) >= Mathf.Abs(da))
            {
                fwd = s.axisB * Mathf.Sign(db == 0f ? 1f : db);
                size = new Vector2(s.sizeA, s.sizeB);
            }
            else
            {
                fwd = s.axisA * Mathf.Sign(da);
                size = new Vector2(s.sizeB, s.sizeA);
            }
            return Quaternion.LookRotation(fwd, Vector3.up);
        }

        /// <summary>Un punto de vista en cada lado, en el suelo real (coordenadas del mundo: la raíz está en el origen).</summary>
        void BuildSpots(float gap)
        {
            spots.Clear();
            Vector2 h = SurfaceSize * 0.5f;
            AddSpot(new Vector3(0f, 0f, -h.y - gap), 0f);
            AddSpot(new Vector3(h.x + gap, 0f, 0f), -90f);
            AddSpot(new Vector3(0f, 0f, h.y + gap), 180f);
            AddSpot(new Vector3(-h.x - gap, 0f, 0f), 90f);
        }

        void AddSpot(Vector3 local, float yaw)
        {
            var p = Surface.TransformPoint(local);
            p.y = floorY;
            spots.Add(new ViewSpot { floorPosition = transform.InverseTransformPoint(p), yaw = Surface.eulerAngles.y + yaw - transform.eulerAngles.y });
        }

        /// <summary>Luz, colisiones invisibles (tablero y suelo) para que los coches que vuelan no atraviesen nada.</summary>
        void BuildSupport()
        {
            if (OnTable)
            {
                var top = new GameObject("ColisionMesa");
                top.transform.SetParent(Surface, false);
                top.transform.localPosition = new Vector3(0f, -0.025f, 0f);
                var box = top.AddComponent<BoxCollider>();
                box.size = new Vector3(SurfaceSize.x + TableInset * 2f, 0.05f, SurfaceSize.y + TableInset * 2f);
            }
            var floorGo = new GameObject("ColisionSuelo");
            floorGo.transform.SetParent(transform, false);
            floorGo.transform.position = new Vector3(Surface.position.x, floorY - 0.05f, Surface.position.z);
            floorGo.AddComponent<BoxCollider>().size = new Vector3(12f, 0.1f, 12f);

            var sun = new GameObject("Luz principal").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            sun.transform.rotation = Quaternion.Euler(65f, Surface.eulerAngles.y - 30f, 0f);

            // Ambiente algo más claro que en la sala virtual: la habitación real suele estar iluminada.
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.62f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);
        }

        /// <summary>Ajuste fino de la altura (unos centímetros) por si la mesa detectada no coincide del todo.</summary>
        public void AdjustHeight(float delta)
        {
            if (!Ready) return;
            heightTweak = Mathf.Clamp(heightTweak + delta, -MaxHeightTweak, MaxHeightTweak);
            var p = Surface.position;
            p.y = baseHeight + heightTweak;
            Surface.position = p;
        }
    }
}
