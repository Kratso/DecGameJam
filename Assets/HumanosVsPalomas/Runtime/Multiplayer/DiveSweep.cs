using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>One host tick of motion for one street visit. Only the host knows Player.</summary>
    internal readonly struct DiveBody
    {
        public readonly ushort Visit;
        public readonly ulong? Player;
        public readonly Vector3 From, To;

        public DiveBody(byte id, byte generation, ulong? player, Vector3 from, Vector3 to)
        {
            Visit = (ushort)(id | generation << 8);
            Player = player;
            From = from;
            To = to;
        }
    }

    /// <summary>Static map solids plus the host's moving, upright pedestrian capsules.</summary>
    internal sealed class DiveSweep
    {
        // CharacterController dimensions in the two player prefabs. Walker uses the human shape too.
        const float Radius = .12f, Axis = .35f / 2 - Radius;
        const float CombinedRadius = Radius + .28f, CombinedAxis = Axis + 1.75f / 2 - .28f;
        readonly PhysicsScene scene;
        readonly HashSet<Collider> cover;
        Collider[] overlaps = new Collider[16];
        RaycastHit[] hits = new RaycastHit[16];

        // Register only map geometry. Player colliders, props and helpers outside this set
        // cannot intercept a dive. Layer 2 pedestrians come exclusively from the motion list.
        public DiveSweep(PhysicsScene scene, IEnumerable<Collider> solids)
        {
            this.scene = scene;
            cover = new HashSet<Collider>(solids);
        }

        // All distances below are fractions of this segment. Infinity means no contact.
        public float Cover(Vector3 start, Vector3 delta)
        {
            Vector3 bottom = start - Vector3.up * Axis, top = start + Vector3.up * Axis;
            int count;
            // A cast can miss initial penetration. Either buffer being full means the
            // nearest eligible solid may be missing, even if some hits look usable.
            while ((count = scene.OverlapCapsule(bottom, top, Radius, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; ++i)
                if (cover.Contains(overlaps[i]))
                    return 0;

            float length = delta.magnitude;
            if (length == 0) return float.PositiveInfinity;
            var direction = delta / length;
            while ((count = scene.CapsuleCast(bottom, top, Radius, direction, hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; ++i)
                if (hits[i].distance < best && cover.Contains(hits[i].collider))
                    best = hits[i].distance;
            return best / length;
        }

        // A tick can straddle the end of the perch leap or the range limit. Sample each
        // pedestrian over exactly the fraction of time spent on this segment.
        public float First(MatchRound round, Vector3 start, Vector3 delta, float begin, float end,
            IReadOnlyList<DiveBody> people, out DiveBody struck)
        {
            float best = Cover(start, delta);
            struck = default;
            for (int i = 0; i < people.Count; ++i)
            {
                var body = people[i];
                if (!round.CanHit(body.Visit, body.Player)) continue;
                var motion = body.To - body.From;
                var centre = body.From + Vector3.up * .895f + motion * begin;
                float at = Entry(start - centre, delta - motion * (end - begin));
                // Solids win ties. Between pedestrians prefer the lower opaque visit
                // number regardless of player ownership or enumeration order.
                if (at <= 1 && (at < best || at == best && body.Visit < struck.Visit))
                {
                    best = at;
                    struck = body;
                }
            }
            return best;
        }

        // Subtract the pedestrian's motion and expand its capsule by the bird's.
        // Test the cylindrical side and both round ends against the relative line.
        static float Entry(Vector3 offset, Vector3 motion)
        {
            var radial = new Vector3(offset.x, 0, offset.z);
            var flat = new Vector3(motion.x, 0, motion.z);
            float beyond = Mathf.Max(0, Mathf.Abs(offset.y) - CombinedAxis);
            if (radial.sqrMagnitude + beyond * beyond <= CombinedRadius * CombinedRadius)
                return 0;
            float side = Root(radial, flat);
            if (side <= 1 && Mathf.Abs(offset.y + side * motion.y) <= CombinedAxis)
                return side;
            var cap = Vector3.up * CombinedAxis;
            return Mathf.Min(Root(offset - cap, motion), Root(offset + cap, motion));
        }

        static float Root(Vector3 offset, Vector3 motion)
        {
            float a = motion.sqrMagnitude, b = Vector3.Dot(offset, motion);
            if (a == 0 || b >= 0) return float.PositiveInfinity;
            float c = offset.sqrMagnitude - CombinedRadius * CombinedRadius;
            float discriminant = b * b - a * c;
            if (c < 0 || discriminant < 0) return float.PositiveInfinity;
            return c / (-b + Mathf.Sqrt(discriminant));
        }
    }
}
