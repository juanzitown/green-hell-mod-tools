using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch(typeof(Construction), nameof(Construction.DestroyMe))]
    internal static class FootbridgeRemoval
    {
        private const float SnapTolerance = 0.2f;
        private const float MinPlankSpacing = 0.23f;
        private const float MaxPlankSpacing = 0.36f;
        private const float MaxPlankRise = 0.2f;
        private static bool _removingRun;

        private struct Deck
        {
            internal Vector3 Center;
            internal Vector3 Axis;
            internal Vector3 CrossAxis;
            internal float HalfLength;
            internal float HalfWidth;
        }

        private static void Prefix(Construction __instance, bool __1, out List<Construction> __state)
        {
            __state = null;
            var level = MainLevel.Instance;
            if (_removingRun || __1 || !level || !level.m_LevelStarted || !IsLiveFootbridge(__instance) ||
                Construction.s_AllConstructions == null)
                return;

            // Snapshot adjoining segments before native destruction clears their attachment data.
            var candidates = new List<Construction>();
            foreach (var construction in Construction.s_AllConstructions)
            {
                if (construction != __instance && IsLiveFootbridge(construction))
                    candidates.Add(construction);
            }

            var run = new List<Construction> { __instance };
            var planks = new List<Construction>(candidates);
            planks.Add(__instance);
            planks.RemoveAll(segment => segment.m_Info.m_ID != Enums.ItemID.Temp_Bridge);
            var decks = new Dictionary<Construction, Deck>();
            for (int i = 0; i < run.Count; i++)
            {
                var segment = run[i];
                for (int j = candidates.Count - 1; j >= 0; j--)
                {
                    var candidate = candidates[j];
                    if (!HasSnapConnection(segment, candidate) && !HasSnapConnection(candidate, segment) &&
                        !SharesPlankRun(segment, candidate, planks, decks) &&
                        !SharesDeckEnd(segment, candidate, decks))
                        continue;

                    run.Add(candidate);
                    candidates.RemoveAt(j);
                }
            }
            __state = run;
            _removingRun = true;
        }

        private static void Finalizer(List<Construction> __state)
        {
            if (__state != null)
                _removingRun = false;
        }

        private static void Postfix(Construction __instance, bool __2, bool __3, List<Construction> __state)
        {
            if (__state == null || (__instance && !__instance.m_Destroying && !__instance.m_IsBeingDestroyed))
                return;

            int retried = 0;
            for (int i = 1; i < __state.Count; i++)
            {
                var segment = __state[i];
                if (IsLiveFootbridge(segment))
                {
                    segment.DestroyMe(false, false, __2, __3);
                    retried++;
                }
            }
            FootbridgeTrace.LogRemoval(__instance, __state.Count, retried);
        }

        private static bool SharesPlankRun(Construction first, Construction second, List<Construction> planks,
            Dictionary<Construction, Deck> decks)
        {
            Vector3 direction;
            if (first.m_Info.m_ID != Enums.ItemID.Temp_Bridge || second.m_Info.m_ID != Enums.ItemID.Temp_Bridge ||
                !TryPlankStep(first, second, out direction))
                return false;

            // Legacy bridge boards are wide across the walkway, so their short axis runs along the bridge.
            Deck a = GetDeck(first, decks);
            Deck b = GetDeck(second, decks);
            if (a.HalfWidth > 0f && b.HalfWidth > 0f &&
                Mathf.Abs(Vector3.Dot(direction, a.CrossAxis)) >= 0.92f &&
                Mathf.Abs(Vector3.Dot(direction, b.CrossAxis)) >= 0.92f)
                return true;

            // Some legacy planks have no useful mesh bounds. Require a third plank to confirm the lane.
            foreach (var plank in planks)
            {
                if (plank == first || plank == second)
                    continue;
                Vector3 continuation;
                if ((TryPlankStep(second, plank, out continuation) && Vector3.Dot(direction, continuation) >= 0.96f) ||
                    (TryPlankStep(plank, first, out continuation) && Vector3.Dot(direction, continuation) >= 0.96f))
                    return true;
            }
            return false;
        }

        private static bool TryPlankStep(Construction first, Construction second, out Vector3 direction)
        {
            direction = second.transform.position - first.transform.position;
            if (Mathf.Abs(direction.y) > MaxPlankRise)
                return false;
            direction.y = 0f;
            float distanceSquared = direction.sqrMagnitude;
            if (distanceSquared < MinPlankSpacing * MinPlankSpacing ||
                distanceSquared > MaxPlankSpacing * MaxPlankSpacing ||
                Quaternion.Angle(first.transform.rotation, second.transform.rotation) > 30f)
                return false;

            direction /= Mathf.Sqrt(distanceSquared);
            return true;
        }

        private static bool IsLiveFootbridge(Construction construction)
        {
            return FootbridgeTrace.IsFootbridge(construction) && construction.gameObject.activeInHierarchy &&
                !construction.m_Destroying && !construction.m_IsBeingDestroyed;
        }

        private static bool HasSnapConnection(Construction parent, Construction child)
        {
            if (parent.m_ConstructionSlots == null)
                return false;

            var attachedSlot = child.m_ConstructionSlot;
            foreach (var slot in parent.m_ConstructionSlots)
            {
                if (!slot)
                    continue;
                if (slot == attachedSlot || slot.m_Construction == child)
                    return true;

                // Legacy saves can lose both references. Require the expected prefab at the
                // snap point and avoid taking a segment already attached to another slot.
                if (attachedSlot || slot.m_Construction ||
                    (slot.transform.position - child.transform.position).sqrMagnitude > SnapTolerance * SnapTolerance)
                    continue;

                if (slot.m_ChangeToID == child.m_Info.m_ID)
                    return true;
                if (slot.m_MatchingItemIDs == null)
                    continue;

                foreach (var itemId in slot.m_MatchingItemIDs)
                {
                    if (itemId == child.m_Info.m_ID)
                        return true;
                }
            }
            return false;
        }

        private static bool SharesDeckEnd(Construction first, Construction second, Dictionary<Construction, Deck> decks)
        {
            // Look for a continuous walkable deck, including saves with no usable snap slots.
            if ((first.transform.position - second.transform.position).sqrMagnitude > 18f * 18f)
                return false;

            Deck a = GetDeck(first, decks);
            Deck b = GetDeck(second, decks);
            if (a.HalfLength <= 0f || b.HalfLength <= 0f)
                return false;

            Vector3 axis = Vector3.ProjectOnPlane(a.Axis, Vector3.up).normalized;
            Vector3 otherAxis = Vector3.ProjectOnPlane(b.Axis, Vector3.up).normalized;
            float alignment = Vector3.Dot(axis, otherAxis);
            if (Mathf.Abs(alignment) < 0.9f)
                return false;

            float forward = Vector3.Dot(b.Center - a.Center, axis);
            if (Mathf.Abs(forward) < Mathf.Max(a.HalfLength, b.HalfLength))
                return false;

            float side = Mathf.Sign(forward);
            Vector3 endA = a.Center + side * a.Axis * a.HalfLength;
            Vector3 endB = b.Center - side * Mathf.Sign(alignment) * b.Axis * b.HalfLength;
            Vector3 gap = endB - endA;
            float lateral = Vector3.Dot(gap, Vector3.Cross(Vector3.up, axis));
            return Mathf.Abs(Vector3.Dot(gap, axis)) <= 0.65f && Mathf.Abs(gap.y) <= 0.55f &&
                Mathf.Abs(lateral) <= Mathf.Clamp(Mathf.Min(a.HalfWidth, b.HalfWidth) * 0.6f, 0.2f, 0.45f);
        }

        private static Deck GetDeck(Construction construction, Dictionary<Construction, Deck> decks)
        {
            Deck deck;
            if (decks.TryGetValue(construction, out deck))
                return deck;

            var root = construction.transform;
            Bounds bounds = default(Bounds);
            bool found = false;
            foreach (var mesh in construction.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.sharedMesh || mesh.GetComponentInParent<Construction>() != construction)
                    continue;

                var local = mesh.sharedMesh.bounds;
                var toRoot = root.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 point = toRoot.MultiplyPoint3x4(corner);
                    if (found)
                        bounds.Encapsulate(point);
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        found = true;
                    }
                }
            }

            if (found)
            {
                Vector3 across = root.TransformVector(Vector3.right * bounds.extents.x);
                Vector3 forward = root.TransformVector(Vector3.forward * bounds.extents.z);
                bool acrossIsLonger = across.sqrMagnitude > forward.sqrMagnitude;
                Vector3 longitudinal = acrossIsLonger ? across : forward;
                Vector3 transverse = acrossIsLonger ? forward : across;
                deck.Center = root.TransformPoint(bounds.center);
                deck.Axis = longitudinal.normalized;
                deck.CrossAxis = Vector3.ProjectOnPlane(transverse, Vector3.up).normalized;
                deck.HalfLength = longitudinal.magnitude;
                deck.HalfWidth = Mathf.Min(across.magnitude, forward.magnitude);
            }
            decks.Add(construction, deck);
            return deck;
        }
    }
}
