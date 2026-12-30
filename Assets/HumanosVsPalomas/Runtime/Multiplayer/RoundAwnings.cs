using System;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. Stall bits run west to east, north row first.</summary>
    internal sealed class RoundAwnings
    {
        public const int Count = 6;
        public const int Interval = 20 * MatchRound.Hz;
        public const int Notice = 5 * MatchRound.Hz;
        const int Deployed = 4;
        const int Swaps = (MatchRound.PlayTicks - 1) / Interval;

        // A complete pose, including the pair to animate. The opening has no pair.
        // Version zero opens the market. Odd versions warn, even ones exchange.
        internal readonly struct Frame
        {
            public readonly ushort Round;
            public readonly byte Version, Mask;
            public readonly int Retract, Extend;
            public readonly long SwitchAt;

            public Frame(ushort round, byte version, byte mask, int retract, int extend, long switchAt)
            {
                Round = round;
                Version = version;
                Mask = mask;
                Retract = retract;
                Extend = extend;
                SwitchAt = switchAt;
            }

            public bool Warning => (Version & 1) != 0;
            public bool Covers(int stall) => (uint)stall < Count && (Mask & (1 << stall)) != 0;
        }

        readonly MatchRound match;
        readonly int[] order = { 0, 1, 2, 3, 4, 5 };

        public RoundAwnings(MatchRound match, int seed)
        {
            this.match = match;
            var random = new Random(seed);
            for (int i = Count - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }

        /// <summary>The four roofs that greet the players, before the round's clock starts.</summary>
        public Frame Opening
        {
            get
            {
                byte mask = 0;
                for (int i = 0; i < Deployed; ++i)
                    mask |= (byte)(1 << order[i]);
                return new Frame(match.Id, 0, mask, -1, -1, 0);
            }
        }

        // Before sweeping a dive, sample the incoming tick and apply both changes
        // together. Sampling it again after impacts gives the same pose for sight.
        public bool TrySample(long tick, out Frame frame)
        {
            frame = default;
            if ((match.Stage != MatchRound.Phase.Playing && match.Stage != MatchRound.Phase.Countdown) ||
                tick < match.Starts || tick >= match.Deadline || tick < match.Now || tick > match.Now + 1)
                return false;

            int elapsed = (int)(tick - match.Starts);
            int swaps = elapsed / Interval;
            bool warning = swaps < Swaps && elapsed % Interval >= Interval - Notice;
            int pair = warning ? swaps : swaps - 1;
            byte mask = 0;
            for (int i = 0; i < Deployed; ++i)
                mask |= (byte)(1 << order[(swaps + i) % Count]);

            frame = new Frame(match.Id, (byte)(swaps * 2 + (warning ? 1 : 0)), mask,
                pair < 0 ? -1 : order[pair % Count],
                pair < 0 ? -1 : order[(pair + Deployed) % Count],
                pair < 0 ? 0 : match.Starts + (pair + 1) * Interval);
            return true;
        }

        // Exclusive deadline for the rack at this stall. The first roof in the
        // deployed window retracts next. No use can outlast the round itself.
        public long CoveredUntil(int stall)
        {
            if (!TrySample(match.Now, out var current) || !current.Covers(stall)) return 0;
            int swaps = current.Version / 2;
            for (int i = 0; i < Deployed; ++i)
                if (order[(swaps + i) % Count] == stall)
                    return Math.Min(match.Deadline, match.Starts + (swaps + i + 1) * Interval);
            return 0;
        }

        // Create a fresh view for each draw. A repair restores the correct pose
        // without playing a rattle or a mechanical stop a second time.
        internal sealed class View
        {
            public enum Change { Ignored, Restored, Warning, Exchange }

            readonly ushort round;
            bool ready;
            public Frame Current { get; private set; }

            public View(ushort round) => this.round = round;

            public Change Apply(Frame frame, bool repair = false)
            {
                if (frame.Round != round || ready && frame.Version <= Current.Version)
                    return Change.Ignored;
                bool live = ready && !repair && frame.Version == Current.Version + 1;
                Current = frame;
                ready = true;
                if (!live) return Change.Restored;
                return frame.Warning ? Change.Warning : Change.Exchange;
            }
        }
    }
}
