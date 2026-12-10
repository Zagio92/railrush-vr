using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Input
{
    /// <summary>
    /// Piloto de IA sencillo: mira la pista por delante, calcula la velocidad máxima de cada
    /// curva con la misma física que el coche y suelta el gatillo a tiempo para frenar.
    /// "skill" (0..1) decide cuánto se acerca al límite; "inconsistency" añade errores.
    /// Es la base para los perfiles del diseño (prudente, agresiva, inconsistente).
    /// </summary>
    public class AIRacerInput : IRacerInput
    {
        public float skill = 0.9f;
        public float inconsistency = 0.05f;
        public float lookAhead = 1.2f;

        public float Throttle { get; private set; }
        public bool LaneChangePressed => false;
        public bool ResetPressed => false;

        readonly SlotCar car;
        float noise;
        float noiseTimer;

        public AIRacerInput(SlotCar car, float skill = 0.9f)
        {
            this.car = car;
            this.skill = skill;
        }

        public void Tick(float dt)
        {
            if (car == null || car.Path == null) return;
            var path = car.Path;
            var spec = car.Spec;

            noiseTimer -= dt;
            if (noiseTimer <= 0f)
            {
                noiseTimer = Random.Range(0.4f, 1.2f);
                noise = Random.Range(-inconsistency, inconsistency);
            }
            float margin = Mathf.Clamp(skill + noise, 0.5f, 1.12f);

            // Velocidad que podemos llevar ahora para llegar a cada punto por debajo de su límite.
            float allowed = spec.maxSpeed;
            float brake = spec.brakeRate;
            for (float d = 0f; d <= lookAhead; d += 0.05f)
            {
                var smp = path.Evaluate(car.S + d);
                float k = TrackPath.LaneCurvature(smp.curvature, car.LaneOffset);
                float vCorner = SlotCarPhysics.CornerSpeedLimit(k, spec, smp.bankDeg) * margin;
                if (float.IsInfinity(vCorner)) continue;
                // Con el freno motor la velocidad cae de forma aproximadamente exponencial: v' = -brake·v.
                float vNow = vCorner + brake * d;
                allowed = Mathf.Min(allowed, vNow);
            }

            float throttle = allowed / spec.maxSpeed;
            if (car.Speed > allowed) throttle = 0f;
            Throttle = Mathf.Clamp01(throttle);
        }
    }
}
