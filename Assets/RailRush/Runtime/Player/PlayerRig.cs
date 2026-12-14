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
    /// Cámara libre en el editor: botón derecho + ratón para mirar, botón derecho + WASD/QE para volar
    /// (Mayús = rápido), rueda para acercar, botón central para desplazar y V para volver a la vista fija.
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
        bool heightSet, heightDirty;
        const string PrefHeight = "railrush_altura_mesa";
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

        /// <summary>
        /// Realidad mixta con visor: el origen del jugador se queda en el del seguimiento (la habitación real no se
        /// mueve), así que no hay teletransporte entre lados de la mesa ni altura guardada: se camina alrededor.
        /// </summary>
        bool RealWorld => area != null && area.Mode == GameMode.RealidadMixta && XRControllers.XRActive;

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
            // Realidad mixta: fondo transparente para que detrás se vea el passthrough (la habitación real).
            // Se repasa en cada Update por si el visor arranca después de montar el mundo.
            Camera.backgroundColor = RealWorld ? Color.clear : DarkBackground;
            Camera.allowHDR = false;
            head.AddComponent<AudioListener>();

            LeftHand = BuildHand("ManoIzquierda", new Color(0.2f, 0.6f, 1f));
            RightHand = BuildHand("ManoDerecha", new Color(1f, 0.45f, 0.1f));
            ApplySpot();
        }

        Transform BuildHand(string name, Color accent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            // Modelo del mando de Meta Quest 3 (se oculta como "Mando" mientras se lleva el de slot).
            if (QuestControllerModel.Build(t, name == "ManoIzquierda", "Mando") != null)
            {
                t.gameObject.SetActive(false);
                return t;
            }
            var dark = MaterialLibrary.Lit(new Color(0.08f, 0.08f, 0.09f), 0.5f);
            // Pose de agarre de OpenXR: el eje Z atraviesa el puño, así que la empuñadura va a lo largo de Z.
            var grip = MaterialLibrary.Primitive(PrimitiveType.Capsule, t, new Vector3(0f, 0f, -0.01f), new Vector3(0.035f, 0.05f, 0.035f), dark, "Mando");
            grip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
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

        static Color DarkBackground => new Color(0.02f, 0.02f, 0.03f);

        void Update()
        {
            var bg = RealWorld ? Color.clear : DarkBackground;
            if (Camera.backgroundColor != bg) Camera.backgroundColor = bg;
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
                if (!heightSet && floorOriginSet && XRControllers.TryGetPose(XRNode.CenterEye, out var eye, out _) && eye.y > 0.6f)
                    ApplyInitialHeight(eye.y);
                HandleXRControls();
            }
            else
            {
                if (!heightSet) ApplyInitialHeight(-1f);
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
            if (Mathf.Abs(y) > 0.4f) AdjustTable(y * 0.25f * Time.unscaledDeltaTime);
            else SaveHeightIfDirty();

            if (r.stickClickDown || l.stickClickDown)
            {
                // En realidad mixta, el clic del joystick vuelve a colocar la pista (mesa o suelo) donde está ahora el jugador.
                if (RealWorld) ReplaceRequested?.Invoke();
                else ApplySpot();
            }
        }

        // Cámara libre en el editor (sin visor).
        bool freeCam;
        Vector3 freePos;
        float freeYaw, freePitch;

        void HandleDesktopControls()
        {
            int dir = 0;
            float height = 0f;
            bool look = false, pan = false, fast = false;
            Vector2 mouse = Vector2.zero;
            float scroll = 0f;
            Vector3 move = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var ms = Mouse.current;
            if (ms != null)
            {
                look = ms.rightButton.isPressed;
                pan = ms.middleButton.isPressed;
                mouse = ms.delta.ReadValue() * 0.1f;
                scroll = ms.scroll.ReadValue().y;
            }
            if (kb != null)
            {
                fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (look)
                {
                    // Con el botón derecho pulsado, WASD/QE vuelan (como en la vista de escena de Unity).
                    if (kb.wKey.isPressed) move.z += 1f;
                    if (kb.sKey.isPressed) move.z -= 1f;
                    if (kb.dKey.isPressed) move.x += 1f;
                    if (kb.aKey.isPressed) move.x -= 1f;
                    if (kb.eKey.isPressed) move.y += 1f;
                    if (kb.qKey.isPressed) move.y -= 1f;
                }
                else
                {
                    if (kb.qKey.wasPressedThisFrame) dir = -1;
                    if (kb.eKey.wasPressedThisFrame) dir = 1;
                }
                if (kb.vKey.wasPressedThisFrame) { freeCam = false; ApplySpot(); }
                if (kb.pageUpKey.isPressed) height = 1f;
                if (kb.pageDownKey.isPressed) height = -1f;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            look = UnityEngine.Input.GetMouseButton(1);
            pan = UnityEngine.Input.GetMouseButton(2);
            mouse = new Vector2(UnityEngine.Input.GetAxis("Mouse X"), UnityEngine.Input.GetAxis("Mouse Y")) * 2f;
            scroll = UnityEngine.Input.mouseScrollDelta.y;
            fast = UnityEngine.Input.GetKey(KeyCode.LeftShift);
            if (look)
            {
                if (UnityEngine.Input.GetKey(KeyCode.W)) move.z += 1f;
                if (UnityEngine.Input.GetKey(KeyCode.S)) move.z -= 1f;
                if (UnityEngine.Input.GetKey(KeyCode.D)) move.x += 1f;
                if (UnityEngine.Input.GetKey(KeyCode.A)) move.x -= 1f;
                if (UnityEngine.Input.GetKey(KeyCode.E)) move.y += 1f;
                if (UnityEngine.Input.GetKey(KeyCode.Q)) move.y -= 1f;
            }
            else
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Q)) dir = -1;
                if (UnityEngine.Input.GetKeyDown(KeyCode.E)) dir = 1;
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.V)) { freeCam = false; ApplySpot(); }
            if (UnityEngine.Input.GetKey(KeyCode.PageUp)) height = 1f;
            if (UnityEngine.Input.GetKey(KeyCode.PageDown)) height = -1f;
