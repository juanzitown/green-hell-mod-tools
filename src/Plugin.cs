using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GHTimers
{
    [BepInPlugin(PluginId, "Green Hell Timers", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string PluginId = "local.greenhell.timers";
        private Harmony _harmony;

        private void Awake()
        {
            _harmony = new Harmony(PluginId);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Campfire HUD labels enabled.");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
                _harmony.UnpatchSelf();

            CampfireLabels.RemoveLabels();
        }
    }

    [HarmonyPatch(typeof(HUDFirecamp), "UpdateIcons")]
    internal static class CampfireLabels
    {
        private static readonly List<Text> Labels = new List<Text>();
        private static readonly HashSet<Image> LabeledIcons = new HashSet<Image>();
        private static Font _font;

        private static void Postfix(List<FireIconData> ___m_Datas)
        {
            foreach (FireIconData entry in ___m_Datas)
            {
                if (!(entry.fireSource is Firecamp) || !entry.icon || !entry.icon.gameObject.activeInHierarchy)
                    continue;

                if (LabeledIcons.Contains(entry.icon))
                    continue;

                if (!_font)
                    _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (!_font)
                    return;

                LabeledIcons.RemoveWhere(icon => !icon);
                Labels.RemoveAll(label => !label);
                Labels.Add(CreateLabel(entry.icon.rectTransform));
                LabeledIcons.Add(entry.icon);
            }
        }

        private static Text CreateLabel(RectTransform icon)
        {
            var labelObject = new GameObject("GHTimers Campfire Label", typeof(RectTransform));
            labelObject.layer = icon.gameObject.layer;
            var rect = (RectTransform)labelObject.transform;
            rect.SetParent(icon, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 4f);
            rect.sizeDelta = new Vector2(120f, 24f);

            var label = labelObject.AddComponent<Text>();
            label.font = _font;
            label.fontSize = 16;
            label.alignment = TextAnchor.LowerCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = "Campfire";

            var outline = labelObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            return label;
        }

        internal static void RemoveLabels()
        {
            foreach (Text label in Labels)
            {
                if (label)
                    Object.Destroy(label.gameObject);
            }

            Labels.Clear();
            LabeledIcons.Clear();
        }
    }
}
