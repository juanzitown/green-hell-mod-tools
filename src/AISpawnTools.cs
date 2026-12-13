using System.Text.RegularExpressions;
using AIs;
using UnityEngine;
using UnityEngine.AI;
using AIID = AIs.AI.AIID;
using Gender = FarmAnimalStats.Gender;

namespace GHTimers
{
    internal static class AISpawnTools
    {
        private static readonly float[] SpawnDistances = { 1.7f, 1.15f };

        internal static readonly AIID[] EnemiesAndNpcs =
        {
            AIID.Hunter, AIID.Savage, AIID.Spearman, AIID.Thug, AIID.Kid, AIID.KidRunner
        };

        internal static readonly AIID[] Animals =
        {
            AIID.Armadillo, AIID.ArmadilloThreeBanded, AIID.Capybara, AIID.GiantAnteater,
            AIID.GreenIguana, AIID.Jaguar, AIID.Peccary, AIID.Puma, AIID.Mouse, AIID.Tapir,
            AIID.AlbinoCaiman, AIID.BlackCaiman, AIID.CaimanLizard, AIID.CaneToad,
            AIID.PoisonDartFrog, AIID.RedFootedTortoise, AIID.SouthAmericanRattlesnake
        };

        internal static readonly AIID[] FishAndInvertebrates =
        {
            AIID.AngelFish, AIID.Arowana, AIID.DiscusFish, AIID.PeacockBass, AIID.Piranha, AIID.Stingray,
            AIID.BrasilianWanderingSpider, AIID.Centipede, AIID.Crab, AIID.GoliathBirdEater, AIID.Scorpion
        };

        // The game's FarmAnimalData registers gender and breeding for these species.
        internal static bool HasGender(AIID id)
        {
            return id == AIID.Capybara || id == AIID.Tapir || id == AIID.Peccary ||
                id == AIID.GiantAnteater || id == AIID.Armadillo || id == AIID.ArmadilloThreeBanded;
        }

        internal static string DisplayName(AIID id)
        {
            if (id == AIID.Mouse)
                return "Rat";
            if (id == AIID.None)
                return "AI";
            return Regex.Replace(id.ToString().Replace('_', ' '), "(?<=[a-z])(?=[A-Z])", " ");
        }

