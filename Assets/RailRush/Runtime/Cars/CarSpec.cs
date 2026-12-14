using System;
using UnityEngine;

namespace RailRush.Cars
{
    public enum ThrottleCurve
    {
        Lineal,
        Suave,     // más precisión con poco gatillo
        Agresiva,  // más potencia al principio del recorrido
    }

    /// <summary>
    /// Parámetros de un coche. Valores en metros, segundos y "g" (gravedades), a escala de la pista.
    /// Todos son valores iniciales para ajustar probando en el visor.
    /// </summary>
    [Serializable]
    public class CarSpec
    {
        public string displayName = "Bestia V8";
        [Tooltip("Modelo 3D en Resources/RailRush/Cars (vacío = modelo provisional con primitivas).")]
        public string model = "muscle";
        public Color bodyColor = new Color(0.9f, 0.15f, 0.1f);
        public Color accentColor = new Color(0.95f, 0.95f, 0.95f);
        /// <summary>Color del taller de pintura (CarPaint): si customPaint, la chapa se pinta de paintColor.</summary>
        [NonSerialized] public bool customPaint;
        [NonSerialized] public Color paintColor;

        [Header("Motor")]
        [Tooltip("Velocidad máxima en recta con el gatillo a fondo (m/s).")]
        public float maxSpeed = 3.4f;
        [Tooltip("Rapidez con la que el motor alcanza la velocidad pedida (1/s).")]
        public float accelRate = 1.5f;
        [Tooltip("Freno motor al soltar el gatillo (1/s). Un slot real frena fuerte sin gatillo.")]
        public float brakeRate = 3.2f;
        [Tooltip("Rozamiento aerodinámico y de rodadura.")]
        public float drag = 0.03f;

        [Header("Agarre")]
        [Tooltip("Agarre lateral de los neumáticos, en g.")]
        public float tireGrip = 0.7f;
        [Tooltip("Agarre extra del imán, en g.")]
        public float magnetGrip = 1.0f;
        [Tooltip("Compuesto de los neumáticos (ver Tires). Lo pone Tires.Apply; el agarre ya viene multiplicado.")]
        public TireCompound tires = TireCompound.Estandar;
        [Tooltip("Zona de derrape: cuánto se puede pasar del límite antes de salirse (0,15 = 15 %).")]
        public float slideMargin = 0.15f;
        [Tooltip("Pérdida de velocidad al derrapar en el borde de la zona (m/s²).")]
        public float slideDecel = 5f;
        [Tooltip("Ángulo máximo de cola abierta al derrapar (grados).")]
        public float maxSlipAngle = 28f;

        [Header("Dinámica sobre la guía")]
        [Tooltip("Distancia de la guía al eje trasero, en fracción del largo del coche.")]
        [Range(0.4f, 0.9f)] public float rearAxleFraction = 0.68f;
        [Tooltip("Distancia de la guía al centro de gravedad, en fracción del largo del coche.")]
        [Range(0.2f, 0.7f)] public float cogFraction = 0.42f;
        [Tooltip("Radio de giro de la carrocería (inercia de giro), en fracción del largo. Más alto = cola más pesada.")]
        [Range(0.1f, 0.5f)] public float gyrationFraction = 0.28f;
        [Tooltip("Ángulo de deriva de las ruedas traseras en el que dan su máximo agarre (grados). Más alto = la cola se abre más antes del límite.")]
        public float rearPeakSlip = 12f;
        [Tooltip("Agarre de las ruedas traseras ya deslizando, respecto al máximo (0,92 = pierde un 8 %).")]
        [Range(0.6f, 1f)] public float rearSlidingGrip = 0.92f;
        [Tooltip("Rozamiento de la guía en la ranura que frena el giro de la carrocería. Más bajo = colea más.")]
        public float guideYawDamping = 0.03f;
        [Tooltip("Cuánto siguen las ruedas traseras la trazada geométrica por dentro de la curva (0 = nada, 1 = remolque puro).")]
        [Range(0f, 1f)] public float rearInsideTracking = 0f;
        [Tooltip("Agarre lateral que se pierde al acelerar o frenar fuerte (círculo de adherencia).")]
        [Range(0f, 1f)] public float tractionLoss = 0.6f;
        [Tooltip("Trompo: si la carrocería gira más de este ángulo respecto a la ranura, el coche se sale (grados).")]
        public float spinOutAngle = 70f;

        [Header("Cuerpo")]
        [Tooltip("Peso de la carrocería (g), sin motor, ruedas, imán ni chasis. Real: 20-25 g las de competición, 30-35 g las de colección.")]
        [Range(MinBodyGrams, MaxBodyGrams)] public float bodyGrams = 28f;
        public Vector3 size = new Vector3(0.064f, 0.034f, 0.146f);
        [Tooltip("Escala del coche respecto a 'size' (modelo y colisionador). 0,85 deja sitio para dos coches en las horquillas.")]
        [Range(0.5f, 1.2f)] public float scale = 0.85f;

