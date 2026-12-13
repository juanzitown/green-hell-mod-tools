using UnityEngine;
using UnityEngine.UI;
using static GHTimers.ToolControls;

namespace GHTimers
{
    internal sealed class ToolPageScroll
    {
        private const float Height = 244f;
        private readonly ScrollRect _scroll;
        private readonly RectTransform _track;
        internal readonly RectTransform Content;

        internal ToolPageScroll(RectTransform page)
        {
            var viewport = PlaceControl(page, "Tab viewport", 520f, Height, -5f, 4f);
            viewport.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.15f, 0.11f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Content = PlaceControl(viewport, "Tab content", 520f, Height, 0f, 0f);

            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = Content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 32f;

            _track = PlaceControl(page, "Tab scrollbar", 10f, Height, 262f, 4f);
            _track.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.15f, 0.11f);
            var handle = CreateRect(_track, "Scroll handle", Vector2.zero);
            var grip = handle.gameObject.AddComponent<Image>();
            grip.color = ActiveTabColor;
            var scrollbar = _track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = grip;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            _scroll.verticalScrollbar = scrollbar;
            _track.gameObject.SetActive(false);
        }

        internal void SetContentHeight(float height)
        {
            _scroll.StopMovement();
            Content.sizeDelta = new Vector2(Content.sizeDelta.x, Mathf.Max(Height, height));
            Content.anchoredPosition = new Vector2(0f,
                Mathf.Clamp(Content.anchoredPosition.y, 0f, Mathf.Max(0f, height - Height)));
            _track.gameObject.SetActive(height > Height);
        }
    }
}