        internal static string Spawn(AIID id, Gender? gender = null)
        {
            var player = Player.Get();
            var level = MainLevel.Instance;
            var game = GreenHellGame.Instance;
            if (!level || !level.m_LevelStarted || !player || player.IsDead() || !game)
                return "Load a game to spawn AI.";
            if (!ReplTools.IsPlayingAlone() && !ReplTools.AmIMaster())
                return "Only the co-op host can spawn AI.";

            string name = DisplayName(id);
            var prefab = game.GetPrefab(id.ToString());
            if (!prefab || !prefab.GetComponent<AI>())
                return name + " prefab is unavailable in this game.";

            var template = prefab.GetComponent<AI>();
            int areaMask = GetAreaMask(template, id);
            Vector3 forward = SpawnPlacement.AimDirection(player);
            var collider = player.m_Collider;
            Vector3 start = player.transform.position + Vector3.up * (collider ? collider.bounds.extents.y : 0.85f);
            Quaternion rotation = Quaternion.LookRotation(-forward, Vector3.up);
            Vector3 dropStart = Vector3.zero;
            RaycastHit lowerFloor = default(RaycastHit);
            foreach (float distance in SpawnDistances)
            {
                Vector3 position = start + forward * distance;
                RaycastHit obstruction;
                if (Physics.SphereCast(start, 0.22f, forward, out obstruction, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                if (template is Fish)
                {
                    Vector3 water;
                    if (TryFindWater(position, areaMask, out water))
                        return SpawnAt(prefab, position, water, rotation, name, gender, null);
                    continue;
                }

                RaycastHit floor;
                if (!TryFindFloor(position, out floor))
                    continue;

                Vector3 landing;
                if (floor.distance <= 1.75f && TryGetWalkablePoint(floor, areaMask, out landing))
                    return SpawnAt(prefab, position, landing, rotation, name, gender, floor.collider);
                if (!lowerFloor.collider && floor.distance > 1.75f)
                {
                    dropStart = position;
                    lowerFloor = floor;
                }
            }

            Vector3 lowerLanding;
            if (lowerFloor.collider && TryGetWalkablePoint(lowerFloor, areaMask, out lowerLanding))
                return SpawnAt(prefab, dropStart, lowerLanding, rotation, name, gender, lowerFloor.collider);

            return template is Fish ? "Aim toward water where this fish can swim." :
                "No navigable landing ahead. Aim toward open ground.";
        }

        private static string SpawnAt(GameObject prefab, Vector3 position, Vector3 landing, Quaternion rotation,
            string name, Gender? gender, Collider floor)
        {
            var spawned = Object.Instantiate(prefab, position, rotation);
            if (!spawned)
                return "The game could not spawn " + name + ".";

            var ai = spawned.GetComponent<AI>();
            if (gender.HasValue)
            {
                var stats = ai.GetFarmAnimalStats();
                if (!stats)
                {
                    Object.Destroy(spawned);
                    return name + " does not have gender data in this game.";
                }
                stats.SetGender(gender.Value);
                ai.ReplicationSetDirty();
                name = gender.Value + " " + name;
            }
            if (floor && !(floor is TerrainCollider))
                AISummonFloorContact.Register(ai, floor);
            spawned.AddComponent<AISpawnDrop>().Begin(ai, landing);
            return name + " spawned.";
        }

        private static bool TryFindFloor(Vector3 start, out RaycastHit floor)
        {
            floor = default(RaycastHit);
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(start, Vector3.down, 60f,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.normal.y < 0.55f || hit.collider.GetComponentInParent<Being>())
                    continue;

                var item = hit.collider.GetComponentInParent<Item>();
                if (item && !(item is Construction))
                    continue;

                var body = hit.rigidbody;
                if (body && !body.isKinematic)
                    continue;

                nearest = hit.distance;
                floor = hit;
            }
            return floor.collider;
        }

        private static bool TryGetWalkablePoint(RaycastHit floor, int areaMask, out Vector3 landing)
        {
            bool terrain = floor.collider is TerrainCollider;
            NavMeshHit hit;
            if ((NavMesh.SamplePosition(floor.point, out hit, terrain ? 0.75f : 0.4f, areaMask) &&
                Mathf.Abs(hit.position.y - floor.point.y) <= (terrain ? 0.4f : 0.2f)) ||
                (!terrain && (areaMask & 1) != 0 &&
                AISummonPlatform.TryBuild(floor, out hit)))
            {
                landing = hit.position;
                return true;
            }
            landing = floor.point;
            return false;
        }

        private static bool TryFindWater(Vector3 start, int areaMask, out Vector3 landing)
        {
            for (float depth = 0f; depth <= 60f; depth += 1f)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(start - Vector3.up * depth, out hit, 1f, areaMask) &&
                    hit.position.y <= start.y + 0.05f)
                {
                    landing = hit.position;
                    return true;
                }
            }
            landing = start;
            return false;
        }

        private static int GetAreaMask(AI template, AIID id)
        {
            if (template is Fish)
                return AIManager.s_WaterAreaMask;
            if (AI.IsCaiman(id) || id == AIID.Crab)
                return AIManager.s_AnimalWalkableAreaMask | AIManager.s_WaterAreaMask;
            return AI.IsHuman(id) || AI.IsPredator(id) || HasGender(id)
                ? AIManager.s_HumanWalkableAreaMask : AIManager.s_AnimalWalkableAreaMask;
        }
    }

    internal sealed class AISpawnDrop : MonoBehaviour
    {
        private AI _ai;
        private Vector3 _start;
        private Vector3 _landing;
        private float _elapsed;
        private float _duration;

        internal void Begin(AI ai, Vector3 landing)
        {
            _ai = ai;
            _start = transform.position;
            _landing = landing;
            _duration = Mathf.Sqrt(2f * Mathf.Max(0.04f, _start.y - landing.y) / 9.81f);
            // AI.Start creates the game's navigation agent, so let it run after landing.
            _ai.enabled = false;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _duration);
            transform.position = Vector3.Lerp(_start, _landing, progress * progress);
            if (progress < 1f)
                return;

            _ai.enabled = true;
            Destroy(this);
        }
    }
}
