using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AIs;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace GHTimers
{
    // Built only when a summon lands on a solid surface with no game navigation at that height.
    internal sealed class AISummonPlatform : MonoBehaviour
    {
        private NavMeshData _meshData;
        private NavMeshDataInstance _instance;
        private Collider _floor;
        private Matrix4x4 _floorTransform;

        internal static bool TryBuild(RaycastHit floor, out NavMeshHit landing)
        {
            var platform = floor.collider.gameObject.AddComponent<AISummonPlatform>();
            if (platform.Build(floor) &&
                NavMesh.SamplePosition(floor.point, out landing, 0.4f, 1) &&
                Mathf.Abs(landing.position.y - floor.point.y) <= 0.2f)
                return true;

            platform.Release();
            Destroy(platform);
            landing = default(NavMeshHit);
            return false;
        }

        private bool Build(RaycastHit floor)
        {
            _floor = floor.collider;
            _floorTransform = _floor.transform.localToWorldMatrix;
            var bounds = _floor.bounds;
            Vector3 origin = floor.point;
            const float spacing = 0.25f;
            const float range = 5f;
            float left = Mathf.Max(bounds.min.x, origin.x - range);
            float right = Mathf.Min(bounds.max.x, origin.x + range);
            float back = Mathf.Max(bounds.min.z, origin.z - range);
            float front = Mathf.Min(bounds.max.z, origin.z + range);
            int columns = Mathf.CeilToInt((right - left) / spacing) + 1;
            int rows = Mathf.CeilToInt((front - back) / spacing) + 1;
            var vertices = new Vector3[columns * rows];
            var supported = new bool[vertices.Length];
            var triangles = new List<int>();

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int index = row * columns + column;
                    var point = new Vector3(Mathf.Min(left + column * spacing, right), origin.y,
                        Mathf.Min(back + row * spacing, front));
                    RaycastHit hit;
                    if (!TryContact(_floor, point, out hit))
                        continue;

                    vertices[index] = hit.point - origin;
                    supported[index] = true;
                    if (row == 0 || column == 0)
                        continue;

                    int previous = index - columns;
                    if (supported[previous - 1] && supported[index - 1] && supported[previous])
                    {
                        triangles.Add(previous - 1);
                        triangles.Add(index - 1);
                        triangles.Add(previous);
                    }
                    if (supported[index - 1] && supported[previous])
                    {
                        triangles.Add(previous);
                        triangles.Add(index - 1);
                        triangles.Add(index);
                    }
                }
            }

            if (triangles.Count == 0)
                return false;

            var mesh = new Mesh();
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var sources = new List<NavMeshBuildSource>
            {
                new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mesh,
                    transform = Matrix4x4.Translate(origin),
                    area = 0
                }
            };
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.15f;
            settings.minRegionArea = 0.1f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.05f;
            Bounds localBounds = mesh.bounds;
            localBounds.Expand(new Vector3(0.5f, 2f, 0.5f));
            _meshData = NavMeshBuilder.BuildNavMeshData(settings, sources, localBounds, origin, Quaternion.identity);
            Destroy(mesh);
            if (_meshData)
                _instance = NavMesh.AddNavMeshData(_meshData);
            return _instance.valid;
        }

        private void OnEnable()
        {
            if (_meshData)
                _instance = NavMesh.AddNavMeshData(_meshData);
        }

        private void LateUpdate()
        {
            if (!_floor || !_floor.enabled || _floor.transform.localToWorldMatrix != _floorTransform)
            {
                Release();
                Destroy(this);
            }
        }

        private void OnDisable()
        {
            if (_instance.valid)
                _instance.Remove();
        }

        private void OnDestroy()
        {
            Release();
        }

        private void Release()
        {
            if (_instance.valid)
                _instance.Remove();
            if (_meshData)
                Destroy(_meshData);
            _meshData = null;
        }

        internal static bool TryContact(Collider floor, Vector3 point, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            return floor && floor.enabled && floor.gameObject.activeInHierarchy &&
                floor.Raycast(new Ray(point + Vector3.up * 0.5f, Vector3.down), out hit, 1f) &&
                hit.normal.y >= 0.55f;
        }
    }

    [HarmonyPatch(typeof(TransformModule), "GetRaycastHit")]
    internal static class AISummonFloorContact
    {
        private static readonly ConditionalWeakTable<AI, Collider> Floors = new ConditionalWeakTable<AI, Collider>();

        internal static void Register(AI ai, Collider floor)
        {
            Floors.Add(ai, floor);
        }

        private static bool Prefix(Vector3 pos, AI ___m_AI, ref RaycastHit ___s_RaycastHit)
        {
            Collider floor;
            RaycastHit hit;
            if (!___m_AI || !Floors.TryGetValue(___m_AI, out floor) ||
                !AISummonPlatform.TryContact(floor, pos, out hit))
                return true;

            ___s_RaycastHit = hit;
            return false;
        }
    }
}
