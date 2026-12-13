using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using static GHTimers.ToolControls;
using AIID = AIs.AI.AIID;
using Gender = FarmAnimalStats.Gender;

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
        private const int AiPageIndex = 4;
        private const int DebugPageIndex = 3;
        private static readonly string[] PageNames = { "General", "Carry", "Items", "Debug", "AI" };
        private static readonly RectTransform[] Pages = new RectTransform[PageNames.Length];
        private static readonly ToolPageScroll[] PageScrolls = new ToolPageScroll[PageNames.Length];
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
            new SpawnChoice(Enums.ItemID.Coconut_Green, "Green Coconut"),
            new SpawnChoice(Enums.ItemID.Cassava_bulb, "Cassava Bulb"),
            new SpawnChoice(Enums.ItemID.Malanga_bulb, "Malanga Bulb"),
            new SpawnChoice(Enums.ItemID.Palm_heart, "Palm Heart"),
            new SpawnChoice(Enums.ItemID.Phallus_indusiatus, "White Mushroom"),
            new SpawnChoice(Enums.ItemID.Gerronema_viridilucens, "Glowing Mushroom"),
            new SpawnChoice(Enums.ItemID.Honeycomb, "Honeycomb"),
            new SpawnChoice(Enums.ItemID.Beef_Jerky, "Beef Jerky"),
            new SpawnChoice(Enums.ItemID.Can_small, "Small Can")
        };

        private static readonly SpawnChoice[] Plants =
        {
            new SpawnChoice(Enums.ItemID.Banana_Seeds, "Banana Seeds"),
            new SpawnChoice(Enums.ItemID.Casava_Seeds, "Cassava Seeds"),
            new SpawnChoice(Enums.ItemID.Cocona_Seeds, "Cocona Seeds"),
            new SpawnChoice(Enums.ItemID.Guanabana_Seeds, "Guanabana Seeds"),
            new SpawnChoice(Enums.ItemID.Malanga_Seeds, "Malanga Seeds"),
            new SpawnChoice(Enums.ItemID.Bamboo_Stick, "Bamboo Stick"),
            new SpawnChoice(Enums.ItemID.Brazil_nut, "Brazil Nut"),
            new SpawnChoice(Enums.ItemID.Raffia_nut, "Raffia Nut"),
            new SpawnChoice(Enums.ItemID.Albahaca_flower_Dryed, "Dried Albahaca Flower"),
            new SpawnChoice(Enums.ItemID.molineria_flowers_Dryed, "Dried Molineria Flowers"),
            new SpawnChoice(Enums.ItemID.monstera_deliciosa_flower_Dryed, "Dried Monstera Flower"),
            new SpawnChoice(Enums.ItemID.plantain_lilly_flowers_Dryed, "Dried Plantain Lily Flowers"),
            new SpawnChoice(Enums.ItemID.psychotria_viridis_berries_Dryed, "Dried Psychotria Berries"),
            new SpawnChoice(Enums.ItemID.Quassia_Amara_flowers_Dryed, "Dried Quassia Amara Flowers"),
            new SpawnChoice(Enums.ItemID.tobacco_flowers_Dryed, "Dried Tobacco Flowers")
        };

        private static readonly SpawnChoice[] Fertilizers =
        {
            new SpawnChoice(Enums.ItemID.compost, "Compost"),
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
            new SpawnChoice(Enums.ItemID.Modern_Axe, "Modern Axe"),
            new SpawnChoice(Enums.ItemID.Machete, "Machete"),
            new SpawnChoice(Enums.ItemID.Tribe_Spear, "Tribal Spear"),
            new SpawnChoice(Enums.ItemID.Tribe_Axe, "Tribal Axe"),
            new SpawnChoice(Enums.ItemID.Bamboo_Blowpipe, "Bamboo Blowpipe"),
            new SpawnChoice(Enums.ItemID.Blowpipe_Arrow, "Blowpipe Dart")
        };

        private static readonly SpawnChoice[] Equipment =
        {
            new SpawnChoice(Enums.ItemID.Bidon, "Canteen"),
            new SpawnChoice(Enums.ItemID.Coconut_Bidon, "Coconut Bidon"),
            new SpawnChoice(Enums.ItemID.Pot, "Cooking Pot"),
            new SpawnChoice(Enums.ItemID.Bamboo_Bowl, "Bamboo Bowl"),
            new SpawnChoice(Enums.ItemID.Fishing_Rod, "Fishing Rod"),
            new SpawnChoice(Enums.ItemID.Bone_Hook, "Bone Hook"),
            new SpawnChoice(Enums.ItemID.Leaf_Bandage, "Leaf Bandage"),
            new SpawnChoice(Enums.ItemID.Honey_Dressing, "Honey Dressing"),
            new SpawnChoice(Enums.ItemID.Painkillers, "Painkillers")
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
            new SpawnChoice(Enums.ItemID.Bone, "Bone"),
            new SpawnChoice(Enums.ItemID.Liane, "Liana"),
            new SpawnChoice(Enums.ItemID.Fiber, "Fiber"),
            new SpawnChoice(Enums.ItemID.Wood_Resin, "Wood Resin"),
            new SpawnChoice(Enums.ItemID.Bird_feather, "Bird Feather"),
            new SpawnChoice(Enums.ItemID.River_silt, "River Mud"),
            new SpawnChoice(Enums.ItemID.Campfire_ash, "Campfire Ash"),
            new SpawnChoice(Enums.ItemID.Dry_leaf, "Dry Leaf")
        };

        private static RectTransform _tab;
        private static RectTransform _panel;
        private static Canvas _canvas;
        private static Text _godModeLabel;
        private static Text _constructionModeLabel;
        private static Text _campfireLabel;
        private static Text _handCapacityLabel;
        private static Text _cargoCapacityLabel;
        private static System.Action _refreshGroundItems;
        private static System.Action _cancelGroundWipe;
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
                float tabStep = 520f / Pages.Length;
                float x = (i - (Pages.Length - 1) * 0.5f) * tabStep;
                var tab = PlaceControl(_panel, PageNames[i] + " tab", tabStep - 6f, 30f, x, 40f);
                AddButton(tab, PageNames[i], () => ShowPage(index));
                PageButtons[i] = tab.GetComponent<Image>();
                Pages[i] = PlaceControl(_panel, PageNames[i] + " page", 520f, 286f, 0f, 80f);
                PageScrolls[i] = new ToolPageScroll(Pages[i]);
            }

            var general = PageScrolls[0].Content;
            _godModeLabel = AddRow(general, -128f, 4f, BackpackTools.ToggleGodMode);
            _campfireLabel = AddRow(general, 128f, 4f, CampfireClock.Toggle);
            _constructionModeLabel = AddRow(general, -128f, 40f, ConstructionMode.Toggle);
            var rainStatus = AddCaption(general, 0f, 116f, 494f, "");
            AddRow(general, 0f, 80f, () => rainStatus.text = RainTools.Trigger(), "Trigger Rain");

            CreateCarryPage(PageScrolls[1]);
            CreateItemsPage(Pages[2], PageScrolls[2]);

            AddGroundWipeControls(Pages[DebugPageIndex], PageScrolls[DebugPageIndex]);
            CreateAiPage(Pages[AiPageIndex], PageScrolls[AiPageIndex]);
            ShowPage(0);
        }

        private static void AddGroundWipeControls(RectTransform page, ToolPageScroll scroll)
        {
            const float listTop = 36f;
            const float highlightsHeight = 121f;
            var wipe = new GroundItemWipe();
            var list = new ToolListView(scroll.Content, listTop);
            var highlights = PlaceControl(scroll.Content, "Game Engine Debug", 520f, highlightsHeight, 0f, listTop);
            var title = AddCaption(highlights, 0f, 0f, 480f, "Game Engine Debug");
            title.alignment = TextAnchor.MiddleLeft;
            title.color = new Color(0.80f, 0.86f, 0.58f);
            AddCaption(highlights, 0f, 23f, 480f, "Highlights within " + InvisibleObjectHighlights.Range + " m")
                .alignment = TextAnchor.MiddleLeft;
            AddDebugCheckbox(highlights, -128f, 51f, "Triggers", InvisibleObjectHighlights.Category.Triggers);
            AddDebugCheckbox(highlights, 128f, 51f, "Spawns", InvisibleObjectHighlights.Category.Spawns);
            AddDebugCheckbox(highlights, -128f, 85f, "Nav obstacles", InvisibleObjectHighlights.Category.Navigation);
            AddDebugCheckbox(highlights, 128f, 85f, "Colliders", InvisibleObjectHighlights.Category.Colliders);
            var status = AddCaption(page, -102f, 251f, 300f, "");
            status.alignment = TextAnchor.MiddleLeft;
            var confirmation = PlaceControl(page, "Ground wipe confirmation", 520f, 30f, 0f, 249f);
            confirmation.gameObject.SetActive(false);

            _cancelGroundWipe = () =>
            {
                if (confirmation.gameObject.activeSelf)
                    status.text = "";
                confirmation.gameObject.SetActive(false);
                wipe.Cancel();
            };

            System.Action<Enums.ItemID?, string> preview = (id, name) =>
            {
                int count = wipe.Preview(id);
                status.text = count == 0 ? "No eligible items remain." :
                    "Remove " + count + " × " + name + " (loaded map)?";
                confirmation.gameObject.SetActive(count > 0);
            };

            AddCaption(scroll.Content, -161f, 0f, 166f, "Ground Items (Loaded)").alignment = TextAnchor.MiddleLeft;
            AddButton(PlaceControl(scroll.Content, "Clear item guide", 100f, 28f, 48f, 0f), "Clear Line", () =>
            {
                _cancelGroundWipe();
                GroundItemGuide.Clear();
                status.text = "Item guide cleared.";
            });
            var clearAll = AddButton(PlaceControl(scroll.Content, "Clear all ground items", 144f, 28f, 177f, 0f),
                "Clear All (0)", () => preview(null, "ground items"));
            var clearButton = clearAll.GetComponentInParent<Button>();
            _refreshGroundItems = () =>
            {
                wipe.Refresh();
                clearAll.text = "Clear All (" + wipe.Total + ")";
                clearButton.interactable = wipe.Total > 0;
                var rows = new List<KeyValuePair<Enums.ItemID, int>>(wipe.Counts);
                rows.Sort((a, b) => string.Compare(CurrentItemName(a.Key), CurrentItemName(b.Key),
                    System.StringComparison.CurrentCultureIgnoreCase));
                list.Rebuild(view =>
                {
                    if (rows.Count == 0)
                        view.AddRow("No loose ground items in loaded areas.", null);
                    foreach (var row in rows)
                    {
                        var name = CurrentItemName(row.Key);
                        view.AddRow(name + " (" + row.Value + ")", GetItemIcon(row.Key),
                            new ToolListView.RowAction("Find", () =>
                            {
                                _cancelGroundWipe();
                                var player = Player.Get();
                                var item = player ? wipe.FindClosest(row.Key, player.transform.position) : null;
                                status.text = !item ? "No matching ground item remains." :
                                    GroundItemGuide.Track(item) ? "Tracking " + name + ". Close the backpack to follow." :
                                    "The item guide is unavailable.";
                            }),
                            new ToolListView.RowAction("Wipe", () => preview(row.Key, name)));
                    }
                });
                float highlightsTop = listTop + list.Height + 10f;
                highlights.anchoredPosition = new Vector2(0f, -highlightsTop);
                scroll.SetContentHeight(highlightsTop + highlightsHeight);
            };

            AddButton(PlaceControl(confirmation, "Confirm wipe", 94f, 28f, 99f, 0f), "Confirm", () =>
            {
                int count = wipe.Confirm();
                confirmation.gameObject.SetActive(false);
                status.text = count == 0 ? "No eligible items remain." : "Queued " + count + " items for removal.";
                _refreshGroundItems();
            });
            AddButton(PlaceControl(confirmation, "Cancel wipe", 94f, 28f, 200f, 0f), "Cancel",
                () => _cancelGroundWipe());
        }

        private static string CurrentItemName(Enums.ItemID id)
        {
            string key = id.ToString();
            var game = GreenHellGame.Instance;
            var localization = game ? game.GetLocalization() : null;
            string label = localization == null ? null : localization.Get(key, true);
            return string.IsNullOrEmpty(label) ? key.Replace('_', ' ') : label;
        }

        private static void CreateAiPage(RectTransform page, ToolPageScroll scroll)
        {
            var list = new ToolListView(scroll.Content, 0f);
            var status = AddCaption(page, 0f, 254f, 500f, "");
            list.Rebuild(view =>
            {
                AddAiRows(view, "Enemy / NPC", AISpawnTools.EnemiesAndNpcs, status);
                AddAiRows(view, "Animals", AISpawnTools.Animals, status);
                AddAiRows(view, "Fish and Invertebrates", AISpawnTools.FishAndInvertebrates, status);
            });
            scroll.SetContentHeight(list.Height);
        }

        private static void AddAiRows(ToolListView view, string group, AIID[] choices, Text status)
        {
            view.AddSection(group);
            foreach (var id in choices)
            {
                string name = AISpawnTools.DisplayName(id);
                if (AISpawnTools.HasGender(id))
                    view.AddRow(name, null,
                        new ToolListView.RowAction("Spawn ♂", () => status.text = AISpawnTools.Spawn(id, Gender.Male)),
                        new ToolListView.RowAction("Spawn ♀", () => status.text = AISpawnTools.Spawn(id, Gender.Female)));
                else
                    view.AddRow(name, null, new ToolListView.RowAction("Spawn", () => status.text = AISpawnTools.Spawn(id)));
            }
        }

        private static void CreateItemsPage(RectTransform page, ToolPageScroll scroll)
        {
            var list = new ToolListView(scroll.Content, 0f);
            var status = AddCaption(page, 0f, 254f, 500f, "");
            list.Rebuild(view =>
            {
                AddItemRows(view, "Food", Foods, status);
                AddItemRows(view, "Seeds and Planting Materials", Plants, status);
                AddItemRows(view, "Fertilizer", Fertilizers, status);
                AddItemRows(view, "Weapons", Weapons, status);
                AddItemRows(view, "Equipment and Medicine", Equipment, status);
                AddItemRows(view, "Resources", Resources, status);
            });
            scroll.SetContentHeight(list.Height);
        }

        private static void AddItemRows(ToolListView view, string group, SpawnChoice[] choices, Text status)
        {
            view.AddSection(group);
            foreach (var choice in choices)
                view.AddRow(choice.Label, GetItemIcon(choice.Id),
                    new ToolListView.RowAction("Spawn", () => status.text = ItemSpawner.Spawn(choice.Id, choice.Label)));
        }

        private static void AddDebugCheckbox(RectTransform page, float x, float top, string caption,
            InvisibleObjectHighlights.Category category)
        {
            var row = PlaceControl(page, caption, 244f, 30f, x, top);
            var background = row.gameObject.AddComponent<Image>();
            background.color = ButtonColor;
            AddCaption(row, 18f, 2f, 190f, caption);

            var box = PlaceControl(row, "Checkbox", 18f, 18f, -100f, 6f);
            var boxImage = box.gameObject.AddComponent<Image>();
            boxImage.color = new Color(0.12f, 0.14f, 0.09f);
            boxImage.raycastTarget = false;
            var mark = PlaceControl(box, "Checked", 10f, 10f, 0f, 4f).gameObject.AddComponent<Image>();
            mark.color = new Color(0.69f, 0.82f, 0.40f);
            mark.raycastTarget = false;

            var toggle = row.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = mark;
            toggle.isOn = InvisibleObjectHighlights.IsVisible(category);
            toggle.onValueChanged.AddListener(value => InvisibleObjectHighlights.SetVisible(category, value));
        }

        private static void ShowPage(int index)
        {
            if (_cancelGroundWipe != null)
                _cancelGroundWipe();

            for (int i = 0; i < Pages.Length; i++)
            {
                Pages[i].gameObject.SetActive(i == index);
                PageButtons[i].color = i == index ? ActiveTabColor : ButtonColor;
            }
            if (index == DebugPageIndex)
                _refreshGroundItems();
        }

        private static void CreateCarryPage(ToolPageScroll scroll)
        {
            var list = new ToolListView(scroll.Content, 0f);
            list.Rebuild(view =>
            {
                view.AddSection("Hand Carry");
                _handCapacityLabel = view.AddRow("Hand capacity boost", null,
                    new ToolListView.RowAction("", CarryCapacity.Toggle));
                AddCarryLimit(view, "Mud", CarryCapacity.Mud);
                AddCarryLimit(view, "Logs", CarryCapacity.Logs);
                AddCarryLimit(view, "Long sticks", CarryCapacity.LongSticks);
                AddCarryLimit(view, "Coconuts", CarryCapacity.Coconuts);
                AddCarryLimit(view, "Big rocks", CarryCapacity.BigRocks);
                AddCarryLimit(view, "Leaves", CarryCapacity.Leaves);
                view.AddRow("Hand limits apply in solo play.", null);
                view.AddSection("Cargo");
                _cargoCapacityLabel = view.AddRow("Cargo capacity boost", null,
                    new ToolListView.RowAction("", SleighCapacity.Toggle));
                view.AddStepper("Sleigh capacity", () => SleighCapacity.Capacity.ToString(), SleighCapacity.ShiftCapacity);
                view.AddRow("Sleigh boost works while hosting alone. Unload overflow before guests join.", null);
            });
            scroll.SetContentHeight(list.Height);
        }

        private static void AddCarryLimit(ToolListView view, string name, CarryCapacity.Limit limit)
        {
            view.AddStepper(name, () => limit.Amount.ToString(),
                delta => limit.Amount = Mathf.Clamp(limit.Amount + delta, limit.Minimum, limit.Maximum));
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

        private static void Refresh()
        {
            _godModeLabel.text = BackpackTools.GodMode ? "God mode: ON" : "God mode: OFF";
            _constructionModeLabel.text = ConstructionMode.Enabled ? "Construction mode: ON" : "Construction mode: OFF";
            _campfireLabel.text = CampfireClock.Enabled ? "Enhanced Campfire: ON" : "Enhanced Campfire: OFF";
            _handCapacityLabel.text = CarryCapacity.Enabled ? "On" : "Off";
            var cargoButton = _cargoCapacityLabel.GetComponentInParent<Button>(true);
            cargoButton.interactable = SleighCapacity.CanBoost;
            _cargoCapacityLabel.text = !cargoButton.interactable ? "Paused" : SleighCapacity.Enabled ? "On" : "Off";
        }

        private static void TogglePanel()
        {
            if (_panel.gameObject.activeSelf)
            {
                ClosePanel();
                return;
            }

            _panel.gameObject.SetActive(true);
            Refresh();
            if (Pages[DebugPageIndex].gameObject.activeSelf)
                _refreshGroundItems();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(HUDBackpack), nameof(HUDBackpack.OnPocketClick))]
        private static void ClosePanel()
        {
            if (_panel)
            {
                _panel.gameObject.SetActive(false);
                if (_cancelGroundWipe != null)
                    _cancelGroundWipe();
            }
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
            _refreshGroundItems = null;
            _cancelGroundWipe = null;
        }
    }
}
