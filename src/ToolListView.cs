using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static GHTimers.ToolControls;

namespace GHTimers
{
    internal sealed class ToolListView
    {
        internal struct RowAction
        {
            internal readonly string Label;
            internal readonly UnityAction Click;

            internal RowAction(string label, UnityAction click)
            {
                Label = label;
                Click = click;
            }
        }

        private const float Width = 500f;
        private const float ButtonWidth = 122f;
        private readonly RectTransform _content;
        private float _top;
        internal float Height => _top;

        internal ToolListView(RectTransform pageContent, float top)
        {
            _content = PlaceControl(pageContent, "List rows", Width, 0f, 0f, top);
        }

        internal void Rebuild(Action<ToolListView> populate)
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            _top = 4f;
            populate(this);
            _content.sizeDelta = new Vector2(Width, _top);
        }

        internal void AddSection(string title)
        {
            var label = CreateLabel(title, 16f, Width - 32f, 24f);
            label.color = new Color(0.80f, 0.86f, 0.58f);
            _top += 28f;
        }

        internal Text AddRow(string caption, Sprite sprite, params RowAction[] actions)
        {
            float left = 16f;
            if (sprite)
            {
                var icon = PlaceControl(_content, "Item icon", 24f, 24f, left + 12f - Width * 0.5f, _top + 2f)
                    .gameObject.AddComponent<Image>();
                icon.sprite = sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                left += 32f;
            }

            CreateLabel(caption, left, Width - left - 10f - actions.Length * (ButtonWidth + 6f), 28f);
            Text actionLabel = null;
            for (int i = 0; i < actions.Length; i++)
            {
                var action = actions[i];
                float x = Width * 0.5f - 4f - ButtonWidth * 0.5f - (actions.Length - i - 1) * (ButtonWidth + 6f);
                actionLabel = AddButton(PlaceControl(_content, action.Label, ButtonWidth, 28f, x, _top),
                    action.Label, action.Click);
            }
            _top += 34f;
            return actionLabel;
        }

        internal void AddStepper(string caption, Func<string> readValue, Action<int> shift)
        {
            const float arrowWidth = 34f;
            float right = Width * 0.5f - 4f;
            CreateLabel(caption, 16f, Width - 148f, 28f);
            var value = CreateLabel(readValue(), Width - ButtonWidth - 4f + arrowWidth, ButtonWidth - 2f * arrowWidth, 28f);
            value.alignment = TextAnchor.MiddleCenter;
            AddButton(PlaceControl(_content, caption + " decrease", arrowWidth, 28f, right - ButtonWidth + arrowWidth / 2f,
                _top), "−", () => { shift(-1); value.text = readValue(); });
            AddButton(PlaceControl(_content, caption + " increase", arrowWidth, 28f, right - arrowWidth / 2f, _top),
                "+", () => { shift(1); value.text = readValue(); });
            _top += 34f;
        }

        private Text CreateLabel(string caption, float left, float width, float height)
        {
            var rect = PlaceControl(_content, "List label", width, height, left + (width - Width) * 0.5f, _top);
            var label = AddText(rect, TextAnchor.MiddleLeft);
            label.fontSize = 13;
            label.text = caption;
            return label;
        }
    }
}
