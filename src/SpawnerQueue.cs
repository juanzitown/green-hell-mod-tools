using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using AIs;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GHTimers
{
    internal static class SpawnerQueue
    {
        private const int RequestsPerFrame = 8;
        private const double FrameBudgetMilliseconds = 2d;

        private struct Request
        {
            internal Object Target;
            internal BalanceSystem20 BalanceSystem;
            internal Vector3 Position;
            internal float QueuedAt;
            internal float DistanceSquared;
        }

        private static readonly Dictionary<Object, Request> Pending = new Dictionary<Object, Request>();
        private static readonly List<Request> Batch = new List<Request>();
        private static ManualLogSource _logger;
        private static Harmony _hooks;
        private static bool _enabled;
        private static bool _attempted;
        private static MainLevel _level;
        private static Object _replaying;
        private static Action<AISpawner> _worldSpawn;
        private static Action<AISpawnerLocal> _localSpawn;
        private static Func<AISpawner, bool> _worldCanSpawn;
        private static Func<AISpawnerLocal, bool> _localCanSpawn;
        private static Func<BalanceSystem20, bool> _isDeserializing;
        private static float _nextReport;
        private static int _aiAttempts;
        private static int _terrainEntries;
        private static double _slowestBatch;

        internal static void Initialize(ConfigFile config, ManualLogSource logger)
        {
            _logger = logger;
            _enabled = config.Bind("Diagnostics", "QueueSpawnerRequests", true,
                "Batch regular AI and terrain balance spawn requests nearest first after entering a save. Requires restart.").Value;
        }

        private static void InstallHooks()
        {
            _attempted = true;
            var harmony = new Harmony("local.greenhell.timers.spawner-queue");
            try
            {
                var world = AccessTools.DeclaredMethod(typeof(AISpawner), "UpdateSpawn");
                var local = AccessTools.DeclaredMethod(typeof(AISpawnerLocal), "UpdateSpawn");
                _worldSpawn = AccessTools.MethodDelegate<Action<AISpawner>>(world);
                _localSpawn = AccessTools.MethodDelegate<Action<AISpawnerLocal>>(local);
                _worldCanSpawn = AccessTools.MethodDelegate<Func<AISpawner, bool>>(
                    AccessTools.DeclaredMethod(typeof(AISpawner), "CanSpawn"));
                _localCanSpawn = AccessTools.MethodDelegate<Func<AISpawnerLocal, bool>>(
                    AccessTools.DeclaredMethod(typeof(AISpawnerLocal), "CanSpawn"));
                _isDeserializing = AccessTools.MethodDelegate<Func<BalanceSystem20, bool>>(
                    AccessTools.DeclaredMethod(typeof(BalanceSystem20), "IsDeserializingNetworkData"));

                PatchPrefix(harmony, world, nameof(BeforeWorldSpawn));
                PatchPrefix(harmony, local, nameof(BeforeLocalSpawn));
                PatchPrefix(harmony, AccessTools.DeclaredMethod(typeof(BalanceSystem20), "OnObjectTriggerExit"), nameof(CancelTerrainEntry));
                PatchPrefix(harmony, AccessTools.DeclaredMethod(typeof(BalanceSystem20), nameof(BalanceSystem20.OnObjectTriggerEnter)),
                    nameof(BeforeTerrainEntry));
                _hooks = harmony;
                _logger.LogInfo("Spawner queue enabled in the loaded save.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                _logger.LogWarning("Spawner queue could not start. " + error.Message);
            }
        }

        private static void PatchPrefix(Harmony harmony, MethodInfo method, string prefix)
        {
            harmony.Patch(method, prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SpawnerQueue), prefix)));
        }

        private static bool BeforeWorldSpawn(AISpawner __instance, List<Vector3> ___m_Positions,
            float ___m_MinDistance, float ___m_MaxDistance)
        {
            if (!CanQueue(__instance))
                return true;
            if (Pending.ContainsKey(__instance) || !_worldCanSpawn(__instance))
                return false;

            QueueAI(__instance, ___m_Positions, ___m_MinDistance, ___m_MaxDistance);
            return false;
        }

        private static bool BeforeLocalSpawn(AISpawnerLocal __instance, List<Vector3> ___m_Positions,
            float ___m_MinDistance, float ___m_MaxDistance)
        {
            if (!CanQueue(__instance))
                return true;
            if (Pending.ContainsKey(__instance) || !_localCanSpawn(__instance))
                return false;

            QueueAI(__instance, ___m_Positions, ___m_MinDistance, ___m_MaxDistance);
            return false;
        }

        private static void QueueAI(Behaviour spawner, List<Vector3> positions, float min, float max)
        {
            var playerPosition = Player.Get().transform.position;
            float closest = max;
            Vector3 nearest = Vector3.zero;
            bool found = false;
            foreach (var position in positions)
            {
                float distance = Vector3.Distance(position, playerPosition);
                if (distance > min && distance < closest)
                {
                    closest = distance;
                    nearest = position;
                    found = true;
                }
            }
            if (found)
                AddRequest(spawner, nearest, null);
        }

        private static bool BeforeTerrainEntry(BalanceSystem20 __instance, GameObject obj)
        {
            if (!obj || !obj.name.StartsWith("Terrain_BalanceSpawner", StringComparison.OrdinalIgnoreCase) ||
                !CanQueue(obj) || _isDeserializing(__instance))
                return true;

            if (!Pending.ContainsKey(obj))
                AddRequest(obj, obj.transform.position, __instance);
            return false;
        }

        private static void CancelTerrainEntry(GameObject obj)
        {
            if (obj)
                Pending.Remove(obj);
        }

        private static bool CanQueue(Object target)
        {
            return _hooks != null && _replaying != target && _level && _level == MainLevel.Instance &&
                _level.m_LevelStarted && Player.Get() && ReplTools.IsPlayingAlone();
        }

        private static void AddRequest(Object target, Vector3 position, BalanceSystem20 system)
        {
            Pending.Add(target, new Request
            {
                Target = target,
                Position = position,
                BalanceSystem = system,
                QueuedAt = Time.unscaledTime
            });
        }

        internal static void Update()
        {
            if (!_enabled)
                return;

            var level = MainLevel.Instance;
            if (_level != level)
            {
                ClearRequests();
                _level = level;
            }
            if (!level || !level.m_LevelStarted || Time.timeScale <= 0f)
                return;

            var player = Player.Get();
            if (!player)
                return;

            if (!_attempted && ReplTools.IsPlayingAlone())
                InstallHooks();
            if (_hooks == null)
                return;

            if (Pending.Count > 0)
                ProcessBatch(player.transform.position);

            if (Time.unscaledTime >= _nextReport)
            {
                if (_aiAttempts > 0 || _terrainEntries > 0)
                    _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                        "Spawner queue: {0} AI checks, {1} terrain entries, {2} pending; slowest batch {3:F2}ms.",
                        _aiAttempts, _terrainEntries, Pending.Count, _slowestBatch));
                _aiAttempts = _terrainEntries = 0;
                _slowestBatch = 0d;
                _nextReport = Time.unscaledTime + 4f;
            }
        }

        private static void ProcessBatch(Vector3 position)
        {
            long start = Stopwatch.GetTimestamp();
            float overdue = Time.unscaledTime - 0.5f;
            foreach (var request in Pending.Values)
            {
                var candidate = request;
                candidate.DistanceSquared = (candidate.Position - position).sqrMagnitude;
                Batch.Add(candidate);
            }
            Batch.Sort((left, right) =>
            {
                bool leftOverdue = left.QueuedAt < overdue;
                bool rightOverdue = right.QueuedAt < overdue;
                if (leftOverdue || rightOverdue)
                    return left.QueuedAt.CompareTo(right.QueuedAt);
                return left.DistanceSquared.CompareTo(right.DistanceSquared);
            });

            try
            {
                int processed = 0;
                foreach (var request in Batch)
                {
                    if (processed > 0 && (processed >= RequestsPerFrame || ElapsedMilliseconds(start) >= FrameBudgetMilliseconds))
                        break;
                    if (!Pending.Remove(request.Target) || !request.Target)
                        continue;

                    _replaying = request.Target;
                    var ai = request.Target as AISpawner;
                    var localAI = request.Target as AISpawnerLocal;
                    var terrain = request.Target as GameObject;
                    if (ai && ai.isActiveAndEnabled)
                    {
                        _worldSpawn(ai);
                        _aiAttempts++;
                        processed++;
                    }
                    else if (localAI && localAI.isActiveAndEnabled)
                    {
                        _localSpawn(localAI);
                        _aiAttempts++;
                        processed++;
                    }
                    else if (terrain && terrain.activeInHierarchy && request.BalanceSystem)
                    {
                        request.BalanceSystem.OnObjectTriggerEnter(terrain);
                        _terrainEntries++;
                        processed++;
                    }
                    _replaying = null;
                }
            }
            finally
            {
                _replaying = null;
                Batch.Clear();
                _slowestBatch = Math.Max(_slowestBatch, ElapsedMilliseconds(start));
            }
        }

        private static double ElapsedMilliseconds(long start)
        {
            return (Stopwatch.GetTimestamp() - start) * (1000d / Stopwatch.Frequency);
        }

        private static void ClearRequests()
        {
            Pending.Clear();
            Batch.Clear();
            _aiAttempts = _terrainEntries = 0;
            _slowestBatch = 0d;
            _nextReport = Time.unscaledTime + 4f;
        }

        internal static void Shutdown()
        {
            if (_hooks != null)
                _hooks.UnpatchSelf();
            _hooks = null;
            _level = null;
            _attempted = false;
            ClearRequests();
        }
    }
}
