using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class CarryCapacity
    {
        internal sealed class Limit
        {
            internal readonly int Minimum;
            internal readonly int Maximum;
            internal int Amount { get; set; }

            internal Limit(int minimum, int amount, int maximum)
            {
                Minimum = minimum;
                Amount = amount;
                Maximum = maximum;
            }
        }

        internal static readonly Limit Mud = new Limit(1, 3, 6);
        internal static readonly Limit Logs = new Limit(3, 5, 10);
        internal static readonly Limit LongSticks = new Limit(5, 10, 15);
        internal static readonly Limit Coconuts = new Limit(1, 3, 6);
        internal static readonly Limit BigRocks = new Limit(1, 3, 6);
        internal static readonly Limit Leaves = new Limit(1, 8, 16);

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
        private const int VisibleAttachments = 5;
        private static int _loadingDepth;
        internal static bool Enabled { get; private set; }

        internal static void Toggle()
        {
            Enabled = !Enabled;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HeavyObject), "FindFreeSlot")]
        private static bool PreparePickup(HeavyObject __instance, List<Transform> ___m_DummiesToAttach,
            System.Collections.IDictionary ___m_Attached, ref int ___m_NumObjectsToAttach, ref Transform __result)
        {
            ___m_NumObjectsToAttach = PrepareSlots(__instance, ___m_DummiesToAttach);
            if (___m_NumObjectsToAttach == ___m_DummiesToAttach.Count || ___m_Attached.Count < ___m_NumObjectsToAttach)
                return true;

            __result = null;
            return false;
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

        [HarmonyPatch]
        private static class UpdateCarryVisuals
        {
            private static readonly ConditionalWeakTable<HeavyObject, List<Renderer>> Hidden =
                new ConditionalWeakTable<HeavyObject, List<Renderer>>();

            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(HeavyObject), nameof(HeavyObject.AttachHeavyObject));
                yield return AccessTools.Method(typeof(HeavyObject), nameof(HeavyObject.DetachHeavyObject));
            }

            private static void Postfix(HeavyObject __instance, List<Transform> ___m_DummiesToAttach,
                System.Collections.IDictionary ___m_Attached)
            {
                List<Renderer> hidden;
                if (Hidden.TryGetValue(__instance, out hidden))
                {
                    foreach (var renderer in hidden)
                        if (renderer)
                            renderer.forceRenderingOff = false;
                    hidden.Clear();
                }

                if (___m_Attached.Count <= VisibleAttachments)
                    return;

                if (hidden == null)
                    hidden = Hidden.GetOrCreateValue(__instance);

                // The main object in the player's hands is already visible.
                int attached = 0;
                foreach (var slot in ___m_DummiesToAttach)
                {
                    var item = ___m_Attached[slot] as HeavyObject;
                    if (!item || ++attached <= VisibleAttachments)
                        continue;

                    foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer.forceRenderingOff)
                            continue;
                        renderer.forceRenderingOff = true;
                        hidden.Add(renderer);
                    }
                }
            }
        }

        private static int PrepareSlots(HeavyObject item, List<Transform> slots)
        {
            SlotLayout layout;
            int originalCount = Layouts.TryGetValue(item, out layout) ? layout.OriginalCount : slots.Count;
            if (item.m_Info == null || (_loadingDepth == 0 && (!Enabled || !ReplTools.IsPlayingAlone())))
                return originalCount;

            Limit limit = GetLimit(item.m_Info.m_ID);
            if (limit == null)
                return originalCount;

            // Previously saved stacks may be larger than the current setting.
            int capacity = (_loadingDepth > 0 ? limit.Maximum : limit.Amount) - 1;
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

        private static Limit GetLimit(Enums.ItemID id)
        {
            switch (id)
            {
                case Enums.ItemID.mud_to_build:
                    return Mud;
                case Enums.ItemID.Log:
                case Enums.ItemID.Bamboo_Log:
                    return Logs;
                case Enums.ItemID.Long_Stick:
                case Enums.ItemID.Bamboo_Long_Stick:
                    return LongSticks;
                case Enums.ItemID.Coconut_Green:
                case Enums.ItemID.Coconut_Green_Destroyable:
                    return Coconuts;
                case Enums.ItemID.Big_Stone:
                    return BigRocks;
                case Enums.ItemID.Palm_Leaf:
                case Enums.ItemID.Banana_Leaf:
                    return Leaves;
                default:
                    return null;
            }
        }
    }
}
