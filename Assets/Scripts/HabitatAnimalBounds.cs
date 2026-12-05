using UnityEngine;

namespace DeerWolfSim
{
    public sealed class HabitatAnimalBounds : MonoBehaviour
    {
        public PlaneHabitatGenerator surface;
        public HabitatBoundary boundary;
        public float radius = 1;
        private Rigidbody body;
        private DeerBehavior deer;
        private WolfBehavior wolf;

        public static void Inherit(GameObject animal, GameObject source)
        {
            var sourceBounds = source.GetComponent<HabitatAnimalBounds>();
            if (sourceBounds == null || (sourceBounds.surface == null && sourceBounds.boundary == null)) return;
            var bounds = animal.GetComponent<HabitatAnimalBounds>() ?? animal.AddComponent<HabitatAnimalBounds>();
            bounds.surface = sourceBounds.surface;
            bounds.boundary = sourceBounds.boundary;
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
            if (surface == null && boundary == null) return;
            if (deer != null && deer.targetTransform != Vector3.zero)
                deer.targetTransform = ClampTarget(deer.targetTransform);
            if (wolf != null && wolf.targetTransform != Vector3.zero)
                wolf.targetTransform = ClampTarget(wolf.targetTransform);
            Vector3 position = Clamp(transform.position, radius);
            if ((position - transform.position).sqrMagnitude < .000001f) return;
            Vector3 correction = position - transform.position;
            correction.y = 0;
            if (correction.sqrMagnitude > .000001f)
            {
                // Give an escaping animal a destination inside the habitat, rather than pinning it to the edge.
                Vector3 inward = Clamp(position, radius + 3);
                if (deer != null && deer.targetTransform != Vector3.zero) deer.targetTransform = inward;
                if (wolf != null && wolf.targetTransform != Vector3.zero) wolf.targetTransform = inward;
                if (body != null && !body.isKinematic)
                {
                    Vector3 normal = correction.normalized;
                    Vector3 velocity = body.linearVelocity;
                    body.linearVelocity = velocity - normal * Mathf.Min(0, Vector3.Dot(velocity, normal));
                }
            }
            // Keep the visible Transform and physics pose in sync when correcting an escape.
            transform.position = position;
            if (body != null) body.position = position;
        }

        private Vector3 Clamp(Vector3 position, float margin) => boundary != null
            ? boundary.Clamp(position, margin) : surface.ClampToSurface(position, margin);

        private Vector3 ClampTarget(Vector3 target)
        {
            Vector3 clamped = Clamp(target, radius);
            Vector3 difference = clamped - target;
            difference.y = 0;
            return difference.sqrMagnitude > .0001f ? Clamp(target, radius + 3) : clamped;
        }
    }
}
