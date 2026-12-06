using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameSpeedSlider : MonoBehaviour
{
    [SerializeField] private Slider slider;
    [SerializeField] private gameController controller;
    [SerializeField] private TMP_Text text;

    private void Start()
    {
        slider.minValue = 1;
        slider.maxValue = 180;

        slider.value = controller.gameSpeed;

        slider.onValueChanged.AddListener(ChangeGameSpeed);
    }

    private void ChangeGameSpeed(float value)
    {
        controller.gameSpeed = value;
        text.text = value.ToString();
    }

    private void OnDestroy()
    {
        slider.onValueChanged.RemoveListener(ChangeGameSpeed);
    }
}