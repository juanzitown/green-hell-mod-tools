using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GHTimers
{
    internal static class NativeHudFont
    {
        private static readonly FieldInfo TriggerName = AccessTools.Field(typeof(HUDTrigger), "m_Name");

        internal static void Apply(Text label)
        {
            var hud = HUDTrigger.GetNormal();
            var source = hud && TriggerName != null ? TriggerName.GetValue(hud) as Text : null;
            if (source && source.font)
            {
                label.font = source.font;
                label.fontStyle = source.fontStyle;
            }
            else
            {
                label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
        }
    }
}
