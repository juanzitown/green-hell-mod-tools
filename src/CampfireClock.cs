using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class CampfireClock
    {
        private static readonly FieldInfo BurningDuration = AccessTools.Field(typeof(Firecamp), "m_BurningDuration");
        private static readonly Func<Firecamp, float> BurningLength = (Func<Firecamp, float>)Delegate.CreateDelegate(
            typeof(Func<Firecamp, float>), AccessTools.Method(typeof(Firecamp), "GetBurningLength"));
        private static readonly FieldInfo InverseTimeCurve = AccessTools.Field(typeof(TOD_Time), "timeCurveInverse");

        private static MainLevel _level;
        private static int _sampledFrame = -1;
        private static float _sampleSeconds;
        private static float _sampleBurnTime;
        private static float _burnRate;
        internal static bool Enabled { get; private set; }
        private static bool _burnRatePatched;
        private const float BurnMultiplier = 3f;

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(Firecamp), "UpdateBuriningDuration")]
        private static IEnumerable<CodeInstruction> SlowFuelConsumption(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var scale = AccessTools.Method(typeof(CampfireClock), nameof(ScaleBurnDelta));
            for (int i = 0; i < codes.Count; i++)
            {
                var code = codes[i];
                if (code.opcode == OpCodes.Add && i + 1 < codes.Count &&
                    codes[i + 1].StoresField(BurningDuration))
                {
                    // Scale the elapsed game time before the native code consumes fuel.
                    var call = new CodeInstruction(OpCodes.Call, scale);
                    call.labels.AddRange(code.labels);
                    code.labels.Clear();
                    _burnRatePatched = true;
                    yield return call;
                }
                yield return code;
            }
        }

        private static float ScaleBurnDelta(float hours)
        {
            return Enabled ? hours / BurnMultiplier : hours;
        }

        internal static void Toggle()
        {
            Enabled = !Enabled;
            if (!Enabled)
                CampfireLabels.RemoveLabels();
        }

        internal static float GetRemainingBurnTime(Firecamp fire, out int percent)
        {
            float capacity = BurningLength(fire);
            float remaining = Mathf.Clamp(capacity - (float)BurningDuration.GetValue(fire), 0f, capacity);
            percent = capacity > 0f ? Mathf.RoundToInt(100f * remaining / capacity) : 0;
            return Enabled && _burnRatePatched ? remaining * BurnMultiplier : remaining;
        }

        internal static float EstimateSeconds(float remainingHours)
        {
            var level = MainLevel.Instance;
            var sky = level ? level.m_TODSky : null;
            var clock = sky && sky.Components != null ? sky.Components.Time : null;
            if (clock && clock.ProgressTime && !clock.UseDeviceTime && Time.timeScale > 0f &&
                clock.m_DayLengthInMinutes > 0f && clock.m_NightLengthInMinutes > 0f &&
                clock.m_DayLen > 0f && clock.m_NightLen > 0f)
            {
                var inverse = clock.UseTimeCurve && InverseTimeCurve != null
                    ? InverseTimeCurve.GetValue(clock) as AnimationCurve : null;
                if (!clock.UseTimeCurve || inverse != null)
                {
                    // The game advances the clock at separate speeds between 06:00 and 18:00 and overnight.
                    float day = 3600f * clock.m_DayLengthInMinutes / clock.m_DayLen;
                    float night = 3600f * clock.m_NightLengthInMinutes / clock.m_NightLen;
                    float hour = Mathf.Repeat(sky.Cycle.Hour, 24f);
                    float end = hour + remainingHours;
                    float projected = Mathf.Floor(end / 24f) * SecondsFromMidnight(24f, day, night, inverse) +
                        SecondsFromMidnight(Mathf.Repeat(end, 24f), day, night, inverse) -
                        SecondsFromMidnight(hour, day, night, inverse);
                    if (projected >= 0f && !float.IsInfinity(projected))
                        return projected / Time.timeScale;
                }
            }

            float rate = GetBurnRate();
            return rate > 0f ? remainingHours / rate : float.NaN;
        }

        private static float SecondsFromMidnight(float hour, float day, float night, AnimationCurve inverse)
        {
            float start = RawHour(0f, inverse);
            float dawn = RawHour(6f, inverse);
            float dusk = RawHour(18f, inverse);
            float current = RawHour(hour, inverse);
            if (hour <= 6f)
                return (current - start) * night;
            if (hour <= 18f)
                return (dawn - start) * night + (current - dawn) * day;
            return (dawn - start) * night + (dusk - dawn) * day + (current - dusk) * night;
        }

        private static float RawHour(float hour, AnimationCurve inverse)
        {
            return inverse == null ? hour : inverse.Evaluate(hour);
        }

        private static float GetBurnRate()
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
