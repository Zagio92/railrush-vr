using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Cars
{
    /// <summary>Coches disponibles. Diseños propios o modelos con licencia libre (ver Docs/CREDITOS.md), con nombre propio.</summary>
    public enum CarModelChoice
    {
        // Valores fijos: la escena guarda el número, así que no se deben reordenar ni reutilizar
        // (0 y 1 eran el Turismo 25 y el Prototipo GT, ya retirados).
        [InspectorName("Bestia V8")] BestiaV8 = 2,
        [InspectorName("Saeta 57")] Saeta = 3,
        [InspectorName("Chispa")] Chispa = 4,
        [InspectorName("Filigrana")] Filigrana = 5,
    }

    /// <summary>Categoría del coche (pensada para campeonatos por categoría más adelante).</summary>
    public enum CarCategory
    {
        Stock = 0,
        Clasico = 1,
        GT = 2,
        Kart = 3,
        Rally = 4,
    }

    /// <summary>
    /// Aspecto de cada coche: modelo 3D, colores y medidas. La física (velocidad, agarre...) sigue
    /// en el CarSpec de cada coche, editable en el Inspector.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CarCatalog
    {
        /// <summary>Orden en el que aparecen en el menú.</summary>
        public static readonly CarModelChoice[] All = { CarModelChoice.BestiaV8, CarModelChoice.Saeta, CarModelChoice.Chispa, CarModelChoice.Filigrana };

        /// <summary>Devuelve un coche válido (un valor guardado de un coche retirado pasa al indicado).</summary>
        public static CarModelChoice Valid(CarModelChoice c, CarModelChoice fallback) =>
            System.Array.IndexOf(All, c) >= 0 ? c : fallback;

        public static string Name(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => "Saeta 57",
            CarModelChoice.Chispa => "Chispa",
            CarModelChoice.Filigrana => "Filigrana GT",
            _ => "Bestia V8",
        };

        public static CarCategory Category(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => CarCategory.Clasico,
            CarModelChoice.Chispa => CarCategory.Kart,
            CarModelChoice.Filigrana => CarCategory.GT,
            _ => CarCategory.Stock,
        };

        public static string CategoryName(CarCategory c) => c switch
        {
            CarCategory.Clasico => T("Clásico"),
            CarCategory.GT => "GT",
            CarCategory.Kart => "Kart",
            CarCategory.Rally => "Rally",
            _ => "Stock",
        };

        /// <summary>Peso de la carrocería de cada coche (g). El chasis es común: 55 g.</summary>
        public static float BodyGrams(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => 22f,  // carrocería fina de competición
            CarModelChoice.Chispa => 26f, // kart: poca carrocería, pero motor y escapes a la vista
            CarModelChoice.Filigrana => 30f, // GT de carrocería ancha con alerón y paragolpes gruesos
            _ => 33f,                     // muscle car de colección, carrocería gruesa
        };

        /// <summary>Línea de peso para el menú y el garaje: "Carrocería 22 g · total 77 g".</summary>
        public static string WeightLine(CarSpec spec) =>
            F("Carrocería {0:0.#} g · total {1:0.#} g", spec.bodyGrams, spec.TotalGrams);

        public static string Description(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => T("Barchetta de carreras de los 50 con alerón.\nBlanca con franjas azules. Carrocería de competición:\nligera, acelera y frena fuerte, pero colea rápido."),
            CarModelChoice.Filigrana => T("GT de carrocería ancha, granate con filigranas doradas.\nAlerón trasero y aletas anchas: estable en curva,\npero pesa más que un coche de competición."),
            CarModelChoice.Chispa => T("Kart hot rod con el motor al aire y escapes cromados.\nCorto y ágil, con ruedas traseras gordas.\nPeso medio: el más equilibrado."),
            _ => T("Muscle car con compresor sobre el capó.\nCarrocería gruesa de colección: pesada, tarda en\narrancar, pero derrapa suave y avisa antes de salirse."),
        };

        /// <summary>Decoraciones alternativas para rivales repetidos (solo coches pintables).</summary>
        public static void Livery(CarSpec spec, CarModelChoice choice, int index)
        {
            if (choice != CarModelChoice.Saeta) return;
            var liveries = new[]
            {
                (new Color(0.78f, 0.06f, 0.08f), new Color(0.95f, 0.95f, 0.92f)), // rojo con franjas blancas
                (new Color(0.98f, 0.72f, 0.05f), new Color(0.06f, 0.06f, 0.07f)), // amarillo con negro
                (new Color(0.05f, 0.36f, 0.18f), new Color(0.96f, 0.85f, 0.3f)),  // verde con oro
            };
            var l = liveries[(index - 1 + liveries.Length) % liveries.Length];
            spec.bodyColor = l.Item1;
            spec.accentColor = l.Item2;
        }

        public static void Apply(CarSpec spec, CarModelChoice choice)
        {
            switch (choice)
            {
                case CarModelChoice.Saeta:
                    // Importado del .glb de Pixabay con Tools/car_model/import_glb_scene.py (60 mm de ancho, 126 mm de largo).
                    spec.displayName = "Saeta 57";
                    spec.bodyGrams = BodyGrams(CarModelChoice.Saeta);
                    spec.model = "roadster";
                    spec.bodyColor = new Color(0.93f, 0.93f, 0.9f);
                    spec.accentColor = new Color(0.08f, 0.2f, 0.78f);
                    spec.size = new Vector3(0.060f, 0.036f, 0.126f);
                    spec.scale = 1f;
                    break;
                case CarModelChoice.Chispa:
                    // Kart de Sloyd (CC BY 4.0, ver CREDITOS.md) importado con Tools/car_model/import_glb_kart.py
                    // (60 mm de ancho, 94 mm de largo, ruedas traseras más grandes que las delanteras).
                    spec.displayName = "Chispa";
                    spec.bodyGrams = BodyGrams(CarModelChoice.Chispa);
                    spec.model = "kart";
                    spec.size = new Vector3(0.060f, 0.036f, 0.094f);
                    spec.scale = 1f;
                    break;
                case CarModelChoice.Filigrana:
                    // "Car" de Sloyd (CC BY 4.0, ver CREDITOS.md) importado con Tools/car_model/import_glb_textured.py
                    // (60 mm de ancho, 120 mm de largo; textura con mapas de metal y de normales).
                    spec.displayName = "Filigrana GT";
                    spec.bodyGrams = BodyGrams(CarModelChoice.Filigrana);
                    spec.model = "filigrana";
                    spec.size = new Vector3(0.060f, 0.043f, 0.120f);
                    spec.scale = 1f;
                    break;
                default:
                    // Importado del .glb de Sergio con Tools/car_model/import_glb.py (60 mm de ancho, 125 mm de largo).
                    spec.displayName = "Bestia V8";
                    spec.bodyGrams = BodyGrams(CarModelChoice.BestiaV8);
                    spec.model = "muscle";
                    spec.size = new Vector3(0.060f, 0.043f, 0.125f);
                    spec.scale = 1f;
                    break;
            }
        }
    }
}
