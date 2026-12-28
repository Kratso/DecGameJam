using System;

namespace HumanosVsPalomas
{
    // Match the two existing owner bits. These additional choices never go on the live wire.
    [Flags]
    internal enum Errands : byte { None = 0, Street = 1, Paper = 2, Post = 4, Bench = 8, Window = 16 }

    /// <summary>
    /// One host shopper. An action number identifies a visit across all five destinations,
    /// independent of the ticket numbers that each queue issues separately.
    /// </summary>
    internal sealed class ErrandCard
    {
        public enum Signal { Begin, Aligned, BackInside, Cancel }
        public enum Visit { Ignored, Active, Interrupted, Finished }

        // First 30 Hz tick at or beyond the letter hide at 76% of PostLetter (1.8 s).
        const int PostTicks = 42;

        Errands current;
        uint lastAction;
        long began, sampled;

        public static Errands Deal(Random random)
        {
            // A partial shuffle gives every unordered triple six equally likely orders.
            Errands assigned = Errands.None;
            var choices = new[] { Errands.Street, Errands.Paper, Errands.Post, Errands.Bench, Errands.Window };
            for (int remaining = choices.Length; remaining > 2; --remaining)
            {
                int index = random.Next(remaining);
                assigned |= choices[index];
                choices[index] = choices[remaining - 1];
            }
            return assigned;
        }

        internal static int Duration(Errands destination) => destination switch
        {
            Errands.Paper => PublicBody.PaperTicks,
            Errands.Post => PostTicks,
            Errands.Bench => 5 * MatchRound.Hz,
            Errands.Window => 4 * MatchRound.Hz,
            Errands.Street => 5 * MatchRound.Hz, // Earliest return. Elapsed time alone is insufficient.
            _ => 0
        };

        // Host observations only. Begin at aligned service (already seated for the bench)
        // or when a street exit is safely out of view. Approach and queue time never count.
        // The outcome describes the visit, even for an unassigned or repeated action.
        public Visit Observe(long tick, uint action, Errands destination, Signal signal)
        {
            int duration = Duration(destination);
            if (duration == 0 || action == 0)
                return Visit.Ignored;

            if (signal == Signal.Begin)
            {
                if (action <= lastAction || current != Errands.None || lastAction != 0 && tick <= sampled)
                    return Visit.Ignored;
                current = destination;
                lastAction = action;
                began = sampled = tick;
                return Visit.Active;
            }

            if (action != lastAction || destination != current || tick < sampled)
                return Visit.Ignored;
            bool trip = current == Errands.Street;
            if (signal != Signal.Cancel && (tick == sampled ||
                signal != (trip ? Signal.BackInside : Signal.Aligned)))
                return Visit.Ignored;

            if (signal == Signal.Cancel || (trip ? tick - began < duration : tick != sampled + 1))
            {
                current = Errands.None;
                sampled = tick;
                return Visit.Interrupted;
            }

            sampled = tick;
            if (tick - began < duration)
                return Visit.Active;

            current = Errands.None;
            return Visit.Finished;
        }
    }
}
