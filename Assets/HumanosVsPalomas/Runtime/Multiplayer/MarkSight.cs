using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Test both kinds of shopper against the same static market cover.</summary>
    internal sealed class MarkSight
    {
        readonly PhysicsScene scene;
        readonly HashSet<Collider> solids;
        Collider[] overlaps = new Collider[8];
        RaycastHit[] hits = new RaycastHit[8];

        public MarkSight(PhysicsScene scene, IEnumerable<Collider> solids)
        {
            this.scene = scene;
            this.solids = new HashSet<Collider>(solids);
        }

        public bool Visible(Vector3 eye, Vector3 feet)
        {
            if (!float.IsFinite(eye.sqrMagnitude) || !float.IsFinite(feet.sqrMagnitude))
                return false;

            // Rays starting inside cover can miss it. As with the dive sweep, never
            // trust a saturated buffer or let a helper or a cosmetic object block sight.
            int count;
            while ((count = scene.OverlapSphere(eye, .001f, overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; ++i)
                if (solids.Contains(overlaps[i])) return false;

            // Sample the 1.75 m body, independent of animated bones, outfit or camera.
            return Clear(eye, feet + Vector3.up * 1.55f) || Clear(eye, feet + Vector3.up * .95f);
        }

        bool Clear(Vector3 origin, Vector3 point)
        {
            var delta = point - origin;
            float distance = delta.magnitude;
            if (distance == 0) return true;
            if (!float.IsFinite(distance)) return false;
            int count;
            while ((count = scene.Raycast(origin, delta / distance, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            for (int i = 0; i < count; ++i)
                if (solids.Contains(hits[i].collider)) return false;
            return true;
        }
    }
}
