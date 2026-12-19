using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Mirino dinamico: croce (pistola, SMG, fucile d'assalto, mitragliatrice), cerchio largo (pompa),
    /// puntino (fucile di precisione). Si allarga con la dispersione reale dell'arma (raffica + movimento).
    /// Mirando con un'ottica viene sostituito dal red dot o dal reticolo ACOG (senza bordo nero).
    /// </summary>
    public class DynamicCrosshair
    {
        const float LineLength = 22f;
        const float LineWidth = 4f;
        const int CircleDots = 16;

        readonly RectTransform root;
        readonly RectTransform cross, circle, dot, redDot, acog;
        readonly RectTransform[] lines = new RectTransform[4];
        readonly RectTransform[] ringDots = new RectTransform[CircleDots];
        readonly List<Image> tinted = new();

        public RectTransform Root => root;

        public DynamicCrosshair(Transform parent)
        {
            var c = new Vector2(0.5f, 0.5f);
            root = UiFactory.Rect(parent, "Crosshair", c, c, Vector2.zero, Vector2.zero);

            // Croce: 4 trattini che si allontanano dal centro.
            cross = UiFactory.Rect(root, "Cross", c, c, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                var img = UiFactory.Panel(cross, "Line" + i, c, c, Color.white);
                lines[i] = img.rectTransform;
                tinted.Add(img);
            }
            tinted.Add(UiFactory.Panel(cross, "Center", c, c, Color.white, new Vector2(-2, -2), new Vector2(2, 2)));

            // Cerchio: anello di puntini.
            circle = UiFactory.Rect(root, "Circle", c, c, Vector2.zero, Vector2.zero);
            for (int i = 0; i < CircleDots; i++)
            {
                var img = UiFactory.Panel(circle, "Dot" + i, c, c, Color.white, new Vector2(-3, -3), new Vector2(3, 3));
                ringDots[i] = img.rectTransform;
                tinted.Add(img);
            }
            tinted.Add(UiFactory.Panel(circle, "Center", c, c, Color.white, new Vector2(-2, -2), new Vector2(2, 2)));

            // Puntino.
            dot = UiFactory.Rect(root, "Dot", c, c, Vector2.zero, Vector2.zero);
            tinted.Add(UiFactory.Panel(dot, "D", c, c, Color.white, new Vector2(-4, -4), new Vector2(4, 4)));

            // Red dot: punto rosso luminoso dentro una cornice sottile.
            redDot = UiFactory.Rect(root, "RedDot", c, c, Vector2.zero, Vector2.zero);
            var frame = new Color(0.05f, 0.05f, 0.05f, 0.55f);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 120f;
                UiFactory.Panel(redDot, "F" + i, c, c, frame, p - new Vector2(4, 4), p + new Vector2(4, 4));
            }
            UiFactory.Panel(redDot, "Glow", c, c, new Color(1f, 0.1f, 0.05f, 0.35f), new Vector2(-9, -9), new Vector2(9, 9));
            UiFactory.Panel(redDot, "Dot", c, c, new Color(1f, 0.15f, 0.1f, 1f), new Vector2(-5, -5), new Vector2(5, 5));

            // ACOG: reticolo a punta (chevron) con linea di caduta sotto, senza bordo nero.
            acog = UiFactory.Rect(root, "Acog", c, c, Vector2.zero, Vector2.zero);
            var amber = new Color(1f, 0.35f, 0.1f, 0.95f);
            var left = UiFactory.Panel(acog, "ChevL", c, c, amber, new Vector2(-3, -26), new Vector2(3, 0)).rectTransform;
            left.pivot = new Vector2(0.5f, 1f);
            left.anchoredPosition = Vector2.zero;
            left.sizeDelta = new Vector2(5, 30);
            left.localRotation = Quaternion.Euler(0, 0, -35f);
            var right = UiFactory.Panel(acog, "ChevR", c, c, amber, new Vector2(-3, -26), new Vector2(3, 0)).rectTransform;
            right.pivot = new Vector2(0.5f, 1f);
            right.anchoredPosition = Vector2.zero;
            right.sizeDelta = new Vector2(5, 30);
            right.localRotation = Quaternion.Euler(0, 0, 35f);
            var dark = new Color(0f, 0f, 0f, 0.75f);
            UiFactory.Panel(acog, "Drop", c, c, dark, new Vector2(-1.5f, -260), new Vector2(1.5f, -40));
            for (int i = 1; i <= 4; i++)
                UiFactory.Panel(acog, "Tick" + i, c, c, dark, new Vector2(-14 + i * 2, -40 - i * 50 - 1.5f), new Vector2(14 - i * 2, -40 - i * 50 + 1.5f));
            UiFactory.Panel(acog, "HL", c, c, dark, new Vector2(-400, -1.5f), new Vector2(-60, 1.5f));
            UiFactory.Panel(acog, "HR", c, c, dark, new Vector2(60, -1.5f), new Vector2(400, 1.5f));
        }

        /// <summary>
        /// spreadDeg: dispersione in gradi; zoom: ingrandimento attuale; aimAmount 0..1; recoil 0..1 (animazione).
        /// </summary>
        public void Refresh(WeaponData w, float spreadDeg, float zoom, float aimAmount, float recoil, Color color, Camera cam)
        {
            bool sight = w.Sight != SightType.None && aimAmount > 0.6f;
            redDot.gameObject.SetActive(sight && w.Sight == SightType.RedDot);
            acog.gameObject.SetActive(sight && w.Sight == SightType.Acog);
            cross.gameObject.SetActive(!sight && w.Crosshair == CrosshairStyle.Cross);
            circle.gameObject.SetActive(!sight && w.Crosshair == CrosshairStyle.Circle);
            dot.gameObject.SetActive(!sight && w.Crosshair == CrosshairStyle.Dot);
            if (sight) return;

            // Raggio sullo schermo (unità del canvas, alto 1080) che corrisponde alla dispersione.
            float vHalf = (cam ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float radius = Mathf.Tan(spreadDeg * Mathf.Deg2Rad) / Mathf.Tan(vHalf) * 540f * zoom;
            radius += recoil * w.Recoil * 0.4f;
            radius = Mathf.Clamp(radius, 6f, 420f);

            if (w.Crosshair == CrosshairStyle.Cross)
            {
                for (int i = 0; i < 4; i++)
                {
                    bool vertical = i < 2;
                    float sign = i % 2 == 0 ? 1f : -1f;
                    var rt = lines[i];
                    rt.sizeDelta = vertical ? new Vector2(LineWidth, LineLength) : new Vector2(LineLength, LineWidth);
                    float off = radius + LineLength * 0.5f;
                    rt.anchoredPosition = vertical ? new Vector2(0, sign * off) : new Vector2(sign * off, 0);
                }
            }
            else if (w.Crosshair == CrosshairStyle.Circle)
            {
                for (int i = 0; i < CircleDots; i++)
                {
                    float a = i / (float)CircleDots * Mathf.PI * 2f;
                    ringDots[i].anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                }
            }
            else
            {
                // Puntino: cresce un po' con la dispersione, per far capire che senza ottica è impreciso.
                dot.localScale = Vector3.one * Mathf.Clamp(1f + radius / 60f, 1f, 3f);
            }

            foreach (var img in tinted) img.color = color;
        }
    }
}
