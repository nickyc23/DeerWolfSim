using UnityEngine;
using UnityEngine.UI;

public class panelButton : MonoBehaviour
{
    [SerializeField] private GameObject[] creaturePrefabs;
    [SerializeField] private PlacePrefab2 placementManager;
    [SerializeField] public int ID;

    public void SelectCreature()
    {
        placementManager.SelectPrefab(
            creaturePrefabs,
            GetComponent<Button>()
        );
    }
}
