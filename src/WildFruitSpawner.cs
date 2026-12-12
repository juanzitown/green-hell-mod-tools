using UnityEngine;

namespace GHTimers
{
    internal static class WildFruitSpawner
    {
        internal static string Spawn(Enums.ItemID fruit, string name)
        {
            var level = MainLevel.Instance;
            var player = Player.Get();
            var items = ItemsManager.Get();
            if (!level || !level.m_LevelStarted || !player || player.IsDead() || !items)
                return "Load a game to spawn fruit.";

            var position = player.transform.position + player.transform.forward * 0.7f + Vector3.up * 0.7f;
            var item = items.CreateItem(fruit, true, position, Quaternion.identity, true);
            return item ? name + " spawned nearby." : "Could not spawn " + name + ".";
        }
    }
}
