using UnityEngine;

public class GenerateBoundary : MonoBehaviour
{

    [SerializeField] private GameObject wallPrefab;
    private float wallHeight = 5f;
    private float wallThickness = 0.5f;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        GenerateWalls();
    }

    private void GenerateWalls()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();

        if (meshFilter == null || meshFilter.sharedMesh == null)
        {
            Debug.LogError("Ground plane has no MeshFilter!");
            return;
        }

        Bounds bounds = meshFilter.sharedMesh.bounds;

        float minX = bounds.min.x;
        float maxX = bounds.max.x;
        float minZ = bounds.min.z;
        float maxZ = bounds.max.z;
        float surfaceY = bounds.max.y;

        // Four corners of the ground plane.
        Vector3[] corners =
        {
            transform.TransformPoint(new Vector3(minX, surfaceY, minZ)),
            transform.TransformPoint(new Vector3(maxX, surfaceY, minZ)),
            transform.TransformPoint(new Vector3(maxX, surfaceY, maxZ)),
            transform.TransformPoint(new Vector3(minX, surfaceY, maxZ))
        };

        // Generate a wall between each pair of corners.
        for (int i = 0; i < 4; i++)
        {
            Vector3 start = corners[i];
            Vector3 end = corners[(i + 1) % 4];

            Vector3 direction = (end - start).normalized;
            float length = Vector3.Distance(start, end);

            Vector3 center = (start + end) / 2f
                             + transform.up * (wallHeight / 2f);

            Quaternion rotation = Quaternion.LookRotation(
                direction,
                transform.up
            );

            GameObject wall = Instantiate(
                wallPrefab,
                center,
                rotation
            );

            // Assumes a unit-sized cube prefab.
            wall.transform.localScale = new Vector3(
                wallThickness,
                wallHeight,
                length
            );

            wall.transform.SetParent(transform, true);
            wall.layer = LayerMask.NameToLayer("Boundary");
        }
    }
}
