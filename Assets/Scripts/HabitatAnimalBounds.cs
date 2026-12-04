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
            if (body != null) body.position = position;
            else transform.position = position;
        }
    }
}
