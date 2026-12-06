using UnityEngine;

namespace DeerWolfSim
{
    [DisallowMultipleComponent]
    public sealed class SimulationAudio : MonoBehaviour
    {
        [Header("Music")]
        [SerializeField] private AudioClip musicClip;
        [Range(0, 1)][SerializeField] private float musicVolume = .1f;

        [Header("Forest background")]
        [SerializeField] private AudioClip forestAmbience;
        [SerializeField] private AudioClip nightAmbience;
        [SerializeField] private DayNightCycle dayNightCycle;
        [Range(0, 1)] [SerializeField] private float ambienceVolume = .15f;
        [Min(0)] [SerializeField] private float fadeInSeconds = 2;

        [Header("Animal placement")]
        [SerializeField] private AudioClip placementPop;
        [Range(0, 1)] [SerializeField] private float placementVolume = .6f;
        [Tooltip("Keeps holding the placement button from stacking dozens of sounds.")]
        [Min(0)] [SerializeField] private float minimumPopInterval = .075f;

        private static SimulationAudio current;
        private AudioSource musicSource;
        private AudioSource ambienceSource;
        private AudioSource placementSource;
        private AudioSource nightSource;
        private float nextPopTime;
        private float fadeProgress;

        private void Awake()
        {
            musicSource = CreateSource(true);
            musicSource.clip = musicClip;
            musicSource.volume = musicVolume;

            ambienceSource = CreateSource(true);
            ambienceSource.clip = forestAmbience;
            nightSource = CreateSource(true);
            nightSource.clip = nightAmbience;
            if (dayNightCycle == null) dayNightCycle = GetComponent<DayNightCycle>();
            placementSource = CreateSource(false);
            placementSource.clip = placementPop;
        }

        private AudioSource CreateSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0; // Camera pan/zoom must not change UI or background loudness.
            source.pitch = 1;
            source.dopplerLevel = 0;
            return source;
        }

        private void OnEnable()
        {
            current = this;
            nextPopTime = 0;
            fadeProgress = fadeInSeconds > 0 ? 0 : 1;
            UpdateVolumes();
            if (forestAmbience != null) ambienceSource.Play();
            if (nightAmbience != null) nightSource.Play();

            if (musicClip != null) musicSource.Play();
        }

        private void Update()
        {
            // Audio stays at natural speed when the simulation's time scale changes.
            fadeProgress = fadeInSeconds > 0
                ? Mathf.Clamp01(fadeProgress + Time.unscaledDeltaTime / fadeInSeconds)
                : 1;
            UpdateVolumes();
        }

        private void UpdateVolumes()
        {
            float day = nightAmbience != null && dayNightCycle != null ? dayNightCycle.Daylight : 1;
            // Equal-power blend avoids a volume dip while forest and night recordings crossfade.
            ambienceSource.volume = ambienceVolume * fadeProgress * Mathf.Sqrt(day);
            nightSource.volume = ambienceVolume * fadeProgress * Mathf.Sqrt(1 - day);
        }

        public static void PlayPlacement()
        {
            if (current == null || !current.isActiveAndEnabled || current.placementPop == null) return;
            float now = Time.unscaledTime;
            if (now < current.nextPopTime) return;
            current.nextPopTime = now + current.minimumPopInterval;
            current.placementSource.PlayOneShot(current.placementPop, current.placementVolume);
        }

        private void OnDisable()
        {
            musicSource.Stop();
            ambienceSource.Stop();
            nightSource.Stop();
            placementSource.Stop();
            if (current == this) current = null;
        }
    }
}
