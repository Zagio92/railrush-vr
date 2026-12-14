using System;
using System.Collections.Generic;
using RailRush.Input;
using RailRush.Player;
using RailRush.Progress;
using RailRush.Race;
using RailRush.Util;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using static RailRush.Util.Loc;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RailRush.UI
{
    /// <summary>
    /// Tablón de récords en un lateral de la mesa (pedido de Sergio): mejor vuelta por piloto y coche en el
    /// circuito, con pestañas AMIGOS y GLOBAL. Los datos vienen de <see cref="Leaderboards.Service"/>: de Meta
    /// cuando la app está dada de alta, y si no, de este visor.
    /// Las pestañas se pulsan apuntando con el mando y apretando el gatillo, solo fuera de carrera (en carrera
    /// el gatillo es el acelerador). En el editor, con clic del ratón.
    /// </summary>
    public class RecordsBoard : MonoBehaviour
    {
        const float PanelW = 900f, PanelH = 760f, Scale = 0.001f; // 0,9 × 0,76 m
        const int Rows = 8;
        static readonly Color Amber = new Color(1f, 0.702f, 0.102f);
        static readonly Color Blue = new Color(0.161f, 0.659f, 1f);
        static readonly Color Dim = new Color(0.55f, 0.6f, 0.7f);
        static readonly Color Bg = new Color(0.078f, 0.094f, 0.141f);

        string trackId;
        PlayerRig rig;
        /// <summary>Si devuelve false (en carrera), las pestañas no responden al gatillo.</summary>
        public Func<bool> CanInteract;

        LeaderboardFilter filter = LeaderboardFilter.Global;
        RectTransform canvasRt;
        readonly RectTransform[] tabs = new RectTransform[2];
        readonly Image[] tabBg = new Image[2];
        readonly Text[,] cells = new Text[Rows, 4];
        Text status, empty;
        LineRenderer laser;
        float prevL, prevR, refreshTimer;
        int fetchId;

        public static RecordsBoard Build(Vector3 floorPos, Vector3 facing, float centerY, string trackId, string trackName, PlayerRig rig)
        {
            var go = new GameObject("Tablon de records");
            facing.y = 0f;
            go.transform.SetPositionAndRotation(floorPos, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var b = go.AddComponent<RecordsBoard>();
            b.trackId = trackId;
            b.rig = rig;
            b.BuildInternal(centerY, trackName);
            Leaderboards.Service.Changed += b.Refresh;
            b.Refresh();
            return b;
        }

        void OnDestroy() => Leaderboards.Service.Changed -= Refresh;

        void BuildInternal(float centerY, string trackName)
        {
            var steel = MaterialLibrary.Lit(new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.7f);
            var frame = MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.4f);
            float w = PanelW * Scale, h = PanelH * Scale;
            float bottom = centerY - h * 0.5f;
            // Atril: dos patas y travesaño, como un panel de boxes.
            foreach (float sx in new[] { -1f, 1f })
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(sx * w * 0.42f, bottom * 0.5f, -0.03f), new Vector3(0.04f, bottom, 0.04f), steel, "Pata");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, 0.25f, -0.03f), new Vector3(w * 0.84f, 0.03f, 0.03f), steel, "Travesano");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, centerY, -0.025f), new Vector3(w + 0.04f, h + 0.04f, 0.05f), frame, "Caja");

            var cgo = new GameObject("Texto", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasRt = (RectTransform)cgo.transform;
            canvasRt.sizeDelta = new Vector2(PanelW, PanelH);
            canvasRt.localScale = Vector3.one * Scale;
            canvasRt.localPosition = new Vector3(0f, centerY, 0.002f);
            canvasRt.localRotation = Quaternion.Euler(0f, 180f, 0f); // se lee desde delante (+Z del tablón)
            var bg = Rect("Fondo", canvasRt, new Vector2(0f, 0f), new Vector2(PanelW, PanelH));
            bg.gameObject.AddComponent<Image>().color = Bg;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var title = Txt(font, T("RÉCORDS"), 56, new Vector2(30f, PanelH - 70f), new Vector2(400f, 64f), Amber, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Txt(font, trackName, 30, new Vector2(30f, PanelH - 112f), new Vector2(PanelW - 60f, 40f), Dim, TextAnchor.MiddleLeft);

            // Pestañas.
            string[] names = { T("AMIGOS"), "GLOBAL" };
            for (int i = 0; i < 2; i++)
            {
                var tab = Rect("Pestana" + names[i], canvasRt, new Vector2(PanelW - 30f - (2 - i) * 190f, PanelH - 92f), new Vector2(180f, 64f));
                tabBg[i] = tab.gameObject.AddComponent<Image>();
                var t = Txt(font, names[i], 32, Vector2.zero, new Vector2(180f, 64f), Color.white, TextAnchor.MiddleCenter, tab);
                t.fontStyle = FontStyle.Bold;
                tabs[i] = tab;
            }

            // Cabecera y filas: POS · PILOTO · COCHE · TIEMPO.
            float[] colX = { 30f, 110f, 470f, 700f };
            float[] colW = { 80f, 350f, 220f, 170f };
            string[] heads = { T("POS"), T("PILOTO"), T("COCHE"), T("TIEMPO") };
            float y0 = PanelH - 175f;
            for (int c = 0; c < 4; c++)
                Txt(font, heads[c], 26, new Vector2(colX[c], y0), new Vector2(colW[c], 36f), Dim, c == 3 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            for (int r = 0; r < Rows; r++)
            {
                float y = y0 - 62f - r * 58f;
                for (int c = 0; c < 4; c++)
                    cells[r, c] = Txt(font, "", 36, new Vector2(colX[c], y), new Vector2(colW[c], 50f), Color.white, c == 3 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            }
            empty = Txt(font, "", 30, new Vector2(30f, y0 - 150f), new Vector2(PanelW - 60f, 80f), Dim, TextAnchor.MiddleCenter);
            status = Txt(font, "", 22, new Vector2(30f, 22f), new Vector2(PanelW - 60f, 34f), Dim, TextAnchor.MiddleLeft);

            laser = new GameObject("LaserRecords").AddComponent<LineRenderer>();
            laser.transform.SetParent(transform, false);
            laser.useWorldSpace = true;
            laser.positionCount = 2;
            laser.widthMultiplier = 0.004f;
            laser.sharedMaterial = MaterialLibrary.Unlit(Blue);
            laser.enabled = false;
            PaintTabs();
        }

        /// <summary>Rectángulo anclado abajo a la izquierda del lienzo (coordenadas en px desde esa esquina).</summary>
        static RectTransform Rect(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text Txt(Font font, string text, int size, Vector2 pos, Vector2 box, Color color, TextAnchor align, RectTransform parent = null)
        {
            var rt = Rect("Texto", parent ?? canvasRt, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        void PaintTabs()
        {
            for (int i = 0; i < 2; i++)
                tabBg[i].color = (int)filter == i ? Blue : new Color(1f, 1f, 1f, 0.1f);
        }

        public void SetFilter(LeaderboardFilter f)
        {
            if (f == filter) return;
            filter = f;
            PaintTabs();
            Refresh();
        }

        public void Refresh()
        {
            var svc = Leaderboards.Service;
            status.text = svc.Status + (svc.IsOnline ? "" : (filter == LeaderboardFilter.Amigos ? T("  ·  amigos al conectar con Meta") : ""));
            int id = ++fetchId;
            svc.Fetch(trackId, filter, Rows, list =>
            {
                if (this == null || id != fetchId) return;
                for (int r = 0; r < Rows; r++)
                {
                    bool has = list != null && r < list.Count;
                    var e = has ? list[r] : default;
                    Color c = has && e.isMe ? Amber : Color.white;
                    cells[r, 0].text = has ? e.rank + "º" : "";
                    cells[r, 1].text = has ? e.player : "";
                    cells[r, 2].text = has ? e.car : "";
                    cells[r, 3].text = has ? RaceController.FormatTime(e.seconds) : "";
                    for (int k = 0; k < 4; k++) cells[r, k].color = k == 0 && !e.isMe ? Dim : c;
                }
                empty.text = list == null || list.Count == 0 ? T("Aún no hay récords en este circuito.\n¡Marca la primera vuelta!") : "";
            });
        }

        void Update()
        {
            // Por si cambia el estado de la conexión, se refresca de vez en cuando.
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) { refreshTimer = 30f; Refresh(); }

            laser.enabled = false;
            bool interact = CanInteract == null || CanInteract();
            if (!interact) return;

            if (XRControllers.XRActive && rig != null)
            {
                XRControllers.Update();
                HandRay(XRNode.RightHand, rig.RightHand, XRControllers.Right.trigger, ref prevR);
                HandRay(XRNode.LeftHand, rig.LeftHand, XRControllers.Left.trigger, ref prevL);
                return;
            }
#if ENABLE_INPUT_SYSTEM
            var ms = Mouse.current;
            if (ms != null && ms.leftButton.wasPressedThisFrame && rig != null)
            {
                int tab = HitTab(rig.Camera.ScreenPointToRay(ms.position.ReadValue()), out _);
                if (tab >= 0) SetFilter((LeaderboardFilter)tab);
            }
#endif
        }

        void HandRay(XRNode node, Transform hand, float trigger, ref float prev)
        {
            bool pressed = trigger > 0.7f && prev <= 0.7f;
            prev = trigger;
            if (hand == null || !hand.gameObject.activeInHierarchy || hand.parent == null) return;
            if (!XRControllers.TryGetAimPose(node, out var p, out var r)) return;
            var ray = new Ray(hand.parent.TransformPoint(p), hand.parent.rotation * (r * Vector3.forward));
            int tab = HitTab(ray, out var point);
            if (tab < -1) return; // no apunta al tablón
            laser.enabled = true;
            laser.SetPosition(0, ray.origin);
            laser.SetPosition(1, point);
            if (tab >= 0 && pressed) SetFilter((LeaderboardFilter)tab);
        }

        /// <summary>Pestaña apuntada (0 o 1), -1 si apunta al tablón pero no a una pestaña, -2 si no apunta.</summary>
        int HitTab(Ray ray, out Vector3 point)
        {
            point = default;
            var plane = new Plane(canvasRt.forward, canvasRt.position);
            if (!plane.Raycast(ray, out float dist) || dist > 6f) return -2;
            point = ray.GetPoint(dist);
            Vector2 local = canvasRt.InverseTransformPoint(point);
            if (!canvasRt.rect.Contains(local)) return -2;
            for (int i = 0; i < 2; i++)
                if (tabs[i].rect.Contains((Vector2)tabs[i].InverseTransformPoint(point))) return i;
            return -1;
        }
    }
}
