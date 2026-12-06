using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;

public class tabPage : MonoBehaviour
{
    public RectTransform rTransform;

    public float slideSpeed = 8f;
    private Vector2 hiddenPosition;
    private Vector2 outPosition = new Vector2(0, -433);
    public bool screenOut = false;

    [SerializeField] private PlacePrefab2 placementManager;

    private gameController gameController;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        gameController = FindAnyObjectByType<gameController>();

        rTransform = GetComponent<RectTransform>();

        hiddenPosition = rTransform.anchoredPosition;
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            screenOut = !screenOut;

            if (screenOut && gameController.selectedCreature != null)
            {
                gameController.DeselectCreature();
            }
        }

        Vector2 targetPosition = screenOut ? outPosition : hiddenPosition;

        placementManager.gameObject.SetActive(rTransform.anchoredPosition.y > (hiddenPosition.y + 5));

        if (!screenOut)
        {
            placementManager.ClearSelection();
        }

        rTransform.anchoredPosition = Vector2.Lerp(
            rTransform.anchoredPosition,
            targetPosition,
            Time.deltaTime * slideSpeed
            );
    }
}
