using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeerWolfSim
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField] private DayNightSettings settings;
        [Tooltip("Optional. Uses this scene's directional light when left empty.")]
        [SerializeField] private Light sun;

        public DayNightSettings Settings => settings;
        public SimulationClock Clock { get; private set; }
        public long DayNumber => Clock?.DayNumber ?? 1;
        public float Hour => (float)(Clock?.Hour ?? 0);
        public double TotalDays => Clock?.TotalDays ?? 0;
        public double ElapsedDays => Clock?.ElapsedDays ?? 0;
        public bool IsDay => settings != null && settings.IsDay(Hour);
        public float Daylight => settings != null ? settings.Daylight(Hour) : 1;
        public int DaySpeed { get; private set; } = 1;
        public event Action<long> DayChanged;

        private Material originalSkybox, runtimeSkybox;
        private AmbientMode originalAmbientMode;
        private Color originalAmbientLight, originalFog, originalLightColor;
        private float originalReflection, originalLightIntensity;
        private Quaternion originalLightRotation;
        private Light originalSun;
        private bool captured;
        private GUIStyle clockStyle;
        private GameObject speedControls;
        private Text speedLabel;

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError("DayNightCycle needs a DayNightSettings asset.", this);
                enabled = false;
                return;
            }
            Clock = new SimulationClock(settings.startingDay, settings.startingHour);
            Clock.DayChanged += day => DayChanged?.Invoke(day);
            if (sun == null)
                foreach (var light in FindObjectsByType<Light>())
                    if (light.type == LightType.Directional && light.gameObject.scene == gameObject.scene && light.enabled)
                    { sun = light; break; }
        }

        private void OnEnable()
        {
            if (Clock == null) return;
            originalAmbientMode = RenderSettings.ambientMode;
            originalAmbientLight = RenderSettings.ambientLight;
            originalFog = RenderSettings.fogColor;
            originalReflection = RenderSettings.reflectionIntensity;
            originalSkybox = RenderSettings.skybox;
            originalSun = RenderSettings.sun;
            if (sun != null)
            {
                originalLightRotation = sun.transform.rotation;
                originalLightColor = sun.color;
                originalLightIntensity = sun.intensity;
                RenderSettings.sun = sun;
            }
            if (originalSkybox != null)
            {
                runtimeSkybox = new Material(originalSkybox) { name = "Day Night Sky (runtime)" };
                RenderSettings.skybox = runtimeSkybox;
            }
            captured = true;
            ApplyLighting();
            CreateSpeedControls();
            speedControls.SetActive(settings.showClock);
        }

        private void Update()
        {
            AdvanceCalendar(Time.deltaTime);
            ApplyLighting();
            speedControls.SetActive(settings.showClock);
        }

        // Scale only calendar time. Keep the existing game speed and pause behavior.
        public void AdvanceCalendar(float simulationSeconds)
        {
            Clock.Advance((double)simulationSeconds * DaySpeed, Mathf.Max(1, settings.secondsPerDay));
        }

        public void CycleDaySpeed()
        {
            DaySpeed = DaySpeed % 3 + 1;
            if (speedLabel != null) speedLabel.text = $"Day speed: {DaySpeed}x  >";
        }

        private void CreateSpeedControls()
        {
            if (speedControls != null) return;
            // Use the scene's UI event system so these clicks also block world placement/selection.
            speedControls = new GameObject("Day Speed Controls", typeof(Canvas), typeof(GraphicRaycaster));
            speedControls.transform.SetParent(transform, false);
            var canvas = speedControls.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var buttonObject = new GameObject("Day Speed", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(speedControls.transform, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -52);
            rect.sizeDelta = new Vector2(260, 32);
            var background = buttonObject.GetComponent<Image>();
            background.color = new Color(.12f, .15f, .12f, .9f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(CycleDaySpeed);

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            speedLabel = labelObject.GetComponent<Text>();
            speedLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            speedLabel.fontSize = 18;
            speedLabel.alignment = TextAnchor.MiddleCenter;
            speedLabel.color = Color.white;
            speedLabel.raycastTarget = false;
            speedLabel.text = $"Day speed: {DaySpeed}x  >";
        }

        private void ApplyLighting()
        {
            float daylight = Daylight;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(settings.nightAmbientColor, settings.dayAmbientColor, daylight);
            RenderSettings.fogColor = Color.Lerp(settings.nightAmbientColor, originalFog, daylight);
            RenderSettings.reflectionIntensity = originalReflection * Mathf.Lerp(0.1f, 1, daylight);
            if (runtimeSkybox != null && runtimeSkybox.HasProperty("_Exposure"))
                runtimeSkybox.SetFloat("_Exposure", Mathf.Lerp(settings.nightSkyExposure, settings.daySkyExposure, daylight));
            if (sun == null) return;
            float dayLength = settings.sunsetHour - settings.sunriseHour;
            float arc = IsDay ? (Hour - settings.sunriseHour) / dayLength
                : Mathf.Repeat(Hour - settings.sunsetHour, 24) / (24 - dayLength);
            // The same directional light supplies a gentle moonlit fill at night.
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(5, 175, arc), settings.sunAzimuth, 0);
            sun.intensity = Mathf.Lerp(settings.nightLightIntensity, settings.dayLightIntensity, daylight);
            var daytimeColor = Color.Lerp(settings.twilightColor, settings.dayLightColor, daylight);
            sun.color = Color.Lerp(settings.nightLightColor, daytimeColor, daylight);
        }

        private void OnGUI()
        {
            if (settings == null || !settings.showClock || Clock == null) return;
            if (clockStyle == null)
                clockStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            int minutes = Mathf.Min(1439, Mathf.FloorToInt(Hour * 60));
            GUI.Box(new Rect((Screen.width - 260) / 2f, 12, 260, 36),
                $"Day {DayNumber}  |  {minutes / 60:00}:{minutes % 60:00}  |  {(IsDay ? "Day" : "Night")}", clockStyle);
        }

        private void OnDisable()
        {
            if (speedControls != null) speedControls.SetActive(false);
            if (!captured) return;
            RenderSettings.ambientMode = originalAmbientMode;
            RenderSettings.ambientLight = originalAmbientLight;
            RenderSettings.fogColor = originalFog;
            RenderSettings.reflectionIntensity = originalReflection;
            RenderSettings.skybox = originalSkybox;
            RenderSettings.sun = originalSun;
            if (sun != null)
            {
                sun.transform.rotation = originalLightRotation;
                sun.color = originalLightColor;
                sun.intensity = originalLightIntensity;
            }
            if (runtimeSkybox != null) Destroy(runtimeSkybox);
            captured = false;
        }

        private void OnDestroy()
        {
            if (speedControls != null) Destroy(speedControls);
        }
    }
}
