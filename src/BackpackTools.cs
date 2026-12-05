using System.Collections;
using System.Collections.Generic;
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
        private static float _nextContactCheck;
        private static float _nextAilmentCheck;
        private static bool _cleaningDebris;
        private static bool _discardBlueprintRefunds;
        private static readonly Collider[] Contacts = new Collider[192];
        private static readonly HashSet<Item> ProcessedContacts = new HashSet<Item>();
        private static readonly HashSet<ConstructionGhost> ProcessedBlueprints = new HashSet<ConstructionGhost>();
        private static readonly HashSet<Item> DemolishedSources = new HashSet<Item>();
        private static readonly HashSet<Item> DeletedGroundItems = new HashSet<Item>();
        private static readonly HashSet<Item> NewDebris = new HashSet<Item>();
        private static readonly List<Item> DebrisToDelete = new List<Item>();
        private static readonly FieldInfo DiseaseRequests = AccessTools.Field(typeof(PlayerDiseasesModule), "m_Requests");
        internal static bool GodMode { get; private set; }
        internal static bool OneTapDestroy { get; private set; }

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
            _nextContactCheck = 0f;
            _nextAilmentCheck = 0f;
        }

        internal static void DisableGodMode()
        {
            if (!GodMode)
                return;

            GodMode = false;
            Cheats.m_GodMode = _previousNativeGodMode;
            DemolishedSources.Clear();
            DeletedGroundItems.Clear();
            NewDebris.Clear();
            DebrisToDelete.Clear();
        }

        internal static void ToggleDemolition() { OneTapDestroy = !OneTapDestroy; }

        internal static void Update()
        {
            var level = MainLevel.Instance;
            if (level != _level)
            {
                _level = level;
                DisableGodMode();
                OneTapDestroy = false;
            }

            if ((!GodMode && !OneTapDestroy) || !level || !level.m_LevelStarted)
                return;

            var player = Player.Get();
            if (!player || player.IsDead())
                return;

            if (GodMode)
            {
                FillSurvivalMeters();
                ClearAilments();
                DebrisToDelete.AddRange(NewDebris);
                NewDebris.Clear();
                foreach (Item debris in DebrisToDelete)
                    RemoveLooseItem(debris);
                DebrisToDelete.Clear();
                DemolishedSources.RemoveWhere(item => !item);
                DeletedGroundItems.RemoveWhere(item => !item);
            }

            if (Time.timeScale <= 0f || !ReplTools.IsPlayingAlone() ||
                (Cursor.visible && Cursor.lockState != CursorLockMode.Locked))
                return;

            var bag = Inventory3DManager.Get();
            if ((bag && bag.IsActive()) || GreenHellGame.IsYesNoDialogActive())
                return;

            if (GodMode)
                DestroyContacts(player);

            if (!OneTapDestroy || !Input.GetKeyDown(KeyCode.F7))
                return;

            var cameras = CameraManager.Get();
            var camera = cameras ? cameras.m_MainCamera : null;
            if (!camera)
                return;

            RaycastHit hit;
            Ray aim = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(aim, out hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            TryDemolish(hit.collider.GetComponentInParent<Construction>());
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

        private static void DestroyContacts(Player player)
        {
            if (Time.time < _nextContactCheck)
                return;
            _nextContactCheck = Time.time + 0.1f;

            var body = player.m_CharacterController;
            if (body == null || !body.transform)
                return;

            Transform bodyTransform = body.transform;
            Vector3 center = bodyTransform.TransformPoint(body.center);
            Vector3 scale = bodyTransform.lossyScale;
            float bodyRadius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float segment = Mathf.Max(0f, body.height * Mathf.Abs(scale.y) * 0.5f - bodyRadius);
            Vector3 offset = bodyTransform.up * segment;
            float radius = bodyRadius + Mathf.Max(0.10f, body.skinWidth);
            int count = Physics.OverlapCapsuleNonAlloc(center - offset, center + offset, radius, Contacts,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

            ProcessedContacts.Clear();
            ProcessedBlueprints.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider collider = Contacts[i];
                Contacts[i] = null;
                if (!collider || collider.transform.IsChildOf(player.transform))
                    continue;

                var blueprint = collider.GetComponentInParent<ConstructionGhost>();
                if (blueprint)
                {
                    if (ProcessedBlueprints.Add(blueprint))
                        CancelBlueprint(blueprint);
                    continue;
                }

                var item = collider.GetComponentInParent<Item>();
                if (!CanRemoveWorldItem(item))
                    continue;

                var construction = item as Construction;
                if (construction)
                {
                    if (!collider.isTrigger && !construction.m_Destroying && ProcessedContacts.Add(item))
                        DestroyWithDebrisCleanup(item, () => TryDemolish(construction, false));
                    continue;
                }

                if (collider.isTrigger && (item.transform.position - center).sqrMagnitude >
                    (segment + radius + 0.25f) * (segment + radius + 0.25f))
                    continue;
                if (!ProcessedContacts.Add(item))
                    continue;

                RemoveLooseItem(item);
            }
            ProcessedContacts.Clear();
            ProcessedBlueprints.Clear();
        }

        private static bool CanRemoveWorldItem(Item item)
        {
            return item && !item.m_ScenarioItem && !item.m_DestroyingOnlyScript && !item.m_IsBeingDestroyed &&
                !item.m_InPlayersHand && !item.m_InInventory && !item.m_InStorage;
        }

        private static void RemoveLooseItem(Item item)
        {
            if (!CanRemoveWorldItem(item) || item is Construction || item.IsImmutableSceneObject())
                return;

            var slot = item.m_CurrentSlot;
            if ((slot && !slot.IsStack()) || (item.transform.parent && item.transform.parent.GetComponentInParent<Construction>()))
                return;

            if (!DeletedGroundItems.Add(item))
                return;

            bool previous = _cleaningDebris;
            _cleaningDebris = true;
            try
            {
                RecordStaticRemoval(item);
                Object.Destroy(item.gameObject);
            }
            finally
            {
                _cleaningDebris = previous;
            }
        }

        private static void RecordStaticRemoval(Item item)
        {
            if (!item.IsSceneObject() && !item.m_IsPlant && !item.m_IsTree && !item.m_IsLeaf)
                return;

            var manager = StaticObjectsManager.Get();
            if (!manager || manager.m_ReplacedMap == null || manager.m_DestroyedObjects == null)
                return;

            StaticObjectClass source = null;
            foreach (var replacement in manager.m_ReplacedMap)
            {
                if (replacement.Value == item.gameObject)
                {
                    source = replacement.Key;
                    break;
                }
            }
            if (source == null)
                return;

            Vector3 position = item.transform.position;
            manager.ObjectDestroyed(item.gameObject);
            var records = manager.m_DestroyedObjects.GetPointsInGivenRadius(position, 0.01f);
            if (records == null)
                return;

            foreach (StaticObjectsDestroyedData record in records)
            {
                if (record.m_Static != source)
                    continue;

                // A negative timestamp tells the game's regrowth loop to leave this deletion alone.
                record.m_State = StaticObjectDestroyedState.Destroyed;
                record.m_DestroyTime = -1f;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BalanceSystem20), "ItemDestroyed")]
        private static void MarkFullSpawnRemoval(string __0, GameObject __1, ref bool __2, GameObject __3,
            Dictionary<string, List<BalanceSystemObject>> ___m_ObjectsInArea)
        {
            // Deleting a whole spawned item is distinct from unloading it or deleting one child of a cluster.
            if (!__1 || __1 != __3)
                return;

            var item = __1.GetComponent<Item>();
            if (!item || !DeletedGroundItems.Contains(item))
                return;

            __2 = true;
            List<BalanceSystemObject> records;
            if (!___m_ObjectsInArea.TryGetValue(__0, out records))
                return;

            foreach (BalanceSystemObject record in records)
            {
                if (record.m_GameObject != __1 || !record.m_BalanceSpawner)
                    continue;

                var spawner = record.m_BalanceSpawner.GetComponent<BalanceSpawner>();
                if (spawner)
                    spawner.m_LastSpawnObjectTime = Time.time;
                break;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Item), "OnDestroyToCollect")]
        private static bool SkipGroundItemBreakup(Item __instance)
        {
            return !DeletedGroundItems.Contains(__instance);
        }

        private static void CancelBlueprint(ConstructionGhost blueprint)
        {
            if (!blueprint.m_CanDeconstruct || blueprint.m_Challenge || blueprint.IsChapelRebuildActivityGhost() ||
                blueprint is ConstructionGhostWithQsSupport ||
                (blueprint.m_State != ConstructionGhost.GhostState.Building &&
                    blueprint.m_State != ConstructionGhost.GhostState.ChainBuildingWaiting))
                return;

            _discardBlueprintRefunds = true;
            try
            {
                blueprint.Deconstruct();
            }
            finally
            {
                _discardBlueprintRefunds = false;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(GhostSlot), nameof(GhostSlot.Deconstruct))]
        private static bool SkipContactBlueprintRefund() { return !_discardBlueprintRefunds; }

        private static void DestroyWithDebrisCleanup(Item source, System.Action destroy)
        {
            if (!DemolishedSources.Add(source))
                return;

            bool previous = _cleaningDebris;
            _cleaningDebris = true;
            try
            {
                destroy();
            }
            finally
            {
                _cleaningDebris = previous;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Item), "OnDestroy")]
        private static void StartDeferredDebrisCleanup(Item __instance, out bool __state)
        {
            __state = _cleaningDebris;
            if (DemolishedSources.Remove(__instance) || DeletedGroundItems.Contains(__instance))
                _cleaningDebris = true;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Item), "OnDestroy")]
        private static void EndDeferredDebrisCleanup(Item __instance, bool __state)
        {
            DeletedGroundItems.Remove(__instance);
            _cleaningDebris = __state;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ItemsManager), nameof(ItemsManager.CreateItem), new[] {
            typeof(GameObject), typeof(bool), typeof(Vector3), typeof(Quaternion), typeof(bool) })]
        private static void CollectNewDebris(Item __result)
        {
            if (_cleaningDebris && __result)
                NewDebris.Add(__result);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Construction), nameof(Construction.TakeDamage))]
        private static bool DemolishOnPlayerHit(Construction __instance, DamageInfo __0, ref bool __result)
        {
            if (!OneTapDestroy || __0.m_FromReplication || __0.m_FromThrow || __0.m_FromDamageSensor ||
                !ReplTools.IsPlayingAlone())
                return true;

            var player = Player.Get();
            if (!player || player.IsDead())
                return true;

            var attacker = __0.m_Damager;
            var tool = __0.m_DamageItem;
            bool localHit = attacker && (attacker == player.gameObject || attacker.transform.IsChildOf(player.transform));
            if (!localHit && tool && tool.m_InPlayersHand &&
                (!attacker || attacker == tool.gameObject))
                localHit = true;

            if (!localHit || !TryDemolish(__instance))
                return true;

            __result = true;
            return false;
        }

        private static bool TryDemolish(Construction construction, bool dropMaterials = true)
        {
            if (!construction || construction.m_Destroying || construction.m_ScenarioItem)
                return false;

            // Use native removal without requesting an extra connected-structure sweep.
            construction.DestroyMe(false, false, true, dropMaterials);
            return true;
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
