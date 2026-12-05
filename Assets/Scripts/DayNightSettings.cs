using UnityEngine;

namespace DeerWolfSim
{
    [CreateAssetMenu(menuName = "Deer Wolf Sim/Day Night Settings")]
    public sealed class DayNightSettings : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("Real seconds for 24 game hours at 1x speed. Follows the existing game speed/pause.")]
        [Min(1)] public float secondsPerDay = 360;
        [Min(1)] public int startingDay = 1;
        [Range(0, 23.99f)] public float startingHour = 8;
        [Range(0, 23)] public float sunriseHour = 6;
        [Range(0.25f, 24)] public float sunsetHour = 18;
        [Tooltip("Game hours for sunrise and sunset fades, inside the daytime period.")]
        [Range(0.05f, 6)] public float transitionHours = 1;
        public bool showClock = true;

        [Header("Lighting")]
        [Min(0)] public float dayLightIntensity = 1.2f;
        [Min(0)] public float nightLightIntensity = 0.3f;
        public Color dayLightColor = new Color(1, 0.95f, 0.85f);
        public Color twilightColor = new Color(1, 0.55f, 0.3f);
        public Color nightLightColor = new Color(0.4f, 0.55f, 0.85f);
        public Color dayAmbientColor = new Color(0.45f, 0.5f, 0.6f);
        public Color nightAmbientColor = new Color(0.16f, 0.2f, 0.3f);
        [Range(0, 8)] public float daySkyExposure = 1.3f;
        [Range(0, 8)] public float nightSkyExposure = 0.08f;
        [Range(0, 360)] public float sunAzimuth = 170;

        public bool IsDay(float hour) => hour >= sunriseHour && hour < sunsetHour;

        // A bounded, continuous 0..1 blend shared by lighting and ambience.
        public float Daylight(float hour)
        {
            if (!IsDay(hour)) return 0;
            float fade = Mathf.Max(0.05f, Mathf.Min(transitionHours, (sunsetHour - sunriseHour) / 2));
            float distance = Mathf.Min(hour - sunriseHour, sunsetHour - hour);
            return Mathf.SmoothStep(0, 1, Mathf.Clamp01(distance / fade));
        }

        private void OnValidate()
        {
            secondsPerDay = Mathf.Max(1, secondsPerDay);
            startingDay = Mathf.Max(1, startingDay);
            sunriseHour = Mathf.Clamp(sunriseHour, 0, 23);
            sunsetHour = Mathf.Clamp(sunsetHour, sunriseHour + 0.25f, 24);
            startingHour = Mathf.Clamp(startingHour, 0, 23.99f);
            transitionHours = Mathf.Clamp(transitionHours, 0.05f, (sunsetHour - sunriseHour) / 2);
        }
    }
}
