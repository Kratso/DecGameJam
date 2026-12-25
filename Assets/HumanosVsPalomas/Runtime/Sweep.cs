using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Sphere casts that skip one character. A moving CharacterController's collider can trail its transform
    /// by a physics step, so starting the cast inside it is not enough.
    /// </summary>
    static class Sweep
    {
        static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static bool Cast(Transform skip, Vector3 origin, float radius, Vector3 direction, float distance,
            out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                // Zero distance means the sphere already overlapped the collider, with no usable hit point.
                if (Hits[i].distance <= 0 || Hits[i].transform.IsChildOf(skip) ||
                    found && Hits[i].distance >= nearest.distance)
                    continue;
                nearest = Hits[i];
                found = true;
            }
            return found;
        }

        public static bool Blocked(Transform skip, Vector3 from, Vector3 to)
        {
            var path = to - from;
            return Cast(skip, from, 0.02f, path.normalized, path.magnitude, out _);
        }
    }
}
