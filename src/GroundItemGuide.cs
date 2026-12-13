using UnityEngine;

namespace GHTimers
{
    internal static class GroundItemGuide
    {
        private static Item _target;
        private static MainLevel _level;
        private static LineRenderer _line;
        private static Material _material;

        internal static bool Track(Item item)
        {
            if (!item || (!_line && !CreateLine()))
                return false;

            _target = item;
            _level = MainLevel.Instance;
            return true;
        }

        internal static void Update()
        {
            if (!_line)
                return;
            if (!_target || !_level || _level != MainLevel.Instance || !GroundItemWipe.IsLoosePickup(_target))
            {
                Clear();
                return;
            }

            var items = ItemsManager.Get();
            if (!items || items.m_ToDestroy.Contains(_target))
            {
                Clear();
                return;
            }

            var cameras = CameraManager.Get();
            var camera = cameras != null ? cameras.m_MainCamera : null;
            var bag = Inventory3DManager.Get();
            var map = MapController.Get();
            var notepad = NotepadController.Get();
            var cutscenes = CutscenesManager.Get();
            _line.enabled = camera && Time.timeScale > 0f &&
                !(bag && bag.IsActive()) && !(map && map.IsActive()) &&
                !(notepad && notepad.IsActive()) && !(cutscenes && cutscenes.IsCutscenePlaying());
            if (!_line.enabled)
                return;

            var view = camera.transform;
            _line.SetPosition(0, view.TransformPoint(new Vector3(0f, -0.28f, 0.75f)));
            _line.SetPosition(1, _target.transform.position + Vector3.up * 0.2f);
        }

        private static bool CreateLine()
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader)
                return false;

            _material = new Material(shader);
            _line = new GameObject("Mod Tools Ground Item Guide").AddComponent<LineRenderer>();
            _line.sharedMaterial = _material;
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.startColor = _line.endColor = new Color(0.45f, 1f, 0.38f, 1f);
            _line.startWidth = 0.024f;
            _line.endWidth = 0.09f;
            _line.numCapVertices = 4;
            _line.enabled = false;
            return true;
        }

        internal static void Clear()
        {
            if (_line)
                _line.enabled = false;
            _target = null;
            _level = null;
        }

        internal static void Shutdown()
        {
            Clear();
            if (_line)
                Object.Destroy(_line.gameObject);
            if (_material)
                Object.Destroy(_material);
            _line = null;
            _material = null;
        }
    }
}
