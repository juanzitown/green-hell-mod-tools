using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class BackpackTools
    {
        private static MainLevel _level;
        private static bool _previousNativeGodMode;
        private static float _nextAilmentCheck;
        private static readonly FieldInfo DiseaseRequests = AccessTools.Field(typeof(PlayerDiseasesModule), "m_Requests");
        internal static bool GodMode { get; private set; }

        internal static void ToggleGodMode()
        {
            if (GodMode)
            {
                DisableGodMode();
                return;
            }

            _previousNativeGodMode = Cheats.m_GodMode;
            GodMode = true;
            Cheats.m_GodMode = true;
            _nextAilmentCheck = 0f;
        }

        internal static void DisableGodMode()
        {
            if (!GodMode)
                return;

            GodMode = false;
            Cheats.m_GodMode = _previousNativeGodMode;
        }

        internal static void Update()
        {
            var level = MainLevel.Instance;
            if (level != _level)
            {
                _level = level;
                DisableGodMode();
            }

            if (!level || !level.m_LevelStarted || !GodMode)
                return;

            var player = Player.Get();
            if (!player || player.IsDead())
                return;

            FillSurvivalMeters();
            ClearAilments();
        }

        private static void FillSurvivalMeters()
        {
            var condition = PlayerConditionModule.Get();
            if (condition)
            {
                condition.m_HP = condition.GetMaxHP();
                condition.m_Stamina = condition.GetMaxStamina();
                condition.m_Energy = condition.GetMaxEnergy();
                condition.m_Hydration = condition.GetMaxHydration();
                condition.m_NutritionCarbo = condition.GetMaxNutritionCarbo();
                condition.m_NutritionFat = condition.GetMaxNutritionFat();
                condition.m_NutritionProteins = condition.GetMaxNutritionProtein();
                condition.m_Oxygen = condition.m_MaxOxygen;
            }

            var sanity = PlayerSanityModule.Get();
            if (sanity)
                sanity.m_Sanity = PlayerSanityModule.MAX_SANITY;
        }

        private static void ClearAilments()
        {
            if (Time.unscaledTime < _nextAilmentCheck)
                return;
            _nextAilmentCheck = Time.unscaledTime + 0.25f;

            var diseases = PlayerDiseasesModule.Get();
            if (diseases)
            {
                var queued = DiseaseRequests == null ? null : DiseaseRequests.GetValue(diseases) as IList;
                if (queued != null)
                    queued.Clear();
                if (diseases.IsAnyDiseaseActive())
                    diseases.HealAllDiseases();
            }

            var injuries = PlayerInjuryModule.Get();
            if (!injuries)
                return;
            while (injuries.GetInjuriesCount() > 0)
            {
                int count = injuries.GetInjuriesCount();
                var injury = injuries.GetInjury(count - 1);
                if (injury == null)
                    break;
                injuries.HealInjury(injury);
                if (injuries.GetInjuriesCount() >= count)
                    break;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), nameof(Player.TakeDamage))]
        private static bool BlockPlayerHit(Player __instance, ref bool __result)
        {
            if (!GodMode || __instance != Player.Get())
                return true;

            __result = false;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(PlayerConditionModule), "m_HP", MethodType.Setter)]
        private static bool BlockHealthLoss(PlayerConditionModule __instance, float __0)
        {
            return !GodMode || __instance != PlayerConditionModule.Get() || __0 >= __instance.m_HP;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ItemInfo), "m_Health", MethodType.Setter)]
        private static bool PreserveWeaponDurability(ItemInfo __instance, float __0)
        {
            if (!GodMode || __0 >= __instance.m_Health)
                return true;

            var player = Player.Get();
            if (!player)
                return true;

            return !IsEquippedWeapon(player.GetCurrentItem(Enums.Hand.Left), __instance) &&
                !IsEquippedWeapon(player.GetCurrentItem(Enums.Hand.Right), __instance);
        }

        private static bool IsEquippedWeapon(Item item, ItemInfo info)
        {
            return item && ReferenceEquals(item.m_Info, info) && (info.IsWeapon() || item is ItemTool);
        }
    }
}