#endif
            if (dir != 0) CycleSpot(dir);
            if (height != 0f) AdjustTable(height * 0.25f * Time.unscaledDeltaTime);
            else SaveHeightIfDirty();

            bool wantsFree = look || pan || Mathf.Abs(scroll) > 0.01f;
            if (wantsFree && !freeCam)
            {
                // Empezar la cámara libre desde donde está ahora la vista fija.
                freeCam = true;
                freePos = Head.position;
                var e = Head.rotation.eulerAngles;
                freeYaw = e.y;
                freePitch = e.x > 180f ? e.x - 360f : e.x;
            }
            if (!freeCam)
            {
                ApplyDesktopCamera();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (look)
            {
                freeYaw += mouse.x * 1.5f;
                freePitch = Mathf.Clamp(freePitch - mouse.y * 1.5f, -89f, 89f);
            }
            var rot = Quaternion.Euler(freePitch, freeYaw, 0f);
            float speed = fast ? 3f : 1f;
            if (pan) freePos -= (rot * new Vector3(mouse.x, mouse.y, 0f)) * 0.01f;
            if (Mathf.Abs(scroll) > 0.01f) freePos += rot * Vector3.forward * Mathf.Sign(scroll) * 0.15f * speed;
            freePos += (rot * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * speed * dt;
            Head.SetPositionAndRotation(freePos, rot);
        }

        /// <summary>Altura actual del tablero sobre el suelo (m).</summary>
        public float TableHeight => area.Surface.position.y - transform.position.y;

        /// <summary>
        /// Altura de la mesa al empezar: la última que eligió el jugador o, la primera vez, una cómoda para su
        /// estatura (unos 62 cm por debajo de los ojos: de pie, la pista queda a la altura de la cintura alta).
        /// </summary>
        void ApplyInitialHeight(float eyeHeight)
        {
            heightSet = true;
            if (RealWorld) return; // la altura es la de la mesa real
            float target;
            if (PlayerPrefs.HasKey(PrefHeight)) target = PlayerPrefs.GetFloat(PrefHeight);
            else if (eyeHeight > 0f) target = Mathf.Clamp(eyeHeight - 0.62f, 0.85f, 1.2f);
            else return;
            area.AdjustHeight(target - TableHeight);
        }

        void AdjustTable(float delta)
        {
            area.AdjustHeight(delta);
            heightDirty = true;
        }

        /// <summary>Sube o baja la mesa <paramref name="delta"/> metros y lo guarda (página Ajustes del menú).</summary>
        public void AdjustTableAndSave(float delta)
        {
            AdjustTable(delta);
            SaveHeightIfDirty();
        }

        void SaveHeightIfDirty()
        {
            if (!heightDirty) return;
            heightDirty = false;
            if (area.Mode == GameMode.RealidadMixta) return; // ajuste fino de la mesa real: no se guarda
            PlayerPrefs.SetFloat(PrefHeight, TableHeight);
            PlayerPrefs.Save();
        }

        public void CycleSpot(int dir)
        {
            int n = area.ViewSpots.Count;
            if (n == 0 || RealWorld) return;
            spotIndex = ((spotIndex + dir) % n + n) % n;
            freeCam = false;
            ApplySpot();
        }

        /// <summary>Coloca el origen del jugador para que su cabeza quede en el punto de vista actual, mirando a la mesa.</summary>
        public void ApplySpot()
        {
            if (area == null || area.ViewSpots.Count == 0) return;
            if (RealWorld)
            {
                // El mundo del juego coincide con la habitación real: el origen se queda en su sitio.
                transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                SpotApplied?.Invoke();
                return;
            }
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
            SpotApplied?.Invoke();
        }

        /// <summary>Realidad mixta: el jugador pide volver a colocar la pista (clic del joystick).</summary>
        public event System.Action ReplaceRequested;

        /// <summary>Se ha colocado al jugador en un punto de vista (al empezar, al recentrar o al cambiar de lado).</summary>
        public event System.Action SpotApplied;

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
