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
        screenOut = (gameController.selectedCreature != null);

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
        // Only changes on panel open
        if (!firstOut)
        {
            firstOut = true;
            nameField.text = stats.nameTag;
            genderImage.sprite = genderSprite[stats.gender];
            genderImage.color = genderColors[stats.gender];

            if (stats.parents.Count != 0)
            {
                parentText.text = $"Parents: {string.Join(", ", stats.parents.Select(parent => parent.nameTag))}";
                //$"Parents: {stats.parents[0].nameTag}, {stats.parents[1].nameTag}";
            }
            else
            {
                parentText.text = $"Parents: N/A";
            }

            if (stats.children.Count != 0)
            {
                childrenText.text = $"Children: {string.Join(", ", stats.children.Select(child => child.nameTag))}";
            }
            else
            {
                childrenText.text = $"Children: N/A";
            }
        }

        // The rest can change in real time
        ageText.text = $"Age: {stats.age}";

        HealthBar.fillAmount = stats.stamina / stats.maxStamina;
        healthText.text = $"{stats.stamina.ToString()} / {stats.maxStamina.ToString()}";

        HungerBar.fillAmount = stats.hunger / stats.maxHunger;
        hungerText.text = $"{stats.hunger.ToString()} / {stats.maxHunger.ToString()}";

        ThirstBar.fillAmount = stats.thirst / stats.maxThirst;
        thirstText.text = $"{stats.thirst.ToString()} / {stats.maxThirst.ToString()}";

    }
    public void ChangeName()
    {
        gameController.selectedStats.nameTag = nameField.text;
    }
}
