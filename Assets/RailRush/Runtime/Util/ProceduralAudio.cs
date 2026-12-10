using UnityEngine;

namespace RailRush.Util
{
    /// <summary>
    /// Sonidos generados por código para el prototipo (sin archivos de audio).
    /// Sustituibles más adelante por grabaciones reales de motores de slot.
    /// </summary>
    // Cachés que siguen siendo válidas entre sesiones de Play (se revalidan al usarlas).
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static AudioClip motor, crash, beepLow, beepHigh;

        /// <summary>Zumbido de motor eléctrico en bucle (110 Hz). Se varía con el pitch del AudioSource.</summary>
        public static AudioClip Motor
        {
            get
            {
                if (motor != null) return motor;
                int n = Rate / 2; // 0,5 s = 55 periodos exactos de 110 Hz, bucle sin cortes
                var data = new float[n];
                const float f = 110f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float saw = 2f * Mathf.Repeat(t * f, 1f) - 1f;
                    float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * 2f * t));
                    float whine = Mathf.Sin(2f * Mathf.PI * f * 8f * t);
                    data[i] = 0.45f * saw + 0.2f * sq + 0.15f * whine;
                }
                motor = AudioClip.Create("Motor", n, 1, Rate, false);
                motor.SetData(data, 0);
                return motor;
            }
        }

        /// <summary>Golpe de plástico al salir de pista.</summary>
        public static AudioClip Crash
        {
            get
            {
                if (crash != null) return crash;
                int n = (int)(Rate * 0.35f);
                var data = new float[n];
                var rng = new System.Random(7);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Exp(-t * 18f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float knock = Mathf.Sin(2f * Mathf.PI * 380f * t) * Mathf.Exp(-t * 40f);
                    data[i] = (0.6f * noise + 0.6f * knock) * env;
                }
                crash = AudioClip.Create("Golpe", n, 1, Rate, false);
                crash.SetData(data, 0);
                return crash;
            }
        }

        public static AudioClip BeepLow => beepLow != null ? beepLow : (beepLow = Beep("Pitido", 660f, 0.18f));
        public static AudioClip BeepHigh => beepHigh != null ? beepHigh : (beepHigh = Beep("PitidoSalida", 1320f, 0.4f));

        static AudioClip Beep(string name, float freq, float seconds)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (seconds - t) * 30f);
                data[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * freq * t) * env;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
