using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// The guest's copy of the street. It has no plans, queues or random choices. It plays the host's ticks back
    /// in order, a fixed moment late. Duplicates and packets for a former visitor change nothing.
    /// </summary>
    internal sealed class StreetView
    {
        const float Step = 1f / PlazaSession.TickRate;
        const int History = 16;

        enum Cue { Show, Change, Hide }

        sealed class Person
        {
            public PublicBody Body;
            public readonly PublicBody[] Moves = new PublicBody[History];
            public readonly int[] Ticks = new int[History];
            public int Newest = -1, Mismatches;
            public GameObject Actor;
            public Animator Animator;
            public ErrandProps Props;
            public float Busy;
            public bool Shown;
        }

        readonly Dictionary<byte, Person> people = new();
        readonly Queue<(int tick, Cue cue, Person person, PublicBody body)> cues = new();
        Transform group;
        double clock, arrived;
        int latest;
        bool started;

        public bool Open { get; private set; }
        public ushort Round { get; private set; }
        public int Count
        {
            get
            {
                int count = 0;
                foreach (var person in people.Values)
                    if (person.Shown) ++count;
                return count;
            }
        }

        public Transform Find(byte id, byte generation) =>
            people.TryGetValue(id, out var person) && person.Shown && person.Body.Generation == generation
                ? person.Actor.transform : null;

        public List<(PublicBody, Transform)> Bodies()
        {
            var list = new List<(PublicBody, Transform)>();
            foreach (var person in people.Values)
                if (person.Shown)
                    list.Add((person.Body, person.Actor.transform));
            list.Sort((a, b) => a.Item1.Id.CompareTo(b.Item1.Id));
            return list;
        }

        /// <summary>Accepts a newer round and drops everything from the last one.</summary>
        public bool Start(ushort round, int tick, double now)
        {
            if (Round != 0 && unchecked((short)(round - Round)) <= 0)
                return false;
            Empty();
            Round = round;
            Open = true;
            latest = tick;
            arrived = now;
            return true;
        }

        void Empty()
        {
            foreach (var person in people.Values)
                if (person.Actor)
                    UnityEngine.Object.Destroy(person.Actor);
            people.Clear();
            cues.Clear();
            if (group)
                UnityEngine.Object.Destroy(group.gameObject);
            group = null;
            started = Open = false;
        }

        /// <summary>Ends the round. Its number stays, so that late packets cannot open it again.</summary>
        public void Clear() => Empty();

        public void Forget()
        {
            Empty();
            Round = 0;
        }

        public void Show(int tick, PublicBody body)
        {
            if (people.TryGetValue(body.Id, out var old))
            {
                if (old.Body.Generation == body.Generation)
                    return;
                Remove(old);
            }
            var person = new Person { Body = body };
            people.Add(body.Id, person);
            Record(person, tick, body);
            cues.Enqueue((tick, Cue.Show, person, body));
        }

        public void Change(int tick, PublicBody body)
        {
            if (Current(body, out var person))
                cues.Enqueue((tick, Cue.Change, person, body));
        }

        public void Hide(int tick, byte id, byte generation)
        {
            if (Current(new PublicBody { Id = id, Generation = generation }, out var person))
                cues.Enqueue((tick, Cue.Hide, person, default));
        }

        /// <summary>Returns false for a motion packet that a newer one has overtaken.</summary>
        public bool Advance(int tick, double now)
        {
            if (tick <= latest)
                return false;
            latest = tick;
            arrived = now;
            return true;
        }

        public void Move(int tick, PublicBody body)
        {
            if (Current(body, out var person))
                Record(person, tick, body);
        }

        bool Current(in PublicBody body, out Person person) =>
            people.TryGetValue(body.Id, out person) && person.Body.Generation == body.Generation;

        static void Record(Person person, int tick, in PublicBody body)
        {
            person.Newest = (person.Newest + 1) % History;
            person.Moves[person.Newest] = body;
            person.Ticks[person.Newest] = tick;
        }

        // Poses arrive reliably. This only catches an animator that has ended up somewhere else, for example
        // after a stall. Two samples a second apart rule out the display delay and ordinary transitions.
        public void Repair(int tick, PublicBody body)
        {
            if (!Current(body, out var person) || !person.Shown)
                return;
            var animator = person.Animator;
            bool same = animator.GetCurrentAnimatorStateInfo(0).fullPathHash == body.Clip ||
                animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == body.Clip;
            person.Mismatches = same ? 0 : person.Mismatches + 1;
            if (person.Mismatches < 2 || body.ClipTime > .85f)
                return;
            person.Mismatches = 0;
            animator.CrossFade(body.Clip, .1f, 0, body.ClipTime);
        }

        public void Tick(double now, float dt, PlazaCrowd crowd)
        {
            if (!Open || !crowd)
                return;
            double target = latest * (double)Step + (now - arrived) - PlazaStreet.Delay;
            if (!started || Math.Abs(target - clock) > .5)
                clock = target;
            else
                // Lean towards the host's time without ever running backwards.
                clock += Math.Max(0, dt + (target - clock) * Math.Min(1, dt * 3));

            // Show the opening street at once.
            while (cues.Count > 0 && (!started || cues.Peek().tick * (double)Step <= clock))
            {
                var (_, cue, person, body) = cues.Dequeue();
                if (!people.TryGetValue(person.Body.Id, out var current) || current != person)
                    continue;
                switch (cue)
                {
                    case Cue.Show: Appear(person, body, crowd); break;
                    case Cue.Change: Apply(person, body, false); break;
                    case Cue.Hide: Remove(person); break;
                }
            }
            started = true;
            foreach (var person in people.Values)
                if (person.Shown)
                    Place(person, dt);
        }

        void Appear(Person person, in PublicBody body, PlazaCrowd crowd)
        {
            if (!group)
                group = new GameObject("Street").transform;
            person.Actor = UnityEngine.Object.Instantiate(crowd.Cast[body.Look % crowd.Cast.Count],
                Ground(body.Position), Quaternion.Euler(0, body.Yaw, 0), group);
            person.Actor.name = $"Pedestrian {body.Id}";
            person.Actor.layer = 2;
            person.Animator = person.Actor.GetComponent<Animator>();
            person.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            person.Shown = true;
            if (body.Clip != 0)
                person.Animator.Play(body.Clip, 0, body.ClipTime);
            Apply(person, body, true);
        }

        static void Apply(Person person, in PublicBody body, bool first)
        {
            var animator = person.Animator;
            animator.SetBool(Walker.Waiting, (body.Hold & PublicBody.Pose.Waiting) != 0);
            animator.SetBool(Walker.Reading, (body.Hold & PublicBody.Pose.Reading) != 0);
            animator.SetBool(Walker.Sitting, (body.Hold & PublicBody.Pose.Sitting) != 0);
            // A new arrival joins its clip part of the way through. Never replay the gesture from the start.
            if (!first && body.Gestures != person.Body.Gestures)
            {
                if (body.Gesture < Walker.Triggers.Length)
                    animator.SetTrigger(Walker.Triggers[body.Gesture]);
                else if (body.Gesture == Walker.Stop)
                {
                    foreach (int trigger in Walker.Triggers)
                        animator.ResetTrigger(trigger);
                    animator.CrossFade(Walker.GroundPath, .15f, 0, 0);
                }
            }
            if (body.Gestures != person.Body.Gestures || first && body.Gestures != 0)
                person.Busy = 8;
            person.Body = body;
        }

        void Place(Person person, float dt)
        {
            // Walk back to the two samples around this moment. Hold the last one through a gap.
            int next = person.Newest, last = next;
            for (int i = 1; i < History; ++i)
            {
                int k = (person.Newest - i + History) % History;
                if (person.Moves[k].Id == 0 || person.Ticks[k] > person.Ticks[last])
                    break;
                if (person.Ticks[last] * (double)Step <= clock)
                    break;
                next = last;
                last = k;
            }
            ref var a = ref person.Moves[last];
            ref var b = ref person.Moves[next];
            int span = person.Ticks[next] - person.Ticks[last];
            float t = span <= 0 ? 0 : Mathf.Clamp01((float)(clock / Step - person.Ticks[last]) / span);
            var position = Vector3.Lerp(a.Position, b.Position, t);

            var body = person.Actor.transform;
            var step = position - body.position;
            step.y = 0;
            // The host drives its animators with the distance covered too.
            if (dt > 0)
                Walker.Stride(person.Animator, step.magnitude / dt, dt);
            body.SetPositionAndRotation(step.sqrMagnitude > 0 ? Ground(position) : body.position,
                Quaternion.Euler(0, Mathf.LerpAngle(a.Yaw, b.Yaw, t), 0));

            person.Busy -= dt;
            person.Animator.cullingMode = person.Busy > 0 || (person.Body.Hold & ~PublicBody.Pose.Waiting) != 0
                ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
        }

        static Vector3 Ground(Vector3 p)
        {
            p.y = 0;
            return p + Vector3.up * PlazaPaths.Height(p);
        }

        void Remove(Person person)
        {
            people.Remove(person.Body.Id);
            if (!person.Actor)
                return;
            person.Actor.SetActive(false);
            UnityEngine.Object.Destroy(person.Actor);
        }

        /// <summary>Puts papers and letters in the hands after the animators have run.</summary>
        public void Pose()
        {
            foreach (var person in people.Values)
                if (person.Shown && (person.Props != null || person.Busy > 0 || person.Body.Hold != 0))
                    (person.Props ??= new ErrandProps(person.Animator)).Pose((person.Body.Hold & PublicBody.Pose.Carrying) != 0);
        }
    }
}
