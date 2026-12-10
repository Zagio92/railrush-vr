using System.Collections.Generic;
using RailRush.Input;
using RailRush.Modes;
using RailRush.Util;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RailRush.Player
{
    /// <summary>
    /// Cámara y mandos del jugador, sin depender de prefabs del SDK de Meta.
    /// Con visor: la cabeza y las manos siguen el seguimiento de OpenXR y el origen es el suelo real.
    /// Sin visor (Play en el editor): cámara fija desde el lado de la mesa, para probar con teclado.
    ///
    /// Controles: joystick derecho izquierda/derecha = cambiar de lado de la mesa,
    /// cualquier joystick arriba/abajo = subir o bajar la mesa, clic del joystick derecho = recentrar.
    /// En el editor: Q / E cambian de lado y las teclas Re Pág / Av Pág suben y bajan la mesa.
    /// </summary>
    public class PlayerRig : MonoBehaviour
    {
        public Camera Camera { get; private set; }
        public Transform Head => Camera.transform;
        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }

        IPlayArea area;
        int spotIndex;
        bool recenteredOnce;
        bool floorOriginSet;
        float floorRetryTimer;
        bool stickNeutral = true;
        const float DesktopEyeHeight = 1.65f;

        public static PlayerRig Build(IPlayArea area, int initialSpot)
        {
            var go = new GameObject("Jugador");
            var rig = go.AddComponent<PlayerRig>();
            rig.area = area;
            rig.spotIndex = initialSpot;
            rig.BuildInternal();
            return rig;
        }

        void BuildInternal()
        {
            // Si la escena trae otra cámara principal, la desactivamos para no tener dos.
            foreach (var cam in Camera.allCameras)
                if (cam.CompareTag("MainCamera")) cam.gameObject.SetActive(false);

            var head = new GameObject("Cabeza");
            head.tag = "MainCamera";
            head.transform.SetParent(transform, false);
            Camera = head.AddComponent<Camera>();
            Camera.nearClipPlane = 0.02f;
            Camera.farClipPlane = 40f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
            head.AddComponent<AudioListener>();

            LeftHand = BuildHand("ManoIzquierda", new Color(0.2f, 0.6f, 1f));
            RightHand = BuildHand("ManoDerecha", new Color(1f, 0.45f, 0.1f));
            ApplySpot();
        }

        Transform BuildHand(string name, Color accent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            var dark = MaterialLibrary.Lit(new Color(0.08f, 0.08f, 0.09f), 0.5f);
            var grip = MaterialLibrary.Primitive(PrimitiveType.Capsule, t, new Vector3(0f, -0.02f, -0.03f), new Vector3(0.035f, 0.05f, 0.035f), dark, "Mando");
            grip.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            var ring = MaterialLibrary.Primitive(PrimitiveType.Cylinder, t, new Vector3(0f, 0.01f, 0.015f), new Vector3(0.07f, 0.006f, 0.07f), MaterialLibrary.Unlit(accent), "Anillo");
            ring.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            t.gameObject.SetActive(false);
            return t;
        }

        void OnEnable() => Application.onBeforeRender += OnBeforeRender;
        void OnDisable() => Application.onBeforeRender -= OnBeforeRender;

        void OnBeforeRender()
        {
            if (XRControllers.XRActive) UpdateTracking();
        }

        void Update()
        {
            if (XRControllers.XRActive)
            {
                if (!floorOriginSet)
                {
                    floorRetryTimer -= Time.unscaledDeltaTime;
                    if (floorRetryTimer <= 0f)
                    {
                        floorRetryTimer = 1f;
                        floorOriginSet = XRControllers.TrySetFloorOrigin();
                    }
                }
                UpdateTracking();
                if (!recenteredOnce && XRControllers.TryGetPose(XRNode.CenterEye, out _, out _))
                {
                    recenteredOnce = true;
                    ApplySpot();
                }
                HandleXRControls();
            }
            else
            {
                LeftHand.gameObject.SetActive(false);
                RightHand.gameObject.SetActive(false);
                HandleDesktopControls();
            }
        }

        void UpdateTracking()
        {
            if (XRControllers.TryGetPose(XRNode.CenterEye, out var hp, out var hr))
                Head.SetLocalPositionAndRotation(hp, hr);
            UpdateHand(XRNode.LeftHand, LeftHand);
            UpdateHand(XRNode.RightHand, RightHand);
        }

        static void UpdateHand(XRNode node, Transform t)
        {
            bool ok = XRControllers.TryGetPose(node, out var p, out var r);
            if (t.gameObject.activeSelf != ok) t.gameObject.SetActive(ok);
            if (ok) t.SetLocalPositionAndRotation(p, r);
        }

        void HandleXRControls()
        {
            XRControllers.Update();
            var l = XRControllers.Left;
            var r = XRControllers.Right;

            // Cambiar de lado de la mesa con el joystick derecho (por pasos, sin movimiento continuo).
            float x = r.stick.x;
            if (stickNeutral && Mathf.Abs(x) > 0.75f)
            {
                stickNeutral = false;
                CycleSpot(x > 0f ? 1 : -1);
            }
            else if (Mathf.Abs(x) < 0.3f)
            {
                stickNeutral = true;
            }

            // Altura de la mesa con cualquier joystick.
            float y = Mathf.Abs(l.stick.y) > Mathf.Abs(r.stick.y) ? l.stick.y : r.stick.y;
            if (Mathf.Abs(y) > 0.4f) area.AdjustHeight(y * 0.25f * Time.unscaledDeltaTime);

            if (r.stickClickDown || l.stickClickDown) ApplySpot();
        }

        void HandleDesktopControls()
        {
            int dir = 0;
            float height = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame) dir = -1;
                if (kb.eKey.wasPressedThisFrame) dir = 1;
                if (kb.pageUpKey.isPressed) height = 1f;
                if (kb.pageDownKey.isPressed) height = -1f;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (UnityEngine.Input.GetKeyDown(KeyCode.Q)) dir = -1;
            if (UnityEngine.Input.GetKeyDown(KeyCode.E)) dir = 1;
            if (UnityEngine.Input.GetKey(KeyCode.PageUp)) height = 1f;
            if (UnityEngine.Input.GetKey(KeyCode.PageDown)) height = -1f;
#endif
            if (dir != 0) CycleSpot(dir);
            if (height != 0f) area.AdjustHeight(height * 0.25f * Time.unscaledDeltaTime);
            ApplyDesktopCamera();
        }

        public void CycleSpot(int dir)
        {
            int n = area.ViewSpots.Count;
            if (n == 0) return;
            spotIndex = ((spotIndex + dir) % n + n) % n;
            ApplySpot();
        }

        /// <summary>Coloca el origen del jugador para que su cabeza quede en el punto de vista actual, mirando a la mesa.</summary>
        public void ApplySpot()
        {
            if (area == null || area.ViewSpots.Count == 0) return;
            var spot = area.ViewSpots[spotIndex];
            Vector3 spotWorld = area.Surface.root.TransformPoint(spot.floorPosition);
            float spotYaw = area.Surface.root.eulerAngles.y + spot.yaw;

            if (XRControllers.XRActive && XRControllers.TryGetPose(XRNode.CenterEye, out var hp, out var hr))
            {
                // Girar el origen para que la mirada actual apunte a la mesa y moverlo para que la cabeza quede en el sitio.
                float headYaw = hr.eulerAngles.y;
                transform.rotation = Quaternion.Euler(0f, spotYaw - headYaw, 0f);
                Vector3 headOffset = transform.rotation * new Vector3(hp.x, 0f, hp.z);
                transform.position = new Vector3(spotWorld.x, spotWorld.y, spotWorld.z) - headOffset;
            }
            else
            {
                transform.SetPositionAndRotation(spotWorld, Quaternion.Euler(0f, spotYaw, 0f));
                ApplyDesktopCamera();
            }
        }

        void ApplyDesktopCamera()
        {
            if (area == null) return;
            // Sin visor: ojos a la altura de una persona de pie, mirando al centro de la mesa.
            Vector3 eye = transform.position - transform.forward * 0.4f
                          + Vector3.up * Mathf.Max(DesktopEyeHeight, area.Surface.position.y + 0.8f);
            Head.position = eye;
            Head.rotation = Quaternion.LookRotation(area.Surface.position - eye, Vector3.up);
        }

        public IReadOnlyList<ViewSpot> Spots => area.ViewSpots;
        public int SpotIndex => spotIndex;
    }
}
