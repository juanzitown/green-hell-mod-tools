using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class SpawnPlacement
    {
        private static readonly float[] DistanceScales = { 1f, 0.65f };
        private static Vector3 _backpackAim;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory3DManager), nameof(Inventory3DManager.Activate))]
        private static void CaptureAim(Inventory3DManager __instance)
        {
            if (!__instance.IsActive())
                _backpackAim = CameraForward();
        }

        internal static bool TryFindAhead(Player player, float distance, float clearance,
            out Vector3 position, out Quaternion rotation)
        {
            Vector3 origin = player.transform.position;
            Vector3 forward = AimDirection(player);

            Vector3 probeHeight = Vector3.up * 0.6f;
            bool hasFallback = false;
            position = origin;
            rotation = Quaternion.LookRotation(-forward, Vector3.up);

            foreach (float scale in DistanceScales)
            {
                Vector3 candidate = origin + forward * (distance * scale);

                if (Physics.Linecast(origin + probeHeight, candidate + probeHeight,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                // Stay on the player's level. In a treehouse the ground can be many metres below.
                RaycastHit floor;
                bool hasFloor = Physics.Raycast(candidate + probeHeight, Vector3.down, out floor, 1.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y >= 0.55f;
                if (hasFloor)
                    candidate = floor.point;

                var lower = candidate + Vector3.up * (clearance + 0.05f);
                if (Physics.CheckCapsule(lower, lower + Vector3.up * 0.55f, clearance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                if (hasFloor || !hasFallback)
                {
                    position = candidate;
                    hasFallback = true;
                }
                if (hasFloor)
                    return true;
            }
            return hasFallback;
        }

        internal static Vector3 AimDirection(Player player)
        {
            var inventory = Inventory3DManager.Get();
            Vector3 forward = inventory && inventory.IsActive() && _backpackAim != Vector3.zero
                ? _backpackAim : CameraForward();
            return forward != Vector3.zero ? forward :
                Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        }

        private static Vector3 CameraForward()
        {
            var cameras = CameraManager.Get();
            var camera = cameras != null ? cameras.m_MainCamera : null;
            return camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : Vector3.zero;
        }
    }
}
