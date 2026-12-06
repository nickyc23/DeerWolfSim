using UnityEngine;
using UnityEngine.EventSystems;
using static UnityEngine.GraphicsBuffer;

public class gameController : MonoBehaviour
{
    public float gameSpeed;

    private tabPage tabPage;
    private statsPanel statsPanel;
    private PlacePrefab2 placement;

    public bool creatureSelected = false;
    public GameObject selectedCreature;
    private GameObject hoveredCreature;

    public animalStats selectedStats;

    private Outline hoveredOutline;
    private Outline selectedOutline;

    public LayerMask creatureLayers;

    public int deerCount = 0;
    public int wolfCount = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        tabPage = FindAnyObjectByType<tabPage>();
        statsPanel = FindAnyObjectByType<statsPanel>();
        placement = FindAnyObjectByType<PlacePrefab2>();

        gameSpeed = 1.0f;
    }

    // Update is called once per frame
    void Update()
    {
        CheckForCreatureHover();

        Time.timeScale = gameSpeed;
    }

    private void CheckForCreatureHover()
    {
#if UNITY_EDITOR
        if (DeerWolfSim.ResourceTestOverlay.BlocksPointer)
        {
            UpdateHover(null);
            return;
        }
#endif
        //if (placement != null && placement.IsPlacing)
        //{
        //    UpdateHover(null);
        //    return;
        //}

        // Does not interact with creatures when hovering over UI
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            UpdateHover(null);
            return;
        }

        var camera = Camera.main;
        if (camera == null) { UpdateHover(null); return; }
        Ray ray = camera.ScreenPointToRay(Input.mousePosition);

        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, creatureLayers))
        {
            animalStats stats = hit.collider.GetComponentInParent<animalStats>();

            if (stats != null)
            {
                GameObject target = stats.gameObject;

                // Update hovered creature
                if (hoveredCreature != target)
                {
                    UpdateHover(target);
                }

                // Select creature on left mouse click
                if (Input.GetMouseButtonDown(0))
                {
                    SelectCreature(target);
                }

                return;
            }
        }
        UpdateHover(null);

        // Deselect when clicking empty space
        if (Input.GetMouseButtonDown(0))
        {
            DeselectCreature();
        }
    }

    private void UpdateOutline(GameObject target)
    {
        if (target == null)
        {
            return;
        }

        Outline outline = target.GetComponent<Outline>();

        if (outline != null)
        {
            outline.enabled = (target == hoveredCreature || target == selectedCreature);

            if (target == selectedCreature)
            {
                outline.OutlineColor = Color.yellow;
            }
            else
            {
                outline.OutlineColor = Color.white;
            }
            
        }
    }

    private void UpdateHover(GameObject target)
    {
        GameObject previousHover = hoveredCreature;

        hoveredCreature = target;

        UpdateOutline(previousHover);
        UpdateOutline(hoveredCreature);
    }

    private void SelectCreature(GameObject target)
    {
        if (tabPage != null) tabPage.screenOut = false;

        GameObject previousSelection = selectedCreature;

        selectedCreature = target;
        selectedStats = target.GetComponent<animalStats>();

        creatureSelected = true;

        UpdateOutline(previousSelection);
        UpdateOutline(selectedCreature);

        if (statsPanel != null) statsPanel.firstOut = false;

        Debug.Log("Selected: " + selectedCreature.name);
    }

    public void DeselectCreature()
    {
        GameObject previousSelection = selectedCreature;

        selectedCreature = null;
        selectedStats = null;

        creatureSelected = false;

        UpdateOutline(previousSelection);
    }
}
public enum MovementState
{
    Idle,
    Walking,
    Running
}

public enum BehaviorState
{
    Default,
    Wandering,
    Hungry,
    Thirsty,
    Afraid,
    Mating,
}

public enum NavigationState
{
    Default,
    Seeking
}
