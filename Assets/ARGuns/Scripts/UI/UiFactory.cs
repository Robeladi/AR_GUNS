using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>Crea l'interfaccia via codice, così il prototipo non dipende da prefab UI.</summary>
    public static class UiFactory
    {
        static Font font;
        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color,
            Vector2 offMin = default, Vector2 offMax = default)
        {
            var rt = Rect(parent, name, aMin, aMax, offMin, offMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor align,
            Vector2 aMin, Vector2 aMax, Vector2 offMin = default, Vector2 offMax = default)
        {
            var rt = Rect(parent, name, aMin, aMax, offMin, offMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.8f);
            return t;
        }

        public static Button Button(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax,
            UnityAction onClick, Vector2 offMin = default, Vector2 offMax = default, int fontSize = 34)
        {
            var img = Panel(parent, name, aMin, aMax, new Color(0.1f, 0.1f, 0.1f, 0.65f), offMin, offMax);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.highlightedColor = new Color(1, 1, 1, 0.9f);
            cols.pressedColor = new Color(1, 0.6f, 0.2f, 1f);
            b.colors = cols;
            b.onClick.AddListener(() => AudioFx.Play(SoundBank.UiClick, 0.5f));
            if (onClick != null) b.onClick.AddListener(onClick);
            Label(img.transform, "Text", text, fontSize, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            return b;
        }

        public static HoldButton HoldButton(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax,
            Vector2 offMin = default, Vector2 offMax = default, int fontSize = 40)
        {
            var img = Panel(parent, name, aMin, aMax, new Color(0.8f, 0.15f, 0.1f, 0.55f), offMin, offMax);
            img.raycastTarget = true;
            var hb = img.gameObject.AddComponent<HoldButton>();
            Label(img.transform, "Text", text, fontSize, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            return hb;
        }

        public static InputField Input(Transform parent, string name, string placeholder, Vector2 aMin, Vector2 aMax,
            Vector2 offMin = default, Vector2 offMax = default)
        {
            var img = Panel(parent, name, aMin, aMax, new Color(1, 1, 1, 0.9f), offMin, offMax);
            img.raycastTarget = true;
            var field = img.gameObject.AddComponent<InputField>();
            var ph = Label(img.transform, "Placeholder", placeholder, 32, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            ph.color = new Color(0, 0, 0, 0.4f);
            var txt = Label(img.transform, "Text", "", 32, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            txt.color = Color.black;
            txt.supportRichText = false;
            UnityEngine.Object.Destroy(txt.GetComponent<Shadow>());
            UnityEngine.Object.Destroy(ph.GetComponent<Shadow>());
            field.textComponent = txt;
            field.placeholder = ph;
            field.contentType = InputField.ContentType.Standard;
            return field;
        }

        public static void SetButtonLabel(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        public static Canvas CreateCanvas(string name, int sortOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 1f;
            EnsureEventSystem();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
    }

    /// <summary>Pulsante "tieni premuto" (grilletto).</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }
        public event Action Pressed;

        public void OnPointerDown(PointerEventData e) { IsHeld = true; Pressed?.Invoke(); }
        public void OnPointerUp(PointerEventData e) => IsHeld = false;
        public void OnPointerExit(PointerEventData e) => IsHeld = false;
        void OnDisable() => IsHeld = false;
    }
}
