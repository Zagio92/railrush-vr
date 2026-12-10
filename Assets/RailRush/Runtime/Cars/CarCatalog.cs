using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>Coches disponibles. Todos inventados, sin licencias.</summary>
    public enum CarModelChoice
    {
        // Valores fijos: la escena guarda el número, así que no se deben reordenar ni reutilizar
        // (0 y 1 eran el Turismo 25 y el Prototipo GT, ya retirados).
        [InspectorName("Bestia V8")] BestiaV8 = 2,
        [InspectorName("Saeta 57")] Saeta = 3,
    }

    /// <summary>
    /// Aspecto de cada coche: modelo 3D, colores y medidas. La física (velocidad, agarre...) sigue
    /// en el CarSpec de cada coche, editable en el Inspector.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CarCatalog
    {
        /// <summary>Orden en el que aparecen en el menú.</summary>
        public static readonly CarModelChoice[] All = { CarModelChoice.BestiaV8, CarModelChoice.Saeta };

        /// <summary>Devuelve un coche válido (un valor guardado de un coche retirado pasa al indicado).</summary>
        public static CarModelChoice Valid(CarModelChoice c, CarModelChoice fallback) =>
            System.Array.IndexOf(All, c) >= 0 ? c : fallback;

        public static string Name(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => "Saeta 57",
            _ => "Bestia V8",
        };

        public static string Description(CarModelChoice c) => c switch
        {
            CarModelChoice.Saeta => "Barchetta de carreras de los 50 con alerón.\nBlanca con franjas azules, ligera y nerviosa.",
            _ => "Muscle car con compresor sobre el capó.\nPotente y con mucho carácter.",
        };

        public static void Apply(CarSpec spec, CarModelChoice choice)
        {
            switch (choice)
            {
                case CarModelChoice.Saeta:
                    // Importado del .glb de Pixabay con Tools/car_model/import_glb_scene.py (60 mm de ancho, 126 mm de largo).
                    spec.displayName = "Saeta 57";
                    spec.model = "roadster";
                    spec.bodyColor = new Color(0.93f, 0.93f, 0.9f);
                    spec.accentColor = new Color(0.08f, 0.2f, 0.78f);
                    spec.size = new Vector3(0.060f, 0.036f, 0.126f);
                    spec.scale = 1f;
                    break;
                default:
                    // Importado del .glb de Sergio con Tools/car_model/import_glb.py (60 mm de ancho, 125 mm de largo).
                    spec.displayName = "Bestia V8";
                    spec.model = "muscle";
                    spec.size = new Vector3(0.060f, 0.043f, 0.125f);
                    spec.scale = 1f;
                    break;
            }
        }
    }
}
