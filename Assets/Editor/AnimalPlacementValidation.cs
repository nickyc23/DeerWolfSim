using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    public static class AnimalPlacementValidation
    {
        // Runs in the real Play-mode placement path; fixtures never get saved to a scene.
        public static void Check(PlacePrefab placer, PlaneHabitatGenerator mainHabitat)
        {
            var deer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Deer_001.prefab");
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Placement validation ground";
            plane.layer = LayerMask.NameToLayer("Ground");
            plane.transform.position = new Vector3(10000, 0, 10000);
            plane.transform.localScale = new Vector3(4, 1, 4);
            var generator = plane.AddComponent<PlaneHabitatGenerator>();
            generator.trees.per100SquareMeters = 0;
            generator.plants.per100SquareMeters = 0;
            generator.ponds.per100SquareMeters = 0;
            var settings = new SerializedObject(generator);
            settings.FindProperty("useFixedSeed").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var prototype = new GameObject("Validation tree");
            prototype.transform.position = new Vector3(20000, 0, 20000);
            AddTreePart(prototype, "Trunk", new Vector3(0, 2, 0), new Vector3(.4f, 4, .4f));
            AddTreePart(prototype, "Canopy", new Vector3(0, 5.5f, 0), new Vector3(6, 3, 6));
            GameObject animal = null;
            try
            {
                generator.plants.prefabs = new[] { AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Habitat/GrassPatch.prefab") };
                generator.plants.per100SquareMeters = .0625f; // One item on the 40 x 40 plane.
                generator.Generate();
                var grass = GeneratedItem(plane);
                Vector3 point = new Vector3(grass.position.x, 0, grass.position.z);
                Require(!generator.CanSpawnAt(point, 1.1f), "Vegetation spacing no longer protects grass reservations.");
                Require(generator.CanPlaceAnimalAt(point, 1.1f), "Grass still blocks animal placement.");
                animal = placer.TryPlace(deer, 1, 0, DownRay(point));
                Require(animal != null, "The real placement path still rejects grass.");
                Require(placer.TryPlace(deer, 1, 0, DownRay(point)) == null, "An animal can be placed on another animal.");
                Require(Physics.Raycast(DownRay(point), out var groundHit, 40, LayerMask.GetMask("Ground")), "Fixture ground ray missed.");
                Require(placer.TryPlace(deer, 1, 0, groundHit) == null, "Ground-hit placement bypassed animal overlap protection.");
                Dispose(animal);
                animal = null;

                generator.plants.per100SquareMeters = 0;
                generator.trees.prefabs = new[] { prototype };
                generator.trees.per100SquareMeters = .0625f;
                generator.Generate();
                var tree = GeneratedItem(plane);
                point = new Vector3(tree.position.x, 0, tree.position.z);
                Require(!generator.CanPlaceAnimalAt(point, 1.1f), "Tree trunk is not blocking animal placement.");
                Require(placer.TryPlace(deer, 1, 0, DownRay(point)) == null, "Clicking directly on a tree placed an animal.");
                Require(Physics.Raycast(DownRay(point), out groundHit, 40, LayerMask.GetMask("Ground")), "Tree ground ray missed.");
                Require(placer.TryPlace(deer, 1, 0, groundHit) == null, "Ground-hit placement bypassed trunk protection.");

                bool placedBesideTree = false;
                foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    Vector3 beside = point + direction * 4.6f;
                    if (!generator.CanPlaceAnimalAt(beside, 1.1f)) continue;
                    Require(!generator.CanSpawnAt(beside, 1.1f), "Test point did not exercise the old canopy exclusion zone.");
                    animal = placer.TryPlace(deer, 1, 0, DownRay(beside));
                    Require(animal != null, "Clear ground beside the tree is still rejected.");
                    placedBesideTree = true;
                    Dispose(animal);
                    animal = null;
                    break;
                }
                Require(placedBesideTree, "Could not place beside the tree canopy.");

                generator.trees.per100SquareMeters = 0;
                generator.ponds.prefabs = new[] { AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Habitat/WaterPool.prefab") };
                generator.ponds.per100SquareMeters = .0625f;
                generator.Generate();
                var pond = GeneratedItem(plane);
                point = new Vector3(pond.position.x, 0, pond.position.z);
                Require(!generator.CanPlaceAnimalAt(point, 1.1f), "Pond reservation was lost.");
                Require(placer.TryPlace(deer, 1, 0, DownRay(point)) == null, "An animal can be placed in a pond.");
                Require(placer.TryPlace(deer, 1, 0, DownRay(plane.transform.position + Vector3.right * 19.8f)) == null,
                    "An animal can be placed across the habitat edge.");
            }
            finally
            {
                if (animal != null) Dispose(animal);
                generator.Clear();
                Dispose(plane);
                Dispose(prototype);
                Physics.SyncTransforms();
            }

            // Compare reachable ground locations in the actual generated gameplay scene.
            int oldAllowed = 0, newAllowed = 0;
            var bounds = mainHabitat.GetComponent<MeshFilter>().sharedMesh.bounds;
            var boundary = mainHabitat.GetComponent<HabitatBoundary>();
            int mask = LayerMask.GetMask("Ground", "Trees", "Deer", "Wolf");
            for (int z = 1; z < 30; z++) for (int x = 1; x < 30; x++)
            {
                Vector3 local = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, x / 30f), bounds.center.y,
                    Mathf.Lerp(bounds.min.z, bounds.max.z, z / 30f));
                Vector3 point = mainHabitat.transform.TransformPoint(local);
                if (!Physics.Raycast(DownRay(point), out var hit, 40, mask) || hit.collider.gameObject != mainHabitat.gameObject) continue;
                if (!boundary.CanPlace(hit.point, 1.1f)) continue;
                bool oldRule = mainHabitat.CanSpawnAt(hit.point, 1.1f);
                bool newRule = mainHabitat.CanPlaceAnimalAt(hit.point, 1.1f);
                Require(!oldRule || newRule, "New rules rejected a previously valid point.");
                if (oldRule) oldAllowed++;
                if (newRule) newAllowed++;
            }
            Require(newAllowed > oldAllowed, "New rules did not open additional ground in the gameplay scene.");
            Debug.Log($"Animal placement checks passed: grass and clear ground beside trees allowed; trunks, ponds, animal overlap and edges blocked. {mainHabitat.gameObject.scene.name} sampled valid spots: {oldAllowed} -> {newAllowed}.");
        }

        private static Transform GeneratedItem(GameObject plane)
        {
            var root = plane.scene.GetRootGameObjects().Single(g => g.name == "Generated Plane Habitat" && g.activeSelf
                && g.transform.childCount > 0 && g.transform.GetChild(0).position.x > 9000);
            Require(root.transform.childCount == 1, "Expected exactly one generated fixture object.");
            return root.transform.GetChild(0);
        }

        private static Ray DownRay(Vector3 point) => new Ray(point + Vector3.up * 30, Vector3.down);
        private static void AddTreePart(GameObject tree, string name, Vector3 position, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(tree.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
        }
        private static void Dispose(GameObject item)
        {
            item.SetActive(false);
            Object.Destroy(item);
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
