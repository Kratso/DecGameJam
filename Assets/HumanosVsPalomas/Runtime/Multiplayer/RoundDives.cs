using System;
using System.Collections.Generic;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    /// <summary>One draw's host simulation. No frame time, steering or client-reported hits.</summary>
    internal sealed class RoundDives
    {
        const float Speed = 18, Range = 40, StepLength = Speed / Hz;

        sealed class Flight
        {
            public Dive Key;
            public Vector3 Centre, Leap, Direction;
            public float Remaining = Range;
        }

        readonly MatchRound round;
        readonly DiveSweep sweep;
        readonly List<Flight> active = new();
        readonly List<Impact> contacts = new();
        readonly Dictionary<ulong, Vector3> centres = new();

        public int ActiveCount => active.Count;

        public RoundDives(MatchRound round, DiveSweep sweep)
        {
            this.round = round;
            this.sweep = sweep;
            round.Ended += Clear;
        }

        void Clear()
        {
            active.Clear();
            contacts.Clear();
            centres.Clear();
        }

        /// <summary>Where the sweep left this bird's feet, through the tick of its impact.</summary>
        public bool Flying(ulong bird, out Vector3 feet)
        {
            bool found = centres.TryGetValue(bird, out var centre);
            feet = centre - Vector3.up * .185f;
            return found;
        }

        // Only aim is input. The host supplies the bird, feet, mode and original perch yaw.
        public Rejection Release(Dive key, PigeonMotor.Mode mode, Vector3 feet, float perchYaw, Vector3 aim)
        {
            var centre = feet + Vector3.up * .185f;
            if ((mode != PigeonMotor.Mode.Fly && mode != PigeonMotor.Mode.Perch) ||
                !float.IsFinite(centre.sqrMagnitude) || !float.IsFinite(perchYaw))
                return round.Release(key, Rejection.InvalidPose);

            // Match PigeonMotor's leap. The 40 m straight part starts beyond the roof edge.
            var leap = mode == PigeonMotor.Mode.Perch
                ? Quaternion.Euler(0, perchYaw, 0) * new Vector3(0, .5f, 1.8f) : Vector3.zero;
            var path = aim - (centre + leap);
            float length = path.magnitude;
            if (!float.IsFinite(length) || length < 1 || path.y > -.17f * length)
                return round.Release(key, Rejection.InvalidAim);
            if (length > Range)
                return round.Release(key, Rejection.OutOfRange);

            var result = round.Release(key, sweep.Cover(centre, leap) <= 1 ? Rejection.Blocked : Rejection.None);
            if (result == Rejection.None)
            {
                active.Add(new Flight { Key = key, Centre = centre, Leap = leap, Direction = path / length });
                centres[key.Bird] = centre;
            }
            return result;
        }

        // Step once per host tick with previous and current feet for the same visits.
        // MatchRound sorts all impacts by attacker before accepting any task completions.
        public void Step(long tick, IReadOnlyList<DiveBody> people, IReadOnlyList<ulong> completed = null)
        {
            if (tick <= round.Now) return;
            contacts.Clear();
            if (round.Stage == Phase.Playing && tick < round.Deadline && active.Count != 0)
            {
                if (tick != round.Now + 1)
                    throw new ArgumentException("Supply every tick of an active dive.", nameof(tick));
                for (int i = active.Count - 1; i >= 0; --i)
                {
                    bool ended = Advance(active[i], people, out var contact);
                    centres[active[i].Key.Bird] = active[i].Centre;
                    if (!ended) continue;
                    contacts.Add(contact);
                    active.RemoveAt(i);
                }
            }
            round.Step(round.Id, tick, contacts, completed);
            foreach (var contact in contacts) centres.Remove(contact.Dive.Bird);
        }

        bool Advance(Flight bird, IReadOnlyList<DiveBody> people, out Impact contact)
        {
            float leap = bird.Leap.magnitude;
            float used = Mathf.Min(leap, StepLength);
            if (used > 0)
            {
                var hop = used == leap ? bird.Leap : bird.Leap * (used / leap);
                if (Travel(bird, hop, 0, used / StepLength, people, out contact)) return true;
                bird.Leap -= hop;
                if (used == StepLength) return false;
            }

            float distance = Mathf.Min(StepLength - used, bird.Remaining);
            if (Travel(bird, bird.Direction * distance, used / StepLength, (used + distance) / StepLength,
                people, out contact))
                return true;
            bird.Remaining -= distance;
            if (bird.Remaining > 0) return false;
            contact = new Impact(bird.Key, Contact.Miss);
            return true;
        }

        bool Travel(Flight bird, Vector3 delta, float begin, float end, IReadOnlyList<DiveBody> people,
            out Impact contact)
        {
            float at = sweep.First(round, bird.Centre, delta, begin, end, people, out var body);
            bird.Centre += delta * Mathf.Min(at, 1);
            contact = default;
            if (at > 1) return false;
            contact = body.Visit == 0 ? new Impact(bird.Key, Contact.Miss) :
                body.Player.HasValue ? new Impact(bird.Key, Contact.Human, body.Player.Value) :
                new Impact(bird.Key, Contact.Neighbour, body.Visit);
            return true;
        }
    }
}
