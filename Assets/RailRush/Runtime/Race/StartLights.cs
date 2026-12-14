using RailRush.Track;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>Pórtico de salida con semáforo sobre la línea de meta.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class StartLights : MonoBehaviour
    {
        Renderer[] lamps;
        Material off, red, green;
        AudioSource audioSource;

        public static StartLights Build(Transform trackRoot, TrackPath path)
        {
            var smp = path.Evaluate(0f);
            var go = new GameObject("Portico de salida");
            go.transform.SetParent(trackRoot, false);
            go.transform.localPosition = smp.position - smp.up * TrackPath.SurfaceHeight;
            go.transform.localRotation = Quaternion.LookRotation(smp.forward, Vector3.up);
            var sl = go.AddComponent<StartLights>();
            // Si la meta está en la recta de boxes, el pórtico cruza también la calle de boxes.
            sl.BuildInternal(path.Layout.trackWidth + (path.IsPitAt(0f) ? 2f * path.PitRoadWidth : 0f));
            return sl;
        }

        void BuildInternal(float trackWidth)
        {
            var frame = MaterialLibrary.Lit(new Color(0.85f, 0.85f, 0.88f), 0.5f, 0.6f);
            var box = MaterialLibrary.Lit(new Color(0.06f, 0.06f, 0.07f), 0.3f);
            off = MaterialLibrary.Lit(new Color(0.15f, 0.02f, 0.02f), 0.8f);
            red = MaterialLibrary.Unlit(new Color(1f, 0.12f, 0.08f));
            green = MaterialLibrary.Unlit(new Color(0.15f, 1f, 0.3f));

            float half = trackWidth * 0.5f + 0.04f;
            const float height = 0.16f;
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(-half, height * 0.5f, 0f), new Vector3(0.012f, height, 0.012f), frame, "PosteI");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(half, height * 0.5f, 0f), new Vector3(0.012f, height, 0.012f), frame, "PosteD");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, height, 0f), new Vector3(half * 2f + 0.012f, 0.014f, 0.014f), frame, "Travesano");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, height + 0.022f, 0f), new Vector3(0.1f, 0.03f, 0.02f), box, "Caja");

            lamps = new Renderer[4];
            for (int i = 0; i < lamps.Length; i++)
            {
                float x = (i - 1.5f) * 0.022f;
                // Lámparas en las dos caras del pórtico para verlas desde cualquier lado de la mesa.
                var lamp = MaterialLibrary.Primitive(PrimitiveType.Sphere, transform, new Vector3(x, height + 0.022f, 0f), new Vector3(0.016f, 0.016f, 0.026f), off, "Luz" + i);
                lamps[i] = lamp.GetComponent<Renderer>();
            }

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.6f;
        }

        /// <summary>stage: 0 = apagado, 1..3 = rojas encendidas, 4 = verde.</summary>
        /// <summary>Cambio del semáforo de salida (los semáforos de decorado del creador de pistas lo copian).</summary>
        public static event System.Action<int> StageChanged;

        public void Show(int stage)
        {
            StageChanged?.Invoke(stage);
            for (int i = 0; i < lamps.Length; i++)
            {
                Material m = off;
                if (stage >= 4) m = green;
                else if (i < stage) m = red;
                lamps[i].sharedMaterial = m;
            }
        }

        public void Beep(bool go) => audioSource.PlayOneShot(go ? ProceduralAudio.BeepHigh : ProceduralAudio.BeepLow, 0.7f);
    }
}
