using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class ConstructionMode
    {
        private const int SlotsPerFrame = 24;
        private const float PendingTimeout = 30f;
        private static readonly Dictionary<ConstructionGhost, float> Pending = new Dictionary<ConstructionGhost, float>();
        private static readonly List<ConstructionGhost> Batch = new List<ConstructionGhost>();

        internal static bool Enabled { get; private set; }

        internal static void Toggle()
        {
            Enabled = !Enabled;
            if (!Enabled)
                Pending.Clear();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(GhostSlot), nameof(GhostSlot.GetActions))]
        private static void OfferInsertAction(List<TriggerAction.TYPE> __0, ConstructionGhost ___m_Parent,
            bool ___m_Fulfilled, Enums.ItemID ___m_ItemID)
        {
            if (!Enabled || !___m_Parent || ___m_Fulfilled || ___m_ItemID == Enums.ItemID.None ||
                (___m_Parent.m_State != ConstructionGhost.GhostState.Building &&
                    ___m_Parent.m_State != ConstructionGhost.GhostState.ChainBuildingWaiting))
                return;

            // The native Insert action fills the slot and consumes a matching item only if present.
            if (!__0.Contains(TriggerAction.TYPE.Insert))
                __0.Add(TriggerAction.TYPE.Insert);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ConstructionController), "OnInputAction")]
        private static void RememberPlacement(ConstructionGhost ___m_Ghost, out ConstructionGhost __state)
        {
            __state = Enabled && ___m_Ghost && ___m_Ghost.m_State == ConstructionGhost.GhostState.Dragging
                ? ___m_Ghost : null;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ConstructionController), "OnInputAction")]
        private static void QueuePlacedGhost(ConstructionGhost __state)
        {
            // The placement controller only transitions this preview to Building after validation.
            if (__state && __state.m_State == ConstructionGhost.GhostState.Building)
                Queue(__state);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ConstructionChainController), "SetupConstructionChainOwner")]
        private static void QueuePlacedChain(List<ConstructionGhostChain> ___m_Chain)
        {
            if (!Enabled)
                return;

            foreach (var ghost in ___m_Chain)
            {
                if (ghost && ghost.m_ChainOwner)
                    Queue(ghost);
            }
        }

        private static void Queue(ConstructionGhost ghost)
        {
            Pending[ghost] = Time.unscaledTime + PendingTimeout;
        }

        internal static void Update()
        {
            if (!Enabled || Pending.Count == 0 || Time.timeScale <= 0f)
                return;

            Batch.Clear();
            Batch.AddRange(Pending.Keys);
            int remaining = SlotsPerFrame;
            foreach (var ghost in Batch)
            {
                if (!ghost || ghost.m_IsBeingDestroyed || ghost.IsReady() || Time.unscaledTime >= Pending[ghost])
                {
                    Pending.Remove(ghost);
                    continue;
                }

                // A chain activates each group in order. Let the game advance it before filling the next group.
                if (ghost.m_State != ConstructionGhost.GhostState.Building ||
                    !ReplTools.ReplIsOwner(ghost) || remaining == 0)
                    continue;

                while (remaining > 0 && ghost && !ghost.m_IsBeingDestroyed &&
                    ghost.m_State == ConstructionGhost.GhostState.Building && !ghost.IsReady())
                {
                    var slot = GetNextSlot(ghost);
                    if (!slot)
                    {
                        Pending.Remove(ghost);
                        break;
                    }

                    // Fulfill runs native stage and replication callbacks without consuming inventory.
                    slot.Fulfill(false);
                    remaining--;
                    if (ghost)
                        Pending[ghost] = Time.unscaledTime + PendingTimeout;
                }
            }
            Batch.Clear();
        }

        private static GhostSlot GetNextSlot(ConstructionGhost ghost)
        {
            if (ghost.m_CurrentStep < 0 || ghost.m_CurrentStep >= ghost.m_Steps.Count)
                return null;

            foreach (var slot in ghost.m_Steps[ghost.m_CurrentStep].m_Slots)
            {
                if (slot && !slot.m_Fulfilled && slot.m_ItemID != Enums.ItemID.None)
                    return slot;
            }
            return null;
        }
    }
}
