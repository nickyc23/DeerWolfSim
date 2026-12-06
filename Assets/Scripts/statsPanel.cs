using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.EventSystems.EventTrigger;

public class statsPanel : MonoBehaviour
{
    private gameController gameController;

    public RectTransform rTransform;

    private float slideSpeed = 5f;
    private Vector2 hiddenPosition;
    private Vector2 outPosition = new Vector2(0, -433);

    public bool screenOut = false;
    public bool firstOut = false;

    [SerializeField] private Image genderImage;
    [SerializeField] private Sprite[] genderSprite;

    private Color32[] genderColors = new Color32[]
        {
            new Color32(107, 214, 224, 255),
            new Color32(254, 141, 255, 255)
        };

    [SerializeField] private Image HealthBar;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private Image HungerBar;
    [SerializeField] private TMP_Text hungerText;
    [SerializeField] private Image ThirstBar;
    [SerializeField] private TMP_Text thirstText;
    [SerializeField] private TMP_InputField nameField;
    [SerializeField] private TMP_Text ageText;
    [SerializeField] private TMP_Text parentText;
    [SerializeField] private TMP_Text childrenText;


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
        screenOut = gameController != null && gameController.selectedCreature != null && gameController.selectedStats != null;

        Vector2 targetPosition = screenOut ? outPosition : hiddenPosition;

        if (screenOut)
        {
            UpdateStatPanel(gameController.selectedStats);
        }
        else
        {
            firstOut = false;
        }

        rTransform.anchoredPosition = Vector2.Lerp(
            rTransform.anchoredPosition,
            targetPosition,
            Time.deltaTime * slideSpeed
            );
    }

    // Updates stat panel to stats of selected animal
    public void UpdateStatPanel(animalStats stats)
    {
        if (stats == null) return;

        // Only changes on panel open
        if (!firstOut)
        {
            firstOut = true;
            nameField.text = stats.nameTag;
            genderImage.sprite = genderSprite[stats.gender];
            genderImage.color = genderColors[stats.gender];

        }

        // Refresh while open, so deaths and births update without reselecting.
        string parentNames = string.Join(", ", stats.parents.Where(parent => parent != null).Select(parent => parent.nameTag));
        string childNames = string.Join(", ", stats.children.Where(child => child != null).Select(child => child.nameTag));
        parentText.text = parentNames.Length == 0 ? "Parents: N/A" : "Parents: " + parentNames;
        childrenText.text = childNames.Length == 0 ? "Children: N/A" : "Children: " + childNames;

        // The rest can change in real time
        ageText.text = $"Age: {stats.age}";

        HealthBar.fillAmount = stats.stamina / stats.maxStamina;
        healthText.text = $"{stats.stamina.ToString()} / {stats.maxStamina.ToString()}";

        HungerBar.fillAmount = stats.hunger / stats.maxHunger;
        hungerText.text = $"{Mathf.RoundToInt(stats.hunger)} / {Mathf.RoundToInt(stats.maxHunger)}";

        ThirstBar.fillAmount = stats.thirst / stats.maxThirst;
        thirstText.text = $"{Mathf.RoundToInt(stats.thirst)} / {Mathf.RoundToInt(stats.maxThirst)}";

    }
    public void ChangeName()
    {
        if (gameController != null && gameController.selectedStats != null && nameField != null)
            gameController.selectedStats.nameTag = nameField.text;
    }
}
