using UnityEngine;

namespace DeerWolfSim
{
    public sealed class HabitatAnimalBounds : MonoBehaviour
    {
        public PlaneHabitatGenerator surface;
        public float radius = 1;
        private Rigidbody body;
        private DeerBehavior deer;
        private WolfBehavior wolf;

        public static void Inherit(GameObject animal, GameObject source)
        {
            var sourceBounds = source.GetComponent<HabitatAnimalBounds>();
            if (sourceBounds == null || sourceBounds.surface == null) return;
            var bounds = animal.GetComponent<HabitatAnimalBounds>() ?? animal.AddComponent<HabitatAnimalBounds>();
            bounds.surface = sourceBounds.surface;
            bounds.RefreshRadius();
        }

        public void RefreshRadius()
        {
            radius = Mathf.Max(.35f, transform.localScale.x * 1.1f);
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            deer = GetComponent<DeerBehavior>();
            wolf = GetComponent<WolfBehavior>();
        }

        private void LateUpdate()
        {
            if (surface == null) return;
            if (deer != null && deer.targetTransform != Vector3.zero)
                deer.targetTransform = surface.ClampToSurface(deer.targetTransform, radius);
            if (wolf != null && wolf.targetTransform != Vector3.zero)
                wolf.targetTransform = surface.ClampToSurface(wolf.targetTransform, radius);
            Vector3 position = surface.ClampToSurface(transform.position, radius);
            if ((position - transform.position).sqrMagnitude < .000001f) return;
            // Keep the visible Transform and physics pose in sync when correcting an escape.
            transform.position = position;
            if (body != null) body.position = position;
        }
    }
}
