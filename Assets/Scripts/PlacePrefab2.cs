using DeerWolfSim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PlacePrefab2 : MonoBehaviour
{
    [SerializeField] gameController gameController;
    [SerializeField] private DayNightCycle cycle;
    [SerializeField] private LayerMask groundLayer;
    private float placementInterval = 0.25f;

    private GameObject[] prefabToPlace;
    private Button selectedButton;
    private int selectedID = -1;

    private bool isPlacing = false;
    private float placementTimer = 0f;

    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;

        gameObject.SetActive(false);
    }

    public void SelectPrefab(GameObject[] prefab, Button sourceButton)
    {
        // Clicking the currently selected button deselects it.
        if (selectedButton == sourceButton)
        {
            ClearSelection();
            return;
        }

        // Deselect the previous button.
        ClearSelection();

        // Select the new button and prefab.
        prefabToPlace = prefab;
        selectedButton = sourceButton;
        isPlacing = true;

        selectedButton.Select();

        selectedID = selectedButton.GetComponent<panelButton>().ID;
    }

    public void ClearSelection()
    {
        // Clear EventSystem selection if it belongs to our button.
        if (EventSystem.current != null &&
            selectedButton != null &&
            EventSystem.current.currentSelectedGameObject == selectedButton.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        selectedButton = null;
        selectedID = -1;
        prefabToPlace = null;
        isPlacing = false;
        placementTimer = 0f;
    }

    private void Update()
    {
        // Stop placement if the selected button gets disabled.
        if (selectedButton != null && !selectedButton.isActiveAndEnabled)
        {
            ClearSelection();
        }
        else if (selectedButton != null)
        {
            selectedButton.Select();
        }

        if (!isPlacing || prefabToPlace == null)
        {
            return;
        }

        // Check whether the mouse is being held down.
#if UNITY_EDITOR
        if (ResourceTestOverlay.BlocksPointer) { placementTimer = 0; return; }
#endif
        if (Input.GetMouseButton(0))
        {
            // Don't place creatures over UI.
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
                return;

            placementTimer -= Time.deltaTime;

            if (placementTimer > 0f)
                return;

            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);

            int placementMask = groundLayer | LayerMask.GetMask("Deer", "Wolf", "Trees", "Ponds", "Corpses");

            if (Physics.Raycast(ray, out RaycastHit hit, 1000f, placementMask))
            {
                // Only allow placement if the ray hits the ground.
                if (((1 << hit.collider.gameObject.layer) & groundLayer.value) == 0)
                    return;

                Debug.Log("PlacePrefab Raycast Successful");

                float randomYRotation = Random.Range(0f, 360f);

                Quaternion randomRotation = Quaternion.Euler(
                    0f, randomYRotation, 0f
                );

                int randomPrefab = Random.Range(0, prefabToPlace.Length);

                GameObject animal = Instantiate(
                    prefabToPlace[randomPrefab],
                    hit.point,
                    randomRotation
                );

                animalStats newStats = animal.GetComponent<animalStats>();

                newStats.Initialize(gameController, cycle);
                newStats.setStats(selectedID, randomPrefab);
                animal.transform.localScale = Vector3.one * newStats.scale;

                placementTimer = placementInterval;
            }
            else
            {
                Debug.Log("PlacePrefab Raycast Failed");
            }
        }
        else
        {
            // Reset the timer when the mouse is released.
            placementTimer = 0f;
        }
    }

    private void OnDisable()
    {
        // Disabling the panel cancels placement mode.
        ClearSelection();
    }
}
