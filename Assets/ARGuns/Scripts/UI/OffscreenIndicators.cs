using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Frecce sul bordo dello schermo che indicano dove si trovano i bersagli e i droni fuori visuale.
    /// Colore per tipo (kamikaze giallo e lampeggiante, cecchino rosa, boss viola); i civili non vengono indicati.
    /// </summary>
    public class OffscreenIndicators
    {
        const int Max = 10;
        const float Margin = 70f;
        readonly RectTransform parent;
        readonly List<Image> arrows = new();
        static Sprite arrowSprite;

        public OffscreenIndicators(RectTransform parent)
        {
            this.parent = parent;
            arrowSprite ??= MakeArrow();
            for (int i = 0; i < Max; i++)
            {
                var img = UiFactory.Panel(parent, "Arrow" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white, new Vector2(-30, -30), new Vector2(30, 30));
                img.sprite = arrowSprite;
                img.raycastTarget = false;
                img.enabled = false;
                arrows.Add(img);
            }
        }

        public void Update(Camera cam, bool active)
        {
            int n = 0;
            var space = SharedSpace.Instance;
            if (active && cam && space && space.IsCalibrated)
            {
                Vector2 half = parent.rect.size * 0.5f - new Vector2(Margin, Margin);
                foreach (var t in SoloTarget.All)
                {
                    if (n >= Max) break;
                    if (!t || t.Dead || !t.ShowIndicator) continue;
                    Vector3 vp = cam.WorldToViewportPoint(space.SharedToWorldPoint(t.SharedPos));
                    bool onScreen = vp.z > 0 && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.03f && vp.y < 0.97f;
                    if (onScreen) continue;
                    Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
                    if (vp.z < 0) v = -v; // dietro di te: la proiezione è ribaltata
                    if (v.sqrMagnitude < 1e-6f) v = Vector2.down;
                    // Porta il punto sul bordo del rettangolo dello schermo.
                    Vector2 dir = new Vector2(v.x * parent.rect.width, v.y * parent.rect.height).normalized;
                    float k = Mathf.Min(Mathf.Abs(dir.x) > 1e-4f ? half.x / Mathf.Abs(dir.x) : float.MaxValue,
                                        Mathf.Abs(dir.y) > 1e-4f ? half.y / Mathf.Abs(dir.y) : float.MaxValue);
                    var img = arrows[n++];
                    img.enabled = true;
                    img.rectTransform.anchoredPosition = dir * k;
                    img.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                    Color c = t.IndicatorColor;
                    bool urgent = t is Drone d && d.Kind == DroneKind.Kamikaze;
                    float pulse = urgent ? 1f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 10f)) : 1f;
                    img.rectTransform.localScale = Vector3.one * pulse;
                    img.color = new Color(c.r, c.g, c.b, 0.9f);
                }
            }
            for (int i = n; i < Max; i++) arrows[i].enabled = false;
        }

        /// <summary>Freccia (triangolo che punta a destra) con bordo scuro, disegnata via codice.</summary>
        static Sprite MakeArrow()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s - 0.5f;
                    // Triangolo: punta a destra (u=0.95), base a u=0.15.
                    float w = Mathf.InverseLerp(0.95f, 0.15f, u) * 0.42f;
                    bool inside = u > 0.15f && u < 0.95f && Mathf.Abs(v) < w;
                    float wi = Mathf.InverseLerp(0.88f, 0.22f, u) * 0.34f;
                    bool core = u > 0.22f && u < 0.88f && Mathf.Abs(v) < wi;
                    px[y * s + x] = core ? new Color32(255, 255, 255, 255) : inside ? new Color32(30, 30, 30, 200) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }
    }
}
