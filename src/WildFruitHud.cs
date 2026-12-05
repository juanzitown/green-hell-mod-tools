using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GHTimers
{
    [HarmonyPatch(typeof(BalanceSystem20), "OnBalanceAttachmentSpawnerEnter")]
    internal static class WildFruitHud
    {
        private const float MaxDistance = 14f;
        private static readonly FieldInfo SpawnRecords = AccessTools.Field(typeof(BalanceSystem20), "m_QuadTree");
        private static readonly Dictionary<BalanceAttachmentSpawner, string> Trees = new Dictionary<BalanceAttachmentSpawner, string>();
        private static readonly List<BalanceAttachmentSpawner> UnloadedTrees = new List<BalanceAttachmentSpawner>();
        private static BalanceAttachmentSpawner _target;
        private static float _nextRefresh;
        private static Text _label;
        private static Canvas _canvas;

        private static void Postfix(BalanceAttachmentSpawner __1)
        {
            if (!__1 || Trees.ContainsKey(__1) || __1.m_ItemIDNamesList == null)
                return;

            foreach (string name in __1.m_ItemIDNamesList)
            {
                string fruit = GetFruitName(name);
                if (fruit == null)
                    continue;

                Trees.Add(__1, fruit);
                return;
            }
        }

        private static string GetFruitName(string itemName)
        {
            switch (itemName)
            {
                case nameof(Enums.ItemID.Banana):
                case nameof(Enums.ItemID.Banana_Low_Flower):
                case nameof(Enums.ItemID.Banana_Medium_Flower):
                case nameof(Enums.ItemID.Banana_High_Flower):
                    return "Banana";
                case nameof(Enums.ItemID.Coconut_Green):
                case nameof(Enums.ItemID.Coconut_Green_Destroyable):
                case nameof(Enums.ItemID.coconuts_on_tree_01):
                    return "Coconut";
                default:
                    return null;
            }
        }

        internal static void Update()
        {
            var level = MainLevel.Instance;
            var cameras = CameraManager.Get();
            var camera = cameras != null ? cameras.m_MainCamera : null;
            if (!level || !level.m_LevelStarted || !camera || Time.timeScale <= 0f ||
                (MapController.Get() != null && MapController.Get().IsActive()) ||
                (NotepadController.Get() != null && NotepadController.Get().IsActive()) ||
                (CutscenesManager.Get() != null && CutscenesManager.Get().IsCutscenePlaying()))
            {
                SetVisible(false);
                return;
            }

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.15f;
                _target = FindTarget(camera);
                if (_target && EnsureLabel())
                {
                    string text = Trees[_target] + GetStatus(_target);
                    if (_label.text != text)
                        _label.text = text;
                }
            }

            if (!_target || !_target.isActiveAndEnabled || !_label || !_canvas)
            {
                SetVisible(false);
                return;
            }

            Vector3 screen = camera.WorldToScreenPoint(GetAnchor(_target));
            Vector2 local = Vector2.zero;
            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            bool visible = screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)_canvas.transform, new Vector2(screen.x, screen.y), uiCamera, out local);
            if (visible)
                _label.rectTransform.anchoredPosition = local;
            SetVisible(visible);
        }

        private static BalanceAttachmentSpawner FindTarget(Camera camera)
        {
            BalanceAttachmentSpawner best = null;
            float bestScore = float.MaxValue;
            foreach (var pair in Trees)
            {
                BalanceAttachmentSpawner tree = pair.Key;
                if (!tree)
                {
                    UnloadedTrees.Add(tree);
                    continue;
                }
                if (!tree.isActiveAndEnabled)
                    continue;

                float distance = (tree.transform.position - camera.transform.position).sqrMagnitude;
                if (distance > MaxDistance * MaxDistance)
                    continue;

                Vector3 viewport = camera.WorldToViewportPoint(GetAnchor(tree));
                float x = viewport.x - 0.5f;
                float y = viewport.y - 0.5f;
                if (viewport.z <= 0f || Mathf.Abs(x) > 0.20f || Mathf.Abs(y) > 0.27f)
                    continue;

                float score = x * x + y * y + distance * 0.00005f;
                if (score < bestScore)
                {
                    best = tree;
                    bestScore = score;
                }
            }

            foreach (BalanceAttachmentSpawner tree in UnloadedTrees)
                Trees.Remove(tree);
            UnloadedTrees.Clear();
            return best;
        }

        private static Vector3 GetAnchor(BalanceAttachmentSpawner tree)
        {
            return tree.transform.position + Vector3.up * 1.5f;
        }

        private static string GetStatus(BalanceAttachmentSpawner tree)
        {
            var balance = BalanceSystem20.Get();
            var records = balance != null && SpawnRecords != null ? SpawnRecords.GetValue(balance) as QuadTreeBalanceSystem : null;
            if (records == null)
                return "";

            BalanceSystemObject record = records.GetObjectInPos(tree.transform.position);
            if (record != null && record.m_GameObject && record.m_GameObject.activeInHierarchy &&
                !record.m_AllChildrenDestroyed && GetFruitName(record.m_ItemID.ToString()) == Trees[tree])
                return " · Ready";

            float nextCheck = tree.m_LastSpawnObjectTime > 0f
                ? tree.m_LastSpawnObjectTime + BalanceSystem20.s_BalanceSpawnerCooldown
                : 0f;
            bool waitingAfterFailedCheck = false;
            if (record == null && tree.m_LastNoSpawnObjectTime > 0f)
            {
                float retryAfter = tree.m_LastNoSpawnObjectTime + BalanceSystem20.s_BalanceSpawnerNoSpawnCooldown;
                if (retryAfter >= nextCheck)
                {
                    nextCheck = retryAfter;
                    waitingAfterFailedCheck = true;
                }
            }
            else if (record != null && tree.m_StaticSystem && record.m_AllChildrenDestroyed && record.m_LastSpawnObjectTime > 0f)
                nextCheck = Mathf.Max(nextCheck, record.m_LastSpawnObjectTime + BalanceSystem20.s_BalanceSpawnerCooldown);

            float seconds = (nextCheck - Time.time) / Mathf.Max(Time.timeScale, 0.001f);
            if (!(seconds > 0f) || seconds >= int.MaxValue)
                return " · No fruit";

            string status = waitingAfterFailedCheck ? " · Retry allowed in " : " · Spawn cooldown ";
            return status + Mathf.CeilToInt(seconds).ToString(CultureInfo.InvariantCulture) + "s";
        }

        private static bool EnsureLabel()
        {
            if (_label && _canvas)
                return true;

            var hud = HUDFirecamp.Get();
            _canvas = hud ? hud.GetComponentInParent<Canvas>() : null;
            if (!_canvas)
                return false;

            var obj = new GameObject("GHTimers Wild Fruit Label", typeof(RectTransform));
            obj.transform.SetParent(_canvas.transform, false);
            obj.layer = _canvas.gameObject.layer;
            _label = obj.AddComponent<Text>();
            _label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            _label.fontSize = 16;
            _label.color = Color.white;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.raycastTarget = false;
            _label.rectTransform.sizeDelta = new Vector2(240f, 30f);
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = Color.black;
            return true;
        }

        private static void SetVisible(bool visible)
        {
            if (_label)
                _label.enabled = visible;
        }

        internal static void RemoveLabel()
        {
            if (_label)
                UnityEngine.Object.Destroy(_label.gameObject);
            Trees.Clear();
        }
    }
}
