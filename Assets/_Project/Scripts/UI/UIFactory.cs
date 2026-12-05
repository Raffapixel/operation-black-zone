using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlackZone
{
    /// <summary>Small helpers to build the "command terminal" UI in code (no prefabs needed).</summary>
    public static class UIFactory
    {
        public static readonly Color PanelBg = new Color(0.035f, 0.045f, 0.045f, 0.82f);
        public static readonly Color Frame = new Color(0.78f, 0.66f, 0.36f, 0.85f);
        public static readonly Color Olive = new Color(0.56f, 0.62f, 0.4f, 1f);
        public static readonly Color TextMain = new Color(0.88f, 0.9f, 0.84f, 1f);
        public static readonly Color TextDim = new Color(0.62f, 0.65f, 0.6f, 1f);
        public static readonly Color Danger = new Color(0.9f, 0.32f, 0.25f, 1f);

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null)
                {
#if UNITY_2022_2_OR_NEWER
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
                }
                return font;
            }
        }

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.6f;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        public static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image AddImage(RectTransform rt, Color color, Sprite sprite = null, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image Panel(RectTransform rt, bool framed = true)
        {
            var img = AddImage(rt, PanelBg);
            if (framed)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(Frame.r, Frame.g, Frame.b, 0.45f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, TextAnchor align, Color color,
                                 Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, pivot, pos, sizeDelta);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string label, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size,
                                    Action onClick, Sprite sprite = null)
        {
            var rt = MakeRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var img = AddImage(rt, PanelBg, sprite, true);
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = Frame;
            o.effectDistance = new Vector2(2f, -2f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.75f, 0.7f, 0.55f, 1f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Label("Label", rt, label, fontSize, TextAnchor.MiddleCenter, TextMain, Vector2.zero, Vector2.one,
                  new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return b;
        }

        /// <summary>A horizontal fill bar (background + left-anchored fill). Returns the fill image.</summary>
        public static Image Bar(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var bg = MakeRect(name, parent, anchor, anchor, pivot, pos, size);
            AddImage(bg, new Color(0f, 0f, 0f, 0.55f));
            var f = MakeRect("Fill", bg, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            f.offsetMin = new Vector2(2, 2);
            f.offsetMax = new Vector2(-2, -2);
            var img = AddImage(f, fill, ProceduralArt.Square);
            img.type = UnityEngine.UI.Image.Type.Filled;
            img.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            return img;
        }
    }
}
