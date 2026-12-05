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

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetCapacity))]
        private static void DoubleCargoCapacity(Stand __instance, ref int __result)
        {
            if (_visualLimitPatched && IsSupportedCartCargo(__instance))
                __result *= 2;
        }

        private static bool IsSupportedCartCargo(Stand stand)
        {
            var parent = stand.m_StandParent as SleighStand;
            if (!parent || parent.m_elevatorGameObject)
                return false;
            if (!parent.m_sleighGameObject && !(parent.m_SleighStandParent is Sleigh) && !parent.GetComponentInParent<Sleigh>())
                return false;

            switch (stand.GetStoredItemId())
            {
                case Enums.ItemID.Log:
                case Enums.ItemID.Bamboo_Log:
                case Enums.ItemID.Palm_Leaf:
                case Enums.ItemID.Banana_Leaf:
                    return true;
                default:
                    return false;
            }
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
        private static void UseExistingPosition(Stand __instance, ref int __0, out bool __state)
        {
            __state = MapCargoIndex(__instance, ref __0);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetItemPosition))]
        private static void OffsetOverflowPosition(bool __state, ref Vector3 __result)
        {
            if (__state)
                __result += Vector3.up * 0.25f;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetItemRotation))]
        private static void UseExistingRotation(Stand __instance, ref int __0)
        {
            MapCargoIndex(__instance, ref __0);
        }

        private static bool MapCargoIndex(Stand stand, ref int index)
        {
            int visualCount = stand.m_Vis.Count;
            if (visualCount == 0 || index < visualCount || !IsSupportedCartCargo(stand))
                return false;

            // Unloading overflow still needs a valid pose from the original stack.
            index %= visualCount;
            return true;
        }
    }
}
