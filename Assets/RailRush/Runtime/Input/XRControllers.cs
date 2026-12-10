using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace RailRush.Input
{
    /// <summary>
    /// Lectura de los mandos de Quest mediante la API XR de Unity (UnityEngine.XR.InputDevices).
    /// Funciona con OpenXR (el proveedor que recomienda Meta) sin depender de prefabs del SDK.
    /// Guarda el estado anterior de los botones para detectar pulsaciones.
    /// </summary>
    // Cachés que siguen siendo válidas entre sesiones de Play (se revalidan al usarlas).
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class XRControllers
    {
        public struct HandState
        {
            public bool valid;
            public float trigger;
            public float grip;
            public bool primary;    // A / X
            public bool secondary;  // B / Y
            public bool menu;
            public bool stickClick;
            public Vector2 stick;
            public bool primaryDown, secondaryDown, menuDown, stickClickDown;
        }

        public static HandState Left, Right;
        static int lastFrame = -1;

        /// <summary>Hay un visor XR funcionando (en el editor sin visor, falso).</summary>
        public static bool XRActive => XRSettings.isDeviceActive;

        public static void Update()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            Read(XRNode.LeftHand, ref Left);
            Read(XRNode.RightHand, ref Right);
        }

        static void Read(XRNode node, ref HandState st)
        {
            var dev = InputDevices.GetDeviceAtXRNode(node);
            bool prevPrimary = st.primary, prevSecondary = st.secondary, prevMenu = st.menu, prevClick = st.stickClick;
            st.valid = dev.isValid;
            if (!st.valid)
            {
                st.trigger = st.grip = 0f;
                st.primary = st.secondary = st.menu = st.stickClick = false;
                st.stick = Vector2.zero;
            }
            else
            {
                dev.TryGetFeatureValue(XRCommonUsages.trigger, out st.trigger);
                dev.TryGetFeatureValue(XRCommonUsages.grip, out st.grip);
                dev.TryGetFeatureValue(XRCommonUsages.primaryButton, out st.primary);
                dev.TryGetFeatureValue(XRCommonUsages.secondaryButton, out st.secondary);
                dev.TryGetFeatureValue(XRCommonUsages.menuButton, out st.menu);
                dev.TryGetFeatureValue(XRCommonUsages.primary2DAxisClick, out st.stickClick);
                dev.TryGetFeatureValue(XRCommonUsages.primary2DAxis, out st.stick);
            }
            st.primaryDown = st.primary && !prevPrimary;
            st.secondaryDown = st.secondary && !prevSecondary;
            st.menuDown = st.menu && !prevMenu;
            st.stickClickDown = st.stickClick && !prevClick;
        }

        public static bool TryGetPose(XRNode node, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid) return false;
            bool okPos, okRot;
            if (node == XRNode.CenterEye || node == XRNode.Head)
            {
                okPos = dev.TryGetFeatureValue(XRCommonUsages.centerEyePosition, out position)
                        || dev.TryGetFeatureValue(XRCommonUsages.devicePosition, out position);
                okRot = dev.TryGetFeatureValue(XRCommonUsages.centerEyeRotation, out rotation)
                        || dev.TryGetFeatureValue(XRCommonUsages.deviceRotation, out rotation);
            }
            else
            {
                okPos = dev.TryGetFeatureValue(XRCommonUsages.devicePosition, out position);
                okRot = dev.TryGetFeatureValue(XRCommonUsages.deviceRotation, out rotation);
            }
            return okPos && okRot;
        }

        /// <summary>Vibración breve en un mando. Amplitud 0..1, duración en segundos.</summary>
        public static void Haptic(XRNode node, float amplitude, float duration)
        {
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid) return;
            if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                dev.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }

        static readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

        /// <summary>Pide al sistema XR que el origen de seguimiento sea el suelo (altura real del jugador).</summary>
        public static bool TrySetFloorOrigin()
        {
            SubsystemManager.GetSubsystems(subsystems);
            bool any = false;
            foreach (var s in subsystems)
            {
                if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    any |= s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }
            return any;
        }
    }
}
