using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace GHTimers
{
    [HarmonyPatch(typeof(GhostSlot), nameof(GhostSlot.Deconstruct))]
    internal static class BlueprintRefunds
    {
        private static bool Prefix()
        {
            return !ConstructionMode.Enabled;
        }
    }

    [HarmonyPatch]
    internal static class ConstructionSpoils
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(Construction), "CreateItemsOnDestroy");
            yield return AccessTools.DeclaredMethod(typeof(Decoration), "CreateItemsOnDestroy");
            yield return AccessTools.DeclaredMethod(typeof(DecorationShelf), "CreateItemsOnDestroy");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var ownerCheck = AccessTools.Method(typeof(Item), nameof(Item.ReplIsOwner));
            var refundCheck = AccessTools.Method(typeof(ConstructionSpoils), nameof(ShouldRefundMaterials));
            bool replaced = false;
            foreach (var instruction in instructions)
            {
                // The first check gates recipe refunds. The base method checks ownership again to release cargo.
                if (!replaced && instruction.Calls(ownerCheck))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = refundCheck;
                    replaced = true;
                }
                yield return instruction;
            }
        }

        private static bool ShouldRefundMaterials(Item item)
        {
            return !ConstructionMode.Enabled && item.ReplIsOwner();
        }
    }

    [HarmonyPatch(typeof(BirdHouse), "CreateItemsOnDestroy")]
    internal static class BirdHouseSpoils
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var drops = AccessTools.Field(typeof(BirdHouse), "m_DropOnDestroyItems");
            var count = AccessTools.Method(typeof(BirdHouseSpoils), nameof(GetDebrisCount));
            bool afterDrops = false;
            foreach (var instruction in instructions)
            {
                // The debris array is separate from the trap's existing catch.
                if (afterDrops && instruction.opcode == OpCodes.Ldlen)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = count;
                }
                afterDrops = instruction.LoadsField(drops);
                yield return instruction;
            }
        }

        private static int GetDebrisCount(Array drops)
        {
            return ConstructionMode.Enabled ? 0 : drops.Length;
        }
    }
}
