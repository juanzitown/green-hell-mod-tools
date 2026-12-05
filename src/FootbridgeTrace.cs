using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    internal static class FootbridgeTrace
    {
        private const float NearDistance = 65f;
        private sealed class Bridge
        {
            internal readonly HashSet<string> LoggedEvents = new HashSet<string>();
            internal int Updates;
            internal double UpdateMilliseconds;
            internal double SlowestUpdate;
            internal float NextSlowLog;
            internal Renderer[] Renderers;
            internal int VisibleRenderers;
            internal float NextVisibilityCheck;
        }

        private static readonly Dictionary<Construction, Bridge> Bridges = new Dictionary<Construction, Bridge>();
        private static readonly List<Construction> Unloaded = new List<Construction>();
        private static ConfigEntry<bool> _enabled;
        private static ManualLogSource _logger;
        private static MainLevel _level;
        private static Construction _nearest;
        private static float _sampleSeconds;
        private static int _frames;
        private static float _worstFrame;

        internal static void Initialize(ConfigFile config, ManualLogSource logger)
        {
            _logger = logger;
            _enabled = config.Bind("Diagnostics", "TraceFootbridges", true,
                "Log Temp_Bridge and Temp_Bridge_Snap lifecycle timings and nearby frame samples.");
        }

        private static bool Enabled { get { return _enabled != null && _enabled.Value; } }

        private static bool IsFootbridge(Construction construction)
        {
            if (!construction || construction.m_Info == null)
                return false;

            var id = construction.m_Info.m_ID;
            return id == Enums.ItemID.Temp_Bridge || id == Enums.ItemID.Temp_Bridge_Snap;
        }

        private static Bridge Track(Construction construction)
        {
            Bridge bridge;
            if (!Bridges.TryGetValue(construction, out bridge))
            {
                bridge = new Bridge();
                Bridges.Add(construction, bridge);
            }
            return bridge;
        }

        internal static void Update()
        {
            var level = MainLevel.Instance;
            if (level != _level)
            {
                _level = level;
                Bridges.Clear();
                _nearest = null;
                ResetFrameSample();
                if (Enabled && level && Construction.s_AllConstructions != null)
                    foreach (Construction construction in Construction.s_AllConstructions)
                        if (IsFootbridge(construction))
                            Track(construction);
            }

            if (!Enabled || !level || !level.m_LevelStarted || Bridges.Count == 0)
                return;

            var player = Player.Get();
            if (!player)
                return;

            var bag = Inventory3DManager.Get();
            if (Time.timeScale <= 0f || (bag && bag.IsActive()))
            {
                ResetFrameSample();
                return;
            }

            Vector3 position = player.transform.position;
            float closest = NearDistance * NearDistance;
            Construction nearest = null;
            foreach (var pair in Bridges)
            {
                var construction = pair.Key;
                if (!construction)
                {
                    Unloaded.Add(construction);
                    continue;
                }
                if (!construction.gameObject.activeInHierarchy)
                    continue;

                float distance = (construction.transform.position - position).sqrMagnitude;
                if (distance < closest)
                {
                    nearest = construction;
                    closest = distance;
                }
            }

            foreach (Construction construction in Unloaded)
                Bridges.Remove(construction);
            Unloaded.Clear();

            if (_nearest && _nearest.gameObject.activeInHierarchy &&
                (_nearest.transform.position - position).sqrMagnitude < NearDistance * NearDistance)
                nearest = _nearest;

            if (_nearest != nearest)
            {
                _nearest = nearest;
                ResetFrameSample();
                if (nearest)
                {
                    Bridge bridge = Bridges[nearest];
                    bridge.Renderers = nearest.GetComponentsInChildren<Renderer>(true);
                    bridge.VisibleRenderers = CountVisible(bridge.Renderers);
                    bridge.NextVisibilityCheck = Time.unscaledTime;
                    _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                        "Passadico trace: approached {0} at {1}; {2}/{3} renderers visible, {4} colliders, frame {5:F1}ms",
                        nearest.m_Info.m_ID, nearest.transform.position, bridge.VisibleRenderers, bridge.Renderers.Length,
                        nearest.GetComponentsInChildren<Collider>(true).Length, Time.unscaledDeltaTime * 1000f));
                }
            }

            if (!nearest)
                return;

            Bridge sample = Bridges[nearest];
            if (sample.Renderers != null && Time.unscaledTime >= sample.NextVisibilityCheck)
            {
                sample.NextVisibilityCheck = Time.unscaledTime + 0.15f;
                int visible = CountVisible(sample.Renderers);
                if ((visible == 0) != (sample.VisibleRenderers == 0))
                    _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                        "Passadico trace: {0} at {1}; visibility {2}->{3}, frame {4:F1}ms",
                        nearest.m_Info.m_ID, nearest.transform.position, sample.VisibleRenderers, visible,
                        Time.unscaledDeltaTime * 1000f));
                sample.VisibleRenderers = visible;
            }

            float seconds = Time.unscaledDeltaTime;
            _sampleSeconds += seconds;
            _frames++;
            _worstFrame = Mathf.Max(_worstFrame, seconds);
            if (_sampleSeconds < 4f)
                return;

            _logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                "Passadico trace: {0} at {1}; frame avg {2:F1}ms, max {3:F1}ms; UpdateMe {4} calls, max {5:F2}ms, total {6:F2}ms",
                nearest.m_Info.m_ID, nearest.transform.position, _sampleSeconds * 1000f / _frames,
                _worstFrame * 1000f, sample.Updates, sample.SlowestUpdate, sample.UpdateMilliseconds));
            ResetFrameSample();
        }

        private static int CountVisible(Renderer[] renderers)
        {
            int count = 0;
            foreach (Renderer renderer in renderers)
                if (renderer && renderer.isVisible)
                    count++;
            return count;
        }

        private static void ResetFrameSample()
        {
            _sampleSeconds = _worstFrame = 0f;
            _frames = 0;
            Bridge sample;
            if (_nearest && Bridges.TryGetValue(_nearest, out sample))
            {
                sample.Updates = 0;
                sample.UpdateMilliseconds = sample.SlowestUpdate = 0d;
            }
        }

        private static double ElapsedMilliseconds(long start)
        {
            return (Stopwatch.GetTimestamp() - start) * (1000d / Stopwatch.Frequency);
        }

        [HarmonyPatch]
        private static class Lifecycle
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (string name in new[] { "Start", "Enable", "SetupAfterLoad" })
                {
                    MethodInfo method = AccessTools.DeclaredMethod(typeof(Construction), name);
                    if (method != null)
                        yield return method;
                }
            }

            private static void Prefix(Construction __instance, out long __state)
            {
                __state = Enabled && IsFootbridge(__instance) ? Stopwatch.GetTimestamp() : 0L;
            }

            private static void Postfix(Construction __instance, MethodBase __originalMethod, long __state)
            {
                if (!Enabled || !IsFootbridge(__instance))
                    return;

                Bridge bridge = Track(__instance);
                double milliseconds = __state == 0L ? 0d : ElapsedMilliseconds(__state);
                bool first = bridge.LoggedEvents.Add(__originalMethod.Name);
                if (!first && (milliseconds < 6d || Time.unscaledTime < bridge.NextSlowLog))
                    return;

                bridge.NextSlowLog = Time.unscaledTime + 1f;
                _logger.LogInfo(string.Format(CultureInfo.InvariantCulture, "Passadico trace: {0} {1} at {2}; wrapper {3:F2}ms",
                    __instance.m_Info.m_ID, __originalMethod.Name, __instance.transform.position, milliseconds));
            }
        }

        [HarmonyPatch(typeof(Construction), nameof(Construction.UpdateMe))]
        private static class UpdateTiming
        {
            private static void Prefix(Construction __instance, out long __state)
            {
                __state = Enabled && ReferenceEquals(__instance, _nearest) ? Stopwatch.GetTimestamp() : 0L;
            }

            private static void Postfix(Construction __instance, long __state)
            {
                if (__state == 0L)
                    return;

                Bridge sample;
                if (!Bridges.TryGetValue(__instance, out sample))
                    return;

                double milliseconds = ElapsedMilliseconds(__state);
                sample.Updates++;
                sample.UpdateMilliseconds += milliseconds;
                sample.SlowestUpdate = System.Math.Max(sample.SlowestUpdate, milliseconds);
            }
        }
    }
}
