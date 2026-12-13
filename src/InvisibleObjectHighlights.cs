using System;
using System.Collections.Generic;
using System.Diagnostics;
using AIs;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GHTimers
{
    internal static class InvisibleObjectHighlights
    {
        internal const float Range = 12f;
        private const int LabelLimit = 12;
        private const float LabelWidth = 380f;
        private const float LabelHeight = 40f;
        private const int ObjectsPerFrame = 128;
        private const double ScanBudgetMilliseconds = 0.6d;

        [Flags]
        internal enum Category
        {
            Triggers = 1,
            Spawns = 2,
            Navigation = 4,
            Colliders = 8
        }

        private sealed class Marker
        {
            internal Transform Target;
            internal Collider Collider;
            internal NavMeshObstacle NavigationObstacle;
            internal int SceneHandle;
            internal Category Category;
            internal string Identifier;
            internal string Caption;
            internal Color Color;
            internal float DistanceSquared;
            internal Vector2 LabelPosition;

            internal Vector3 Position
            {
                get { return Collider && Collider.enabled && Collider.gameObject.activeInHierarchy ? Collider.bounds.center : Target.position; }
            }
        }

        private static readonly Stack<Transform> Pending = new Stack<Transform>();
        private static readonly List<GameObject> Roots = new List<GameObject>();
        private static readonly List<Component> Components = new List<Component>();
        private static readonly List<Marker> Markers = new List<Marker>();
        private static readonly List<Marker> InView = new List<Marker>();
        private static readonly List<Marker> Shown = new List<Marker>();
        private static readonly List<Text> Labels = new List<Text>();
        private static Canvas _canvas;
        private static RectTransform _layer;
        private static MainLevel _level;
        private static float _nextSelection;
        private static Category _categories;

        private static bool Enabled => _categories != 0;

        internal static bool IsVisible(Category category)
        {
            return (_categories & category) != 0;
        }

        internal static void SetVisible(Category category, bool visible)
        {
            bool wasEnabled = Enabled;
            _categories = visible ? _categories | category : _categories & ~category;
            Shown.Clear();
            _nextSelection = 0f;
            if (wasEnabled && !Enabled)
                Shutdown();
            else if (!wasEnabled && Enabled)
            {
                SceneManager.sceneLoaded += SceneLoaded;
                SceneManager.sceneUnloaded += SceneUnloaded;
            }
        }

        internal static void Update()
        {
            if (!Enabled)
                return;

            var level = MainLevel.Instance;
            if (_level != level)
            {
                ClearMarkers();
                _level = level;
                if (level)
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                        QueueScene(SceneManager.GetSceneAt(i));
            }

            var cameras = CameraManager.Get();
            var camera = cameras != null ? cameras.m_MainCamera : null;
            var bag = Inventory3DManager.Get();
            if (!level || !level.m_LevelStarted || !camera || Time.timeScale <= 0f ||
                (bag && bag.IsActive()) || (MapController.Get() != null && MapController.Get().IsActive()) ||
                (NotepadController.Get() != null && NotepadController.Get().IsActive()) ||
                (CutscenesManager.Get() != null && CutscenesManager.Get().IsCutscenePlaying()))
            {
                if (_layer && _layer.gameObject.activeSelf)
                    _layer.gameObject.SetActive(false);
                return;
            }

            ScanObjects();
            if (!_layer && !CreateLayer())
                return;
            if (!_layer.gameObject.activeSelf)
                _layer.gameObject.SetActive(true);

            if (Time.unscaledTime >= _nextSelection)
            {
                _nextSelection = Time.unscaledTime + 0.25f;
                SelectMarkers(camera);
            }

            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            for (int i = 0; i < Labels.Count; i++)
            {
                var label = Labels[i];
                Vector2 point = Vector2.zero;
                bool visible = i < Shown.Count && Shown[i].Target &&
                    (camera.transform.position - Shown[i].Position).sqrMagnitude <= Range * Range &&
                    ScreenPoint(camera, Shown[i].Position, out point) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, point, uiCamera, out point);
                label.enabled = visible;
                if (visible)
                {
                    label.rectTransform.anchoredPosition = point;
                    float distance = Vector3.Distance(camera.transform.position, Shown[i].Position);
                    label.rectTransform.localScale = Vector3.one * LabelScale(distance);
                }
            }
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_level)
                QueueScene(scene);
        }

        private static void SceneUnloaded(Scene scene)
        {
            Markers.RemoveAll(marker => marker.SceneHandle == scene.handle);
            Shown.Clear();
            _nextSelection = 0f;
        }

        private static void QueueScene(Scene scene)
        {
            if (!scene.isLoaded)
                return;

            scene.GetRootGameObjects(Roots);
            for (int i = Roots.Count - 1; i >= 0; i--)
                Pending.Push(Roots[i].transform);
            Roots.Clear();
        }

        private static void ScanObjects()
        {
            if (Pending.Count == 0)
                return;

            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < ObjectsPerFrame && Pending.Count > 0; i++)
            {
                var target = Pending.Pop();
                if (target && target != _layer)
                {
                    for (int child = target.childCount - 1; child >= 0; child--)
                        Pending.Push(target.GetChild(child));
                    Inspect(target);
                }

                if ((Stopwatch.GetTimestamp() - start) * (1000d / Stopwatch.Frequency) >= ScanBudgetMilliseconds)
                    break;
            }
        }

        private static void Inspect(Transform target)
        {
            var obj = target.gameObject;
            obj.GetComponents(Components);
            Collider trigger = null, solid = null;
            NavMeshObstacle navigationObstacle = null;
            bool spawner = IsSpawnName(obj.name);
            string aiName = null;
            bool scenarioTrigger = false;
            foreach (var component in Components)
            {
                if (!component)
                    continue;

                var obstacle = component as NavMeshObstacle;
                if (obstacle)
                    navigationObstacle = obstacle;

                var collider = component as Collider;
                if (collider)
                {
                    if (collider.isTrigger)
                        trigger = collider;
                    else if (!(collider is TerrainCollider))
                        solid = collider;
                }

                if (component is MonoBehaviour)
                {
                    string type = component.GetType().Name;
                    spawner |= IsSpawnName(type);
                    var world = component as AISpawner;
                    var local = component as AISpawnerLocal;
                    if (world)
                        aiName = AISpawnTools.DisplayName(world.m_ID) + " spawner";
                    else if (local)
                        aiName = AISpawnTools.DisplayName(local.m_ID) + " spawner";
                    scenarioTrigger |= type.EndsWith("TriggerZone", StringComparison.Ordinal) ||
                        type.EndsWith("SceneTrigger", StringComparison.Ordinal) ||
                        type.EndsWith("ScenarioTrigger", StringComparison.Ordinal);
                }
            }
            Components.Clear();

            if (navigationObstacle)
            {
                var marker = CreateMarker(target, null, Category.Navigation, "Nav obstacle", new Color(0.88f, 0.69f, 1f));
                marker.NavigationObstacle = navigationObstacle;
                Markers.Add(marker);
            }
            if (spawner || aiName != null)
                Markers.Add(new Marker
                {
                    Target = target,
                    SceneHandle = obj.scene.handle,
                    Category = Category.Spawns,
                    Caption = aiName ?? obj.name,
                    Color = new Color(0.42f, 1f, 0.88f)
                });
            if (trigger || scenarioTrigger)
                Markers.Add(CreateMarker(target, trigger, Category.Triggers, "Trigger", new Color(1f, 0.77f, 0.36f)));
            if (solid)
                Markers.Add(CreateMarker(target, solid, Category.Colliders, "Collider", new Color(0.63f, 0.82f, 1f)));
        }

        private static bool IsSpawnName(string name)
        {
            return name.IndexOf("spawner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("spawnpoint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("spawn_point", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("spawn point", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Marker CreateMarker(Transform target, Collider collider, Category category, string caption, Color color)
        {
            string name = target.name;
            if (name.Length > 48)
                name = name.Substring(0, 45) + "...";
            var item = target.GetComponentInParent<Item>();
            var id = item && item.m_Info != null ? item.m_Info.m_ID : Enums.ItemID.None;
            string instance = "#" + target.gameObject.GetInstanceID();
            if (item && item.gameObject != target.gameObject)
                instance = "#" + item.gameObject.GetInstanceID() + "/" + instance;
            return new Marker
            {
                Target = target,
                Collider = collider,
                SceneHandle = target.gameObject.scene.handle,
                Category = category,
                Caption = caption + " · " + name,
                Identifier = id == Enums.ItemID.None ? instance : id + " (" + (int)id + ") " + instance,
                Color = color
            };
        }

        private static bool ScreenPoint(Camera camera, Vector3 position, out Vector2 point)
        {
            Vector3 view = camera.WorldToViewportPoint(position);
            if (view.z <= 0f || view.x < 0.03f || view.x > 0.97f || view.y < 0.03f || view.y > 0.97f)
            {
                point = Vector2.zero;
                return false;
            }

            point = camera.ViewportToScreenPoint(view);
            return true;
        }

        private static void SelectMarkers(Camera camera)
        {
            InView.Clear();
            Shown.Clear();
            Vector3 position = camera.transform.position;
            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            foreach (var marker in Markers)
            {
                if (!marker.Target || !IsVisible(marker.Category) ||
                    (marker.Category == Category.Colliders && !marker.Collider))
                    continue;
                if ((position - marker.Target.position).sqrMagnitude > Range * Range)
                    continue;
                Vector3 anchor = marker.Position;
                marker.DistanceSquared = (position - anchor).sqrMagnitude;
                Vector2 screen;
                if (marker.DistanceSquared <= Range * Range && ScreenPoint(camera, anchor, out screen) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, screen, uiCamera, out marker.LabelPosition))
                    InView.Add(marker);
            }
            InView.Sort((left, right) => left.DistanceSquared.CompareTo(right.DistanceSquared));

            foreach (var marker in InView)
            {
                bool overlaps = false;
                foreach (var other in Shown)
                {
                    float scale = (LabelScale(Mathf.Sqrt(marker.DistanceSquared)) +
                        LabelScale(Mathf.Sqrt(other.DistanceSquared))) * 0.5f;
                    if (Mathf.Abs(other.LabelPosition.x - marker.LabelPosition.x) < LabelWidth * scale &&
                        Mathf.Abs(other.LabelPosition.y - marker.LabelPosition.y) < (LabelHeight + 4f) * scale)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps)
                    continue;

                int index = Shown.Count;
                Shown.Add(marker);
                var label = index < Labels.Count ? Labels[index] : CreateLabel();
                string caption = marker.Caption;
                if (marker.NavigationObstacle)
                    caption += marker.NavigationObstacle.isActiveAndEnabled ? " [ON]" : " [OFF]";
                if (!string.IsNullOrEmpty(marker.Identifier))
                    caption += "\n" + marker.Identifier;
                if (label.text != caption)
                    label.text = caption;
                if (label.color != marker.Color)
                    label.color = marker.Color;
                if (Shown.Count >= LabelLimit)
                    break;
            }
        }

        private static float LabelScale(float distance)
        {
            return Mathf.Lerp(1f, 0.58f, Mathf.InverseLerp(3f, Range, distance));
        }

        private static bool CreateLayer()
        {
            var hud = HUDFirecamp.Get();
            var canvas = hud ? hud.GetComponentInParent<Canvas>() : null;
            if (!canvas)
                return false;

            _canvas = canvas.rootCanvas;
            var layerObject = new GameObject("GHTimers Invisible Object Highlights", typeof(RectTransform));
            layerObject.layer = _canvas.gameObject.layer;
            _layer = (RectTransform)layerObject.transform;
            _layer.SetParent(_canvas.transform, false);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            Labels.Clear();
            Shown.Clear();
            _nextSelection = 0f;
            return true;
        }

        private static Text CreateLabel()
        {
            var obj = new GameObject("Invisible Object Marker", typeof(RectTransform));
            obj.layer = _layer.gameObject.layer;
            obj.transform.SetParent(_layer, false);
            var label = obj.AddComponent<Text>();
            NativeHudFont.Apply(label);
            label.fontSize = 13;
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.sizeDelta = new Vector2(LabelWidth, LabelHeight);
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = Color.black;
            Labels.Add(label);
            return label;
        }

        private static void ClearMarkers()
        {
            Pending.Clear();
            Roots.Clear();
            Components.Clear();
            Markers.Clear();
            InView.Clear();
            Shown.Clear();
            _nextSelection = 0f;
        }

        internal static void Shutdown()
        {
            _categories = 0;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneUnloaded -= SceneUnloaded;
            ClearMarkers();
            Labels.Clear();
            if (_layer)
                UnityEngine.Object.Destroy(_layer.gameObject);
            _layer = null;
            _canvas = null;
            _level = null;
        }
    }
}