        /// <summary>Medidas reales del coche (size × scale).</summary>
        public Vector3 Size => size * scale;

        // ---- Peso ----
        // Todos los coches llevan el mismo chasis (motor, ruedas, imán, guía): lo que cambia es la
        // carrocería. El motor y el imán son iguales, así que un coche más ligero acelera y frena más,
        // y el imán lo sujeta con más g; uno pesado tiene más inercia y derrapa más progresivo.
        public const float ChassisGrams = 55f;
        public const float MinBodyGrams = 15f, MaxBodyGrams = 35f;
        /// <summary>Peso con el que están ajustados accelRate, brakeRate y magnetGrip (carrocería de 28 g).</summary>
        public const float ReferenceGrams = 83f;

        public float TotalGrams => ChassisGrams + Mathf.Clamp(bodyGrams, MinBodyGrams, MaxBodyGrams);
        /// <summary>Masa total (kg).</summary>
        public float Mass => TotalGrams / 1000f;
        /// <summary>Referencia / peso: &gt; 1 en coches ligeros.</summary>
        public float LightnessFactor => ReferenceGrams / TotalGrams;
        /// <summary>Aceleración del motor según el peso (1/s).</summary>
        public float AccelRateEff => accelRate * LightnessFactor;
        /// <summary>Freno motor según el peso (1/s).</summary>
        public float BrakeRateEff => brakeRate * LightnessFactor;
        /// <summary>Agarre del imán según el peso, en g (la fuerza del imán es la misma para todos).</summary>
        public float MagnetGripEff => magnetGrip * LightnessFactor;
    }

    /// <summary>
    /// Física arcade del coche, sin estado de Unity: funciones puras fáciles de probar y de
    /// reutilizar por la IA (que necesita predecir el límite de cada curva).
    /// </summary>
    public static class SlotCarPhysics
    {
        public const float Gravity = 9.81f;

        public static float ApplyCurve(float trigger, ThrottleCurve curve)
        {
            trigger = Mathf.Clamp01(trigger);
            switch (curve)
            {
                case ThrottleCurve.Suave: return Mathf.Pow(trigger, 1.7f);
                case ThrottleCurve.Agresiva: return Mathf.Pow(trigger, 0.6f);
                default: return trigger;
            }
        }

        /// <summary>
        /// Aceleración longitudinal. Como un motor de continua: el gatillo fija la velocidad
        /// objetivo y el coche tiende a ella; si va más rápido que lo pedido, el motor frena.
        /// </summary>
        public static float LongitudinalAccel(float speed, float throttle, CarSpec spec)
        {
            float target = throttle * spec.maxSpeed;
            float diff = target - speed;
            float rate = diff >= 0f ? spec.AccelRateEff : spec.BrakeRateEff;
            return diff * rate - spec.drag * speed * speed;
        }

        /// <summary>
        /// Integra el giro de la carrocería alrededor de la guía (ver SlotCar.UpdateBodyYaw).
        /// psiDeg: ángulo carrocería − ranura (grados, + = izquierda). yawRate: giro absoluto (rad/s, + = izquierda).
        /// k: curvatura del carril (+ = izquierda). vDot: aceleración longitudinal (m/s²).
        /// </summary>
        public static void StepBodyYaw(ref float psiDeg, ref float yawRate, float v, float vDot, float k, float bankDeg, CarSpec spec, float dt)
        {
            float len = spec.Size.z;
            float L = Mathf.Max(0.02f, len * spec.rearAxleFraction);
            float d = Mathf.Clamp(len * spec.cogFraction, 0.01f, L);
            float rg = len * spec.gyrationFraction;
            // Una carrocería pesada (que va arriba, lejos del chasis) cuesta más de girar: colea más despacio.
            float inertia = (rg * rg + d * d) / spec.LightnessFactor;
            float peak = Mathf.Max(1f, spec.rearPeakSlip) * Mathf.Deg2Rad;

            float aMax = LateralLimit(spec, bankDeg);
            float traction = Mathf.Clamp01(Mathf.Abs(vDot) / aMax);
            float fMax = aMax * (d / L) * Mathf.Sqrt(Mathf.Max(0.2f, 1f - spec.tractionLoss * traction * traction));
            float geom = 1f - spec.rearInsideTracking;

            float psi = psiDeg * Mathf.Deg2Rad;
            if (float.IsNaN(psi) || float.IsNaN(yawRate)) { psi = 0f; yawRate = 0f; }

            // Muy despacio no hay fuerzas que valgan: las ruedas ruedan y la carrocería se endereza
            // poco a poco al avanzar (como un remolque); parada, se queda quieta. Evita que el agarre,
            // que depende de la velocidad, se vuelva inestable a velocidad casi cero.
            const float slowSpeed = 0.3f;
            if (v < slowSpeed)
            {
                psi *= Mathf.Exp(-Mathf.Max(0f, v) / L * dt);
                yawRate = v * k;
                psiDeg = psi * Mathf.Rad2Deg;
                return;
            }

            // Paso de integración pequeño frente a la rigidez del neumático (que crece al bajar la velocidad).
            float stiffRate = L * L * (fMax / peak) / (Mathf.Max(v, slowSpeed) * inertia);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * stiffRate / 0.4f), Mathf.CeilToInt(dt / 0.004f), 400);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                // Velocidad lateral del eje trasero en ejes de la carrocería (+ = hacia la izquierda).
                float vLat = -v * Mathf.Sin(psi) - L * yawRate + geom * L * v * k;
                float vLong = Mathf.Max(0.05f, v * Mathf.Cos(psi));
                float alpha = Mathf.Atan2(vLat, vLong);
                float a = Mathf.Abs(alpha);
                float f = a <= peak ? fMax * a / peak
                    : fMax * Mathf.Lerp(1f, spec.rearSlidingGrip, Mathf.Clamp01((a - peak) / (1.5f * peak)));
                float tire = -Mathf.Sign(alpha) * f;

