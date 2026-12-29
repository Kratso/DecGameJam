using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas.PlayTests
{
    // One host draw. Sample after LiveRound.Step, without advancing PlazaStreet.Targets'
    // previous feet a second time (the dive sweep needs them on the next tick).
    internal sealed class ScoredMarks
    {
        readonly PlazaSession session;
        readonly LiveRound live;
        readonly Dictionary<ulong, Renderer> heads = new();
        readonly Dictionary<ulong, Vector3> eyes = new();
        readonly List<DiveBody> people = new();
        readonly RoundMarks marks;

        public ScoredMarks(PlazaSession session, IReadOnlyDictionary<ulong, PigeonMotor> birds)
        {
            this.session = session;
            live = session.Live;
            var layout = session.Layout;
            var sight = new MarkSight(layout.gameObject.scene.GetPhysicsScene(),
                layout.GetComponentsInChildren<Collider>());
            foreach (var bird in birds)
                heads.Add(bird.Key, bird.Value.transform.Find("Body/Head").GetComponent<Renderer>());
            marks = new RoundMarks(live.Match, birds.Keys, sight.Visible);
        }

        bool Current => session.Manager.IsServer && session.Live == live && session.Street.Ready &&
            session.Street.Round == live.Match.Id && live.Match.ContactsResolved(live.Match.Id, live.Match.Now);

        public bool Observe(IEnumerable<(PublicBody body, Transform transform)> street)
        {
            if (!Current) return false;
            eyes.Clear();
            foreach (var pair in heads)
            {
                var head = pair.Value;
                // Paloma01 has no eye sockets. Follow the animated head's midpoint.
                if (head && head.gameObject.activeInHierarchy)
                    eyes.Add(pair.Key, head.transform.TransformPoint(head.localBounds.center));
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
