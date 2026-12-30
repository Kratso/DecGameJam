using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Host only. Runs one scored draw on the real street: the clock, dives, lives, credit and roofs.
    /// PlazaStreet calls it once per network tick, before anybody walks.
    /// </summary>
    internal sealed class LiveRound
    {
        readonly PlazaSession session;
        readonly IReadOnlyDictionary<ulong, PigeonMotor> birds;
        readonly List<DiveBody> people = new();
        readonly RoundRoofs roofs;
        readonly RoundDives dives;
        readonly ScoredMarks marks;
        // Null on a map without moving awnings, along with their racks.
        readonly MarketRoofs canvas;
        readonly CanvasClearance clearance;
        float stepped;
        readonly List<RoundMarks.Marker> markers = new();
        ushort sequence;

        public readonly MatchRound Match;
        internal RoundAwnings Awnings { get; }
        internal LiveDisguises Wardrobe { get; }
        /// <summary>The awnings at the current tick. The mask is empty on a map without them.</summary>
        internal RoundAwnings.Frame Cover { get; private set; }

        public LiveRound(MatchRound match, PlazaSession session, IReadOnlyDictionary<ulong, PigeonMotor> birds,
            int? rotation = null)
        {
            Match = match;
            this.session = session;
            this.birds = birds;
            Physics.SyncTransforms();
            var layout = session.Layout;
            var solids = layout.GetComponentsInChildren<Collider>();
            var scene = layout.gameObject.scene.GetPhysicsScene();
            dives = new RoundDives(match, new DiveSweep(scene, solids));
            canvas = MarketRoofs.In(layout);
            if (canvas != null)
            {
                // Its own seed. Nothing public about the awnings may hint at roles or errands.
                Awnings = new RoundAwnings(match, rotation ?? new System.Random().Next());
                Cover = Awnings.Opening;
                canvas.Show(Cover, 0);
                clearance = new CanvasClearance(match, scene, solids, canvas.Panels, session.Perches, birds);
                Wardrobe = new LiveDisguises(match, session, Awnings);
                session.Crowd.Wardrobe = Wardrobe;
            }
            // Listeners run in this order. Return the bird to its roof before setting its recovery.
            roofs = new RoundRoofs(match, session.Perches, birds);
            _ = new RoundReactions(match, session, session.Crowd.RetireNeighbour);
            marks = new ScoredMarks(session, this, birds);
            match.ImpactResolved += Resolve;
            match.Ended += Freeze;
        }

        /// <summary>Everybody has the street and their own body. Start the countdown.</summary>
        public void Begin(IEnumerable<ulong> players)
        {
            // PlazaStreet keeps the loading deadline. The round's clock starts here.
            foreach (ulong id in players)
                Match.Loaded(Match.Id, id, Match.Now);
        }

        /// <summary>Resolves this tick's contacts. Returns whether people may walk and earn credit in it.</summary>
        public bool Step()
        {
            if (Match.Stage != MatchRound.Phase.Countdown && Match.Stage != MatchRound.Phase.Playing)
                return false;
            MoveCanvas(Match.Now + 1);
            session.Street.Targets(people);
            dives.Step(Match.Now + 1, people);
            foreach (var pair in birds)
                if (pair.Value && dives.Flying(pair.Key, out var feet))
                    pair.Value.Glide(feet);
            return Match.Stage == MatchRound.Phase.Playing;
        }

        // Before the sweep, so that a dive, sight and the racks all meet the same cover in one tick.
        void MoveCanvas(long tick)
        {
            stepped = Time.time;
            if (Awnings == null || !Awnings.TrySample(tick, out var frame))
                return;
            bool changed = frame.Mask != Cover.Mask;
            Cover = frame;
            canvas.Show(frame, tick);
            if (changed)
                Physics.SyncTransforms();
            // Every tick. A bird with no way out yet tries again on the next one.
            clearance.Apply(frame, tick);
        }

        /// <summary>Keeps the cloth and crank smooth between two ticks. Only a tick changes the cover.</summary>
        public void Animate()
        {
            if (canvas != null && Match.Stage == MatchRound.Phase.Playing)
                canvas.Show(Cover, Match.Now + Mathf.Clamp01((Time.time - stepped) * MatchRound.Hz));
        }

        /// <summary>The paper reached this player's hand in the current tick, after its impacts.</summary>
        public void Bought(ulong player) => Match.TryCreditPaper(Match.Id, Match.Now, player);

        /// <summary>One step of an errand, seen by the host. Nobody else learns whether it counted.</summary>
        public ErrandCard.Visit Observe(ulong player, uint action, Errands destination, ErrandCard.Signal signal) =>
            Match.ObserveErrand(Match.Id, Match.Now, player, action, destination, signal);

        public void Steer(ulong bird, Vector3 direction, float climb, bool run, bool aim, Vector3 target)
        {
            roofs.Steer(Match.Id, bird, direction, climb, run);
            if (aim)
                roofs.Aim(Match.Id, bird, target, out _);
            else if (birds.TryGetValue(bird, out var motor) && motor)
                motor.StopAiming();
        }

        public void TakeOff(ulong bird)
        {
            if (!birds.TryGetValue(bird, out var motor) || !motor)
                return;
            // Only a perch is reserved. A bird on the ground just needs its legs back.
            if (motor.Current != PigeonMotor.Mode.Ground)
                roofs.TakeOff(Match.Id, bird);
            else if (Match.CanMove(bird))
                motor.TakeOff();
        }

        public void Perch(ulong bird) => roofs.Approach(Match.Id, bird);

        public MatchRound.Rejection Dive(ulong bird, Vector3 target)
        {
            // The motor's prediction must agree that there is something below to dive at.
            if (!roofs.Aim(Match.Id, bird, target, out _))
            {
                if (birds.TryGetValue(bird, out var idle) && idle)
                    idle.StopAiming();
                return MatchRound.Rejection.InvalidAim;
            }
            var motor = birds[bird];
            var result = dives.Release(new MatchRound.Dive(Match.Id, bird, ++sequence), motor.Current,
                motor.transform.position, motor.Perch ? motor.Perch.eulerAngles.y : 0, target);
            if (result == MatchRound.Rejection.None)
                motor.CommitDive();
            else
                motor.StopAiming();
            return result;
        }

        /// <summary>Follows the marks once this tick's contacts and steps are on the street.</summary>
        public void Watch() => marks.Observe(session.Street.Bodies());

        /// <summary>Marks a pedestrian this bird can see. Age is how many host ticks ago the player asked.</summary>
        public bool Mark(ulong bird, ushort order, int age, ushort visit) =>
            marks.Select(Match.Id, bird, order, Match.Now - age, visit);

        /// <summary>The marks a player may see now. Always empty for a human.</summary>
        public void MarksFor(ulong viewer, List<PublicMark> output)
        {
            output.Clear();
            marks.ForViewer(viewer, markers);
            foreach (var marker in markers)
                output.Add(new PublicMark(marker, Match.Now));
        }

        float Seconds(long tick) => Mathf.Max(0, tick - Match.Now) / (float)MatchRound.Hz;

        void Resolve(MatchRound.Impact hit)
        {
            ulong bird = hit.Dive.Bird;
            if (birds.TryGetValue(bird, out var motor) && motor)
            {
                float rest = Seconds(Match.ForOwner(bird).AttackAt);
                if (Match.PerchOf(bird).HasValue)
                    motor.Recover(rest);
                else
                {
                    dives.Flying(bird, out var feet);
                    motor.EndDive(feet, rest);
                }
            }
            if (hit.Kind == MatchRound.Contact.Human && session.Avatars.TryGetValue(hit.Target, out var human))
            {
                if (human.Body) session.Street.Struck(human.Body.transform);
                human.EndLife();
            }
            else if (hit.Kind == MatchRound.Contact.Neighbour)
                session.Street.Struck(session.Street.Find((byte)hit.Target, (byte)(hit.Target >> 8)));
        }

        // Hold the last moment behind the results. The street stops too, because Step returns false.
        void Freeze()
        {
            if (session.Crowd && session.Crowd.Wardrobe == Wardrobe)
                session.Crowd.Wardrobe = null;
            foreach (var motor in birds.Values)
                if (motor)
                    motor.enabled = false;
        }

        /// <summary>What everybody may know, with times on the shared server clock.</summary>
        public RoundState Public(double now) => new()
        {
            Active = true,
            Draw = Match.Id,
            Stage = Match.Stage,
            Outcome = Match.Outcome,
            Mistakes = (ushort)Match.Mistakes,
            Limit = (short)(Match.Limit ?? RoundState.Unlimited),
            Until = Match.Stage == MatchRound.Phase.Countdown ? now + Seconds(Match.Starts) :
                Match.Stage == MatchRound.Phase.Playing ? now + Seconds(Match.Deadline) : 0,
            Elapsed = Match.Stage == MatchRound.Phase.Finished
                ? (ushort)((Match.Now - Match.Starts) / MatchRound.Hz) : (ushort)0
        };
    }

    /// <summary>The part of a match that every player sees.</summary>
    internal struct RoundState : Unity.Netcode.INetworkSerializable, System.IEquatable<RoundState>
    {
        public const short Unlimited = -1;

        public bool Active;
        public ushort Draw, Mistakes, Elapsed;
        public MatchRound.Phase Stage;
        public MatchRound.Result Outcome;
        // Kept after the return to the lobby, to say why the last match had no winner.
        public MatchRound.Stop Stop;
        public short Limit;
        public double Until;

        public void NetworkSerialize<T>(Unity.Netcode.BufferSerializer<T> s) where T : Unity.Netcode.IReaderWriter
        {
            s.SerializeValue(ref Active);
            s.SerializeValue(ref Draw);
            s.SerializeValue(ref Mistakes);
            s.SerializeValue(ref Elapsed);
            s.SerializeValue(ref Stage);
            s.SerializeValue(ref Outcome);
            s.SerializeValue(ref Stop);
            s.SerializeValue(ref Limit);
            s.SerializeValue(ref Until);
        }

        // The end of a stage is recomputed every tick. Send it again only when it really moves.
        public bool Equals(RoundState other) => Active == other.Active && Draw == other.Draw &&
            Mistakes == other.Mistakes && Elapsed == other.Elapsed && Stage == other.Stage &&
            Outcome == other.Outcome && Stop == other.Stop && Limit == other.Limit &&
            System.Math.Abs(Until - other.Until) < .1;
    }

    /// <summary>One player's own result. Only that player and the host receive it.</summary>
    internal struct Score : Unity.Netcode.INetworkSerializable, System.IEquatable<Score>
    {
        // A human's private list and what is done from it. Birds have none.
        public Errands Assigned, Done;
        public byte Hits, Mistakes, Misses;
        public MatchRound.Contact LastContact;
        public bool Paper => (Done & Errands.Paper) != 0;

        public Score(MatchRound.Recap own)
        {
            Assigned = own.Assigned;
            Done = own.Done;
            Hits = (byte)Mathf.Min(own.Hits, 255);
            Mistakes = (byte)Mathf.Min(own.Mistakes, 255);
            Misses = (byte)Mathf.Min(own.Misses, 255);
            LastContact = own.LastContact;
        }

        public void NetworkSerialize<T>(Unity.Netcode.BufferSerializer<T> s) where T : Unity.Netcode.IReaderWriter
        {
            s.SerializeValue(ref Assigned);
            s.SerializeValue(ref Done);
            s.SerializeValue(ref Hits);
            s.SerializeValue(ref Mistakes);
            s.SerializeValue(ref Misses);
            s.SerializeValue(ref LastContact);
        }

        public bool Equals(Score other) => Assigned == other.Assigned && Done == other.Done && Hits == other.Hits &&
            Mistakes == other.Mistakes && Misses == other.Misses && LastContact == other.LastContact;
    }
}
