using System;
using System.Collections.Generic;
using System.IO;
using RailRush.Cars;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>
    /// Una vuelta grabada: posición y orientación del coche (en ejes de la pista) a lo largo del tiempo.
    /// Se guarda en JSON en la carpeta de datos del juego, una por circuito (la mejor vuelta).
    /// </summary>
    [Serializable]
    public class GhostLap
    {
        public string trackId;
        public int car;
        public float lapTime;
        public List<float> t = new List<float>();
        public List<Vector3> pos = new List<Vector3>();
        public List<Quaternion> rot = new List<Quaternion>();

        public int Count => t.Count;

        public void Add(float time, Vector3 p, Quaternion r)
        {
            t.Add(time);
            pos.Add(p);
            rot.Add(r);
        }

        public void Clear()
        {
            t.Clear();
            pos.Clear();
            rot.Clear();
        }

        /// <summary>Pose interpolada en el instante "time" de la vuelta. Falso si la vuelta ya ha terminado.</summary>
        public bool Sample(float time, out Vector3 p, out Quaternion r)
        {
            p = default;
            r = Quaternion.identity;
            int n = t.Count;
            if (n == 0 || time > t[n - 1]) return false;
            if (time <= t[0])
            {
                p = pos[0];
                r = rot[0];
                return true;
            }
            // Búsqueda binaria del tramo [i, i+1] que contiene "time".
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (t[mid] <= time) lo = mid; else hi = mid;
            }
            float u = Mathf.InverseLerp(t[lo], t[hi], time);
            p = Vector3.Lerp(pos[lo], pos[hi], u);
            r = Quaternion.Slerp(rot[lo], rot[hi], u);
            return true;
        }

        public GhostLap Copy() => JsonUtility.FromJson<GhostLap>(JsonUtility.ToJson(this));

        static string FileFor(string trackId) =>
            System.IO.Path.Combine(Application.persistentDataPath, "fantasma_" + trackId + ".json");

        public static GhostLap Load(string trackId)
        {
            try
            {
                string file = FileFor(trackId);
                if (!File.Exists(file)) return null;
                var lap = JsonUtility.FromJson<GhostLap>(File.ReadAllText(file));
                return lap != null && lap.Count > 1 && lap.trackId == trackId ? lap : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo leer el fantasma de " + trackId + ": " + e.Message);
                return null;
            }
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FileFor(trackId), JsonUtility.ToJson(this));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo guardar el fantasma de " + trackId + ": " + e.Message);
            }
        }

        public static void Delete(string trackId)
        {
            string file = FileFor(trackId);
            if (File.Exists(file)) File.Delete(file);
        }
    }

    /// <summary>
    /// Graba cada vuelta del jugador y, si es su mejor vuelta en este circuito, la guarda como fantasma.
    /// Se ejecuta después de los coches, para grabar la posición ya movida en este frame.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class GhostRecorder : MonoBehaviour
    {
        /// <summary>Muestras por segundo (se interpolan al reproducir).</summary>
        public float sampleRate = 30f;

        /// <summary>Mejor vuelta grabada (la de archivo o una nueva de esta sesión).</summary>
        public GhostLap Best { get; private set; }
        /// <summary>Se ha grabado una vuelta más rápida que el fantasma: la recibe el coche fantasma.</summary>
        public event Action<GhostLap> NewBest;

        RaceController race;
        Transform trackRoot;
        CarModelChoice car;
        readonly GhostLap current = new GhostLap();
        float lastSampleT = -1f;

        public void Init(RaceController race, Transform trackRoot, CarModelChoice car, GhostLap best)
        {
            this.race = race;
            this.trackRoot = trackRoot;
            this.car = car;
            Best = best;
            current.trackId = race.TrackId;
            current.car = (int)car;
            race.LapCompleted += OnLap;
        }

        void OnDestroy()
        {
            if (race != null) race.LapCompleted -= OnLap;
        }

        void OnLap(Racer r)
        {
            if (!r.IsPlayer) return;
            // La vuelta acaba de cerrarse: se añade el punto de meta y, si mejora al fantasma (o no había), lo sustituye.
            Record(r, r.LastLapTime);
            bool better = r.NewBestThisLap || Best == null || r.LastLapTime < Best.lapTime;
            if (better && current.Count > 1)
            {
                Best = current.Copy();
                Best.lapTime = r.LastLapTime;
                Best.Save();
                NewBest?.Invoke(Best);
            }
            current.Clear();
            lastSampleT = -1f;
        }

        void LateUpdate()
        {
            var p = race != null ? race.Player : null;
            if (p == null || race.Phase != RacePhase.Racing) return;
            float time = p.CurrentLapTime;
            // Carrera reiniciada (el tiempo ha vuelto atrás sin cerrar vuelta): se empieza de nuevo.
            if (time < lastSampleT) { current.Clear(); lastSampleT = -1f; }
            if (lastSampleT >= 0f && time - lastSampleT < 1f / sampleRate) return;
            Record(p, time);
        }

        void Record(Racer p, float time)
        {
            if (p.Car == null || trackRoot == null) return;
            var tr = p.Car.transform;
            current.Add(time, trackRoot.InverseTransformPoint(tr.position), Quaternion.Inverse(trackRoot.rotation) * tr.rotation);
            lastSampleT = time;
        }
    }

    /// <summary>
    /// Coche fantasma: repite la mejor vuelta, sincronizada con la vuelta en curso del jugador.
    /// Translúcido, y casi invisible cuando está encima del coche del jugador para no taparlo.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class GhostCar : MonoBehaviour
    {
        static readonly Color GhostColor = new Color(0.161f, 0.659f, 1f, 0.38f); // #29A8FF (RailRush VR Look)

        RaceController race;
        GhostLap lap;
        Material material;
        GameObject model;
        int modelCar = -1;

        public static GhostCar Build(Transform trackRoot, RaceController race, GhostLap lap)
        {
            var go = new GameObject("Fantasma");
            go.transform.SetParent(trackRoot, false);
            var g = go.AddComponent<GhostCar>();
            g.race = race;
            g.material = MaterialLibrary.Ghost(GhostColor);
            g.SetLap(lap);
            return g;
        }

        public void SetLap(GhostLap newLap)
        {
            lap = newLap;
            if (lap == null || lap.car == modelCar) return;
            // Modelo del coche con el que se hizo la vuelta, todo con el material translúcido.
            if (model != null) Destroy(model);
            var spec = new CarSpec();
            CarCatalog.Apply(spec, CarCatalog.Valid((CarModelChoice)lap.car, CarModelChoice.BestiaV8));
            var visual = CarVisual.Build(transform, spec);
            model = visual.gameObject;
            Destroy(visual); // sin animación ni luces: solo la forma
            foreach (var rend in model.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[rend.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                rend.sharedMaterials = mats;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            modelCar = lap.car;
        }

        void LateUpdate()
        {
            var p = race != null ? race.Player : null;
            bool show = lap != null && model != null && p != null && race.Phase != RacePhase.Finished;
            float time = p != null && race.Phase == RacePhase.Racing ? p.CurrentLapTime : 0f;
            if (show && lap.Sample(time, out var pos, out var rot))
            {
                transform.localPosition = pos;
                transform.localRotation = rot;
                // Se desvanece cuando va encima del coche del jugador.
                float d = p.Car != null ? Vector3.Distance(p.Car.transform.position, transform.position) / Mathf.Max(0.01f, transform.lossyScale.x) : 1f;
                var c = GhostColor;
                c.a = Mathf.Lerp(0.06f, GhostColor.a, Mathf.InverseLerp(0.05f, 0.25f, d));
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
                model.SetActive(true);
            }
            else if (model != null)
            {
                model.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
