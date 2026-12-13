using System.Reflection;
using HarmonyLib;

namespace GHTimers
{
    internal static class RainTools
    {
        private const float DurationMinutes = 60f;
        private static readonly FieldInfo CurrentRain = AccessTools.Field(typeof(RainManager), "m_CurrentRainData");
        private static readonly FieldInfo ScenarioRain = AccessTools.Field(typeof(RainManager), "m_ScenarioRain");
        private static RainManager _manager;
        private static object _activeRain;
        private static float _startedAt;

        internal static string Trigger()
        {
            var level = MainLevel.Instance;
            var rain = RainManager.Get();
            if (!level || !level.m_LevelStarted || !rain)
                return "Rain is unavailable in this level.";
            if (!ReplTools.IsPlayingAlone() && !ReplTools.AmIMaster())
                return "Only the co-op host can trigger rain.";
            if (rain.IsRain())
                return "It is already raining.";
            if (CurrentRain == null || ScenarioRain == null || ScenarioRain.GetValue(rain) == null)
                return "The rain system is unavailable.";

            rain.ScenarioStartRain();
            _activeRain = CurrentRain.GetValue(rain);
            _startedAt = level.GetCurrentTimeMinutes();
            _manager = rain;
            return "Rain triggered for one in-game hour.";
        }

        internal static void Update()
        {
            if (_activeRain == null)
                return;
            var level = MainLevel.Instance;
            if (!level || !_manager || _manager != RainManager.Get())
            {
                _activeRain = null;
                _manager = null;
                return;
            }
            if (level.GetCurrentTimeMinutes() - _startedAt >= DurationMinutes)
                End();
        }

        internal static void End()
        {
            if (_activeRain != null && _manager && _manager == RainManager.Get() &&
                ReferenceEquals(CurrentRain.GetValue(_manager), _activeRain))
                _manager.ScenarioStopRain();
            _activeRain = null;
            _manager = null;
        }
    }
}
