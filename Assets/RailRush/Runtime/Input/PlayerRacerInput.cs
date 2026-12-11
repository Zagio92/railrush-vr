using RailRush.Cars;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RailRush.Input
{
    /// <summary>
    /// Piloto humano: gatillo de cualquiera de los dos mandos (vale para zurdos y diestros),
    /// A/X para recolocar y B/Y para el cambio de carril.
    /// Sin visor (Play en el editor) se puede probar con teclado o mando de consola:
    /// Espacio / Flecha arriba = acelerar (Mayús = medio gas), R = recolocar, L = cambio de carril,
    /// o el gatillo derecho de un mando de Xbox/PlayStation.
    /// </summary>
    public class PlayerRacerInput : IRacerInput
    {
        public ThrottleCurve Curve { get; set; }

        public float Throttle { get; private set; }
        public float RawTrigger { get; private set; }
        public bool LaneChangePressed { get; private set; }
        public bool ResetPressed { get; private set; }
        /// <summary>Mano con la que se está acelerando (para la vibración).</summary>
        public UnityEngine.XR.XRNode ActiveHand { get; private set; } = UnityEngine.XR.XRNode.RightHand;

        float keyboardThrottle;

        public PlayerRacerInput(ThrottleCurve curve)
        {
            Curve = curve;
        }

        public void Tick(float dt)
        {
            XRControllers.Update();
            var l = XRControllers.Left;
            var r = XRControllers.Right;

            float trigger = 0f;
            if (r.trigger >= l.trigger)
            {
                trigger = r.trigger;
                if (r.trigger > 0.05f) ActiveHand = UnityEngine.XR.XRNode.RightHand;
            }
            else
            {
                trigger = l.trigger;
                if (l.trigger > 0.05f) ActiveHand = UnityEngine.XR.XRNode.LeftHand;
            }

            bool reset = l.primaryDown || r.primaryDown;
            bool lane = l.secondaryDown || r.secondaryDown;

            // Teclado y mando de consola, para probar en el editor.
            float desktop = ReadDesktop(dt, ref reset, ref lane);
            trigger = Mathf.Max(trigger, desktop);

            // Pequeña zona muerta para que el gatillo en reposo no mueva el coche.
            trigger = Mathf.InverseLerp(0.03f, 1f, trigger);
            RawTrigger = trigger;
            Throttle = SlotCarPhysics.ApplyCurve(trigger, Curve);
            ResetPressed = reset;
            LaneChangePressed = lane;
        }

        float ReadDesktop(float dt, ref bool reset, ref bool lane)
        {
            bool accel = false, half = false;
            float pad = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                // Con el botón derecho del ratón pulsado, W mueve la cámara libre en vez de acelerar.
                bool flying = Mouse.current != null && Mouse.current.rightButton.isPressed;
                accel = kb.spaceKey.isPressed || kb.upArrowKey.isPressed || (kb.wKey.isPressed && !flying);
                half = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                reset |= kb.rKey.wasPressedThisFrame;
                lane |= kb.lKey.wasPressedThisFrame;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                pad = gp.rightTrigger.ReadValue();
                reset |= gp.buttonSouth.wasPressedThisFrame;
                lane |= gp.buttonNorth.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            accel = UnityEngine.Input.GetKey(KeyCode.Space) || UnityEngine.Input.GetKey(KeyCode.UpArrow) || (UnityEngine.Input.GetKey(KeyCode.W) && !UnityEngine.Input.GetMouseButton(1));
            half = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift);
            reset |= UnityEngine.Input.GetKeyDown(KeyCode.R);
            lane |= UnityEngine.Input.GetKeyDown(KeyCode.L);
#endif
            // El teclado es digital: se suaviza para simular un gatillo.
            float target = accel ? (half ? 0.55f : 1f) : 0f;
            keyboardThrottle = Mathf.MoveTowards(keyboardThrottle, target, dt * 4f);
            return Mathf.Max(keyboardThrottle, pad);
        }
    }
}
