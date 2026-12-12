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
        internal static bool Enabled { get; private set; } = true;

        internal static void Toggle()
        {
            Enabled = !Enabled;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Stand), nameof(Stand.GetCapacity))]
        private static void IncreaseCargoCapacity(Stand __instance, ref int __result)
        {
            if (Enabled && _visualLimitPatched && IsSupportedCartCargo(__instance))
                __result *= 3;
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
                __result += Vector3.up * (0.25f * __state);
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
            if (!Enabled || visualCount == 0 || index < visualCount || !IsSupportedCartCargo(stand))
                return 0;

            // Unloading overflow still needs a valid pose from the original stack.
            int layer = index / visualCount;
            index %= visualCount;
            return layer;
        }
    }
}
