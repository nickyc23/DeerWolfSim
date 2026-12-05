using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PlacePrefab : MonoBehaviour
{
    [SerializeField] gameController gameController;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float placementInterval = 0.01f;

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

    public bool IsPlacing => isPlacing;

    public GameObject TryPlace(GameObject prefab, int creatureID, int prefabID, Ray ray)
    {
        int mask = groundLayer | LayerMask.GetMask("Deer", "Wolf", "Trees");
        return Physics.Raycast(ray, out var hit, 1000f, mask, QueryTriggerInteraction.Ignore)
            ? TryPlace(prefab, creatureID, prefabID, hit) : null;
    }

    public GameObject TryPlace(GameObject prefab, int creatureID, int prefabID, RaycastHit hit)
    {
        if (hit.collider == null || prefab == null || creatureID < 0 || creatureID > 7
            || ((1 << hit.collider.gameObject.layer) & groundLayer.value) == 0) return null;
        if (gameController == null) gameController = FindAnyObjectByType<gameController>();
        if (gameController == null || prefab.GetComponent<animalStats>() == null) return null;
        var habitat = hit.collider.GetComponent<DeerWolfSim.PlaneHabitatGenerator>();
        var boundary = DeerWolfSim.HabitatBoundary.ForGround(hit.collider);
        float scale = creatureID == 3 ? .6f : creatureID == 7 ? .3f : creatureID >= 4 ? .5f : 1f;
        float radius = Mathf.Max(.35f, scale * 1.1f);
        if (habitat != null && !habitat.CanPlaceAnimalAt(hit.point, radius)) return null;
        if (boundary != null && !boundary.CanPlace(hit.point, radius)) return null;
        var animal = Instantiate(prefab, hit.point, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
        var newStats = animal.GetComponent<animalStats>();
        newStats.Initialize(gameController);
        newStats.setStats(creatureID, prefabID);
        animal.transform.localScale = Vector3.one * newStats.scale;
        if (habitat != null || boundary != null)
        {
            var bounds = animal.GetComponent<DeerWolfSim.HabitatAnimalBounds>() ?? animal.AddComponent<DeerWolfSim.HabitatAnimalBounds>();
            bounds.surface = habitat;
            bounds.boundary = boundary;
            bounds.radius = radius;
        }
        Physics.SyncTransforms();
        DeerWolfSim.SimulationAudio.PlayPlacement();
        return animal;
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

            int randomPrefab = Random.Range(0, prefabToPlace.Length);
            if (TryPlace(prefabToPlace[randomPrefab], selectedID, randomPrefab, ray) != null)
                placementTimer = placementInterval;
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
