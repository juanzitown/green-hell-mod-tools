using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    internal static class CampfireClock
    {
        private static readonly FieldInfo BurningDuration = AccessTools.Field(typeof(Firecamp), "m_BurningDuration");
        private static readonly Func<Firecamp, float> BurningLength = (Func<Firecamp, float>)Delegate.CreateDelegate(
            typeof(Func<Firecamp, float>), AccessTools.Method(typeof(Firecamp), "GetBurningLength"));

        private static MainLevel _level;
        private static int _sampledFrame = -1;
        private static float _sampleSeconds;
        private static float _sampleBurnTime;
        private static float _burnRate;

        internal static float GetRemainingBurnTime(Firecamp fire)
        {
            return Mathf.Max(0f, BurningLength(fire) - (float)BurningDuration.GetValue(fire));
        }

        internal static float GetBurnRate()
        {
            var level = MainLevel.Instance;
            if (!ReferenceEquals(level, _level))
            {
                _level = level;
                _sampleSeconds = _sampleBurnTime = _burnRate = 0f;
                _sampledFrame = -1;
            }

            if (!level || !level.m_TODSky || _sampledFrame == Time.frameCount)
                return _burnRate;

            if (_sampledFrame != Time.frameCount - 1)
                _sampleSeconds = _sampleBurnTime = 0f;
            _sampledFrame = Time.frameCount;
            float realSeconds = Time.unscaledDeltaTime;
            if (Time.timeScale <= 0f || realSeconds <= 0f || HUDSleeping.Get() == null ||
                SleepController.Get() == null || ConsciousnessController.Get() == null)
                return _burnRate;

            // This applies the same sleep and unconsciousness rules as Firecamp.
            float burnTime = level.GetGameTimeDeltaScaled();
            if (!(burnTime > 0f) || float.IsInfinity(burnTime))
                return _burnRate;

            // Average across several frames to keep the displayed second stable.
            _sampleSeconds += realSeconds;
            _sampleBurnTime += burnTime;
            if (_sampleSeconds >= 0.25f)
            {
                _burnRate = _sampleBurnTime / _sampleSeconds;
                _sampleSeconds = _sampleBurnTime = 0f;
            }

            return _burnRate;
        }
    }
}
