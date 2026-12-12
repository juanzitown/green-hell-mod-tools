using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class BackpackDiagnostics
    {
        private static readonly FieldInfo PocketImages = AccessTools.Field(typeof(HUDBackpack), "m_PocketImages");
        private static readonly FieldInfo PocketKind = PocketImages == null ? null :
            AccessTools.Field(PocketImages.FieldType.GetGenericArguments()[0], "pocket");
        private static readonly FieldInfo PocketIcon = PocketImages == null ? null :
            AccessTools.Field(PocketImages.FieldType.GetGenericArguments()[0], "icon");
        private static RectTransform _tab;
        private static RectTransform _panel;
        private static Canvas _canvas;
        private static Text _godModeLabel;
        private static Text _demolitionLabel;
        private static Text _highlightLabel;
        private static Text _campfireLabel;
        private static Text _handCapacityLabel;
        private static Text _cargoCapacityLabel;
        private static Text _fruitStatus;
        private static bool _blockedInventoryClick;
        private static Sprite _gearSprite;

        internal static void Update()
        {
            var bag = Inventory3DManager.Get();
            var hud = HUDBackpack.Get();
            if (!bag || !hud || !hud.isActiveAndEnabled || !bag.IsActive() || bag.m_CarriedItem)
            {
                if (_tab)
                    _tab.gameObject.SetActive(false);
                ClosePanel();
                return;
            }

            if (!_tab && !CreateTab(hud))
                return;

            if (!_tab.gameObject.activeSelf)
                _tab.gameObject.SetActive(true);

            if (_panel.gameObject.activeSelf)
                Refresh();
        }

        private static bool CreateTab(HUDBackpack hud)
        {
            var pockets = PocketImages == null ? null : PocketImages.GetValue(hud) as IList;
            if (pockets == null || PocketKind == null || PocketIcon == null)
                return false;

            RawImage fireIcon = null;
            foreach (object pocket in pockets)
            {
                if (pocket != null && (Enums.BackpackPocket)PocketKind.GetValue(pocket) == Enums.BackpackPocket.Right)
                {
                    fireIcon = PocketIcon.GetValue(pocket) as RawImage;
                    if (fireIcon)
                        break;
                }
            }
            if (!fireIcon)
                return false;

            var anchor = fireIcon.rectTransform;
            _canvas = fireIcon.canvas;
            _tab = CreateRect(anchor, "Mod Tools", new Vector2(25f, 25f));
            _tab.anchorMin = _tab.anchorMax = new Vector2(1f, 0.5f);
            _tab.pivot = new Vector2(0f, 0.5f);
            _tab.anchoredPosition = new Vector2(8f, 0f);
            AddGearButton();

            var panelParent = _canvas ? _canvas.rootCanvas.transform : hud.transform;
            _panel = CreateRect(panelParent, "Mod Tools", new Vector2(540f, 276f));
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = Vector2.zero;
            _panel.SetAsLastSibling();
            _panel.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.10f, 0.08f, 0.97f);

            var title = CreateRect(_panel, "Settings heading", new Vector2(210f, 24f));
            PlaceRow(title, 10f);
            AddText(title, TextAnchor.MiddleCenter).text = "Mod Tools";
            var close = CreateRect(_panel, "Close settings", new Vector2(26f, 24f));
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
            close.anchoredPosition = new Vector2(-8f, -8f);
            AddButton(close, "×", ClosePanel);
            const float left = -128f;
            const float right = 128f;
            _godModeLabel = AddRow(_panel, left, 44f, BackpackTools.ToggleGodMode);
            _demolitionLabel = AddRow(_panel, left, 80f, BackpackTools.ToggleDemolition);
            _highlightLabel = AddRow(_panel, left, 116f, InvisibleObjectHighlights.Toggle);
            _campfireLabel = AddRow(_panel, right, 44f, CampfireClock.Toggle);
            _handCapacityLabel = AddRow(_panel, right, 80f, CarryCapacity.Toggle);
            _cargoCapacityLabel = AddRow(_panel, right, 116f, SleighCapacity.Toggle);

            var help = CreateRect(_panel, "Capacity limits", new Vector2(500f, 22f));
            PlaceRow(help, 154f);
            var hint = AddText(help, TextAnchor.MiddleCenter);
            hint.fontSize = 12;
            hint.text = "Solo hand limits: mud 3, logs 5, long sticks 10. Sleigh cargo: 3×.";

            AddRow(_panel, left, 187f, () => SpawnFruit(Enums.ItemID.Banana, "Banana"), "Spawn Banana");
            AddRow(_panel, right, 187f, () => SpawnFruit(Enums.ItemID.Brazil_nut, "Brazil nut"), "Spawn Nuts");
            var status = CreateRect(_panel, "Fruit spawn status", new Vector2(500f, 24f));
            PlaceRow(status, 224f);
            _fruitStatus = AddText(status, TextAnchor.MiddleCenter);
            _fruitStatus.fontSize = 13;
            ClosePanel();
            return true;
        }

        private static void SpawnFruit(Enums.ItemID fruit, string name)
        {
            _fruitStatus.text = WildFruitSpawner.Spawn(fruit, name);
        }

        private static Text AddRow(RectTransform page, float x, float top, UnityEngine.Events.UnityAction action,
            string caption = "")
        {
            var row = CreateRect(page, "Settings button", new Vector2(244f, 30f));
            PlaceRow(row, top);
            row.anchoredPosition += Vector2.right * x;
            return AddButton(row, caption, action);
        }

        private static void AddGearButton()
        {
            var icon = _tab.gameObject.AddComponent<Image>();
            icon.sprite = GetGearSprite();
            icon.color = new Color(0.88f, 0.87f, 0.76f);
            var button = _tab.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            button.onClick.AddListener(TogglePanel);
        }

        private static Sprite GetGearSprite()
        {
            if (_gearSprite)
                return _gearSprite;

            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size / 2f;
                float dy = y + 0.5f - size / 2f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float tooth = Mathf.Cos(8f * Mathf.Atan2(dy, dx));
                float edge = tooth > 0.25f ? 21f : 16.5f;
                float alpha = Mathf.Clamp01(Mathf.Min(edge - radius, radius - 7.5f));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            _gearSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _gearSprite;
        }

        private static void PlaceRow(RectTransform row, float top)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -top);
        }

        private static Text AddButton(RectTransform rect, string caption, UnityEngine.Events.UnityAction action)
        {
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(0.25f, 0.28f, 0.21f, 0.98f);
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

        private static Text AddText(RectTransform rect, TextAnchor align)
        {
            var text = rect.gameObject.AddComponent<Text>();
            NativeHudFont.Apply(text);
            text.fontSize = 15;
            text.alignment = align;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        private static void Refresh()
        {
            _godModeLabel.text = BackpackTools.GodMode ? "God mode: ON" : "God mode: OFF";
            _demolitionLabel.text = BackpackTools.DemolitionMode ? "Demolition mode: ON" : "Demolition mode: OFF";
            _highlightLabel.text = InvisibleObjectHighlights.Enabled ? "Highlight invisible objects: ON" : "Highlight invisible objects: OFF";
            _campfireLabel.text = CampfireClock.Enabled ? "Campfire clock: ON" : "Campfire clock: OFF";
            _handCapacityLabel.text = CarryCapacity.Enabled ? "Hand capacity: ON" : "Hand capacity: OFF";
            _cargoCapacityLabel.text = SleighCapacity.Enabled ? "Cargo capacity: ON" : "Cargo capacity: OFF";
        }

        private static void TogglePanel()
        {
            _panel.gameObject.SetActive(!_panel.gameObject.activeSelf);
            if (_panel.gameObject.activeSelf)
                Refresh();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(HUDBackpack), nameof(HUDBackpack.OnPocketClick))]
        private static void ClosePanel()
        {
            if (_panel)
                _panel.gameObject.SetActive(false);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory3DManager), nameof(Inventory3DManager.OnLMouseDown))]
        private static bool RoutePointerDown(Inventory3DManager __instance)
        {
            _blockedInventoryClick = !__instance.m_CarriedItem && (ContainsPointer(_tab) || ContainsPointer(_panel));
            return !_blockedInventoryClick;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory3DManager), "OnLMouseUp")]
        private static bool RoutePointerUp()
        {
            bool allow = !_blockedInventoryClick;
            _blockedInventoryClick = false;
            return allow;
        }

        private static bool ContainsPointer(RectTransform rect)
        {
            if (!rect || !rect.gameObject.activeInHierarchy || !_canvas)
                return false;

            var canvas = _canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, camera);
        }

        internal static void Remove()
        {
            if (_tab)
                Object.Destroy(_tab.gameObject);
            if (_panel)
                Object.Destroy(_panel.gameObject);
            if (_gearSprite)
            {
                Object.Destroy(_gearSprite.texture);
                Object.Destroy(_gearSprite);
            }
            _tab = _panel = null;
        }
    }
}
