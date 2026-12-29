using System;
using System.Collections.Generic;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. No Unity frame time, network callbacks or public player mapping.</summary>
    internal sealed class MatchRound
    {
        public const int Hz = (int)PlazaSession.TickRate;
        public const int LoadTicks = 20 * Hz, CountdownTicks = 3 * Hz, PlayTicks = 180 * Hz;

        public enum Phase { Loading, Countdown, Playing, Finished, Aborted }
        public enum Stop { None, LoadTimeout, Departure, Cancelled }
        public enum Result { None, LastHumanDown, MistakeLimit, LivingFinisher, Draw }
        public enum Rejection
        {
            None, WrongRound, NotPlaying, NotBird, Menu, Stale, Diving, Recovering,
            InvalidPose, InvalidAim, OutOfRange, Blocked
        }
        public enum Contact { None, Miss, Human, Neighbour }

        // Derive Bird from the sender. A contact comes only from the host's sweep.
        internal readonly struct Dive
        {
            public readonly ushort Round, Sequence;
            public readonly ulong Bird;

            public Dive(ushort round, ulong bird, ushort sequence) =>
                (Round, Bird, Sequence) = (round, bird, sequence);
        }

        internal readonly struct Impact
        {
            public readonly Dive Dive;
            public readonly Contact Kind;
            // Host-only client ID for humans. Pack a neighbour's generation above its street ID.
            public readonly ulong Target;

            public Impact(Dive dive, Contact kind, ulong target = 0) =>
                (Dive, Kind, Target) = (dive, kind, target);
        }

        // Send only to this seat's owner. No target identities or other players' task state.
        internal struct Recap
        {
            public bool Bird, Eliminated;
            public Errands Assigned, Done;
            public bool Paper => (Done & Errands.Paper) != 0;
            public bool Complete => Assigned != Errands.None && Assigned == Done;
            public int Hits, Mistakes, Misses;
            public ushort LastImpact;
            public Contact LastContact;
            public long AttackAt;
        }

        sealed class Seat
        {
            public Recap Own;
            public ErrandCard Card;
            public int? Perch;
            public bool Loaded, Menu, Diving;
            public ushort Sequence, InFlight;
        }

        readonly Dictionary<ulong, Seat> seats = new();
        readonly HashSet<ulong> fallenNeighbours = new();
        readonly ulong[] birds;
        int waiting;
        bool dealt;
        long? contactsThrough;

        public ushort Id { get; }
        public int? Limit { get; }
        public int Mistakes { get; private set; }
        public int Survivors { get; private set; }
        public Phase Stage { get; private set; }
        public Result Outcome { get; private set; }
        public Stop AbortedBy { get; private set; }
        public long Now { get; private set; }
        public long LoadUntil { get; }
        public long Starts { get; private set; }
        public long Deadline => Starts + PlayTicks;

        // Host only. Process the actual outcome (including a duplicate reduced to a miss)
        // before any same-tick task credit. Never forward the private target to a guest.
        public event Action<Impact> ImpactResolved;
        // Runs once, after any final impact. End a draw even if the host never ticks it again.
        public event Action Ended;

        internal MatchRound(ushort id, long tick, ulong[] shuffled, int pigeons, int? limit)
        {
            Id = id;
            Limit = limit;
            Now = tick;
            LoadUntil = tick + LoadTicks;
            waiting = shuffled.Length;
            Survivors = waiting - pigeons;
            // PlazaRoom spawns birds in draw order. Only impact resolution sorts by client.
            for (int i = 0; i < waiting; ++i)
                seats.Add(shuffled[i], new Seat
                {
                    Own = new Recap { Bird = i < pigeons, Assigned = i < pigeons ? Errands.None : Errands.Paper },
                    Perch = i < pigeons ? i : null
                });
            birds = new ulong[pigeons];
            Array.Copy(shuffled, birds, pigeons);
            Array.Sort(birds);
        }

        public Recap ForOwner(ulong client) => seats[client].Own;

        internal bool HasCard(ulong client) =>
            seats.TryGetValue(client, out var seat) && seat.Card != null;

        // Once, before anyone acknowledges the draw. Without a card a human only needs the paper.
        internal bool DealErrands(Random privateRandom)
        {
            if (privateRandom == null || Stage != Phase.Loading || waiting != seats.Count || dealt)
                return false;
            foreach (var seat in seats.Values)
                if (!seat.Own.Bird)
                {
                    seat.Card = new ErrandCard();
                    seat.Own.Assigned = ErrandCard.Deal(privateRandom);
                }
            dealt = true;
            return true;
        }

        public bool Loaded(ushort round, ulong client, long tick)
        {
            if (round != Id || Stage != Phase.Loading || tick < Now ||
                !seats.TryGetValue(client, out var seat) || seat.Loaded)
                return false;
            Step(round, tick);
            if (Stage != Phase.Loading)
                return false;
            seat.Loaded = true;
            if (--waiting == 0)
            {
                Starts = tick + CountdownTicks;
                Stage = Phase.Countdown;
            }
            return true;
        }

        internal void Abort(Stop reason)
        {
            if (Stage == Phase.Finished || Stage == Phase.Aborted)
                return;
            Stage = Phase.Aborted;
            AbortedBy = reason;
            ClearPlay();
        }

        public void SetMenu(ushort round, ulong client, bool open)
        {
            if (round == Id && Stage != Phase.Finished && Stage != Phase.Aborted &&
                seats.TryGetValue(client, out var seat))
                seat.Menu = open;
        }

        public bool CanTransmit(ulong id) => Stage == Phase.Playing &&
            seats.TryGetValue(id, out var seat) && !seat.Menu && !seat.Own.Eliminated;

        internal bool CanListen(ulong id) => Stage == Phase.Playing &&
            seats.TryGetValue(id, out var seat) && !seat.Own.Eliminated;

        public bool CanMove(ulong id) => CanTransmit(id) && !seats[id].Diving &&
            (seats[id].Own.LastContact != Contact.Neighbour || Now >= seats[id].Own.AttackAt);

        // Host indices into PlazaSession.Perches. An approach already occupies its slot.
        public int? PerchOf(ulong id) => seats.TryGetValue(id, out var seat) ? seat.Perch : null;

        bool PerchFree(int slot)
        {
            foreach (ulong bird in birds)
                if (seats[bird].Perch == slot) return false;
            return true;
        }

        public bool ReservePerch(ushort round, ulong id, int slot)
        {
            if (round != Id || !CanMove(id) || !seats[id].Own.Bird || seats[id].Perch.HasValue ||
                slot < 0 || slot >= PlazaSession.Capacity - 1 || !PerchFree(slot))
                return false;
            seats[id].Perch = slot;
            return true;
        }

        public bool TakeOff(ushort round, ulong id)
        {
            if (round != Id || !CanMove(id) || !seats[id].Perch.HasValue)
                return false;
            seats[id].Perch = null;
            return true;
        }

        // The host supplies only current visits. A previously eliminated body cannot shield a living one.
        internal bool CanHit(ushort visit, ulong? player) =>
            (visit & 255) != 0 && visit >> 8 != 0 && (player.HasValue
                ? seats.TryGetValue(player.Value, out var seat) && !seat.Own.Bird && !seat.Own.Eliminated
                : !fallenNeighbours.Contains(visit));

        // Consume a physically rejected sequence too. A delayed repeat after the path
        // clears must never start a dive.
        public Rejection Release(Dive dive, Rejection path = Rejection.None)
        {
            if (dive.Round != Id) return Rejection.WrongRound;
            if (Stage == Phase.Finished || Stage == Phase.Aborted) return Rejection.NotPlaying;
            if (!seats.TryGetValue(dive.Bird, out var seat) || !seat.Own.Bird) return Rejection.NotBird;
            if (unchecked((short)(dive.Sequence - seat.Sequence)) <= 0) return Rejection.Stale;
            seat.Sequence = dive.Sequence;
            if (Stage != Phase.Playing) return Rejection.NotPlaying;
            if (seat.Menu) return Rejection.Menu;
            if (seat.Diving) return Rejection.Diving;
            if (Now < seat.Own.AttackAt) return Rejection.Recovering;
            if (path != Rejection.None) return path;
            seat.Perch = null;
            seat.InFlight = dive.Sequence;
            seat.Diving = true;
            return Rejection.None;
        }

        // Submit one batch per host tick. Its round stamp applies to the clock and credits.
        // Resolve all contacts in ascending client order before any simultaneous credit.
        public void Step(ushort round, long tick, IReadOnlyList<Impact> contacts = null,
            IReadOnlyList<ulong> completed = null)
        {
            if (round != Id || tick <= Now || Stage == Phase.Finished || Stage == Phase.Aborted)
                return;
            Now = tick;
            if (Stage == Phase.Loading)
            {
                if (Now >= LoadUntil) Abort(Stop.LoadTimeout);
                return;
            }
            if (Now < Starts)
                return;
            if (Now >= Deadline)
            {
                Now = Deadline;
                foreach (var seat in seats.Values)
                    if (!seat.Own.Eliminated && seat.Own.Complete)
                    {
                        Finish(Result.LivingFinisher);
                        return;
                    }
                Finish(Result.Draw);
                return;
            }
            Stage = Phase.Playing;
            if (contacts != null)
                foreach (ulong bird in birds)
                    for (int i = 0; i < contacts.Count; ++i)
                    {
                        var hit = contacts[i];
                        if (hit.Dive.Bird == bird && Apply(hit, seats[bird]))
                        {
                            if (Stage != Phase.Playing) return;
                            break;
                        }
                    }
            contactsThrough = tick;
            if (completed != null)
                for (int i = 0; i < completed.Count; ++i)
                    TryCreditPaper(round, tick, completed[i]);
        }

        // Never finish a service inside an impact callback. Another bird could
        // still hit the shopper or the neighbour supplying a disguise this tick.
        internal bool ContactsResolved(ushort round, long tick) =>
            round == Id && Stage == Phase.Playing && tick == Now && tick == contactsThrough;

        bool CanCredit(ushort round, long tick, ulong client, out Seat seat) =>
            seats.TryGetValue(client, out seat) && ContactsResolved(round, tick) &&
            !seat.Own.Bird && !seat.Own.Eliminated;

        internal ErrandCard.Visit ObserveErrand(ushort round, long tick, ulong client,
            uint action, Errands destination, ErrandCard.Signal signal)
        {
            if (!CanCredit(round, tick, client, out var seat) || seat.Card == null ||
                seat.Menu && signal == ErrandCard.Signal.Begin)
                return ErrandCard.Visit.Ignored;
            var visit = seat.Card.Observe(tick, action, destination, signal);
            if (visit == ErrandCard.Visit.Finished)
                seat.Own.Done |= seat.Own.Assigned & destination;
            return visit;
        }

        internal bool TryCreditPaper(ushort round, long tick, ulong buyer)
        {
            if (!CanCredit(round, tick, buyer, out var seat) || seat.Card != null || seat.Own.Paper)
                return false;
            seat.Own.Done = Errands.Paper;
            return true;
        }

        bool Apply(Impact impact, Seat bird)
        {
            if (impact.Dive.Round != Id || !bird.Diving || impact.Dive.Sequence != bird.InFlight)
                return false;
            var kind = impact.Kind;
            var target = impact.Target;
            switch (kind)
            {
                case Contact.Human:
                    if (!seats.TryGetValue(target, out var human) || human.Own.Bird) return false;
                    if (human.Own.Eliminated) kind = Contact.Miss;
                    else
                    {
                        human.Own.Eliminated = true;
                        human.Card = null;
                        --Survivors;
                        ++bird.Own.Hits;
                    }
                    break;
                case Contact.Neighbour:
                    if (target > ushort.MaxValue || (target & 255) == 0 || target >> 8 == 0) return false;
                    if (!fallenNeighbours.Add(target)) kind = Contact.Miss;
                    else
                    {
                        ++Mistakes;
                        ++bird.Own.Mistakes;
                    }
                    break;
                case Contact.Miss: break;
                default: return false;
            }

            // A second dive at the same fallen body recovers as a miss, with no second score.
            if (kind == Contact.Miss) ++bird.Own.Misses;
            bird.Diving = false;
            bird.Own.LastImpact = bird.InFlight;
            bird.Own.LastContact = kind;
            bird.Own.AttackAt = Now + (kind == Contact.Human ? 2 : kind == Contact.Neighbour ? 10 : 3) * Hz;
            var resolved = kind == impact.Kind ? impact : new Impact(impact.Dive, kind);
            if (Survivors == 0) Finish(Result.LastHumanDown, resolved);
            else if (Mistakes == Limit) Finish(Result.MistakeLimit, resolved);
            else
            {
                if (kind == Contact.Neighbour)
                {
                    // This bird released its slot on commitment. At most ten other
                    // birds each occupy one of the eleven return positions.
                    int slot = 0;
                    while (!PerchFree(slot)) ++slot;
                    bird.Perch = slot;
                }
                ImpactResolved?.Invoke(resolved);
            }
            return true;
        }

        void Finish(Result result, Impact? last = null)
        {
            Stage = Phase.Finished;
            Outcome = result;
            try
            {
                if (last.HasValue) ImpactResolved?.Invoke(last.Value);
            }
            finally { ClearPlay(); }
        }

        void ClearPlay()
        {
            // The final owner recaps stay frozen. No active permission, reservation,
            // visit or listener is carried into a new draw.
            foreach (var seat in seats.Values)
            {
                seat.Perch = null;
                seat.Card = null;
                seat.Menu = seat.Diving = false;
                seat.Sequence = seat.InFlight = 0;
            }
            fallenNeighbours.Clear();
            ImpactResolved = null;
            var end = Ended;
            Ended = null;
            end?.Invoke();
        }
    }
}
