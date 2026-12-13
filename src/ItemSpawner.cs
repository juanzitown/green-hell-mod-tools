using UnityEngine;

namespace GHTimers
{
    internal static class ItemSpawner
    {
        internal static string Spawn(Enums.ItemID itemId, string name)
        {
            var level = MainLevel.Instance;
            var player = Player.Get();
            var items = ItemsManager.Get();
            var game = GreenHellGame.Instance;
            if (!level || !level.m_LevelStarted || !player || player.IsDead() || !items || !game)
                return "Load a game to spawn items.";
            var prefab = game.GetPrefab(itemId.ToString());
            if (!prefab || !prefab.GetComponent<Item>() || items.GetInfo(itemId) == null)
                return name + " is unavailable in this game.";

            Vector3 position;
            Quaternion rotation;
            if (!SpawnPlacement.TryFindAhead(player, 0.9f, 0.12f, out position, out rotation))
                return "No clear space ahead. Aim toward an open spot.";

            var item = items.CreateItem(prefab, true, position + Vector3.up * 0.35f, rotation, true);
            return item ? name + " spawned." : "Could not spawn " + name + ".";
        }
    }
}
