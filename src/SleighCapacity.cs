using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class SleighCapacity
    {
        private static bool _visualLimitPatched;
        private static int _constructionLoadDepth;
        private static readonly int[] Presets = { 16, 32, 64, 99 };
        private static int _capacityIndex;
        internal static bool Enabled { get; private set; }
        internal static int Capacity => Presets[_capacityIndex];

        internal static bool CanBoost
        {
            get
            {
                var session = P2PSession.Instance;
                return session != null && ReplTools.IsPlayingAlone() &&
                    (session.GetGameVisibility() == P2PGameVisibility.Singleplayer || ReplTools.AmIMaster());
            }
        }

        internal static void Toggle()
        {
            Enabled = !Enabled;
        }

        internal static void ShiftCapacity(int direction)
        {
            _capacityIndex = (_capacityIndex + direction + Presets.Length) % Presets.Length;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetCapacity))]
        private static void IncreaseCargoCapacity(Stand __instance, ref int __result)
        {
            if (Enabled && _visualLimitPatched && IsSupportedCartCargo(__instance) && CanBoost)
                __result = Capacity;
        }

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(Stand), nameof(Stand.Load))]
        private static IEnumerable<CodeInstruction> PreserveSavedCargo(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceCapacityCall(instructions, nameof(GetSavedCargoLimit));
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Construction), nameof(Construction.Load))]
        private static void BeginConstructionLoad()
        {
            _constructionLoadDepth++;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Construction), nameof(Construction.Load))]
        private static void EndConstructionLoad()
        {
            _constructionLoadDepth--;
        }

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(Stand), nameof(Stand.SetNumItems))]
        private static IEnumerable<CodeInstruction> PreserveEmbeddedCargo(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceCapacityCall(instructions, nameof(GetEmbeddedCargoLimit));
        }

        private static IEnumerable<CodeInstruction> ReplaceCapacityCall(IEnumerable<CodeInstruction> instructions,
            string replacement)
        {
            var capacity = AccessTools.Method(typeof(Stand), nameof(Stand.GetCapacity));
            var loadLimit = AccessTools.Method(typeof(SleighCapacity), replacement);
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(capacity))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = loadLimit;
                }
                yield return instruction;
            }
        }

        private static int GetSavedCargoLimit(Stand stand)
        {
            // Loading an old stack must not discard cargo when the boost starts disabled.
            return IsSupportedCartCargo(stand) ? Mathf.Max(Presets[Presets.Length - 1], stand.m_Vis.Count * 4) :
                stand.GetCapacity();
        }

        private static int GetEmbeddedCargoLimit(Stand stand)
        {
            return _constructionLoadDepth > 0 ? GetSavedCargoLimit(stand) : stand.GetCapacity();
        }

        private static bool IsSupportedCartCargo(Stand stand)
        {
            var parent = stand.m_StandParent as SleighStand;
            if (!parent || parent.m_elevatorGameObject)
                return false;
            if (!parent.m_sleighGameObject && !(parent.m_SleighStandParent is Sleigh) && !parent.GetComponentInParent<Sleigh>())
                return false;
            return true;
        }

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(Stand), nameof(Stand.UpdateVis))]
        private static IEnumerable<CodeInstruction> LimitRenderingToExistingModels(IEnumerable<CodeInstruction> instructions)
        {
            var capacity = AccessTools.Method(typeof(Stand), nameof(Stand.GetCapacity));
            var visualCount = AccessTools.Method(typeof(SleighCapacity), nameof(GetVisualCount));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(capacity))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = visualCount;
                    _visualLimitPatched = true;
                }
                yield return instruction;
            }
        }

        private static int GetVisualCount(Stand stand)
        {
            return IsSupportedCartCargo(stand) ? stand.m_Vis.Count : stand.GetCapacity();
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetItemPosition))]
        private static void UseExistingPosition(Stand __instance, ref int __0, out int __state)
        {
            __state = MapCargoIndex(__instance, ref __0);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetItemPosition))]
        private static void OffsetOverflowPosition(int __state, ref Vector3 __result)
        {
            if (__state > 0)
                __result += Vector3.up * (0.25f * Mathf.Min(__state, 4));
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetItemRotation))]
        private static void UseExistingRotation(Stand __instance, ref int __0)
        {
            MapCargoIndex(__instance, ref __0);
        }

        private static int MapCargoIndex(Stand stand, ref int index)
        {
            int visualCount = stand.m_Vis.Count;
            if (visualCount == 0 || index < visualCount || !IsSupportedCartCargo(stand))
                return 0;

            // Unloading overflow still needs a valid pose from the original stack.
            int layer = index / visualCount;
            index %= visualCount;
            return layer;
        }
    }
}
