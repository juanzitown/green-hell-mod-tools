using System.Collections.Generic;
using System.Globalization;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class WildFruitRoll
    {
        private sealed class RollStream
        {
            internal bool Initialized;
            internal Random.State State;
        }

        private struct RollScope
        {
            internal RollStream Stream;
            internal Random.State Previous;
        }

        private static readonly ConditionalWeakTable<BalanceAttachmentSpawner, RollStream> Streams =
            new ConditionalWeakTable<BalanceAttachmentSpawner, RollStream>();
        private static readonly System.Random Seeds = new System.Random();
        private static BalanceAttachmentSpawner _currentTree;
        private static ConfigEntry<bool> _logRolls;
        private static ManualLogSource _logger;

        internal static void Initialize(ConfigFile config, ManualLogSource logger)
        {
            _logRolls = config.Bind("Wild Fruit", "LogRolls", true,
                "Log the outcome of native spawn checks for wild banana and coconut trees.");
            _logger = logger;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BalanceSystem20), "TryToAttach")]
        private static void EnterTree(BalanceAttachmentSpawner __0, out BalanceAttachmentSpawner __state)
        {
            __state = _currentTree;
            _currentTree = __0;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(BalanceSystem20), "TryToAttach")]
        private static void LeaveTree(BalanceAttachmentSpawner __state)
        {
            _currentTree = __state;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BalanceSystem20), "GetObjectToAttach")]
        private static void UseTreeRandomState(List<string> __1, out RollScope __state)
        {
            __state = default(RollScope);
            if (!_currentTree || __1 == null || !__1.Exists(IsWildFruitAttachment))
                return;

            var stream = Streams.GetValue(_currentTree, tree => new RollStream());
            __state.Previous = Random.state;
            __state.Stream = stream;
            // The game still calls Random.Range and compares the result to its own score.
            if (stream.Initialized)
                Random.state = stream.State;
            else
                Random.InitState(Seeds.Next());
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(BalanceSystem20), "GetObjectToAttach")]
        private static void RestoreRandomState(RollScope __state)
        {
            if (__state.Stream == null)
                return;

            __state.Stream.State = Random.state;
            __state.Stream.Initialized = true;
            Random.state = __state.Previous;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(BalanceSystem20), "GetObjectToAttach")]
        private static void LogNativeOutcome(RollScope __state, List<string> __1, BSItemData __result)
        {
            if (__state.Stream == null || !_logRolls.Value)
                return;

            string fruit = __1.Find(IsWildFruitAttachment);
            string outcome = __result == null ? "missed" : "selected " + __result.m_ItemID;
            _logger.LogInfo("Wild fruit check: " + fruit + " at " + _currentTree.transform.position + " (" + outcome + ")");
        }

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(BalanceSystem20), "GetRandomObject")]
        private static IEnumerable<CodeInstruction> LogNativeRolls(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var nativeRange = AccessTools.Method(typeof(Random), nameof(Random.Range), new[] { typeof(float), typeof(float) });
            var scoreField = AccessTools.Field(typeof(BSItemData), nameof(BSItemData.m_Chance));
            var logRange = AccessTools.Method(typeof(WildFruitRoll), nameof(RollAndLog));

            for (int i = 0; i < codes.Count; i++)
            {
                var code = codes[i];
                if (i >= 5 && code.Calls(nativeRange) && codes[i - 4].opcode == OpCodes.Ldfld &&
                    Equals(codes[i - 4].operand, scoreField) && codes[i - 5].IsLdloc())
                {
                    var loadCandidate = new CodeInstruction(codes[i - 5].opcode, codes[i - 5].operand);
                    loadCandidate.labels.AddRange(code.labels);
                    code.labels.Clear();
                    yield return loadCandidate;
                    code.operand = logRange;
                }
                yield return code;
            }
        }

        private static float RollAndLog(float min, float max, BSItemData candidate)
        {
            float roll = Random.Range(min, max);
            if (_currentTree && _logRolls.Value && IsWildFruitAttachment(candidate.m_ItemID.ToString()))
            {
                float score = candidate.m_Chance;
                _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                    "Wild fruit roll: {0} at {1}, score {2:F4}, roll {3:F4}, score minus roll {4:F4} ({5})",
                    candidate.m_ItemID, _currentTree.transform.position, score, roll, score - roll,
                    score > roll ? "passed" : "missed"));
            }
            return roll;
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
