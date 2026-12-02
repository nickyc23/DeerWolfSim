using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    // Creates reusable mesh assets in the editor; runtime generation only instantiates prefabs.
    public static class PlaneHabitatAssets
    {
        public const string Folder = "Assets/Prefabs/Habitat";

        public static void Configure(PlaneHabitatGenerator generator)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Habitat");
            // These are the slender varieties used by the original painted terrain.
            generator.trees.prefabs = new[] {
                LoadTree("Tree Type0 03"), LoadTree("Tree Type0 05"), LoadTree("Tree Type4 04") };
            generator.trees.per100SquareMeters = 1;
            generator.trees.scaleRange = new Vector2(0.85f, 1.15f);
            generator.plants.prefabs = new[] { Grass() };
            generator.plants.per100SquareMeters = 6;
            generator.ponds.prefabs = new[] { Pond() };
            generator.ponds.per100SquareMeters = 0.03f;
            generator.ponds.groundOffset = 0.02f;
            var settings = new SerializedObject(generator);
            settings.FindProperty("useFixedSeed").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();

            var ground = Material("HabitatGround", Color.white);
            ground.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Handpainted_Grass_and_Ground_Textures/Textures/Grass/Grass_desatured/Grass_desatured_up.png");
            // A fixed UV tiling keeps this material reusable on both example sizes.
            ground.mainTextureScale = new Vector2(25, 25);
            EditorUtility.SetDirty(ground);
            generator.GetComponent<Renderer>().sharedMaterial = ground;
        }

        private static GameObject LoadTree(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/BrokenVector/LowPolyTreePack/Prefabs/{name}.prefab");

        private static Material Material(string name, Color color)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", name == "HabitatWater" ? 0.7f : 0.1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Grass()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/GrassPatch.prefab");
            if (existing != null) return existing;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 2.39996f;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var side = new Vector3(-direction.z, 0, direction.x) * 0.07f;
                Vector3 bottom = direction * (i % 3) * 0.14f;
                Vector3 tip = bottom + Vector3.up * (0.45f + (i % 4) * 0.1f) + direction * 0.22f;
                int start = vertices.Count;
                vertices.Add(bottom - side);
                vertices.Add(bottom + side);
                vertices.Add(tip);
                // Back faces have their own vertices for correct two-sided lighting.
                vertices.Add(bottom + side);
                vertices.Add(bottom - side);
                vertices.Add(tip);
                for (int j = 0; j < 6; j++) triangles.Add(start + j);
            }
            var mesh = new Mesh { name = "GrassPatch" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{Folder}/GrassPatch.asset");
            return SavePrefab("GrassPatch", mesh, new[] { Material("HabitatGrass", new Color(0.43f, 0.57f, 0.17f)) });
        }

        private static GameObject Pond()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/WaterPool.prefab");
            if (existing != null) return existing;
            const int segments = 20;
            var vertices = new List<Vector3> { new Vector3(0, 0.035f, 0) };
            var water = new List<int>();
            var shore = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                float radius = 2.7f + 0.2f * Mathf.Sin(angle * 3) + 0.1f * Mathf.Cos(angle * 5);
                var edge = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle) * 0.8f);
                vertices.Add(edge * radius + Vector3.up * 0.035f);
                vertices.Add(edge * (radius + 0.16f) + Vector3.up * 0.12f);
                vertices.Add(edge * (radius + 0.55f));
            }
            for (int i = 0; i < segments; i++)
            {
                int current = 1 + i * 3;
                int next = 1 + ((i + 1) % segments) * 3;
                water.AddRange(new[] { 0, next, current });
                for (int ring = 0; ring < 2; ring++)
                    shore.AddRange(new[] { current + ring, next + ring, next + ring + 1,
                        current + ring, next + ring + 1, current + ring + 1 });
            }
            var mesh = new Mesh { name = "WaterPool", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(water, 0);
            mesh.SetTriangles(shore, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{Folder}/WaterPool.asset");
            return SavePrefab("WaterPool", mesh, new[] {
                Material("HabitatWater", new Color(0.15f, 0.7f, 0.78f)),
                Material("HabitatShore", new Color(0.56f, 0.58f, 0.29f)) });
        }

        private static GameObject SavePrefab(string name, Mesh mesh, Material[] materials)
        {
            var instance = new GameObject(name);
            try
            {
                instance.AddComponent<MeshFilter>().sharedMesh = mesh;
                instance.AddComponent<MeshRenderer>().sharedMaterials = materials;
                return PrefabUtility.SaveAsPrefabAsset(instance, $"{Folder}/{name}.prefab");
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
