using System.Collections.Generic;
using RailRush.Race;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Track
{
    /// <summary>Decorados del creador de pistas (valores fijos: se guardan en las pistas de los jugadores).</summary>
    public enum DecorKind
    {
        Cono = 0,
        Semaforo = 1,
        Casa = 2,
        Arbol = 3,
        Focos = 4,
        Barriles = 5,
        Cartel = 6,
        Molino = 7,
        Neumaticos = 8,
    }

    /// <summary>
    /// Catálogo y construcción de los decorados: modelos de <see cref="PropLibrary"/> (o el pino del juego para el árbol),
    /// con colisión para que los coches que se salen choquen con ellos. El molino gira las aspas, el semáforo copia al de
    /// salida y los focos están encendidos.
    /// </summary>
    public static class DecorCatalog
    {
        public const int CartelVariants = 5;
        public const float TreeHeight = 0.27f;

        public static readonly DecorKind[] All =
        {
            DecorKind.Cono, DecorKind.Semaforo, DecorKind.Casa, DecorKind.Arbol, DecorKind.Focos,
            DecorKind.Barriles, DecorKind.Cartel, DecorKind.Molino, DecorKind.Neumaticos,
        };

        public static string Name(DecorKind k) => k switch
        {
            DecorKind.Cono => T("Cono"),
            DecorKind.Semaforo => T("Semáforo"),
            DecorKind.Casa => T("Casa"),
            DecorKind.Arbol => T("Árbol"),
            DecorKind.Focos => T("Focos"),
            DecorKind.Barriles => T("Barriles"),
            DecorKind.Cartel => T("Cartel"),
            DecorKind.Molino => T("Molino"),
            DecorKind.Neumaticos => T("Neumáticos"),
            _ => k.ToString(),
        };

        public static string Description(DecorKind k) => k switch
        {
            DecorKind.Cono => T("Para marcar las curvas."),
            DecorKind.Semaforo => T("Pórtico con luces: se enciende con la salida. Encima de la pista se coloca solo."),
            DecorKind.Casa => T("Casa de campo encalada con tejas."),
            DecorKind.Arbol => T("Pino como los del resto del juego."),
            DecorKind.Focos => T("Torre de focos para carreras de noche."),
            DecorKind.Barriles => T("Bidones junto a la pista."),
            DecorKind.Cartel => T("Cartel publicitario: cada uno que pones lleva otro anuncio."),
            DecorKind.Molino => T("Molino manchego: las aspas giran."),
            DecorKind.Neumaticos => T("Muro de neumáticos en las escapatorias."),
            _ => "",
        };

        public static string Icon(DecorKind k) => "deco_" + k.ToString().ToLowerInvariant();

        public static string Model(DecorKind k) => k switch
        {
            DecorKind.Cono => "cono",
            DecorKind.Semaforo => "semaforo",
            DecorKind.Casa => "casa",
            DecorKind.Focos => "focos",
            DecorKind.Barriles => "barriles",
            DecorKind.Cartel => "cartel",
            DecorKind.Molino => "molino",
            DecorKind.Neumaticos => "neumaticos",
            _ => null,
        };

        /// <summary>Radio aproximado en planta (m), para elegir el decorado que se señala y no amontonarlos.</summary>
        public static float Radius(DecorKind k)
        {
            if (k == DecorKind.Arbol) return 0.05f;
            var p = PropLibrary.Get(Model(k));
            return p != null ? Mathf.Max(0.01f, Mathf.Max(p.size.x, p.size.z) * 0.5f) : 0.03f;
        }

        /// <summary>Construye un decorado bajo <paramref name="parent"/> (ejes de la pista). null si falta el modelo.</summary>
        public static GameObject Build(Transform parent, DecorItem item, bool colliders = true)
        {
            var kind = (DecorKind)item.kind;
            var root = new GameObject("Decorado " + kind);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(item.x, 0f, item.z);
            root.transform.localRotation = Quaternion.Euler(0f, item.yaw, 0f);
            root.transform.localScale = Vector3.one * Mathf.Clamp(item.scale <= 0f ? 1f : item.scale, 0.5f, 2f);

            if (kind == DecorKind.Arbol)
            {
                var tree = TreeField.Single(root.transform, TreeHeight);
                if (tree == null)
                {
                    // Sin el modelo: un abeto de conos.
                    var trunk = Util.MaterialLibrary.Lit(new Color(0.35f, 0.24f, 0.15f), 0.1f);
                    var leaves = Util.MaterialLibrary.Lit(new Color(0.12f, 0.3f, 0.12f), 0.1f);
                    Util.MaterialLibrary.Primitive(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.012f, 0.04f, 0.012f), trunk);
                    Util.MaterialLibrary.Primitive(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.08f, 0.2f, 0.08f), leaves);
                }
                if (colliders)
                {
                    var cap = root.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, TreeHeight * 0.5f, 0f);
                    cap.height = TreeHeight;
                    cap.radius = 0.02f;
                }
                return root;
            }

            var prop = PropLibrary.Get(Model(kind));
            if (prop == null)
            {
                Object.Destroy(root);
                return null;
            }
            var mats = (Material[])prop.materials.Clone();
            if (kind == DecorKind.Cartel)
            {
                // Cada cartel con su anuncio.
                for (int i = 0; i < mats.Length; i++)
                    if (prop.materialNames[i] == "anuncio") mats[i] = PropLibrary.WithTexture(mats[i], "cartel_" + Mathf.Abs(item.variant % CartelVariants));
            }
            root.AddComponent<MeshFilter>().sharedMesh = prop.mesh;
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;

            if (kind == DecorKind.Molino)
            {
                var sails = PropLibrary.Get("molino_aspas");
                if (sails != null)
                {
                    var s = new GameObject("Aspas");
                    s.transform.SetParent(root.transform, false);
                    s.transform.localPosition = prop.anchor ?? new Vector3(0f, 0.265f, -0.131f);
                    s.AddComponent<MeshFilter>().sharedMesh = sails.mesh;
                    s.AddComponent<MeshRenderer>().sharedMaterials = sails.materials;
                    s.AddComponent<DecorSpin>();
                }
            }
            if (kind == DecorKind.Semaforo) root.AddComponent<DecorStartLights>().Init(mr, prop);

            if (colliders)
            {
                if (kind == DecorKind.Semaforo || kind == DecorKind.Cartel || kind == DecorKind.Focos)
                {
                    // Solo los postes: por debajo del pórtico pasan los coches.
                    foreach (var b in PostBoxes(kind, prop))
                    {
                        var c = root.AddComponent<BoxCollider>();
                        c.center = b.center;
                        c.size = b.size;
                    }
                }
                else
                {
                    var c = root.AddComponent<BoxCollider>();
                    var bounds = prop.mesh.bounds;
                    c.center = bounds.center;
                    c.size = bounds.size;
                }
            }
            return root;
        }

        static IEnumerable<Bounds> PostBoxes(DecorKind kind, PropLibrary.Prop prop)
        {
            var b = prop.mesh.bounds;
            float h = b.size.y;
            if (kind == DecorKind.Focos)
            {
                yield return new Bounds(new Vector3(0f, h * 0.5f, 0f), new Vector3(0.04f, h, 0.04f));
                yield break;
            }
            float half = b.size.x * 0.5f;
            float inset = kind == DecorKind.Semaforo ? 0.006f : half * 0.36f;
            foreach (float sx in new[] { -1f, 1f })
                yield return new Bounds(new Vector3(sx * (half - inset), h * 0.5f, 0f), new Vector3(0.012f, h, 0.012f));
        }

        /// <summary>Construye todos los decorados de una pista.</summary>
        public static GameObject BuildAll(Transform trackRoot, List<DecorItem> items)
        {
            var root = new GameObject("Decorados propios");
            root.transform.SetParent(trackRoot, false);
            foreach (var it in items) Build(root.transform, it);
            return root;
        }
    }

    /// <summary>Aspas del molino girando despacio.</summary>
    public class DecorSpin : MonoBehaviour
    {
        public float degreesPerSecond = 22f;

        void Update() => transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }

    /// <summary>Luces rojas del semáforo de decorado: se encienden con el semáforo de salida y se apagan al dar la salida.</summary>
    public class DecorStartLights : MonoBehaviour
    {
        MeshRenderer mr;
        int index = -1;
        Material off, on;

        public void Init(MeshRenderer renderer, PropLibrary.Prop prop)
        {
            mr = renderer;
            for (int i = 0; i < prop.materialNames.Length; i++) if (prop.materialNames[i] == "luz_roja") index = i;
            if (index < 0) return;
            off = prop.materials[index];
            on = new Material(off) { name = "RR_Deco_luz_roja_encendida" };
            on.EnableKeyword("_EMISSION");
            if (on.HasProperty("_EmissionColor")) on.SetColor("_EmissionColor", new Color(1f, 0.06f, 0.03f) * 3f);
            Util.MaterialLibrary.SetColor(on, new Color(1f, 0.15f, 0.1f));
            off = new Material(off) { name = "RR_Deco_luz_roja_apagada" };
            off.DisableKeyword("_EMISSION");
            Set(false);
            StartLights.StageChanged += OnStage;
        }

        void OnDestroy()
        {
            StartLights.StageChanged -= OnStage;
            if (on != null) Destroy(on);
            if (off != null) Destroy(off);
        }

        void OnStage(int stage) => Set(stage >= 1 && stage <= 3);

        void Set(bool lit)
        {
            if (mr == null || index < 0) return;
            var mats = mr.sharedMaterials;
            mats[index] = lit ? on : off;
            mr.sharedMaterials = mats;
        }
    }
}
