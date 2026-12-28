using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. The caller supplies eye poses and visits after resolving contacts.</summary>
    internal sealed class RoundMarks
    {
        public const int MemoryTicks = 3 * MatchRound.Hz;
        const int InputAge = MatchRound.Hz / 2;

        // A slot belongs to a bird for one draw. Never give the viewer a reference to
        // a moving actor. A hidden marker must stay still even on a fully updated street.
        internal readonly struct Marker
        {
            public readonly byte Slot;
            public readonly Vector3 Point;
            public readonly long Expires;
            public bool Live => Expires == 0;

            public Marker(byte slot, Vector3 point, long expires) =>
                (Slot, Point, Expires) = (slot, point, expires);
        }

        sealed class Bird
        {
            public readonly ulong Owner;
            public Vector3? Eye;
            public ushort Sequence, Visit;
            public Vector3 Point;
            public long Expires;

            public Bird(ulong owner) => Owner = owner;

            public void Follow(ushort visit, Vector3 point)
            {
                Visit = visit;
                Point = point;
                Expires = 0;
            }
        }

        readonly MatchRound match;
        readonly Func<Vector3, Vector3, bool> visible;
        readonly List<Bird> birds = new();
        readonly Dictionary<ushort, Vector3> positions = new();
        long sampled = -1;

        // The authenticated host roster is fixed for the entire draw. Departures end it.
        public RoundMarks(MatchRound match, IEnumerable<ulong> roster, Func<Vector3, Vector3, bool> visible)
        {
            this.match = match;
            this.visible = visible;
            foreach (ulong owner in roster)
                if (match.ForOwner(owner).Bird && Find(owner) == null)
                    birds.Add(new Bird(owner));
            match.Ended += Clear;
        }

        Bird Find(ulong id)
        {
            foreach (var bird in birds)
                if (bird.Owner == id) return bird;
            return null;
        }

        void Clear()
        {
            positions.Clear();
            birds.Clear();
            sampled = -1;
        }

        // Copy the host sample so later changes to the caller's buffers cannot move
        // a hidden mark or grant an option to a bird that had no eye pose this tick.
        public bool Observe(ushort round, long tick, IReadOnlyDictionary<ulong, Vector3> eyes,
            IReadOnlyList<DiveBody> people)
        {
            if (round != match.Id || match.Stage != MatchRound.Phase.Playing ||
                tick != match.Now || tick <= sampled)
                return false;

            positions.Clear();
            for (int i = 0; i < people.Count; ++i)
            {
                var body = people[i];
                if (match.CanHit(body.Visit, body.Player) && float.IsFinite(body.To.sqrMagnitude))
                    positions[body.Visit] = body.To;
            }
            foreach (var bird in birds)
                bird.Eye = eyes.TryGetValue(bird.Owner, out var eye) && float.IsFinite(eye.sqrMagnitude)
                    ? eye : null;

            foreach (var bird in birds)
            {
                if (bird.Visit == 0) continue;
                // A missing tick cannot extend tracking. Count from the first tick
                // without confirmed vision, even if the host caught up in one frame.
                long until = bird.Expires != 0 ? bird.Expires : sampled + 1 + MemoryTicks;
                if (tick >= until || !positions.TryGetValue(bird.Visit, out var feet))
                {
                    bird.Visit = 0;
                    continue;
                }
                if (SeenByAnyBird(feet)) bird.Follow(bird.Visit, feet);
                else bird.Expires = until;
            }
            sampled = tick;
            return true;
        }

        bool SeenByAnyBird(Vector3 feet)
        {
            foreach (var bird in birds)
                if (bird.Eye.HasValue && visible(bird.Eye.Value, feet))
                    return true;
            return false;
        }

        // The host derives sender from the connection. Consume a valid sequence even
        // on a blocked attempt, so a replay cannot succeed when the view changes.
        public bool Select(ushort round, ulong sender, ushort sequence, long inputTick, ushort visit)
        {
            var bird = Find(sender);
            if (bird == null || match.Stage != MatchRound.Phase.Playing || sampled != match.Now ||
                inputTick < match.Starts || inputTick >= match.Deadline ||
                !PlazaAvatar.Fresh(match.Id, round, bird.Sequence, sequence, (int)(sampled - inputTick), InputAge))
                return false;
            bird.Sequence = sequence;
            // Roof recovery forbids movement and attacks but allows observation.
            if (!match.CanTransmit(sender) || !bird.Eye.HasValue ||
                !positions.TryGetValue(visit, out var feet) || !visible(bird.Eye.Value, feet))
                return false;
            bird.Follow(visit, feet);
            return true;
        }

        public void ForViewer(ulong viewer, List<Marker> output)
        {
            output.Clear();
            if (match.Stage != MatchRound.Phase.Playing || sampled != match.Now || Find(viewer) == null)
                return;
            for (byte slot = 0; slot < birds.Count; ++slot)
            {
                var bird = birds[slot];
                if (bird.Visit != 0)
                    output.Add(new Marker(slot, bird.Point, bird.Expires));
            }
        }
    }
}
