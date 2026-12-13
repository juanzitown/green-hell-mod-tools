using System.Collections;
using System.Collections.Generic;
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
        private static readonly FieldInfo ItemIcons = AccessTools.Field(typeof(ItemsManager), "m_ItemIconsSprites");
        private static readonly Color ButtonColor = new Color(0.25f, 0.28f, 0.21f, 0.98f);
        private static readonly Color ActiveTabColor = new Color(0.39f, 0.43f, 0.26f, 1f);
        private static readonly string[] PageNames = { "General", "Carry", "Spawner" };
        private static readonly RectTransform[] Pages = new RectTransform[PageNames.Length];
        private static readonly Image[] PageButtons = new Image[PageNames.Length];

        private sealed class SpawnChoice
        {
            internal readonly Enums.ItemID Id;
            internal readonly string Label;

            internal SpawnChoice(Enums.ItemID id, string label)
            {
                Id = id;
                Label = label;
            }
        }

        private static readonly SpawnChoice[] Foods =
        {
            new SpawnChoice(Enums.ItemID.Banana, "Banana"),
            new SpawnChoice(Enums.ItemID.Brazil_nut, "Brazil Nut"),
            new SpawnChoice(Enums.ItemID.Raffia_nut, "Raffia Nut"),
            new SpawnChoice(Enums.ItemID.Cocona_fruit, "Cocona"),
            new SpawnChoice(Enums.ItemID.Guanabana_Fruit, "Guanabana"),
            new SpawnChoice(Enums.ItemID.monstera_deliciosa_fruit, "Monstera Fruit"),
            new SpawnChoice(Enums.ItemID.Coconut_Green, "Green Coconut")
        };

        private static readonly SpawnChoice[] Plants =
        {
            new SpawnChoice(Enums.ItemID.Banana_Seeds, "Banana Seeds"),
            new SpawnChoice(Enums.ItemID.Bambus_Seeds, "Bamboo Seeds"),
            new SpawnChoice(Enums.ItemID.Brazilian_Seeds, "Brazilian Seeds"),
            new SpawnChoice(Enums.ItemID.Casava_Seeds, "Cassava Seeds"),
            new SpawnChoice(Enums.ItemID.Cocona_Seeds, "Cocona Seeds"),
            new SpawnChoice(Enums.ItemID.Guanabana_Seeds, "Guanabana Seeds"),
            new SpawnChoice(Enums.ItemID.Malanga_Seeds, "Malanga Seeds"),
            new SpawnChoice(Enums.ItemID.Monstera_Seeds, "Monstera Seeds"),
            new SpawnChoice(Enums.ItemID.Raffia_Seeds, "Raffia Seeds"),
            new SpawnChoice(Enums.ItemID.Albahaca_Seeds, "Albahaca Seeds"),
            new SpawnChoice(Enums.ItemID.Molineria_Seeds, "Molineria Seeds"),
            new SpawnChoice(Enums.ItemID.PlantainLilly_Seeds, "Plantain Lily Seeds"),
            new SpawnChoice(Enums.ItemID.Psychotria_Seeds, "Psychotria Seeds"),
            new SpawnChoice(Enums.ItemID.QuassiaAmara_Seeds, "Quassia Amara Seeds"),
            new SpawnChoice(Enums.ItemID.Tobacco_Seeds, "Tobacco Seeds"),
            new SpawnChoice(Enums.ItemID.compost, "Compost · Fertilizer"),
            new SpawnChoice(Enums.ItemID.animal_droppings_item, "Animal Droppings")
        };

        private static readonly SpawnChoice[] Weapons =
        {
            new SpawnChoice(Enums.ItemID.Stone_Blade, "Stone Blade"),
            new SpawnChoice(Enums.ItemID.Bone_Knife, "Bone Knife"),
            new SpawnChoice(Enums.ItemID.Obsidian_Blade, "Obsidian Blade"),
            new SpawnChoice(Enums.ItemID.metal_blade_weapon, "Metal Blade"),
            new SpawnChoice(Enums.ItemID.Bow, "Bow"),
            new SpawnChoice(Enums.ItemID.Bamboo_Bow, "Bamboo Bow"),
            new SpawnChoice(Enums.ItemID.Tribe_Bow, "Tribal Bow"),
            new SpawnChoice(Enums.ItemID.Arrow, "Arrow"),
            new SpawnChoice(Enums.ItemID.Metal_arrow, "Metal Arrow"),
            new SpawnChoice(Enums.ItemID.Weak_Spear, "Weak Spear"),
            new SpawnChoice(Enums.ItemID.Bamboo_Spear, "Bamboo Spear"),
            new SpawnChoice(Enums.ItemID.Stone_Spear, "Stone Spear"),
            new SpawnChoice(Enums.ItemID.Bone_Spear, "Bone Spear"),
            new SpawnChoice(Enums.ItemID.Obsidian_Spear, "Obsidian Spear"),
            new SpawnChoice(Enums.ItemID.Stone_Axe, "Stone Axe"),
            new SpawnChoice(Enums.ItemID.Bone_Axe, "Bone Axe"),
            new SpawnChoice(Enums.ItemID.Obsidian_Axe, "Obsidian Axe"),
            new SpawnChoice(Enums.ItemID.Modern_Axe, "Modern Axe")
        };

        private static readonly SpawnChoice[] Resources =
        {
            new SpawnChoice(Enums.ItemID.Big_Stone, "Big Rock"),
            new SpawnChoice(Enums.ItemID.Stone, "Stone"),
            new SpawnChoice(Enums.ItemID.Obsidian_Stone, "Obsidian Stone"),
            new SpawnChoice(Enums.ItemID.mud_to_build, "Mud Brick"),
            new SpawnChoice(Enums.ItemID.Small_Stick, "Small Stick"),
            new SpawnChoice(Enums.ItemID.Stick, "Stick"),
            new SpawnChoice(Enums.ItemID.Long_Stick, "Long Stick"),
            new SpawnChoice(Enums.ItemID.Log, "Log"),
            new SpawnChoice(Enums.ItemID.Bamboo_Stick, "Bamboo Stick"),
            new SpawnChoice(Enums.ItemID.Bamboo_Long_Stick, "Long Bamboo Stick"),
            new SpawnChoice(Enums.ItemID.Bamboo_Log, "Bamboo Log"),
            new SpawnChoice(Enums.ItemID.Rope, "Rope"),
            new SpawnChoice(Enums.ItemID.Fire_Board, "Tábua de fricção"),
            new SpawnChoice(Enums.ItemID.Charcoal, "Carvão"),
            new SpawnChoice(Enums.ItemID.Palm_Leaf, "Palm Leaf"),
            new SpawnChoice(Enums.ItemID.Banana_Leaf, "Banana Leaf"),
            new SpawnChoice(Enums.ItemID.Bone, "Bone")
        };
        private static RectTransform _tab;
        private static RectTransform _panel;
        private static Canvas _canvas;
        private static Text _godModeLabel;
        private static Text _constructionModeLabel;
        private static Text _highlightLabel;
        private static Text _campfireLabel;
        private static Text _handCapacityLabel;
        private static Text _cargoCapacityLabel;
        private static Text _spawnStatus;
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
            _panel = CreateRect(panelParent, "Mod Tools", new Vector2(540f, 374f));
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
            CreatePages();
            ClosePanel();
            return true;
        }

        private static void CreatePages()
        {
            for (int i = 0; i < Pages.Length; i++)
            {
                int index = i;
                var tab = PlaceControl(_panel, PageNames[i] + " tab", 166f, 30f, (i - 1) * 172f, 40f);
                AddButton(tab, PageNames[i], () => ShowPage(index));
                PageButtons[i] = tab.GetComponent<Image>();
                Pages[i] = PlaceControl(_panel, PageNames[i] + " page", 520f, 286f, 0f, 80f);
            }

            var general = Pages[0];
            _godModeLabel = AddRow(general, -128f, 4f, BackpackTools.ToggleGodMode);
            _campfireLabel = AddRow(general, 128f, 4f, CampfireClock.Toggle);
            _highlightLabel = AddRow(general, -128f, 40f, InvisibleObjectHighlights.Toggle);
            _constructionModeLabel = AddRow(general, 128f, 40f, ConstructionMode.Toggle);
            var rainStatus = AddCaption(general, 0f, 116f, 494f, "");
            AddRow(general, 0f, 80f, () => rainStatus.text = RainTools.Trigger(), "Trigger Rain");

            var carry = Pages[1];
            _handCapacityLabel = AddRow(carry, -128f, 4f, CarryCapacity.Toggle);
            _cargoCapacityLabel = AddRow(carry, 128f, 4f, SleighCapacity.Toggle);
            AddAmountRow(carry, -128f, 40f, "Mud", CarryCapacity.Mud);
            AddAmountRow(carry, -128f, 72f, "Logs", CarryCapacity.Logs);
            AddAmountRow(carry, -128f, 104f, "Long sticks", CarryCapacity.LongSticks);
            AddAmountRow(carry, -128f, 136f, "Coconuts", CarryCapacity.Coconuts);
            AddAmountRow(carry, -128f, 168f, "Big rocks", CarryCapacity.BigRocks);
            AddAmountRow(carry, -128f, 200f, "Leaves", CarryCapacity.Leaves);
            AddValueRow(carry, 128f, 40f, "Sleigh capacity", SleighCapacity.ShiftCapacity,
                () => SleighCapacity.Capacity + " slots");
            AddCaption(carry, 128f, 80f, 230f, "Hand limits apply in solo play.");
            AddCaption(carry, 128f, 106f, 230f, "Sleigh boost works while hosting alone.");
            AddCaption(carry, 128f, 132f, 230f, "Unload overflow before guests join.");

            var spawner = Pages[2];
            _spawnStatus = AddCaption(spawner, 0f, 256f, 494f, "");
            AddSpawnSelector(spawner, -128f, 4f, "Spawn Food", Foods);
            AddSpawnSelector(spawner, 128f, 4f, "Plant Spawner", Plants);
            AddSpawnSelector(spawner, -128f, 130f, "Spawn Weapon", Weapons);
            AddSpawnSelector(spawner, 128f, 130f, "Spawn Resource", Resources);
            ShowPage(0);
        }

        private static void ShowPage(int index)
        {
            for (int i = 0; i < Pages.Length; i++)
            {
                Pages[i].gameObject.SetActive(i == index);
                PageButtons[i].color = i == index ? ActiveTabColor : ButtonColor;
            }
        }

        private static void AddAmountRow(RectTransform page, float x, float top, string name, CarryCapacity.Limit limit)
        {
            AddValueRow(page, x, top, name, delta =>
                limit.Amount = Mathf.Clamp(limit.Amount + delta, limit.Minimum, limit.Maximum),
                () => limit.Amount.ToString());
        }

        private static void AddValueRow(RectTransform page, float x, float top, string name,
            System.Action<int> change, System.Func<string> readValue)
        {
            var amount = AddCaption(page, x, top, 168f, name + "  " + readValue());
            System.Action<int> shift = delta =>
            {
                change(delta);
                amount.text = name + "  " + readValue();
            };
            AddButton(PlaceControl(page, name + " decrease", 30f, 26f, x - 105f, top), "‹", () => shift(-1));
            AddButton(PlaceControl(page, name + " increase", 30f, 26f, x + 105f, top), "›", () => shift(1));
        }

        private static void AddSpawnSelector(RectTransform page, float x, float top, string action, SpawnChoice[] choices)
        {
            int index = 0;
            var preview = PlaceControl(page, action + " preview", 150f, 82f, x, top);
            preview.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.18f, 0.13f);
            var icon = PlaceControl(preview, "Inventory icon", 46f, 46f, 0f, 4f).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var label = AddCaption(preview, 0f, 50f, 146f, "");
            label.fontSize = 12;

            System.Action refresh = () =>
            {
                SpawnChoice choice = choices[index];
                icon.sprite = GetItemIcon(choice.Id);
                icon.enabled = icon.sprite != null;
                label.text = choice.Label;
                label.rectTransform.anchoredPosition = new Vector2(0f, icon.enabled ? -50f : -28f);
            };
            System.Action<int> shift = delta =>
            {
                index = (index + delta + choices.Length) % choices.Length;
                refresh();
            };
            AddButton(PlaceControl(page, action + " previous", 30f, 32f, x - 98f, top + 25f), "‹", () => shift(-1));
            AddButton(PlaceControl(page, action + " next", 30f, 32f, x + 98f, top + 25f), "›", () => shift(1));
            AddButton(PlaceControl(page, action + " button", 164f, 30f, x, top + 88f), action, () =>
            {
                SpawnChoice choice = choices[index];
                _spawnStatus.text = ItemSpawner.Spawn(choice.Id, choice.Label);
            });
            refresh();
        }

        private static Sprite GetItemIcon(Enums.ItemID itemId)
        {
            var manager = ItemsManager.Get();
            if (!manager || ItemIcons == null)
                return null;

            var icons = ItemIcons.GetValue(manager) as Dictionary<string, Sprite>;
            var info = manager.GetInfo(itemId);
            Sprite sprite;
            return icons != null && info != null && !string.IsNullOrEmpty(info.m_IconName) &&
                icons.TryGetValue(info.m_IconName, out sprite) ? sprite : null;
        }

        private static Text AddCaption(RectTransform page, float x, float top, float width, string caption)
        {
            var text = AddText(PlaceControl(page, "Caption", width, 26f, x, top), TextAnchor.MiddleCenter);
            text.fontSize = 13;
            text.text = caption;
            return text;
        }

        private static Text AddRow(RectTransform page, float x, float top, UnityEngine.Events.UnityAction action,
            string caption = "")
        {
            return AddButton(PlaceControl(page, "Settings button", 244f, 30f, x, top), caption, action);
        }

        private static RectTransform PlaceControl(Transform parent, string name, float width, float height,
            float x, float top)
        {
            var rect = CreateRect(parent, name, new Vector2(width, height));
            PlaceRow(rect, top);
            rect.anchoredPosition += Vector2.right * x;
            return rect;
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
            _constructionModeLabel.text = ConstructionMode.Enabled ? "Construction mode: ON" : "Construction mode: OFF";
            _highlightLabel.text = InvisibleObjectHighlights.Enabled ? "Highlight invisible objects: ON" : "Highlight invisible objects: OFF";
            _campfireLabel.text = CampfireClock.Enabled ? "Enhanced Campfire: ON" : "Enhanced Campfire: OFF";
            _handCapacityLabel.text = CarryCapacity.Enabled ? "Hand capacity: ON" : "Hand capacity: OFF";
            var cargoButton = _cargoCapacityLabel.GetComponentInParent<Button>();
            cargoButton.interactable = SleighCapacity.CanBoost;
            _cargoCapacityLabel.text = !cargoButton.interactable ? "Cargo capacity: PAUSED" :
                SleighCapacity.Enabled ? "Cargo capacity: ON" : "Cargo capacity: OFF";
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
