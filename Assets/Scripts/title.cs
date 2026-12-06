using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class TitleFade : MonoBehaviour
{
    [SerializeField] private Image title;
    [SerializeField] private float fadeDuration = 1f;

    private void Start()
    {
        SetAlpha(0);
        StartCoroutine(Fade(0, 1));
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            StartCoroutine(Fade(title.color.a, 0));
            enabled = false;
        }
    }

    private IEnumerator Fade(float start, float end)
    {
        float elapsed = 0;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            SetAlpha(Mathf.Lerp(start, end, elapsed / fadeDuration));
            yield return null;
        }

        SetAlpha(end);
    }

    private void SetAlpha(float alpha)
    {
        Color color = title.color;
        color.a = alpha;
        title.color = color;
    }
}