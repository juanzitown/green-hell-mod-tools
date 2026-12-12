using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class CarryCapacity
    {
        private sealed class SlotLayout
        {
            internal readonly int OriginalCount;

            internal SlotLayout(int originalCount)
            {
                OriginalCount = originalCount;
            }
        }

        private static readonly ConditionalWeakTable<HeavyObject, SlotLayout> Layouts =
            new ConditionalWeakTable<HeavyObject, SlotLayout>();
        private static int _loadingDepth;
        internal static bool Enabled { get; private set; } = true;

        internal static void Toggle()
        {
            Enabled = !Enabled;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HeavyObject), "FindFreeSlot")]
        private static void PreparePickup(HeavyObject __instance, List<Transform> ___m_DummiesToAttach,
            ref int ___m_NumObjectsToAttach)
        {
            ___m_NumObjectsToAttach = PrepareSlots(__instance, ___m_DummiesToAttach);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(HeavyObject), "FindFreeSlot")]
        private static void RestrictPickup(List<Transform> ___m_DummiesToAttach, int ___m_NumObjectsToAttach,
            ref Transform __result)
        {
            if (__result && ___m_NumObjectsToAttach < ___m_DummiesToAttach.Count &&
                ___m_DummiesToAttach.IndexOf(__result) >= ___m_NumObjectsToAttach)
                __result = null;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HeavyObject), nameof(HeavyObject.CanAttach), new[] { typeof(int) })]
        private static bool CheckBulkPickup(HeavyObject __instance, int __0, List<Transform> ___m_DummiesToAttach,
            System.Collections.IDictionary ___m_Attached, ref int ___m_NumObjectsToAttach, ref bool __result)
        {
            ___m_NumObjectsToAttach = PrepareSlots(__instance, ___m_DummiesToAttach);
            if (___m_NumObjectsToAttach == ___m_DummiesToAttach.Count)
                return true;

            __result = __0 <= ___m_NumObjectsToAttach - ___m_Attached.Count;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HeavyObject), nameof(HeavyObject.Load))]
        private static void BeginLoad()
        {
            _loadingDepth++;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(HeavyObject), nameof(HeavyObject.Load))]
        private static void EndLoad()
        {
            _loadingDepth--;
        }

        private static int PrepareSlots(HeavyObject item, List<Transform> slots)
        {
            SlotLayout layout;
            int originalCount = Layouts.TryGetValue(item, out layout) ? layout.OriginalCount : slots.Count;
            if (item.m_Info == null || (_loadingDepth == 0 && (!Enabled || !ReplTools.IsPlayingAlone())))
                return originalCount;

            int capacity = GetCapacity(item.m_Info.m_ID, originalCount + 1) - 1;
            if (capacity <= originalCount)
                return originalCount;

            if (layout == null)
                Layouts.Add(item, new SlotLayout(originalCount));

            // The object in the player's hands is the first item. The list holds the additional items.
            for (int index = slots.Count; index < capacity; index++)
            {
                Transform template = originalCount > 0 ? slots[index % originalCount] : null;
                var slot = new GameObject("Mod Tools Carry Slot " + index).transform;
                slot.SetParent(template ? template.parent : item.transform, false);
                int layer = originalCount > 0 ? index / originalCount : index + 1;
                slot.localPosition = (template ? template.localPosition : Vector3.zero) + Vector3.up * (0.12f * layer);
                if (template)
                {
                    slot.localRotation = template.localRotation;
                    slot.localScale = template.localScale;
                }
                slots.Add(slot);
            }
            return capacity;
        }

        private static int GetCapacity(Enums.ItemID id, int nativeCapacity)
        {
            switch (id)
            {
                case Enums.ItemID.mud_to_build:
                    return 3;
                case Enums.ItemID.Log:
                case Enums.ItemID.Bamboo_Log:
                    return 5;
                case Enums.ItemID.Long_Stick:
                case Enums.ItemID.Bamboo_Long_Stick:
                    return 10;
                default:
                    return nativeCapacity;
            }
        }
    }
}
