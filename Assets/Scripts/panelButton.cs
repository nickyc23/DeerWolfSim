using UnityEngine;
using UnityEngine.UI;

public class panelButton : MonoBehaviour
{
    [SerializeField] private GameObject[] creaturePrefabs;
    [SerializeField] private PlacePrefab placementManager;
    [SerializeField] public int ID;

    public void SelectCreature()
    {
        placementManager.SelectPrefab(
            creaturePrefabs,
            GetComponent<Button>()
        );
    }
}
