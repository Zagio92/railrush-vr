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
        static AudioClip motor, crash, beepLow, beepHigh, droneBuzz;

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

        /// <summary>
        /// Zumbido de dron en bucle: paso de palas a 200 Hz con armónicos y soplido de aire filtrado.
        /// Se varía con el pitch del AudioSource según las vueltas de los rotores.
        /// </summary>
        public static AudioClip DroneBuzz
        {
            get
            {
                if (droneBuzz != null) return droneBuzz;
                int n = Rate / 2; // 0,5 s = 100 periodos exactos de 200 Hz
                var data = new float[n];
                var rng = new System.Random(11);
                float lp = 0f, lp2 = 0f;
                const float f = 200f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.08f;
                    lp2 += (lp - lp2) * 0.08f;
                    // Tres rotores ligeramente desafinados entre sí (múltiplos exactos de 2 Hz para que el bucle cierre).
                    float blades = 0f;
                    foreach (float k in new[] { 1f, 1.03f, 0.97f })
                    {
                        float fk = Mathf.Round(f * k / 2f) * 2f;
                        blades += Mathf.Sin(2f * Mathf.PI * fk * t) * 0.5f + Mathf.Sin(4f * Mathf.PI * fk * t) * 0.25f
                                  + Mathf.Sin(6f * Mathf.PI * fk * t) * 0.12f;
                    }
                    data[i] = blades * 0.18f + lp2 * 1.6f;
                }
                // Une el final con el principio (el ruido no es periódico).
                int fade = Rate / 50;
                for (int i = 0; i < fade; i++)
                {
                    float w = i / (float)fade;
                    data[n - fade + i] = Mathf.Lerp(data[n - fade + i], data[i], w);
                }
                droneBuzz = AudioClip.Create("Dron", n, 1, Rate, false);
                droneBuzz.SetData(data, 0);
                return droneBuzz;
            }
        }

        /// <summary>Salida de pista: chasquido de la guía saltando del carril, roce de trencillas y golpe de plástico.</summary>
        public static AudioClip Crash
        {
            get
            {
                if (crash != null) return crash;
                int n = (int)(Rate * 0.5f);
                var data = new float[n];
                var rng = new System.Random(7);
                float lp = 0f, hp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.35f;
                    hp = noise - lp;
                    // Chasquido seco inicial (guía saliendo de la ranura).
                    float snap = hp * Mathf.Exp(-t * 120f) * 0.9f;
                    // Golpe de carrocería hueca: dos resonancias de plástico.
                    float body = (Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1270f * t) * 0.3f)
                                 * Mathf.Exp(-t * 35f);
                    // Arrastre/rebote sobre la mesa.
                    float scrape = lp * 0.5f * Mathf.Exp(-t * 7f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 23f * t));
                    data[i] = Mathf.Clamp(snap + body + scrape, -1f, 1f) * 0.9f;
                }
                crash = AudioClip.Create("Golpe", n, 1, Rate, false);
                crash.SetData(data, 0);
                return crash;
            }
        }

        static AudioClip[] clacks;

        /// <summary>Golpecitos de plástico (variantes) para rebotes del coche suelto.</summary>
        public static AudioClip Clack(int variant)
        {
            if (clacks == null || clacks[0] == null)
            {
                clacks = new AudioClip[4];
                var rng = new System.Random(11);
                for (int v = 0; v < clacks.Length; v++)
                {
                    int n = (int)(Rate * 0.09f);
                    var data = new float[n];
                    float f1 = 700f + 260f * v, f2 = f1 * 2.37f;
                    float lp = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate;
                        float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                        lp += (noise - lp) * 0.5f;
                        data[i] = ((noise - lp) * Mathf.Exp(-t * 220f) * 0.7f
                                   + (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.25f)
                                     * Mathf.Exp(-t * 70f)) * 0.8f;
                    }
                    clacks[v] = AudioClip.Create("Clac" + v, n, 1, Rate, false);
                    clacks[v].SetData(data, 0);
                }
            }
            return clacks[((variant % clacks.Length) + clacks.Length) % clacks.Length];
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
