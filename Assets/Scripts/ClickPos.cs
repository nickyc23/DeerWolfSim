using UnityEngine;

public class PlaneClickPosition : MonoBehaviour
{
    public Camera playerCamera;
    public DeerBehavior character;

    private Vector3 position;

    void Update()
    {
        // Checks if left mouse button is down on the plane
        if (Input.GetMouseButton(0))
        {
            // Casts a ray from the camera to the mouse position
            Ray ray = playerCamera.ScreenPointToRay(Input.mousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.gameObject == gameObject)
                {
                    float x = hit.point.x;
                    float z = hit.point.z;

                    position = new Vector3(x, 0, z);

                    // Sets the target transform for KinematicArrive
                    character.targetTransform = position;
                }
            }
        }
    }
}