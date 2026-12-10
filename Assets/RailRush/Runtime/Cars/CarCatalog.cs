using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>Coches disponibles. Todos inventados, sin licencias.</summary>
    public enum CarModelChoice
    {
        // Valores fijos: la escena guarda el número, así que no se deben reordenar.
        [InspectorName("Bestia V8 (modelo de Sergio)")] BestiaV8 = 2,
        [InspectorName("Turismo 25 (amarillo)")] Turismo = 0,
        [InspectorName("Prototipo GT (rojo)")] GT = 1,
    }

    /// <summary>
    /// Aspecto de cada coche: modelo 3D, colores y medidas. La física (velocidad, agarre...) sigue
    /// en el CarSpec de cada coche, editable en el Inspector.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CarCatalog
    {
        /// <summary>Orden en el que aparecen en el menú.</summary>
        public static readonly CarModelChoice[] All = { CarModelChoice.BestiaV8, CarModelChoice.Turismo, CarModelChoice.GT };

        public static string Name(CarModelChoice c) => c switch
        {
            CarModelChoice.BestiaV8 => "Bestia V8",
            CarModelChoice.Turismo => "Turismo 25",
            _ => "Prototipo GT",
        };

        public static string Description(CarModelChoice c) => c switch
        {
            CarModelChoice.BestiaV8 => "Muscle car con compresor sobre el capó.\nPotente y con mucho carácter.",
            CarModelChoice.Turismo => "Turismo de carreras de finales de los 80.\nAmarillo, dorsal 25 y llantas de malla.",
            _ => "Prototipo de resistencia bajo y ancho.\nRojo con franja blanca.",
        };

        public static void Apply(CarSpec spec, CarModelChoice choice)
        {
            switch (choice)
            {
                case CarModelChoice.BestiaV8:
                    // Importado del .glb de Sergio con Tools/car_model/import_glb.py (60 mm de ancho, 125 mm de largo).
                    spec.displayName = "Bestia V8";
                    spec.model = "muscle";
                    spec.size = new Vector3(0.060f, 0.043f, 0.125f);
                    spec.scale = 1f;
                    break;
                case CarModelChoice.Turismo:
                    // Turismo de los 80 a escala 1:32: unos 136 mm de largo y 58 mm de ancho.
                    spec.displayName = "Turismo 25";
                    spec.model = "tc";
                    spec.bodyColor = new Color(1f, 0.70f, 0.0f);
                    spec.accentColor = new Color(0.85f, 0.13f, 0.1f);
                    spec.size = new Vector3(0.058f, 0.043f, 0.136f);
                    spec.scale = 1f;
                    break;
                case CarModelChoice.GT:
                    spec.displayName = "Prototipo GT";
                    spec.model = "gt";
                    spec.size = new Vector3(0.064f, 0.034f, 0.146f);
                    spec.scale = 0.9f;
                    break;
            }
        }
    }
}
