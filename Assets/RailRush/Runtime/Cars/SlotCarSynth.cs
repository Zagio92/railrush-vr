using System.Threading;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Sintetizador en tiempo real del sonido de un coche de slot, sin archivos de audio:
    /// - zumbido agudo del motor eléctrico, que sube con las revoluciones y suena más "cargado" con gatillo;
    /// - silbido de los engranajes;
    /// - rodadura de los neumáticos sobre el plástico;
    /// - "clac" de las uniones entre piezas de pista;
    /// - chirrido al derrapar.
    /// Va en el mismo objeto que un AudioSource 3D (el sonido sale del coche).
    /// </summary>
    // La caché del clip portador sigue siendo válida entre sesiones de Play.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [RequireComponent(typeof(AudioSource))]
    public class SlotCarSynth : MonoBehaviour
    {
        [Range(0f, 1f)] public float masterVolume = 0.7f;
        [Tooltip("Frecuencia del motor parado y a tope (Hz).")]
        public float minFreq = 140f, maxFreq = 1650f;

        // Parámetros escritos desde el hilo principal y leídos desde el de audio.
        volatile float speed01, throttle, slide, active = 1f;
        int pendingClicks;

        // Estado del sintetizador (solo hilo de audio).
        double phase, gearPhase, wobblePhase;
        float smoothSpeed, smoothThrottle, smoothSlide, smoothActive;
        float noiseLp, noiseBp1, noiseBp2;
        float clickEnv, clickTone;
        uint rng = 0x9E3779B9u;
        int sampleRate;

        static AudioClip unityClip;
        volatile int filterCalls;
        volatile bool useStream;
        AudioSource src;

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate <= 0) sampleRate = 48000;
            src = GetComponent<AudioSource>();
            src.clip = UnityClip();
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 0.35f;
            src.maxDistance = 7f;
            src.dopplerLevel = 0f;
            src.volume = 1f;
            src.Play();
            StartCoroutine(CheckFilterRuns());
        }

        /// <summary>
        /// Si el filtro de audio no llega a ejecutarse (pasa en algunos dispositivos o configuraciones de Android),
        /// el sintetizador pasa a generar el sonido en un clip de streaming, que no depende de los filtros.
        /// </summary>
        System.Collections.IEnumerator CheckFilterRuns()
        {
            yield return new WaitForSecondsRealtime(2f);
            if (filterCalls > 0 || useStream || src == null) yield break;
            Debug.LogWarning($"[RailRush] El filtro de audio del motor no se ejecuta (isPlaying={src.isPlaying}, " +
                             $"frecuencia={AudioSettings.outputSampleRate}). Paso a sonido en streaming.");
            useStream = true;
            src.Stop();
            src.clip = AudioClip.Create("RailRushSynthStream", sampleRate, 1, sampleRate, true, OnPcmRead);
            src.loop = true;
            src.Play();
        }

        void OnPcmRead(float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = 1f;
            Synthesize(data, 1);
        }

        /// <summary>Clip constante de valor 1: el sintetizador multiplica la señal por lo que genera.</summary>
        static AudioClip UnityClip()
        {
            if (unityClip != null) return unityClip;
            int n = 4096;
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = 1f;
            unityClip = AudioClip.Create("RailRushSynthCarrier", n, 1, AudioSettings.outputSampleRate, false);
            unityClip.SetData(data, 0);
            return unityClip;
        }

        public void SetState(float speed01, float throttle, float slide, bool onTrack)
        {
            this.speed01 = Mathf.Clamp01(speed01);
            this.throttle = Mathf.Clamp01(throttle);
            this.slide = Mathf.Clamp01(slide);
            active = onTrack ? 1f : 0f;
        }

        /// <summary>El coche ha pasado por la unión entre dos piezas.</summary>
        public void TrackJoint() => Interlocked.Increment(ref pendingClicks);

        float Noise()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 8388608f - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            filterCalls++;
            if (useStream) return;
            Synthesize(data, channels);
        }

        /// <summary>Genera el sonido multiplicando lo que haya en data (el portador vale 1).</summary>
        void Synthesize(float[] data, int channels)
        {
            if (sampleRate <= 0) return;
            float dt = 1f / sampleRate;
            float tSpeed = speed01, tThrottle = throttle, tSlide = slide, tActive = active;
            float k = 1f - Mathf.Exp(-dt * 18f); // suavizado de parámetros (~55 ms)

            if (Interlocked.Exchange(ref pendingClicks, 0) > 0)
            {
                clickEnv = 1f;
                clickTone = 0f;
            }

            for (int i = 0; i < data.Length; i += channels)
            {
                smoothSpeed += (tSpeed - smoothSpeed) * k;
                smoothThrottle += (tThrottle - smoothThrottle) * k;
                smoothSlide += (tSlide - smoothSlide) * k;
                smoothActive += (tActive - smoothActive) * k;

                // Motor: frecuencia según velocidad, un poco más alta con gatillo (el motor "tira").
                float rev = Mathf.Clamp01(smoothSpeed * 0.85f + smoothThrottle * 0.15f);
                float wobble = Mathf.Sin((float)(wobblePhase * 2.0 * Mathf.PI)) * 0.006f;
                float f = Mathf.Lerp(minFreq, maxFreq, rev) * (1f + wobble);
                phase += f * dt;
                if (phase > 1.0) phase -= 1.0;
                gearPhase += f * 2.71f * dt;
                if (gearPhase > 1.0) gearPhase -= 1.0;
                wobblePhase += 7.3 * dt;
                if (wobblePhase > 1.0) wobblePhase -= 1.0;

                float p = (float)phase * 2f * Mathf.PI;
                // Zumbido rico en armónicos: más armónicos altos cuanto más carga.
                float load = 0.35f + 0.65f * smoothThrottle;
                float motor = Mathf.Sin(p) * 0.55f
                              + Mathf.Sin(2f * p) * 0.30f * load
                              + Mathf.Sin(3f * p) * 0.22f * load
                              + Mathf.Sin(5f * p) * 0.10f * load;
                float gear = Mathf.Sin((float)gearPhase * 2f * Mathf.PI) * 0.12f * (0.3f + smoothSpeed);
                float motorAmp = (0.10f + 0.55f * smoothThrottle + 0.35f * smoothSpeed) * Mathf.Clamp01(smoothSpeed * 6f + smoothThrottle);

                // Rodadura: ruido filtrado (paso bajo) proporcional a la velocidad.
                float n = Noise();
                noiseLp += (n - noiseLp) * (0.05f + 0.25f * smoothSpeed);
                float rolling = noiseLp * 0.9f * smoothSpeed;

                // Chirrido de derrape: ruido pasa-banda agudo.
                noiseBp1 += (n - noiseBp1) * 0.6f;
                noiseBp2 += (noiseBp1 - noiseBp2) * 0.6f;
                float squeal = (noiseBp1 - noiseBp2) * 1.4f * smoothSlide
                               + Mathf.Sin(p * 3.3f) * 0.15f * smoothSlide;

                // Unión de piezas: golpe seco y corto.
                float click = 0f;
                if (clickEnv > 0.001f)
                {
                    clickTone += 2900f * dt;
                    click = (n * 0.7f + Mathf.Sin(clickTone * 2f * Mathf.PI) * 0.5f) * clickEnv * (0.25f + 0.75f * smoothSpeed);
                    clickEnv *= 1f - dt * 260f;
                }

                float s = ((motor + gear) * motorAmp * 0.45f + rolling * 0.35f + squeal * 0.5f) * smoothActive
                          + click * 0.45f;
                s *= masterVolume;
                // Saturación suave para que nunca recorte de golpe.
                s = s / (1f + Mathf.Abs(s));

                for (int c = 0; c < channels; c++)
                    data[i + c] *= s;
            }
        }
    }
}
