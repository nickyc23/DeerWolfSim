using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeerWolfSim.Editor
{
    /// <summary>Explicit, repeatable setup of our two habitat prefabs; never edits a scene or animal.</summary>
    public static class HabitatResourceSetup
    {
        private const string Folder = "Assets/Prefabs/Habitat/";

        [MenuItem("Tools/Deer Wolf Sim/Configure Grass and Pond Resources")]
        public static void Configure()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play before updating resource prefabs.");
            ConfigureGrass();
            ConfigurePond();
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureGrass()
        {
            string path = Folder + "GrassPatch.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureResource(root, HabitatResource.ResourceKind.Grass, root.GetComponent<Renderer>(), null);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigurePond()
        {
            // Preserve the original mesh and materials. Extract its existing water and bank geometry.
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "WaterPool.asset");
            if (source == null || source.subMeshCount != 2)
                throw new InvalidOperationException("Expected the habitat pond's water and shore submeshes.");
            Mesh water = SaveMesh(Extract(source, 0, "PondWaterSurface"));
            Mesh shore = SaveMesh(Extract(source, 1, "PondShore"));
            Mesh obstacle = SaveMesh(BuildObstacle(water));
            int obstacleLayer = LayerMask.NameToLayer("Trees");
            if (obstacleLayer < 0) throw new InvalidOperationException("The existing Trees obstacle layer is required.");
            string path = Folder + "WaterPool.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var shoreMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "HabitatShore.mat");
                root.GetComponent<MeshFilter>().sharedMesh = shore;
                root.GetComponent<MeshRenderer>().sharedMaterials = new[] { shoreMaterial };
                var surface = Child(root, "Water Surface");
                SetVisual(surface, water, AssetDatabase.LoadAssetAtPath<Material>(Folder + "HabitatWater.mat"));
                var bed = Child(root, "Dry Pond Bed");
                SetVisual(bed, water, shoreMaterial);
                bed.transform.localPosition = Vector3.down * .02f;
                var barrier = Child(root, "Pond Water Obstacle");
                barrier.layer = obstacleLayer;
                barrier.tag = "Obstacle";
                var collider = barrier.GetComponent<MeshCollider>();
                if (collider == null) collider = barrier.AddComponent<MeshCollider>();
                collider.sharedMesh = obstacle;
                collider.convex = true;
                collider.isTrigger = false;
                ConfigureResource(root, HabitatResource.ResourceKind.Water, surface.GetComponent<Renderer>(), surface.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureResource(GameObject root, HabitatResource.ResourceKind kind, Renderer renderer, Transform water)
        {
            var component = root.GetComponent<HabitatResource>();
            if (component == null) component = root.AddComponent<HabitatResource>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("kind").enumValueIndex = (int)kind;
            var renderers = serialized.FindProperty("resourceRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serialized.FindProperty("waterSurface").objectReferenceValue = water;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var existing = parent.transform.Find(name);
            var child = existing != null ? existing.gameObject : new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            return child;
        }

        private static void SetVisual(GameObject target, Mesh mesh, Material material)
        {
            var filter = target.GetComponent<MeshFilter>();
            if (filter == null) filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        private static Mesh Extract(Mesh source, int submesh, string name)
        {
            var vertices = new List<Vector3>();
            var remap = new Dictionary<int, int>();
            int[] triangles = source.GetTriangles(submesh);
            Vector3[] original = source.vertices;
            for (int i = 0; i < triangles.Length; i++)
            {
                int index = triangles[i];
                if (!remap.TryGetValue(index, out int mapped))
                {
                    mapped = vertices.Count;
                    remap.Add(index, mapped);
                    vertices.Add(original[index]);
                }
                triangles[i] = mapped;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildObstacle(Mesh water)
        {
            Vector3[] surface = water.vertices;
            var vertices = new List<Vector3>();
            // Extend below the surface and three units above it. The closed convex
            // collider covers the water footprint, including rays at animal body height.
            foreach (var vertex in surface) vertices.Add(new Vector3(vertex.x, 0, vertex.z));
            foreach (var vertex in surface) vertices.Add(vertex + Vector3.up * 3);
            var triangles = new List<int>();
            var edges = new Dictionary<(int, int), int>();
            int count = surface.Length;
            int[] waterTriangles = water.triangles;
            for (int i = 0; i < waterTriangles.Length; i += 3)
            {
                int a = waterTriangles[i], b = waterTriangles[i + 1], c = waterTriangles[i + 2];
                triangles.AddRange(new[] { c, b, a, a + count, b + count, c + count });
                CountEdge(a, b); CountEdge(b, c); CountEdge(c, a);
            }
            for (int i = 0; i < waterTriangles.Length; i += 3)
            {
                AddSide(waterTriangles[i], waterTriangles[i + 1]);
                AddSide(waterTriangles[i + 1], waterTriangles[i + 2]);
                AddSide(waterTriangles[i + 2], waterTriangles[i]);
            }
            var mesh = new Mesh { name = "PondWaterObstacle" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void CountEdge(int a, int b)
            {
                var key = (Math.Min(a, b), Math.Max(a, b));
                edges.TryGetValue(key, out int uses);
                edges[key] = uses + 1;
            }
            void AddSide(int a, int b)
            {
                if (edges[(Math.Min(a, b), Math.Max(a, b))] != 1) return;
                triangles.AddRange(new[] { a, b, b + count, a, b + count, a + count });
            }
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string path = Folder + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
