using UnityEngine;
using UnityEngine.UI;

public class panelButton : MonoBehaviour
{
    [SerializeField] private GameObject creaturePrefab;
    [SerializeField] private PlacePrefab placementManager;

    public void SelectCreature()
    {
        placementManager.SelectPrefab(
            creaturePrefab,
            GetComponent<Button>()
        );
    }
}
