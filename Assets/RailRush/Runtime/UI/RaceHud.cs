using System.Text;
using RailRush.Cars;
using RailRush.Modes;
using RailRush.Player;
using RailRush.Race;
using UnityEngine;
using UnityEngine.UI;

namespace RailRush.UI
{
    /// <summary>
    /// Marcador flotante sobre el borde de la mesa, delante del jugador (no pegado a la cara,
    /// por comodidad). Muestra vueltas, tiempos, gatillo y la barra de "tensión" del agarre.
    /// Usa uGUI en el mundo con la fuente integrada para no depender de TextMeshPro.
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        RaceController race;
        PlayerRig rig;
        IPlayArea area;

        Text lapText, timesText, centerText, footerText;
        RectTransform throttleFill, gripFill;
        Image gripImage;
        string message;
        float messageTimer;
        readonly StringBuilder sb = new StringBuilder();

        const float Width = 1100f, Height = 600f, Scale = 0.00036f;

        public static RaceHud Build(RaceController race, PlayerRig rig, IPlayArea area)
        {
            var go = new GameObject("Marcador", typeof(RectTransform));
            var hud = go.AddComponent<RaceHud>();
            hud.race = race;
            hud.rig = rig;
            hud.area = area;
            hud.BuildInternal();
            race.Message += hud.ShowMessage;
            return hud;
        }

        void OnDestroy()
        {
            if (race != null) race.Message -= ShowMessage;
        }

        void BuildInternal()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = rig.Camera;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Width, Height);
            rt.localScale = Vector3.one * Scale;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bg = NewRect("Fondo", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.gameObject.AddComponent<Image>().color = new Color(0.078f, 0.094f, 0.141f, 0.85f); // #141824 (RailRush VR Look)

            // Logotipo oficial (PNG sin fondo) arriba a la izquierda; si no está, el recorte de la portada.
            var logoTex = Resources.Load<Texture2D>("RailRush/Logo");
            var portada = logoTex == null ? Resources.Load<Texture2D>("RailRush/Portada") : null;
            if (logoTex != null || portada != null)
            {
                var logo = NewRect("Logo", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(310f, 142f));
                logo.pivot = new Vector2(0f, 1f);
                var raw = logo.gameObject.AddComponent<RawImage>();
                raw.texture = logoTex != null ? logoTex : portada;
                // Zona central de la portada, donde está el logotipo.
                if (logoTex == null) raw.uvRect = new Rect(0.24f, 0.42f, 0.52f, 0.36f);
            }

            lapText = NewText("Vueltas", font, 60, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(700f, 80f));
            timesText = NewText("Tiempos", font, 40, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(30f, -170f), new Vector2(500f, 250f));
            centerText = NewText("Mensaje", font, 60, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(270f, -100f), new Vector2(520f, 150f));
            centerText.color = new Color(1f, 0.702f, 0.102f); // #FFB31A
            footerText = NewText("Ayuda", font, 28, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(30f, 16f), new Vector2(1040f, 80f));
            footerText.color = new Color(0.7f, 0.75f, 0.85f);

            // Barras: gatillo y tensión del agarre.
            throttleFill = NewBar("Gatillo", new Vector2(700f, -190f), new Color(0.161f, 0.659f, 1f), out _); // #29A8FF
            gripFill = NewBar("Agarre", new Vector2(700f, -250f), new Color(0.3f, 1f, 0.4f), out gripImage);
            var tl = NewText("EtiquetaGatillo", font, 28, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(560f, -175f), new Vector2(140f, 40f));
            tl.text = "Gatillo";
            var gl = NewText("EtiquetaAgarre", font, 28, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(560f, -235f), new Vector2(140f, 40f));
            gl.text = "Agarre";
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text NewText(string name, Font font, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = NewRect(name, transform, anchor, anchor, pos, box);
            rt.pivot = anchor;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            // Nunca se sale de su caja: ajusta el tamaño de letra si el texto no cabe.
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        RectTransform NewBar(string name, Vector2 pos, Color color, out Image fillImage)
        {
            var back = NewRect(name, transform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(360f, 34f));
            back.pivot = new Vector2(0f, 0.5f);
            back.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            var fill = NewRect("Relleno", back, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 0f));
            fill.pivot = new Vector2(0f, 0.5f);
            fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = color;
            fillImage.raycastTarget = false;
            return fill;
        }

        void ShowMessage(string text, float seconds)
        {
            message = text;
            messageTimer = seconds;
        }

        void LateUpdate()
        {
            FollowPlayer();
            var p = race.Player;
            if (p == null) return;
            var car = p.Car;

            lapText.text = race.Phase == RacePhase.Countdown
                ? $"0 / {race.totalLaps}"
                : $"Vuelta {Mathf.Min(p.LapsCompleted + 1, race.totalLaps)} / {race.totalLaps}";

            sb.Clear();
            sb.Append("Actual  ").AppendLine(RaceController.FormatTime(race.Phase == RacePhase.Racing ? p.CurrentLapTime : 0f));
            sb.Append("Última  ").AppendLine(RaceController.FormatTime(p.LastLapTime));
            sb.Append("Mejor   ").AppendLine(RaceController.FormatTime(p.BestLapTime));
            sb.Append("Salidas ").Append(p.Deslots);
            timesText.text = sb.ToString();

            // Barras.
            throttleFill.sizeDelta = new Vector2(360f * car.Throttle, 0f);
            float grip = car.State == CarState.OnTrack ? Mathf.Clamp01(car.GripRatio / (1f + car.Spec.slideMargin)) : 1f;
            gripFill.sizeDelta = new Vector2(360f * grip, 0f);
            gripImage.color = car.GripRatio < 0.85f ? new Color(0.3f, 1f, 0.4f)
                : car.GripRatio < 1f ? new Color(1f, 0.702f, 0.102f) : new Color(1f, 0.25f, 0.2f);

            // Mensaje central.
            if (race.Phase == RacePhase.Countdown)
            {
                centerText.text = race.LightStage >= 1 && race.LightStage <= 3 ? (4 - race.LightStage).ToString() : "";
            }
            else if (race.Phase == RacePhase.Finished && messageTimer <= 0f)
            {
                centerText.text = $"Total {RaceController.FormatTime(p.TotalTime)}";
            }
            else
            {
                messageTimer -= Time.unscaledDeltaTime;
                centerText.text = messageTimer > 0f ? message : (car.LaneChangeArmed ? "Cambio de carril preparado" : "");
            }

            footerText.text = race.Phase == RacePhase.Finished
                ? "A / X o Intro: correr otra vez\nMenú o Esc: menú principal"
                : "Gatillo: acelerar   A/X: recolocar   B/Y: cambio de carril\nJoystick: lado de la mesa / altura   Menú: menú principal";
        }

        bool placed;

        void FollowPlayer()
        {
            if (rig == null || area == null) return;
            // Un poco por debajo de la mirada y a la izquierda, para no tapar la pista cercana.
            // Sigue a la cabeza con retraso, nunca pegado a la cara.
            Vector3 fwd = rig.Head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = rig.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 target = rig.Head.position + fwd * 0.6f - right * 0.32f;
            target.y = Mathf.Max(area.Surface.position.y + 0.25f, rig.Head.position.y - 0.42f);
            Vector3 toPanel = target - rig.Head.position;
            toPanel.y = 0f;
            var look = Quaternion.LookRotation(toPanel.normalized, Vector3.up) * Quaternion.Euler(25f, 0f, 0f);
            float k = placed ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f) : 1f;
            placed = true;
            transform.position = Vector3.Lerp(transform.position, target, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, k);
        }

    }
}
