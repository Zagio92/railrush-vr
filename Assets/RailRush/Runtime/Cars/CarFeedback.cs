using RailRush.Input;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Sonido del motor y, para el coche del jugador, vibración del mando:
    /// zumbido proporcional a la velocidad, pulso fuerte al derrapar y golpe al salir de pista.
    /// </summary>
    [RequireComponent(typeof(SlotCar))]
    public class CarFeedback : MonoBehaviour
    {
        public PlayerRacerInput playerInput; // null para coches de la IA

        SlotCar car;
        AudioSource motor;
        AudioSource fx;
        float hapticTimer;

        void Awake()
        {
            car = GetComponent<SlotCar>();
            motor = gameObject.AddComponent<AudioSource>();
            motor.clip = ProceduralAudio.Motor;
            motor.loop = true;
            motor.spatialBlend = 1f;
            motor.rolloffMode = AudioRolloffMode.Linear;
            motor.minDistance = 0.4f;
            motor.maxDistance = 6f;
            motor.dopplerLevel = 0f;
            motor.volume = 0f;
            motor.Play();

            fx = gameObject.AddComponent<AudioSource>();
            fx.spatialBlend = 1f;
            fx.minDistance = 0.5f;
            fx.maxDistance = 8f;
            fx.dopplerLevel = 0f;
        }

        void OnEnable()
        {
            if (car == null) car = GetComponent<SlotCar>();
            car.Deslotted += OnDeslotted;
        }

        void OnDisable() => car.Deslotted -= OnDeslotted;

        void Update()
        {
            float v01 = car.Spec != null ? Mathf.Clamp01(car.Speed / car.Spec.maxSpeed) : 0f;
            bool onTrack = car.State == CarState.OnTrack;
            float targetVol = onTrack ? 0.08f + 0.35f * car.Throttle + 0.2f * v01 : 0f;
            if (car.Frozen && car.Throttle <= 0f) targetVol = 0.04f;
            motor.volume = Mathf.MoveTowards(motor.volume, targetVol, Time.unscaledDeltaTime * 3f);
            motor.pitch = 0.55f + 1.4f * v01 + 0.15f * car.Throttle + (car.IsSliding ? 0.15f : 0f);

            if (playerInput == null || !XRControllers.XRActive) return;

            hapticTimer -= Time.unscaledDeltaTime;
            if (hapticTimer > 0f) return;
            hapticTimer = 0.08f;
            if (car.IsSliding)
            {
                float excess = Mathf.Clamp01((car.GripRatio - 1f) / Mathf.Max(0.01f, car.Spec.slideMargin));
                XRControllers.Haptic(playerInput.ActiveHand, 0.45f + 0.5f * excess, 0.1f);
            }
            else if (onTrack && car.Speed > 0.05f)
            {
                // Rumor del motor: más fuerte cuanto más rápido.
                XRControllers.Haptic(playerInput.ActiveHand, 0.04f + 0.18f * v01, 0.1f);
            }
        }

        void OnDeslotted(SlotCar c)
        {
            fx.PlayOneShot(ProceduralAudio.Crash, 0.9f);
            if (playerInput != null) XRControllers.Haptic(playerInput.ActiveHand, 1f, 0.3f);
        }
    }
}
