using UnityEngine;
using UnityEngine.UI;

public class panelButton : MonoBehaviour
{
    [SerializeField] private GameObject[] creaturePrefabs;
    [SerializeField] private PlacePrefab2 placementManager;
    [SerializeField] public int ID;

    public void SelectCreature()
    {
        if (placementManager == null) placementManager = FindAnyObjectByType<PlacePrefab2>(FindObjectsInactive.Include);
        var button = GetComponent<Button>();
        if (button == null || creaturePrefabs == null || creaturePrefabs.Length == 0) return;
        if (placementManager != null) placementManager.SelectPrefab(creaturePrefabs, button);
        else
        {
            // SampleScene still uses the original placement component.
            var legacyPlacement = FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
            if (legacyPlacement != null) legacyPlacement.SelectPrefab(creaturePrefabs, button);
        }
    }
}
