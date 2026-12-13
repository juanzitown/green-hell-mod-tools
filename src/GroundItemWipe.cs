using System.Collections.Generic;
using UnityEngine;

namespace GHTimers
{
    internal sealed class GroundItemWipe
    {
        private readonly List<Item> _items = new List<Item>();
        private readonly Dictionary<Enums.ItemID, int> _counts = new Dictionary<Enums.ItemID, int>();
        private readonly List<Item> _preview = new List<Item>();
        private MainLevel _level;
        private Enums.ItemID? _previewType;

        internal int Total => _items.Count;
        internal IEnumerable<KeyValuePair<Enums.ItemID, int>> Counts => _counts;

        internal void Refresh()
        {
            Cancel();
            _items.Clear();
            _counts.Clear();
            _level = MainLevel.Instance;
            var manager = ItemsManager.Get();
            if (!_level || !_level.m_LevelStarted || !manager)
                return;

            foreach (var item in Object.FindObjectsOfType<Item>())
            {
                if (!IsLoosePickup(item) || manager.m_ToDestroy.Contains(item))
                    continue;

                _items.Add(item);
                var id = item.m_Info.m_ID;
                int count;
                _counts.TryGetValue(id, out count);
                _counts[id] = count + 1;
            }
        }

        internal int Preview(Enums.ItemID? type)
        {
            Cancel();
            _previewType = type;
            var manager = ItemsManager.Get();
            if (!_level || _level != MainLevel.Instance || !_level.m_LevelStarted || !manager)
                return 0;

            foreach (var item in _items)
                if (Matches(item) && !manager.m_ToDestroy.Contains(item))
                    _preview.Add(item);
            return _preview.Count;
        }

        internal Item FindClosest(Enums.ItemID type, Vector3 position)
        {
            var manager = ItemsManager.Get();
            if (!_level || _level != MainLevel.Instance || !_level.m_LevelStarted || !manager)
                return null;

            float distance = float.PositiveInfinity;
            Item closest = null;
            foreach (var item in _items)
            {
                if (!IsLoosePickup(item) || item.m_Info.m_ID != type || manager.m_ToDestroy.Contains(item))
                    continue;

                float candidate = (item.transform.position - position).sqrMagnitude;
                if (candidate > distance)
                    continue;

                closest = item;
                distance = candidate;
            }
            return closest;
        }

        internal int Confirm()
        {
            var manager = ItemsManager.Get();
            int queued = 0;
            if (_level && _level == MainLevel.Instance && _level.m_LevelStarted && manager)
            {
                foreach (var item in _preview)
                {
                    if (!Matches(item) || manager.m_ToDestroy.Contains(item))
                        continue;
                    manager.AddItemToDestroy(item);
                    queued++;
                }
            }

            Cancel();
            return queued;
        }

        internal void Cancel()
        {
            _preview.Clear();
            _previewType = null;
        }

        private bool Matches(Item item)
        {
            return IsLoosePickup(item) && (!_previewType.HasValue || item.m_Info.m_ID == _previewType.Value);
        }

        internal static bool IsLoosePickup(Item item)
        {
            if (!item || item.m_Info == null || item is Construction || item.m_IsBeingDestroyed ||
                item.m_ScenarioItem || item.m_DestroyingOnlyScript || item.IsSceneObject() || item.m_Info.m_Static ||
                item.m_Info.m_CantDestroy || item.m_IsTree || item.m_IsPlant || item.m_InPlayersHand ||
                item.m_InInventory || item.m_InStorage || item.m_Storage || item.m_Acre || !item.ReplIsOwner())
                return false;

            if (!item.m_Info.m_CanBeAddedToInventory && !item.m_Info.IsHeavyObject())
                return false;

            var slot = item.m_CurrentSlot;
            var parent = item.transform.parent;
            return (!slot || slot.IsStack()) && (!parent ||
                (!parent.GetComponentInParent<Item>() && !parent.GetComponentInParent<Player>()));
        }
    }
}
