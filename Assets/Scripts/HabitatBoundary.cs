using UnityEngine;

namespace DeerWolfSim
{
    // Shared by placed animals and their offspring. Walls use the AI's existing Trees mask.
    [DisallowMultipleComponent]
    public sealed class HabitatBoundary : MonoBehaviour
    {
        private Collider ground;
        private Terrain terrain;
        private Bounds localBounds;

        public static HabitatBoundary ForGround(Collider ground)
        {
            if (ground == null) return null;
            var existing = ground.GetComponent<HabitatBoundary>();
            if (existing != null) return existing;
            Bounds bounds;
            var terrain = ground.GetComponent<Terrain>();
            if (ground is TerrainCollider && terrain != null && terrain.terrainData != null)
                bounds = new Bounds(terrain.terrainData.size / 2, terrain.terrainData.size);
            else if (ground is MeshCollider mesh && mesh.sharedMesh != null
                && mesh.sharedMesh.bounds.size.y < .01f && Vector3.Dot(ground.transform.up, Vector3.up) > .999f)
                bounds = mesh.sharedMesh.bounds;
            else return null;
            var result = ground.gameObject.AddComponent<HabitatBoundary>();
            result.ground = ground;
            result.terrain = terrain;
            result.localBounds = bounds;
            result.CreateWalls();
            return result;
        }

        public Vector3 Clamp(Vector3 position, float radius)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            float x = Mathf.Min(radius / transform.TransformVector(Vector3.right).magnitude, localBounds.extents.x);
            float z = Mathf.Min(radius / transform.TransformVector(Vector3.forward).magnitude, localBounds.extents.z);
            local.x = Mathf.Clamp(local.x, localBounds.min.x + x, localBounds.max.x - x);
            local.z = Mathf.Clamp(local.z, localBounds.min.z + z, localBounds.max.z - z);
            local.y = localBounds.max.y;
            Vector3 result = transform.TransformPoint(local);
            if (terrain != null) result.y = terrain.SampleHeight(result) + terrain.transform.position.y;
            return result;
        }

        public bool CanPlace(Vector3 point, float radius)
        {
            Vector3 difference = Clamp(point, radius + .15f) - point;
            difference.y = 0;
            if (difference.sqrMagnitude > .0001f) return false;
            foreach (var shape in Physics.OverlapBox(point + Vector3.up * .5f,
                new Vector3(radius, .49f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (shape != ground) return false;
            return true;
        }

        private void CreateWalls()
        {
            int layer = LayerMask.NameToLayer("Trees");
            if (layer < 0) return;
            Vector3 scale = new Vector3(transform.TransformVector(Vector3.right).magnitude,
                transform.TransformVector(Vector3.up).magnitude, transform.TransformVector(Vector3.forward).magnitude);
            float tx = .5f / scale.x, tz = .5f / scale.z;
            float height = localBounds.size.y + 6 / scale.y;
            float y = localBounds.min.y + height / 2 - 1 / scale.y;
            AddWall("West", new Vector3(localBounds.min.x - tx / 2, y, localBounds.center.z),
                new Vector3(tx, height, localBounds.size.z + tz * 2), layer);
            AddWall("East", new Vector3(localBounds.max.x + tx / 2, y, localBounds.center.z),
                new Vector3(tx, height, localBounds.size.z + tz * 2), layer);
            AddWall("South", new Vector3(localBounds.center.x, y, localBounds.min.z - tz / 2),
                new Vector3(localBounds.size.x, height, tz), layer);
            AddWall("North", new Vector3(localBounds.center.x, y, localBounds.max.z + tz / 2),
                new Vector3(localBounds.size.x, height, tz), layer);
            Physics.SyncTransforms();
        }

        private void AddWall(string side, Vector3 center, Vector3 size, int layer)
        {
            var wall = new GameObject("Habitat boundary " + side) { layer = layer, tag = "Obstacle" };
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition = center;
            wall.AddComponent<BoxCollider>().size = size;
        }
    }
}
