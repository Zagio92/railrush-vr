using System;
using RailRush.Cars;
using RailRush.Input;
using RailRush.UI;
using UnityEngine;
using UnityEngine.XR;

namespace RailRush.Player
{
    /// <summary>
    /// En carrera, el coche del jugador se coge con la mano: acercar el mando y apretar el gatillo. Al soltarlo sobre la
    /// pista (en una recta o en una curva, en cualquier carril) sigue desde ahí; fuera de la pista vuelve solo a donde
    /// estaba. Llevarlo hacia delante no adelanta vueltas (ver <see cref="SlotCar.HandRelease"/>).
    /// </summary>
    public class CarGrab : MonoBehaviour
    {
        const float Reach = 0.09f;

        PlayerRig rig;
        SlotCar car;
        Func<Vector3, LaneHit?> finder;
        Transform hand;
        XRNode node;
        Vector3 offsetPos;     // del coche respecto a la mano al cogerlo
        Quaternion offsetRot;
        float prevL, prevR;

        public static CarGrab Build(PlayerRig rig, SlotCar car, Func<Vector3, LaneHit?> finder)
        {
            var go = new GameObject("Coger coche");
            var g = go.AddComponent<CarGrab>();
            g.rig = rig;
            g.car = car;
            g.finder = finder;
            return g;
        }

        void Update()
        {
            if (car == null || rig == null || !XRControllers.XRActive) return;
            var l = XRControllers.Left;
            var r = XRControllers.Right;
            if (hand == null)
            {
                var center = car.transform.TransformPoint(car.BodyCenter);
                if (r.trigger > 0.7f && prevR <= 0.7f && Near(rig.RightHand, center)) Grab(rig.RightHand, XRNode.RightHand);
                else if (l.trigger > 0.7f && prevL <= 0.7f && Near(rig.LeftHand, center)) Grab(rig.LeftHand, XRNode.LeftHand);
            }
            else
            {
                float trig = node == XRNode.RightHand ? r.trigger : l.trigger;
                if (!car.IsHandHeld) hand = null; // la carrera lo ha recolocado (p. ej. nueva salida)
                else if (trig < 0.3f || !hand.gameObject.activeInHierarchy) Release();
                else car.SetHeldPose(hand.TransformPoint(offsetPos), hand.rotation * offsetRot);
            }
            prevL = l.trigger;
            prevR = r.trigger;
        }

        static bool Near(Transform h, Vector3 p) =>
            h != null && h.gameObject.activeInHierarchy && (h.position - p).sqrMagnitude < Reach * Reach;

        void Grab(Transform h, XRNode n)
        {
            if (!car.HandPickUp()) return;
            hand = h;
            node = n;
            offsetPos = h.InverseTransformPoint(car.transform.position);
            offsetRot = Quaternion.Inverse(h.rotation) * car.transform.rotation;
            XRControllers.Haptic(n, 0.4f, 0.06f);
        }

        void Release()
        {
            var h = hand;
            hand = null;
            // Se busca el carril bajo el centro del coche (la guía va en el morro).
            var hit = finder?.Invoke(car.transform.TransformPoint(car.BodyCenter * 0.5f));
            if (hit.HasValue)
            {
                car.HandRelease(hit.Value.s, hit.Value.lane);
                XRControllers.Haptic(node, 0.6f, 0.08f);
            }
            else
            {
                car.HandDrop();
            }
        }

        void OnDestroy()
        {
            if (car != null && car.IsHandHeld) car.HandDrop();
        }
    }
}
