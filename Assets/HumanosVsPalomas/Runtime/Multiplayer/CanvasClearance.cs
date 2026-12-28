using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. Apply all rigs and sync physics before calling Apply.</summary>
    internal sealed class CanvasClearance
    {
        readonly MatchRound match;
        readonly RoundAwnings.View view;
        readonly BoxCollider[][] panels;
        readonly IReadOnlyList<Transform> perches;
        readonly IReadOnlyDictionary<ulong, PigeonMotor> birds;
        readonly ulong[] order;
        readonly DiveSweep destination;
        readonly DiveSweep[] paths = new DiveSweep[RoundAwnings.Count];
        bool opened;

        // Include all map solids, even initially disabled panels. Each group has two pitched boxes.
        public CanvasClearance(MatchRound match, PhysicsScene scene, IEnumerable<Collider> solids,
            BoxCollider[][] panels, IReadOnlyList<Transform> perches, IReadOnlyDictionary<ulong, PigeonMotor> birds)
        {
            this.match = match;
            view = new RoundAwnings.View(match.Id);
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

        // Prime with the opening pose. Return the number of birds with no safe local exit.
        public int Apply(RoundAwnings.Frame frame)
        {
            var previous = view.Current;
            if (match.Stage != MatchRound.Phase.Playing ||
                view.Apply(frame) == RoundAwnings.View.Change.Ignored) return 0;
            if (!opened)
            {
                opened = true;
                return 0;
            }

            int changed = previous.Mask ^ frame.Mask;
            if (changed == 0) return 0;
            int blocked = 0;
            foreach (ulong id in order)
            {
                var motor = birds[id];
                // The committed sweep owns dives. Roof approaches and penalties retain their slots.
                if (motor.Current != PigeonMotor.Mode.Ground && motor.Current != PigeonMotor.Mode.Fly ||
                    match.PerchOf(id).HasValue) continue;
                var body = motor.GetComponent<CharacterController>();
                var centre = motor.transform.position + body.center;
                for (int stall = 0; stall < panels.Length; ++stall)
                {
                    if ((changed & (1 << stall)) == 0) continue;
                    var panel = panels[stall].FirstOrDefault(box => Touches(box, centre, body));
                    if (!panel) continue;
                    bool below = Vector3.Dot(centre - panel.transform.TransformPoint(panel.center),
                        panel.transform.up) < 0;
                    if (!Escape(id, body, paths[stall], below ? Vector3.down : Vector3.up)) ++blocked;
                    break;
                }
            }
            return blocked;
        }

        // Disabled boxes have empty bounds. Project the upright capsule axis into panel
        // space and allow the controller skin at the contact supporting a resting bird.
        static bool Touches(BoxCollider box, Vector3 centre, CharacterController body)
        {
            var t = box.transform;
            var p = Vector3.Scale(t.InverseTransformPoint(centre) - box.center, t.lossyScale);
            var half = Vector3.Scale(box.size, t.lossyScale) * .5f;
            var axis = t.InverseTransformDirection(Vector3.up) * (body.height * .5f - body.radius);
            for (int i = 0; i < 3; ++i)
                p[i] = Mathf.Max(0, Mathf.Abs(p[i]) - Mathf.Abs(half[i]) - Mathf.Abs(axis[i]));
            float reach = body.radius + body.skinWidth;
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