                // Momento respecto a la guía: agarre trasero + centrífuga e inercia en el centro de gravedad + rozamiento de la guía.
                float torque = -L * tire
                               + d * (v * v * k * Mathf.Cos(psi) - vDot * Mathf.Sin(psi))
                               - spec.guideYawDamping * (yawRate - v * k);
                yawRate += torque / inertia * h;
                psi += (yawRate - v * k) * h;
            }
            psi = Mathf.Clamp(psi, -Mathf.PI, Mathf.PI);
            psiDeg = psi * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Fuerza del imán hacia la pista, en fracción de <see cref="CarSpec.magnetGrip"/> × g. El imán sujeta
        /// el coche contra las pletinas; en un rizo es lo único que ayuda a la velocidad a no caerse arriba.
        /// </summary>
        public const float MagnetPullFactor = 0.5f;

        /// <summary>Aceleración por la pendiente (m/s²): frena al subir y empuja al bajar.</summary>
        public static float SlopeAccel(Vector3 trackForward) => -Gravity * trackForward.y;

        /// <summary>
        /// Carga normal sobre la pista por unidad de masa (m/s²), con el eje "arriba" de la pista:
        /// N = v²·kv + imán + g·arriba.y. Si es negativa, nada sujeta el coche y se cae (rizo demasiado lento).
        /// </summary>
        public static float NormalLoad(float speed, float verticalCurvature, float upY, CarSpec spec) =>
            speed * speed * verticalCurvature + MagnetPullFactor * spec.MagnetGripEff * Gravity + Gravity * upY;

        /// <summary>
        /// Velocidad mínima a la entrada de un rizo de radio r para no caerse arriba, sin contar el motor
        /// (conservación de energía: v0² = v_arriba² + 4·g·r, con v_arriba² = r·(g − imán)).
        /// </summary>
        public static float MinLoopEntrySpeed(float radius, CarSpec spec)
        {
            float topSq = Mathf.Max(0f, radius * (Gravity - MagnetPullFactor * spec.MagnetGripEff * Gravity));
            return Mathf.Sqrt(topSq + 4f * Gravity * radius);
        }

        /// <summary>Aceleración lateral máxima que aguanta el coche (m/s²), con peralte.</summary>
        public static float LateralLimit(CarSpec spec, float bankDeg)
        {
            float bank = Mathf.Tan(Mathf.Abs(bankDeg) * Mathf.Deg2Rad);
            return Gravity * (spec.tireGrip + spec.MagnetGripEff + bank);
        }

        /// <summary>Fuerza lateral pedida / límite. Por encima de 1 el coche derrapa.</summary>
        public static float GripRatio(float speed, float laneCurvature, CarSpec spec, float bankDeg)
        {
            float lateral = speed * speed * Mathf.Abs(laneCurvature);
            return lateral / LateralLimit(spec, bankDeg);
        }

        /// <summary>Velocidad máxima sin derrapar en una curvatura dada.</summary>
        public static float CornerSpeedLimit(float laneCurvature, CarSpec spec, float bankDeg)
        {
            float k = Mathf.Abs(laneCurvature);
            if (k < 1e-4f) return float.PositiveInfinity;
            return Mathf.Sqrt(LateralLimit(spec, bankDeg) / k);
        }

        /// <summary>Igual, con el agarre de los neumáticos multiplicado por tireScale (tramos superdeslizantes).</summary>
        public static float CornerSpeedLimit(float laneCurvature, CarSpec spec, float bankDeg, float tireScale)
        {
            float k = Mathf.Abs(laneCurvature);
            if (k < 1e-4f) return float.PositiveInfinity;
            float bank = Mathf.Tan(Mathf.Abs(bankDeg) * Mathf.Deg2Rad);
            return Mathf.Sqrt(Gravity * (spec.tireGrip * tireScale + spec.MagnetGripEff + bank) / k);
        }
    }
}
