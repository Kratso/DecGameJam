using System;
using System.Collections.Generic;
using HumanosVsPalomas.MarketMotion;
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
        // A lossy full record can overtake a reliable action that is being retransmitted.
        // Give that action its turn before marking the recovered state as already applied.
        const double RepairGrace = .4;

        enum Cue { Show, Change, Hide, Impact }

        sealed class Person
        {
            public PublicBody Body;
            public readonly PublicBody[] Moves = new PublicBody[History];
            public readonly int[] Ticks = new int[History];
            public int Newest = -1, Mismatches;
            public GameObject Actor;
            public Animator Animator;
            public MarketOutfit Outfit;
            public ErrandProps Props;
            public float Busy;
            public bool Shown, Departing;
            public int LastEvent, Applied, RepairTick;
            public PublicBody Recovery;
        }

        readonly Dictionary<byte, Person> people = new();
        // Keep the last visit even after removal. A delayed Show cannot resurrect a visitor.
        readonly byte[] generations = new byte[256];
        readonly int[] arrivals = new int[256];
        readonly byte?[] removedLooks = new byte?[256];
        readonly Queue<(int tick, Cue cue, Person person, PublicBody body)> cues = new();
        readonly Queue<(int tick, PublicMark[] marks)> sightings = new();
        PublicMark[] marks = Array.Empty<PublicMark>();
        int marked, markedLatest;
        readonly Queue<(int tick, RoundAwnings.Frame frame)> covers = new();
        Transform group;
        double clock, arrived;
        int latest;
        bool started, receivedMotion;

        public bool Open { get; private set; }
        public ushort Round { get; private set; }
        public int MotionGaps { get; private set; }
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
            if (round == 0 || Round != 0 && unchecked((short)(round - Round)) <= 0)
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
            Array.Clear(generations, 0, generations.Length);
            Array.Clear(arrivals, 0, arrivals.Length);
            Array.Clear(removedLooks, 0, removedLooks.Length);
            cues.Clear();
            sightings.Clear();
            covers.Clear();
            Cover = default;
            marks = Array.Empty<PublicMark>();
            marked = markedLatest = 0;
            if (group)
            {
                group.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(group.gameObject);
            }
            group = null;
            receivedMotion = started = Open = false;
            MotionGaps = 0;
        }

        /// <summary>Ends the round. Its number stays, so that late packets cannot open it again.</summary>
        public void Clear() => Empty();

        public void Forget()
        {
            Empty();
            Round = 0;
        }

        public bool Show(int tick, PublicBody body)
        {
            byte last = generations[body.Id];
            if (!Open || body.Id == 0 || body.Generation == 0 || last != 0 &&
                (unchecked((sbyte)(body.Generation - last)) <= 0 || tick <= arrivals[body.Id]))
                return false;
            if (people.TryGetValue(body.Id, out var old))
            {
                if (tick <= old.LastEvent)
                    return false;
                Remove(old);
            }
            generations[body.Id] = body.Generation;
            removedLooks[body.Id] = null;
            arrivals[body.Id] = tick;
            var person = new Person { Body = body, LastEvent = tick, Applied = tick };
            people.Add(body.Id, person);
            Record(person, tick, body);
            cues.Enqueue((tick, Cue.Show, person, body));
            return true;
        }

        public bool Change(int tick, PublicBody body)
        {
            if (body.Gesture == ImpactMotion.Cue)
            {
                // A reliable Hide authorises exactly one matching, same-tick reaction.
                // Keep this check even when the Hide has already been displayed.
                if (!Open || removedLooks[body.Id] != body.Look || generations[body.Id] != body.Generation ||
                    arrivals[body.Id] != tick || body.ActionTick != tick) return false;
                removedLooks[body.Id] = null;
                cues.Enqueue((tick, Cue.Impact, null, body));
                return true;
            }
            if (!Current(body, out var person) || tick <= person.LastEvent || body.Look != person.Body.Look)
                return false;
            person.LastEvent = tick;
            cues.Enqueue((tick, Cue.Change, person, body));
            return true;
        }

        public bool Hide(int tick, byte id, byte generation)
        {
            if (!Current(new PublicBody { Id = id, Generation = generation }, out var person) ||
                tick <= person.LastEvent)
                return false;
            person.Departing = true;
            removedLooks[id] = person.Body.Look;
            arrivals[id] = person.LastEvent = tick;
            cues.Enqueue((tick, Cue.Hide, person, default));
            return true;
        }

        /// <summary>Returns false for a motion packet that a newer one has overtaken.</summary>
        public bool Advance(int tick, double now)
        {
            if (!Open || tick <= latest)
                return false;
            if (receivedMotion)
                MotionGaps += tick - latest - 1;
            receivedMotion = true;
            latest = tick;
            arrived = now;
            return true;
        }

        /// <summary>The pigeons' marks at a host tick. They appear along with the street of that tick.</summary>
        public void Mark(int tick, PublicMark[] list)
        {
            if (!Open || tick <= markedLatest)
                return;
            markedLatest = tick;
            sightings.Enqueue((tick, list));
        }

        /// <summary>The awnings to show now, in step with the people under them. An empty mask before the first.</summary>
        public RoundAwnings.Frame Cover { get; private set; }
        public double HostTick => clock / Step;

        public void Shelter(int tick, RoundAwnings.Frame frame)
        {
            if (Open)
                covers.Enqueue((tick, frame));
        }

        public void Marks(List<PublicMark> output)
        {
            output.Clear();
            // A last-seen spot runs out here too if the host's packets stop arriving.
            int waited = Math.Max(0, (int)(clock / Step) - marked);
            foreach (var mark in marks)
            {
                if (!mark.Live && mark.Left <= waited) continue;
                var shown = mark;
                shown.Point = PedestrianVisual.Ground(mark.Point);
                if (!mark.Live) shown.Left = (byte)(mark.Left - waited);
                output.Add(shown);
            }
        }

        public void Move(int tick, PublicBody body)
        {
            if (Current(body, out var person) && tick > person.Ticks[person.Newest])
                Record(person, tick, body);
        }

        bool Current(in PublicBody body, out Person person) =>
            people.TryGetValue(body.Id, out person) && !person.Departing && person.Body.Generation == body.Generation;

        static void Record(Person person, int tick, in PublicBody body)
        {
            person.Newest = (person.Newest + 1) % History;
            person.Moves[person.Newest] = body;
            person.Ticks[person.Newest] = tick;
        }

        // Let reliable changes arrive during the display delay. A full record can restore a missed
        // held pose or prop, but cannot emit a gesture or update another generation.
        public void Repair(int tick, PublicBody body)
        {
            if (!Current(body, out var person) || !person.Shown || body.Look != person.Body.Look ||
                tick <= person.LastEvent || tick <= person.Applied)
                return;
            if (!body.SamePose(person.Body) && person.RepairTick == 0)
            {
                person.RepairTick = tick;
                person.Recovery = body;
            }
            // Two samples rule out ordinary clip transitions.
            if (body.Clip == 0)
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
                var (tick, cue, person, body) = cues.Dequeue();
                if (cue == Cue.Impact)
                {
                    if (generations[body.Id] == body.Generation && group)
                        ImpactMotion.Play(body, crowd, group, (float)(clock - tick * (double)Step));
                    continue;
                }
                if (!people.TryGetValue(person.Body.Id, out var current) || current != person)
                    continue;
                switch (cue)
                {
                    case Cue.Show: Appear(person, body, crowd); break;
                    case Cue.Change:
                        if (tick > person.Applied)
                        {
                            Apply(person, body, false);
                            person.Applied = tick;
                        }
                        break;
                    case Cue.Hide: Remove(person); break;
                }
            }
            while (sightings.Count > 0 && (!started || sightings.Peek().tick * (double)Step <= clock))
                (marked, marks) = sightings.Dequeue();
            while (covers.Count > 0 && (!started || covers.Peek().tick * (double)Step <= clock))
                Cover = covers.Dequeue().frame;
            started = true;
            foreach (var person in people.Values)
                if (person.Shown)
                {
                    if (person.RepairTick != 0 && person.RepairTick * (double)Step + RepairGrace <= clock)
                    {
                        if (person.RepairTick > person.LastEvent && !person.Departing &&
                            !person.Recovery.SamePose(person.Body))
                        {
                            Apply(person, person.Recovery, true);
                            person.Applied = person.RepairTick;
                        }
                        person.RepairTick = 0;
                    }
                    Place(person, dt);
                }
        }

        void Appear(Person person, in PublicBody body, PlazaCrowd crowd)
        {
            if (!group)
                group = new GameObject("Street").transform;
            person.Animator = PedestrianVisual.Create(crowd.Cast[body.Look % crowd.Cast.Count],
                body.Position, Quaternion.Euler(0, body.Yaw, 0), group);
            person.Actor = person.Animator.gameObject;
            person.Outfit = person.Actor.GetComponent<MarketOutfit>();
            person.Actor.name = $"Pedestrian {body.Id}";
            person.Shown = true;
            if (body.Clip != 0)
                person.Animator.Play(body.Clip, 0, body.ClipTime);
            Apply(person, body, true);
        }

        // When the reliable action arrives late, preserve the host contact frame.
        // Simply firing a fresh trigger could hand over a second paper after the sale.
        void StartGesture(Animator animator, in PublicBody body)
        {
            float late = body.ActionTick > 0 ? (float)(clock - body.ActionTick * (double)Step) : 0;
            int trigger = Walker.Triggers[body.Gesture];
            if (late <= .085f)
            {
                animator.SetTrigger(trigger);
                return;
            }
            var (path, seconds) = (Errand)body.Gesture switch
            {
                (Errand)Walker.Fitting => ("Base Layer.Market.ChangeOutfit", 3f),
                Errand.Paper => ("Base Layer.Market.BuyPaper", 2.1f),
                Errand.Post => ("Base Layer.Market.PostLetter", 1.8f),
                Errand.Bench => ("Base Layer.Bench.Feed", 5f),
                _ => ("Base Layer.Market.WindowShop", 4f)
            };
            animator.ResetTrigger(trigger);
            if (late < seconds - .065f)
                animator.CrossFadeInFixedTime(Animator.StringToHash(path), .065f, 0, late);
        }

        void Apply(Person person, in PublicBody body, bool first)
        {
            var animator = person.Animator;
            // The clothes come only with the host's result, never at the end of a clip.
            if (person.Outfit)
                person.Outfit.Confirm((body.Hold & PublicBody.Pose.Spare) != 0);
            animator.SetBool(Walker.Waiting, (body.Hold & PublicBody.Pose.Waiting) != 0);
            animator.SetBool(Walker.Reading, (body.Hold & PublicBody.Pose.Reading) != 0);
            animator.SetBool(Walker.Sitting, (body.Hold & PublicBody.Pose.Sitting) != 0);
            // A new arrival joins its clip part of the way through. Never replay the gesture from the start.
            if (!first && body.Gestures != person.Body.Gestures)
            {
                if (body.Gesture < Walker.Triggers.Length)
                    StartGesture(animator, body);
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
                PedestrianVisual.Stride(person.Animator, step / dt, dt);
            float yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
            body.SetPositionAndRotation(step.sqrMagnitude > 0 ? PedestrianVisual.Ground(position) : body.position,
                Quaternion.Euler(0, yaw, 0));
            person.Body.Position = position;
            person.Body.Yaw = yaw;

            person.Busy -= dt;
            person.Animator.cullingMode = person.Busy > 0 || (person.Body.Hold & ~(PublicBody.Pose.Waiting | PublicBody.Pose.Spare)) != 0
                ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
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
                if (person.Shown && (person.Props != null || person.Busy > 0 || (person.Body.Hold & ~PublicBody.Pose.Spare) != 0))
                    (person.Props ??= new ErrandProps(person.Animator)).Pose((person.Body.Hold & PublicBody.Pose.Carrying) != 0);
        }
    }
}
