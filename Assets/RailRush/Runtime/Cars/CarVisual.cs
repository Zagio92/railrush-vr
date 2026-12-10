using RailRush.Util;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Modelo provisional del coche hecho con primitivas (sustituible por un modelo 3D).
    /// El origen del coche es la guía delantera que va en la ranura; la carrocería queda detrás.
    /// </summary>
    public class CarVisual : MonoBehaviour
    {
        Transform[] wheels;
        Renderer laneIndicator;
        float wheelAngle;

        public static CarVisual Build(Transform car, CarSpec spec)
        {
            var root = new GameObject("Modelo").transform;
            root.SetParent(car, false);
            var v = root.gameObject.AddComponent<CarVisual>();

            Vector3 size = spec.size;
            float w = size.x, h = size.y, l = size.z;
            float back = -l * 0.42f; // centro de la carrocería, detrás de la guía
            var bodyMat = MaterialLibrary.Lit(spec.bodyColor, 0.75f, 0.1f);
            var accentMat = MaterialLibrary.Lit(spec.accentColor, 0.6f);
            var darkMat = MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.06f), 0.2f);
            var glassMat = MaterialLibrary.Lit(new Color(0.08f, 0.12f, 0.18f), 0.9f, 0.2f);
            var tireMat = MaterialLibrary.Lit(new Color(0.03f, 0.03f, 0.03f), 0.1f);
            var rimMat = MaterialLibrary.Lit(new Color(0.75f, 0.75f, 0.78f), 0.8f, 0.8f);

            float wheelR = h * 0.32f;
            float bodyY = wheelR + h * 0.18f;

            // Chasis y carrocería.
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY, back), new Vector3(w * 0.92f, h * 0.36f, l * 0.96f), bodyMat, "Carroceria");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.05f, back + l * 0.36f), new Vector3(w * 0.8f, h * 0.28f, l * 0.3f), bodyMat, "Morro");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.2f, back), new Vector3(w * 0.12f, h * 0.02f, l * 0.98f), accentMat, "Franja");
            // Cabina.
            MaterialLibrary.Primitive(PrimitiveType.Sphere, root, new Vector3(0f, bodyY + h * 0.26f, back - l * 0.05f), new Vector3(w * 0.6f, h * 0.38f, l * 0.36f), glassMat, "Cabina");
            // Alerón.
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.42f, back - l * 0.44f), new Vector3(w * 0.98f, h * 0.05f, l * 0.1f), accentMat, "Aleron");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(-w * 0.35f, bodyY + h * 0.28f, back - l * 0.44f), new Vector3(w * 0.05f, h * 0.3f, l * 0.06f), darkMat, "SoporteI");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(w * 0.35f, bodyY + h * 0.28f, back - l * 0.44f), new Vector3(w * 0.05f, h * 0.3f, l * 0.06f), darkMat, "SoporteD");
            // Guía (la "quilla" que va en la ranura).
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, wheelR * 0.4f, 0f), new Vector3(w * 0.06f, h * 0.35f, l * 0.12f), darkMat, "Guia");

            // Ruedas.
            v.wheels = new Transform[4];
            float wz0 = back + l * 0.3f, wz1 = back - l * 0.3f;
            Vector3[] wheelPos =
            {
                new Vector3(-w * 0.5f, wheelR, wz0), new Vector3(w * 0.5f, wheelR, wz0),
                new Vector3(-w * 0.5f, wheelR, wz1), new Vector3(w * 0.5f, wheelR, wz1),
            };
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Rueda" + i).transform;
                pivot.SetParent(root, false);
                pivot.localPosition = wheelPos[i];
                var tire = MaterialLibrary.Primitive(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(wheelR * 2f, w * 0.1f, wheelR * 2f), tireMat, "Neumatico");
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var rim = MaterialLibrary.Primitive(PrimitiveType.Cylinder, pivot, new Vector3(Mathf.Sign(wheelPos[i].x) * w * 0.02f, 0f, 0f), new Vector3(wheelR * 1.1f, w * 0.09f, wheelR * 1.1f), rimMat, "Llanta");
                rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                v.wheels[i] = pivot;
            }

            // Indicador de cambio de carril preparado (encima del coche).
            var ind = MaterialLibrary.Primitive(PrimitiveType.Sphere, root, new Vector3(0f, h * 1.6f, back), Vector3.one * h * 0.4f, MaterialLibrary.Unlit(new Color(1f, 0.8f, 0.1f)), "IndicadorCarril");
            v.laneIndicator = ind.GetComponent<Renderer>();
            v.laneIndicator.enabled = false;

            return v;
        }

        public void Animate(SlotCar car, float dt)
        {
            float wheelR = car.Spec.size.y * 0.32f;
            wheelAngle += car.Speed / Mathf.Max(0.001f, wheelR) * Mathf.Rad2Deg * dt;
            wheelAngle %= 360f;
            foreach (var wh in wheels) wh.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);

            bool showIndicator = car.LaneChangeArmed && car.State == CarState.OnTrack;
            if (showIndicator)
            {
                // Parpadeo suave para que se vea de reojo.
                showIndicator = Mathf.Repeat(Time.time * 3f, 1f) < 0.65f;
            }
            laneIndicator.enabled = showIndicator;
        }
    }
}
