using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. Apply all rigs and sync physics before calling Apply.</summary>
    internal sealed class CanvasClearance
    {
        // How deep a dive must end in the cloth before the bird needs help.
        const float Embedded = .02f;
        readonly MatchRound match;
        readonly BoxCollider[][] panels;
        readonly IReadOnlyList<Transform> perches;
        readonly IReadOnlyDictionary<ulong, PigeonMotor> birds;
        readonly ulong[] order;
        readonly DiveSweep destination;
        readonly DiveSweep[] paths = new DiveSweep[RoundAwnings.Count];
        readonly Dictionary<ulong, int> blockedStalls = new();
        // Cloth that rolled out during a dive. It can end the dive with the bird still inside.
        readonly Dictionary<ulong, int> crossed = new();
        RoundAwnings.Frame previous;
        long lastTick = long.MinValue;

        // Include all map solids, even initially disabled panels. Each group has two pitched boxes.
        public CanvasClearance(MatchRound match, PhysicsScene scene, IEnumerable<Collider> solids,
            BoxCollider[][] panels, IReadOnlyList<Transform> perches, IReadOnlyDictionary<ulong, PigeonMotor> birds)
        {
            this.match = match;
            this.panels = panels;
            this.perches = perches;
            this.birds = birds;
            order = birds.Keys.OrderBy(id => id).ToArray();
            var map = solids.ToArray();
            destination = new DiveSweep(scene, map);
            // Only the cloth passing through this bird may overlap the start of its escape.
            for (int i = 0; i < paths.Length; ++i)
                paths[i] = new DiveSweep(scene, map.Except(panels[i]));
        }

        // Supply the opening pose and every subsequent sample, including unchanged versions.
        // A duplicate tick reports the same unresolved count without attempting another move.
        public int Apply(RoundAwnings.Frame frame, long hostTick)
        {
            if (match.Stage != MatchRound.Phase.Playing || hostTick >= match.Deadline) return 0;
            bool opening = lastTick == long.MinValue;
            if (hostTick <= lastTick || hostTick < match.Now || hostTick > match.Now + 1 ||
                frame.Round != match.Id || frame.Version < previous.Version ||
                !opening && frame.Version == previous.Version && frame.Mask != previous.Mask)
                return blockedStalls.Count;

            int changed = opening ? 0 : previous.Mask ^ frame.Mask;
            previous = frame;
            lastTick = hostTick;
            if (changed == 0 && blockedStalls.Count == 0 && crossed.Count == 0) return 0;
            foreach (ulong id in order)
            {
                // Forget the retry unless this bird still touches the cloth and fails again.
                blockedStalls.Remove(id, out int retry);
                crossed.Remove(id, out int inside);
                int candidates = changed | retry | inside;
                if (candidates == 0) continue;
                var motor = birds[id];
                // The committed sweep owns dives. Look again once this one has ended.
                if (motor.Current == PigeonMotor.Mode.Dive)
                {
                    int deployed = (changed | inside) & frame.Mask;
                    if (deployed != 0) crossed[id] = deployed;
                    continue;
                }
                // Roof approaches and penalties retain their slots.
                if (motor.Current != PigeonMotor.Mode.Ground && motor.Current != PigeonMotor.Mode.Fly ||
                    match.PerchOf(id).HasValue) continue;
                var body = motor.GetComponent<CharacterController>();
                var centre = motor.transform.position + body.center;
                for (int stall = 0; stall < panels.Length; ++stall)
                {
                    if ((candidates & (1 << stall)) == 0) continue;
                    // A dive that only landed on the cloth can fly off by itself.
                    bool caught = ((changed | retry) & (1 << stall)) == 0;
                    if (!TryDirection(stall, centre, body, caught ? -Embedded : body.skinWidth, out var away)) continue;
                    if (!Escape(id, body, paths[stall], away)) blockedStalls[id] = 1 << stall;
                    break;
                }
            }
            return blockedStalls.Count;
        }

        bool TryDirection(int stall, Vector3 centre, CharacterController body, float slack, out Vector3 away)
        {
            foreach (var panel in panels[stall])
            {
                if (!Touches(panel, centre, body, slack)) continue;
                var t = panel.transform;
                bool below = Vector3.Dot(centre - t.TransformPoint(panel.center), t.up) < 0;
                away = below ? Vector3.down : Vector3.up;
                return true;
            }
            away = default;
            return false;
        }

        // Disabled boxes have empty bounds. Project the upright capsule axis into panel
        // space and allow the controller skin at the contact supporting a resting bird.
        static bool Touches(BoxCollider box, Vector3 centre, CharacterController body, float slack)
        {
            var t = box.transform;
            var p = Vector3.Scale(t.InverseTransformPoint(centre) - box.center, t.lossyScale);
            var half = Vector3.Scale(box.size, t.lossyScale) * .5f;
            var axis = t.InverseTransformDirection(Vector3.up) * (body.height * .5f - body.radius);
            for (int i = 0; i < 3; ++i)
                p[i] = Mathf.Max(0, Mathf.Abs(p[i]) - Mathf.Abs(half[i]) - Mathf.Abs(axis[i]));
            float reach = body.radius + slack;
            return p.sqrMagnitude <= reach * reach;
        }

        static readonly Vector3[] Offsets =
        {
            Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
            new(1, 0, 1), new(-1, 0, 1), new(1, 0, -1), new(-1, 0, -1)
        };

        bool Escape(ulong id, CharacterController body, DiveSweep path, Vector3 away)
        {
            var motor = birds[id];
            var start = motor.transform.position;
            foreach (var offset in Offsets)
            {
                var delta = (away + offset) * .5f;
                var feet = start + delta;
                if (Occupied(id, feet) || path.Cover(start + body.center, delta) <= 1 ||
                    destination.Cover(feet + body.center, Vector3.zero) <= 1) continue;

                body.enabled = false;
                motor.transform.position = feet;
                body.enabled = true;
                motor.TakeOff();
                return true;
            }
            return false;
        }

        bool Occupied(ulong id, Vector3 feet)
        {
            // Enclose the .35 m tall pigeon capsules, including disabled perched bodies.
            const float separation = .36f;
            foreach (ulong other in order)
            {
                if (other == id) continue;
                if ((birds[other].transform.position - feet).sqrMagnitude <= separation * separation ||
                    match.PerchOf(other) is int slot &&
                    (perches[slot].position - feet).sqrMagnitude <= separation * separation) return true;
            }
            return false;
        }
    }
}
