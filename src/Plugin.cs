using System.Collections.Generic;
using System.Globalization;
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
            WildFruitRoll.Initialize(Config, Logger);
            _harmony = new Harmony(PluginId);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Campfire HUD timers enabled.");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
                _harmony.UnpatchSelf();

            CampfireLabels.RemoveLabels();
            WildFruitHud.RemoveLabel();
            CargoDeleteHud.Close();
        }

        private void LateUpdate()
        {
            WildFruitHud.Update();
            CargoDeleteHud.Update();
        }

    }

    [HarmonyPatch(typeof(HUDFirecamp), "UpdateIcons")]
    internal static class CampfireLabels
    {
        private static readonly Dictionary<Image, TimerLabel> Labels = new Dictionary<Image, TimerLabel>();
        private static readonly List<Image> DestroyedIcons = new List<Image>();
        private static Font _font;

        private static void Postfix(List<FireIconData> ___m_Datas)
        {
            float burnRate = CampfireClock.GetBurnRate();
            foreach (FireIconData entry in ___m_Datas)
            {
                if (!entry.icon || !entry.icon.gameObject.activeInHierarchy)
                    continue;

                TimerLabel label;
                Labels.TryGetValue(entry.icon, out label);
                var fire = entry.fireSource as Firecamp;
                if (!fire)
                {
                    if (label != null && label.Text)
                        label.Text.enabled = false;
                    continue;
                }

                if (label == null || !label.Text)
                {
                    if (!_font)
                        _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    if (!_font)
                        return;

                    PruneDestroyedIcons();
                    label = new TimerLabel(CreateLabel(entry.icon.rectTransform));
                    Labels[entry.icon] = label;
                }

                label.Text.enabled = true;
                label.Update(fire, burnRate);
            }
        }

        private static void PruneDestroyedIcons()
        {
            foreach (Image icon in Labels.Keys)
            {
                if (!icon)
                    DestroyedIcons.Add(icon);
            }

            foreach (Image icon in DestroyedIcons)
                Labels.Remove(icon);
            DestroyedIcons.Clear();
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
            rect.sizeDelta = new Vector2(200f, 24f);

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
            foreach (TimerLabel label in Labels.Values)
            {
                if (label.Text)
                    Object.Destroy(label.Text.gameObject);
            }

            Labels.Clear();
        }

        private sealed class TimerLabel
        {
            internal readonly Text Text;
            private const int NoEstimate = -1;
            private const int Endless = -2;
            private int _displayedSeconds = NoEstimate;

            internal TimerLabel(Text text)
            {
                Text = text;
            }

            internal void Update(Firecamp fire, float burnRate)
            {
                int seconds = NoEstimate;
                if (fire.m_EndlessFire)
                    seconds = Endless;
                else if (burnRate > 0f)
                {
                    float estimate = CampfireClock.GetRemainingBurnTime(fire) / burnRate;
                    if (!float.IsNaN(estimate) && estimate < int.MaxValue)
                        seconds = Mathf.CeilToInt(estimate);
                }

                if (seconds == _displayedSeconds)
                    return;

                _displayedSeconds = seconds;
                if (seconds == Endless)
                    Text.text = "Campfire · ∞";
                else if (seconds == NoEstimate)
                    Text.text = "Campfire";
                else
                    Text.text = "Campfire · " + seconds.ToString(CultureInfo.InvariantCulture) + "s";
            }
        }
    }
}
