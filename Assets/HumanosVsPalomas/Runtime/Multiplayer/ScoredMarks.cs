using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// The pigeons' shared marks for one host draw. Sample after LiveRound.Step, without advancing
    /// PlazaStreet.Targets' previous feet a second time: the dive sweep needs them on the next tick.
    /// </summary>
    internal sealed class ScoredMarks
    {
        readonly PlazaSession session;
        readonly LiveRound live;
        readonly Dictionary<ulong, Transform> heads = new();
        readonly Dictionary<ulong, Vector3> eyes = new();
        readonly List<DiveBody> people = new();
        readonly RoundMarks marks;

        public ScoredMarks(PlazaSession session, LiveRound live, IReadOnlyDictionary<ulong, PigeonMotor> birds)
        {
            this.session = session;
            this.live = live;
            var sight = Cover(session.Layout);
            foreach (var bird in birds)
                heads.Add(bird.Key, Head(bird.Value));
            marks = new RoundMarks(live.Match, birds.Keys, sight.Visible);
        }

        /// <summary>The market's fixed cover, alike on every computer.</summary>
        public static MarkSight Cover(MarketLayout layout) => new(layout.gameObject.scene.GetPhysicsScene(),
            layout.GetComponentsInChildren<Collider>());

        public static Transform Head(PigeonMotor bird) => bird.transform.Find("Body/Head");

        // Midpoint of the two painted eyes in Head space (tools/painted_cast/pigeon.py).
        public static Vector3 Eye(Transform head) => head.TransformPoint(0, .0309f, .0298f);

        bool Current => session.Manager.IsServer && session.Live == live && session.Street.Ready &&
            session.Street.Round == live.Match.Id && live.Match.ContactsResolved(live.Match.Id, live.Match.Now);

        public bool Observe(IEnumerable<(PublicBody body, Transform transform)> street)
        {
            if (!Current) return false;
            eyes.Clear();
            foreach (var pair in heads)
            {
                var head = pair.Value;
                if (head && head.gameObject.activeInHierarchy)
                    eyes.Add(pair.Key, Eye(head));
            }
            people.Clear();
            foreach (var (body, actor) in street)
            {
                if (!actor || !actor.gameObject.activeInHierarchy) continue;
                ulong? player = null;
                foreach (var avatar in session.Avatars.Values)
                    if (avatar.Body == actor.gameObject)
                    {
                        player = avatar.Player;
                        break;
                    }
                var feet = actor.position;
                people.Add(new DiveBody(body.Id, body.Generation, player, feet, feet));
            }
            return marks.Observe(live.Match.Id, live.Match.Now, eyes, people);
        }

        public bool Select(ushort draw, ulong sender, ushort sequence, long tick, ushort visit) =>
            Current && marks.Select(draw, sender, sequence, tick, visit);

        public void ForViewer(ulong viewer, List<RoundMarks.Marker> output)
        {
            if (Current) marks.ForViewer(viewer, output);
            else output.Clear();
        }
    }
}
