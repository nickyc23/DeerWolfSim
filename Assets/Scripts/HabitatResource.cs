using System;
using UnityEngine;

namespace DeerWolfSim
{
    [DisallowMultipleComponent]
    public sealed class HabitatResource : MonoBehaviour
    {
        public enum ResourceKind { Grass, Water, Meat }

        [SerializeField] private ResourceKind kind;
        [SerializeField] private bool canRegrow = true;
        [Tooltip("Use all child renderers when no explicit renderer list is supplied.")]
        [SerializeField] private bool useChildRenderers;
        [Min(0.01f)] [SerializeField] private float capacity = 100;
        [Tooltip("Only these renderers disappear when empty. Keep the root object alive for regrowth.")]
        [SerializeField] private Renderer[] resourceRenderers = Array.Empty<Renderer>();
        [Tooltip("Ponds only: the water surface shrinks with the remaining stock; the shore and dry bed stay visible.")]
        [SerializeField] private Transform waterSurface;

        private SimulationClock clock;
        private ResourceRegrowth stock;
        private Vector3 fullWaterScale;
        private bool[] rendererEnabled;
        private float displayedAmount = -1;

        public ResourceKind Kind => kind;
        public bool CanRegrow => canRegrow;
        public float Capacity => stock?.Capacity ?? capacity;
        public float Amount => stock?.Amount ?? capacity;
        public bool IsDepleted => stock != null && stock.IsDepleted;
        public bool HasClock => clock != null;
        public int NextRecoveryDays => stock?.NextRecoveryDays ?? 1;
        public double DaysUntilRegrowth => IsDepleted && canRegrow ? Math.Max(0, stock.RegrowAt - clock.TotalDays) : 0;
        public event Action<HabitatResource> AmountChanged;

        private void Awake()
        {
            if (useChildRenderers && resourceRenderers.Length == 0)
                resourceRenderers = GetComponentsInChildren<Renderer>(true);
            rendererEnabled = new bool[resourceRenderers.Length];
            for (int i = 0; i < resourceRenderers.Length; i++)
                rendererEnabled[i] = resourceRenderers[i] != null && resourceRenderers[i].enabled;
            if (waterSurface != null) fullWaterScale = waterSurface.localScale;
        }

        private void Start()
        {
            if (HasClock) return;
            foreach (var cycle in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
                if (cycle.gameObject.scene == gameObject.scene && cycle.Clock != null)
                {
                    BindClock(cycle.Clock);
                    return;
                }
            Debug.LogWarning("HabitatResource needs a DayNightCycle in this scene before it can be consumed.", this);
        }

        /// <summary>Optional explicit binding. Resources normally find their scene's existing clock.</summary>
        public void BindClock(SimulationClock simulationClock)
        {
            if (simulationClock == null) throw new ArgumentNullException(nameof(simulationClock));
            if (clock == simulationClock) return;
            if (clock != null) throw new InvalidOperationException("Cannot replace a resource's clock during its lifetime.");
            clock = simulationClock;
            stock = new ResourceRegrowth(capacity, clock.TotalDays, canRegrow);
            Refresh();
        }

        private void Update() => Refresh();

        /// <summary>Uses game time, including pause and speed changes. No animal behavior is invoked.</summary>
        public void Refresh()
        {
            if (clock == null) return;
            stock.Advance(clock.TotalDays);
            ApplyVisuals();
        }

        public float Consume(float amount)
        {
            if (!isActiveAndEnabled || clock == null) return 0;
            float consumed = stock.Consume(amount, clock.TotalDays);
            ApplyVisuals();
            if (IsDepleted && kind == ResourceKind.Meat && !canRegrow)
            {
                // Remove it from physics immediately; Destroy completes at the end of the frame.
                // A second eater in this frame will receive zero from Consume.
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
            return consumed;
        }

        [ContextMenu("Deplete Resource (Play Mode)")]
        public void Deplete()
        {
            if (Application.isPlaying) Consume(Capacity);
        }

        private void ApplyVisuals()
        {
            if (displayedAmount == Amount) return;
            displayedAmount = Amount;
            for (int i = 0; i < resourceRenderers.Length; i++)
                if (resourceRenderers[i] != null)
                    resourceRenderers[i].enabled = rendererEnabled[i] && !IsDepleted;
            if (kind == ResourceKind.Water && waterSurface != null)
            {
                float scale = Mathf.Sqrt(Amount / Capacity);
                waterSurface.localScale = Vector3.Scale(fullWaterScale, new Vector3(scale, 1, scale));
            }
            AmountChanged?.Invoke(this);
        }
    }
}
