using System;
using System.Collections.Generic;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. Only tests and the detached player supply rack observations.</summary>
    internal sealed class RoundDisguises
    {
        public const int Duration = 3 * MatchRound.Hz;
        public enum Result { Ignored, Busy, Spent, OutOfReach, Uncovered, TooLate, NoMatch, Started, Interrupted, Changed }

        // Host observations, never client claims. Stall is -1 unless the visitor is
        // in reach, unobstructed and free of other interactions. Fit names a group
        // of interchangeable garments. Clothes are the pair on entry to the street.
        internal readonly struct Shopper
        {
            public readonly ushort Visit;
            public readonly ulong? Player;
            public readonly byte Fit;
            public readonly (byte Hat, byte Jacket) Clothes;
            public readonly int Stall;
            public readonly bool Moving;
            // The only other pair this body can wear now, or null for any pair of the same fit.
            public readonly (byte Hat, byte Jacket)? Spare;

            public Shopper(ushort visit, ulong? player, byte fit, (byte Hat, byte Jacket) clothes,
                int stall = -1, bool moving = false, (byte Hat, byte Jacket)? spare = null)
            {
                Spare = spare;
                Visit = visit;
                Player = player;
                Fit = fit;
                Clothes = clothes;
                Stall = stall;
                Moving = moving;
            }
        }

        sealed class Account
        {
            public uint LastAction;
            public byte Used;
            public Result Outcome;
        }

        sealed class Attempt
        {
            public Account Account;
            public Shopper Shopper;
            public (byte Hat, byte Jacket) Target;
            public long Finish;
        }

        readonly MatchRound match;
        readonly Func<int, long> coveredUntil;
        readonly Dictionary<ushort, Shopper> present = new();
        readonly Dictionary<ushort, DisguisePose> poses = new();
        // Human history survives a street return. Neighbours have only a visit.
        readonly Dictionary<(ulong? Player, ushort Visit), Account> accounts = new();
        readonly Attempt[] racks = new Attempt[3];
        long observed = -1;

        public RoundDisguises(MatchRound match, Func<int, long> coveredUntil)
        {
            this.match = match;
            this.coveredUntil = coveredUntil;
            match.Ended += Clear;
        }

        void Clear()
        {
            Array.Clear(racks, 0, racks.Length);
            present.Clear();
            poses.Clear();
            accounts.Clear();
            observed = -1;
        }

        // Both answers stay private to the authenticated owner. Bits 0, 1 and 2
        // represent northwest, northeast and south-central in that order.
        public byte UsedBy(ulong owner) =>
            accounts.TryGetValue((owner, 0), out var account) ? account.Used : (byte)0;

        public Result OutcomeFor(ulong owner) =>
            accounts.TryGetValue((owner, 0), out var account) ? account.Outcome : Result.Ignored;

        public bool TryPose(ushort visit, out DisguisePose pose)
        {
            pose = default;
            return observed == match.Now && present.ContainsKey(visit) && poses.TryGetValue(visit, out pose);
        }

        // Resolve all hits first, then sample the whole street once per tick.
        // Check a reserved outfit against every remaining compatible neighbour,
        // so a departing donor can be replaced by another wearing the same pair.
        public bool Observe(ushort round, long tick, IReadOnlyList<Shopper> street)
        {
            if (!match.ContactsResolved(round, tick) || tick <= observed) return false;
            present.Clear();
            for (int i = 0; i < street.Count; ++i)
            {
                var person = street[i];
                if (!match.CanHit(person.Visit, person.Player)) continue;
                present.Add(person.Visit, person);
                if (!poses.ContainsKey(person.Visit))
                    poses.Add(person.Visit, new DisguisePose(round, person.Visit, 0, tick, -1, person.Clothes));
            }
            bool continuous = tick == observed + 1;
            observed = tick;
            // All three decisions use the same post-impact, pre-change wardrobe.
            // A neighbour finishing at another rack cannot bias the result by slot.
            foreach (var attempt in racks)
                if (attempt != null)
                    attempt.Account.Outcome = Check(attempt, continuous);
            for (int i = 0; i < racks.Length; ++i)
            {
                var attempt = racks[i];
                if (attempt == null) continue;
                var outcome = attempt.Account.Outcome;
                if (outcome == Result.Started) continue;
                var visit = attempt.Shopper.Visit;
                var pose = poses[visit];
                bool success = outcome == Result.Changed;
                if (success && attempt.Shopper.Player.HasValue)
                    attempt.Account.Used |= (byte)(1 << i);
                poses[visit] = new DisguisePose(round, visit, pose.Version + 1, tick, -1,
                    success ? attempt.Target : pose.Clothes);
                racks[i] = null;
            }
            return true;
        }

        Result Check(Attempt attempt, bool continuous)
        {
            var initial = attempt.Shopper;
            if (!continuous || !present.TryGetValue(initial.Visit, out var current) ||
                current.Player != initial.Player || current.Fit != initial.Fit)
                return Result.Interrupted;
            if (current.Moving || current.Stall != initial.Stall) return Result.OutOfReach;
            if (coveredUntil(current.Stall) <= attempt.Finish) return Result.Uncovered;
            if (!FindOutfit(current, attempt.Target, out _)) return Result.NoMatch;
            return observed == attempt.Finish ? Result.Changed : Result.Started;
        }

        // Stable visit order breaks ties without depending on dictionary ordering.
        // A player can never supply an outfit, even when dressed like a neighbour.
        bool FindOutfit(Shopper person, (byte Hat, byte Jacket)? wanted, out (byte Hat, byte Jacket) pair)
        {
            pair = default;
            ushort best = 0;
            foreach (var other in present.Values)
            {
                if (other.Player.HasValue || other.Visit == person.Visit || other.Fit != person.Fit ||
                    best != 0 && other.Visit >= best) continue;
                var clothes = poses[other.Visit].Clothes;
                if (clothes == poses[person.Visit].Clothes || wanted.HasValue && clothes != wanted.Value) continue;
                pair = clothes;
                best = other.Visit;
            }
            return best != 0;
        }

        // The host derives player and visit from the connection, or uses null for
        // its own NPC. Consume each action once, including unsuccessful attempts.
        public Result Begin(ushort round, long tick, ulong? player, ushort visit, uint action, int stall)
        {
            if (observed != tick || !match.ContactsResolved(round, tick) ||
                !present.TryGetValue(visit, out var person) || person.Player != player)
                return Result.Ignored;
            var key = (player, player.HasValue ? (ushort)0 : visit);
            if (!accounts.TryGetValue(key, out var account))
                accounts.Add(key, account = new Account());
            if (action <= account.LastAction) return Result.Ignored;
            account.LastAction = action;
            if (player.HasValue && !match.CanTransmit(player.Value)) return Result.Ignored;
            if ((stall != 0 && stall != 2 && stall != 4) || person.Stall != stall || person.Moving)
                return Result.OutOfReach;
            var answer = Judge(person, account, stall, out var target);
            if (answer != Result.Started) return answer;

            racks[stall / 2] = new Attempt
            {
                Account = account, Shopper = person, Target = target, Finish = tick + Duration
            };
            var pose = poses[visit];
            poses[visit] = new DisguisePose(round, visit, pose.Version + 1, tick, stall, pose.Clothes);
            return account.Outcome = Result.Started;
        }

        // The same answer for a player who still has to walk up to the rack. Changes nothing.
        public Result Preview(ulong player, ushort visit, int stall)
        {
            if (observed != match.Now || !present.TryGetValue(visit, out var person) || person.Player != player ||
                stall != 0 && stall != 2 && stall != 4)
                return Result.Ignored;
            accounts.TryGetValue((player, 0), out var account);
            return Judge(person, account, stall, out _);
        }

        Result Judge(Shopper person, Account account, int stall, out (byte Hat, byte Jacket) target)
        {
            target = default;
            int index = stall / 2;
            if (account != null && (account.Used & (1 << index)) != 0) return Result.Spent;
            if (racks[index] != null || account?.Outcome == Result.Started) return Result.Busy;
            long until = coveredUntil(stall);
            if (until <= observed) return Result.Uncovered;
            long finish = observed + Duration;
            if (finish >= until || finish >= match.Deadline) return Result.TooLate;
            return FindOutfit(person, person.Spare, out target) ? Result.Started : Result.NoMatch;
        }
    }
}
