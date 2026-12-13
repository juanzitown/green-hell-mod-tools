using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class NavigationObstacleQueue
    {
        private const string ObstacleName = "Navmesh_Obstacle";
        private const float RangeScale = 0.25f;
        private const float SceneObstacleRange = 60f;
        private const int ChangesPerFrame = 8;
        private const double ChangeBudgetMilliseconds = 2d;

        private sealed class Entry
        {
            internal NavMeshObstacle Obstacle;
            internal float NearSquared;
            internal float FarSquared;
            internal bool Suspended;
        }

        private struct Change
        {
            internal Entry Entry;
            internal bool Enable;
            internal float DistanceSquared;
        }

        private static readonly Stack<Transform> PendingObjects = new Stack<Transform>();
        private static readonly List<GameObject> SceneRoots = new List<GameObject>();
        private static readonly List<NavMeshObstacle> Discovered = new List<NavMeshObstacle>();
        private static readonly Dictionary<NavMeshObstacle, Entry> Obstacles = new Dictionary<NavMeshObstacle, Entry>();
        private static readonly List<NavMeshObstacle> Destroyed = new List<NavMeshObstacle>();
        private static readonly List<Change> Changes = new List<Change>();
        private static ManualLogSource _logger;
        private static bool _enabled;
        private static MainLevel _level;
        private static int _nextChange;
        private static int _enabledCount;
        private static int _disabledCount;
        private static float _nextRefresh;
        private static float _nextReport;
        private static float _worstFrame;
        private static double _slowestBatch;

        internal static void Initialize(ConfigFile config, ManualLogSource logger)
        {
            _logger = logger;
            _enabled = config.Bind("Diagnostics", "QueueNavigationObstacles", false,
                "Queue Navmesh_Obstacle navigation components nearest first at quarter range while playing alone. Requires restart.").Value;
            if (!_enabled)
                return;

            SceneManager.sceneLoaded += SceneLoaded;
            SceneManager.sceneUnloaded += SceneUnloaded;
            _logger.LogInfo("Navigation obstacle queue enabled while playing alone.");
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_level)
                QueueScene(scene);
        }

        private static void SceneUnloaded(Scene scene)
        {
            _nextRefresh = 0f;
        }

        private static void QueueScene(Scene scene)
        {
            if (!scene.isLoaded)
                return;
            scene.GetRootGameObjects(SceneRoots);
            for (int i = SceneRoots.Count - 1; i >= 0; i--)
                PendingObjects.Push(SceneRoots[i].transform);
            SceneRoots.Clear();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Construction), "Start")]
        private static void TrackNewConstruction(Construction __instance)
        {
            if (_enabled && _level && __instance)
                PendingObjects.Push(__instance.transform);
        }

        internal static void Update()
        {
            if (!_enabled)
                return;

            var level = MainLevel.Instance;
            if (!level || !level.m_LevelStarted || !ReplTools.IsPlayingAlone())
            {
                if (_level)
                    Clear();
                return;
            }

            if (_level != level)
            {
                Clear();
                _level = level;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    QueueScene(SceneManager.GetSceneAt(i));
            }

            var player = Player.Get();
            if (!player || Time.timeScale <= 0f)
                return;

            IndexObstacles();
            Vector3 position = player.transform.position;
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.15f;
                PlanChanges(position);
            }
            ApplyChanges(position);
            _worstFrame = Mathf.Max(_worstFrame, Time.unscaledDeltaTime * 1000f);
            if (Time.unscaledTime < _nextReport)
                return;

            if (_enabledCount > 0 || _disabledCount > 0)
                _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                    "Navigation obstacle queue: {0} enabled, {1} disabled, {2} tracked; slowest batch {3:F2}ms, worst frame {4:F1}ms.",
                    _enabledCount, _disabledCount, Obstacles.Count, _slowestBatch, _worstFrame));
            _enabledCount = _disabledCount = 0;
            _worstFrame = 0f;
            _slowestBatch = 0d;
            _nextReport = Time.unscaledTime + 4f;
        }

        private static void IndexObstacles()
        {
            if (PendingObjects.Count == 0)
                return;

            long start = Stopwatch.GetTimestamp();
            while (PendingObjects.Count > 0)
            {
                var root = PendingObjects.Pop();
                if (root)
                {
                    root.GetComponentsInChildren(true, Discovered);
                    foreach (var obstacle in Discovered)
                        Register(obstacle);
                    Discovered.Clear();
                }
                if (ElapsedMilliseconds(start) >= 0.75d)
                    break;
            }
        }

        private static void Register(NavMeshObstacle obstacle)
        {
            if (!obstacle || !obstacle.name.StartsWith(ObstacleName, StringComparison.OrdinalIgnoreCase) ||
                Obstacles.ContainsKey(obstacle))
                return;

            float near = SceneObstacleRange;
            float far = near * 1.1f;
            var relevance = obstacle.GetComponentInParent<Relevance>(true);
            if (relevance)
            {
                float max = relevance.GetMaxRelevanceRange();
                float min = relevance.GetMinRelevanceRange();
                if (!float.IsInfinity(max) && min >= 0f && max > 0f && max >= min)
                {
                    // The game activates at relevance 0.2 and deactivates at 0.1.
                    near = Mathf.Lerp(max, min, 0.2f) * RangeScale;
                    far = Mathf.Lerp(max, min, 0.1f) * RangeScale;
                }
            }

            var entry = new Entry { Obstacle = obstacle, NearSquared = near * near, FarSquared = far * far };
            Obstacles.Add(obstacle, entry);
            // Newly discovered native obstacles enter the same enable queue as returning obstacles.
            if (obstacle.enabled)
            {
                obstacle.enabled = false;
                entry.Suspended = true;
                _disabledCount++;
            }
        }

        private static void PlanChanges(Vector3 position)
        {
            Changes.Clear();
            _nextChange = 0;
            foreach (var pair in Obstacles)
            {
                var entry = pair.Value;
                var obstacle = entry.Obstacle;
                if (!obstacle)
                {
                    Destroyed.Add(pair.Key);
                    continue;
                }
                if (!obstacle.gameObject.activeInHierarchy)
                    continue;

                float distance = (obstacle.transform.position - position).sqrMagnitude;
                bool enable = entry.Suspended && distance <= entry.NearSquared;
                bool disable = obstacle.enabled && distance > entry.FarSquared;
                if (enable || disable)
                    Changes.Add(new Change { Entry = entry, Enable = enable, DistanceSquared = distance });
            }

            foreach (var obstacle in Destroyed)
                Obstacles.Remove(obstacle);
            Destroyed.Clear();

            Changes.Sort((left, right) =>
            {
                if (left.Enable != right.Enable)
                    return left.Enable ? -1 : 1;
                return left.Enable ? left.DistanceSquared.CompareTo(right.DistanceSquared) :
                    right.DistanceSquared.CompareTo(left.DistanceSquared);
            });
        }

        private static void ApplyChanges(Vector3 position)
        {
            if (_nextChange >= Changes.Count)
                return;

            long start = Stopwatch.GetTimestamp();
            int applied = 0;
            while (_nextChange < Changes.Count && applied < ChangesPerFrame && ElapsedMilliseconds(start) < ChangeBudgetMilliseconds)
            {
                var change = Changes[_nextChange++];
                var entry = change.Entry;
                var obstacle = entry.Obstacle;
                if (!obstacle || !obstacle.gameObject.activeInHierarchy)
                    continue;

                float distance = (obstacle.transform.position - position).sqrMagnitude;
                if (change.Enable && entry.Suspended && distance <= entry.NearSquared)
                {
                    obstacle.enabled = true;
                    entry.Suspended = false;
                    _enabledCount++;
                    applied++;
                }
                else if (!change.Enable && obstacle.enabled && distance > entry.FarSquared)
                {
                    obstacle.enabled = false;
                    entry.Suspended = true;
                    _disabledCount++;
                    applied++;
                }
            }

            _slowestBatch = Math.Max(_slowestBatch, ElapsedMilliseconds(start));
        }

        private static double ElapsedMilliseconds(long start)
        {
            return (Stopwatch.GetTimestamp() - start) * (1000d / Stopwatch.Frequency);
        }

        private static void Clear()
        {
            foreach (var entry in Obstacles.Values)
                if (entry.Suspended && entry.Obstacle)
                    entry.Obstacle.enabled = true;
            Obstacles.Clear();
            PendingObjects.Clear();
            SceneRoots.Clear();
            Discovered.Clear();
            Changes.Clear();
            Destroyed.Clear();
            _level = null;
            _nextChange = _enabledCount = _disabledCount = 0;
            _nextRefresh = _worstFrame = 0f;
            _slowestBatch = 0d;
            _nextReport = Time.unscaledTime + 4f;
        }

        internal static void Shutdown()
        {
            if (!_enabled)
                return;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneUnloaded -= SceneUnloaded;
            Clear();
            _enabled = false;
        }
    }
}
