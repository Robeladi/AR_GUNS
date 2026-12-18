using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Etichetta sopra la testa dell'avversario (nome + barra della salute).
    /// Serve anche per verificare a occhio che la calibrazione sia buona: deve stare sopra la sua testa.
    /// </summary>
    public class RemotePlayerMarker : MonoBehaviour
    {
        PlayerNet player;
        Image healthFill;
        Text label;
        Canvas canvas;

        public static RemotePlayerMarker Create(PlayerNet p)
        {
            var go = new GameObject($"Marker {p.OwnerClientId}");
            var m = go.AddComponent<RemotePlayerMarker>();
            m.player = p;
            m.Build();
            return m;
        }

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(400, 120);
            rt.localScale = Vector3.one * 0.001f; // 400 px = 40 cm
            label = UiFactory.Label(transform, "Name", "", 48, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), Vector2.one);
            UiFactory.Panel(transform, "HealthBg", Vector2.zero, new Vector2(1, 0.4f), new Color(0, 0, 0, 0.6f));
            healthFill = UiFactory.Panel(transform, "HealthFill", Vector2.zero, new Vector2(1, 0.4f), new Color(0.2f, 0.9f, 0.3f, 0.9f));
            healthFill.rectTransform.pivot = new Vector2(0, 0.5f);
        }

        void LateUpdate()
        {
            var space = SharedSpace.Instance;
            var cam = Camera.main;
            bool visible = player && space && space.IsCalibrated && player.Calibrated.Value && player.Alive.Value && cam;
            canvas.enabled = visible;
            if (!visible) return;

            var shape = player.HitShape;
            transform.position = space.SharedToWorldPoint(shape.Head + Vector3.up * 0.35f);
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);

            float h = player.Health.Value / (float)GameConfig.MaxHealth;
            healthFill.rectTransform.anchorMax = new Vector2(h, 0.4f);
            healthFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.1f), new Color(0.2f, 0.9f, 0.3f), h);
            label.text = player.DisplayName;
        }
    }
}
