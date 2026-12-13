using UnityEngine;
using UnityEngine.UI;

namespace GHTimers
{
    internal static class ToolControls
    {
        internal static readonly Color ButtonColor = new Color(0.25f, 0.28f, 0.21f, 0.98f);
        internal static readonly Color ActiveTabColor = new Color(0.39f, 0.43f, 0.26f, 1f);

        internal static RectTransform PlaceControl(Transform parent, string name, float width, float height,
            float x, float top)
        {
            var rect = CreateRect(parent, name, new Vector2(width, height));
            PlaceRow(rect, top);
            rect.anchoredPosition += Vector2.right * x;
            return rect;
        }

        internal static void PlaceRow(RectTransform row, float top)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -top);
        }

        internal static Text AddButton(RectTransform rect, string caption, UnityEngine.Events.UnityAction action)
        {
            var background = rect.gameObject.AddComponent<Image>();
            background.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(action);

            var textRect = CreateRect(rect, "Label", Vector2.zero);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(4f, 0f);
            textRect.offsetMax = new Vector2(-4f, 0f);
            Text label = AddText(textRect, TextAnchor.MiddleCenter);
            label.text = caption;
            return label;
        }

        internal static Text AddText(RectTransform rect, TextAnchor align)
        {
            var text = rect.gameObject.AddComponent<Text>();
            NativeHudFont.Apply(text);
            text.fontSize = 15;
            text.alignment = align;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        internal static RectTransform CreateRect(Transform parent, string name, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }
    }
}
