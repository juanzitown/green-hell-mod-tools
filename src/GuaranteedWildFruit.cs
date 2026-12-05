using System.Collections.Generic;
using HarmonyLib;

namespace GHTimers
{
    [HarmonyPatch(typeof(BalanceSystem20), "GetObjectToAttach")]
    internal static class GuaranteedWildFruit
    {
        private static void Postfix(ref string __0, List<string> __1,
            Dictionary<string, List<BSItemData>> ___m_AttachmentData, ref BSItemData __result)
        {
            if (__result != null || __1 == null || ___m_AttachmentData == null)
                return;

            if (!__1.Exists(IsWildFruitAttachment))
                return;

            // Keep the game's regular selection when it succeeds. On a miss, use
            // the highest-scoring real fruit attachment supported by this tree.
            foreach (var group in ___m_AttachmentData)
            {
                if (group.Key == "Sanity")
                    continue;

                foreach (BSItemData candidate in group.Value)
                {
                    if (candidate == null || (__result != null && candidate.m_Chance <= __result.m_Chance))
                        continue;

                    string itemName = candidate.m_ItemID.ToString();
                    if (!IsWildFruitAttachment(itemName) || !__1.Contains(itemName))
                        continue;

                    __0 = group.Key;
                    __result = candidate;
                }
            }
        }

        private static bool IsWildFruitAttachment(string itemName)
        {
            switch (itemName)
            {
                case nameof(Enums.ItemID.Banana_Low_Flower):
                case nameof(Enums.ItemID.Banana_Medium_Flower):
                case nameof(Enums.ItemID.Banana_High_Flower):
                case nameof(Enums.ItemID.coconuts_on_tree_01):
                    return true;
                default:
                    return false;
            }
        }
    }
}
