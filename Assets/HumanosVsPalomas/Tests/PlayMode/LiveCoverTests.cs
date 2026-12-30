using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HumanosVsPalomas.MarketMotion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        static bool Spare(Component actor) => actor.GetComponent<MarketOutfit>().Changed;

        // A neighbour who stands still, in the outfit that somebody else needs to find.
        Walker Standing(PlazaCrowd crowd, int look, bool spare, Vector3 at)
        {
            var actor = PedestrianVisual.Create(crowd.Cast[look], at, Quaternion.identity, crowd.transform).gameObject;
            Outfits.Wear(actor, spare);
            var walker = new Walker(crowd, actor, at, true) { Look = look };
            crowd.People.Add(walker);
            return walker;
        }

        void AskForRack(ushort sequence) => customer.RequestRpc(game.Session.Street.Round, sequence,
            game.Session.Manager.ServerTime.Tick, PlazaAvatar.Action.Interact, default, PlazaAvatar.Offer.Rack);

        // A rotation that starts with one rack open to the sky and another covered for as long as possible.
        static int RotationWithOpenRack(out int open, out int covered)
        {
            for (int seed = 1; ; ++seed)
            {
                var match = new MatchRound(1, 0, new ulong[] { 1, 0 }, 1, null);
                foreach (ulong id in new ulong[] { 1, 0 }) match.Loaded(1, id, 0);
                match.Step(1, match.Starts);
                var awnings = new RoundAwnings(match, seed);
                open = new[] { 0, 2, 4 }.Where(stall => awnings.CoveredUntil(stall) == 0).DefaultIfEmpty(-1).First();
                covered = new[] { 0, 2, 4 }.OrderByDescending(awnings.CoveredUntil).First();
                if (open >= 0 && awnings.CoveredUntil(covered) == match.Starts + 4 * RoundAwnings.Interval) return seed;
            }
        }

        [UnityTest]
        public IEnumerator LiveCoverSwapsFourRoofsForAWholeRoundAndRestsAfterwards()
        {
            yield return OpenKiosk(1);
            Place(customer, game.Session.Layout.HumanStarts[0].position);
            var rigs = game.Session.Layout.GetComponentsInChildren<MarketAwning>().OrderBy(rig => rig.Stall).ToArray();
            Assert.AreEqual(6, rigs.Length);
            Assert.IsTrue(rigs.All(rig => rig.Covered));
            var live = OpenLive(null, out var motor, null, 53);
            try
            {
                var match = live.Match;
                int Mask() => rigs.Where(rig => rig.Covered).Sum(rig => 1 << rig.Stall);
                Assert.AreEqual(57, Mask(), "the opening four, already in the countdown");
                var sight = ScoredMarks.Cover(game.Session.Layout);
                bool Seen(int stall)
                {
                    var middle = rigs[stall].Panels[0].transform.TransformPoint(rigs[stall].Panels[0].center);
                    return sight.Visible(middle + Vector3.up * 2, new Vector3(middle.x, 0, middle.z));
                }
                // The whole round inside one frame, so that nothing else moves.
                while (match.Stage == Phase.Countdown) live.Step();
                int[] masks = { 57, 43, 46, 30, 23, 53, 57, 43, 46 };
                int swaps = 0;
                while (match.Stage == Phase.Playing)
                {
                    long elapsed = match.Now - match.Starts;
                    Assert.AreEqual(masks[elapsed / RoundAwnings.Interval], Mask(), elapsed.ToString());
                    Assert.AreEqual(Mask(), live.Cover.Mask);
                    if (elapsed % RoundAwnings.Interval == 0 || elapsed % RoundAwnings.Interval == RoundAwnings.Interval - 1)
                    {
                        ++swaps;
                        for (int stall = 0; stall < 6; ++stall)
                            Assert.AreEqual(!rigs[stall].Covered, Seen(stall), $"{elapsed} over {stall}");
                    }
                    live.Step();
                }
                Assert.AreEqual(18, swaps);
                Assert.IsNull(Crowd.Wardrobe);
                game.Session.Street.Close();
                Assert.IsTrue(rigs.All(rig => rig.Covered));
            }
            finally { CloseLive(live, motor); }
        }

        // Where a bird hovers so that a straight dive meets this cloth halfway through its third tick.
        static Vector3 OverTheCloth(MarketAwning rig, PhysicsScene scene, out Vector3 under)
        {
            var panel = rig.Panels[0];
            var middle = panel.transform.TransformPoint(panel.center);
            under = new Vector3(middle.x, rig.transform.position.y, middle.z);
            bool deployed = panel.enabled;
            panel.enabled = true;
            Physics.SyncTransforms();
            float drop = 3 * new DiveSweep(scene, new Collider[] { panel }).Cover(middle + Vector3.up * 3, Vector3.down * 3);
            panel.enabled = deployed;
            Physics.SyncTransforms();
            Assert.That(drop, Is.InRange(2, 3));
            const float ticks = 2.5f, speed = 18f / Hz, centre = .185f;
            return middle + Vector3.up * (3 - drop + ticks * speed - centre);
        }

        // On a miss the cloth took the dive. The bird must fly on, out of every canvas. It may brush along
        // one, where its controller overlaps by about a centimetre, so look 2 cm inside its .12 m capsule.
        static bool OutOfTheCloth(MarketAwning[] rigs, PhysicsScene scene, PigeonMotor motor)
        {
            var centre = motor.transform.position + Vector3.up * .185f;
            var found = new Collider[32];
            int count = scene.OverlapCapsule(centre - Vector3.up * .055f, centre + Vector3.up * .055f, .1f, found,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.Less(count, found.Length);
            return motor.Current == PigeonMotor.Mode.Fly &&
                !found.Take(count).Intersect(rigs.SelectMany(rig => rig.Panels)).Any();
        }

        // Seed 53 closes stall 4 and opens the awning over stall 1 on the first switch.
        [UnityTest]
        public IEnumerator LiveCoverDecidesADiveOnTheTickItMeetsTheCloth(
            [Values(1, 4)] int stall, [Values(3, 4, 5)] int early)
        {
            yield return OpenKiosk(0);
            var rigs = game.Session.Layout.GetComponentsInChildren<MarketAwning>().OrderBy(rig => rig.Stall).ToArray();
            var scene = market.GetPhysicsScene();
            var post = OverTheCloth(rigs[stall], scene, out var under);
            Place(customer, under);
            var live = OpenLive(null, out var motor, null, 53);
            try
            {
                var match = live.Match;
                bool rollsUp = stall == 4;
                // Everything up to the result happens inside one frame, one host tick at a time.
                while (match.Stage == Phase.Countdown) live.Step();
                long exchange = match.Starts + RoundAwnings.Interval;
                while (match.Now < exchange - early) live.Step();
                Assert.AreEqual(rollsUp, rigs[stall].Covered);
                live.TakeOff(1);
                Hover(motor, post);
                Assert.AreEqual(Rejection.None, live.Dive(1, under + Vector3.up * 1.2f));
                while (match.Stage == Phase.Playing && motor.Current == PigeonMotor.Mode.Dive && match.Now < exchange + Hz)
                {
                    live.Step();
                    Assert.AreEqual(match.Now < exchange == rollsUp, rigs[stall].Covered);
                }

                // Two whole ticks above the cloth, then half a tick to reach it. One more is not
                // enough to fly through: a closing awning still catches the bird inside.
                bool saved = rollsUp ? early > 3 : early < 5;
                Assert.AreEqual(saved, customer.Alive);
                var own = match.ForOwner(1);
                if (!saved)
                {
                    Assert.AreEqual(Result.LastHumanDown, match.Outcome);
                    Assert.AreEqual(1, own.Hits);
                    yield break;
                }
                Assert.AreEqual(Contact.Miss, own.LastContact);
                Assert.AreEqual(rollsUp ? exchange - early + 3 : exchange, match.Now, "the tick of the impact");
                Assert.AreEqual(match.Now + 3 * Hz, own.AttackAt);
                Assert.Zero(match.Mistakes);
                yield return new WaitForSeconds(.5f);
                Assert.IsTrue(OutOfTheCloth(rigs, scene, motor), $"{motor.Current} at {motor.transform.position}");
                Assert.AreEqual(Phase.Playing, match.Stage);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveCoverStopsOneDiveAndLetsTheNextThroughOnBothScreens() => RecoveryPair(DiveAcrossTheSwitch);

        IEnumerator DiveAcrossTheSwitch(PlazaSession guest)
        {
            yield return StartRecoveryDraw(guest, false);
            var host = game.Session;
            var live = host.Live;
            var match = live.Match;
            var ticks = host.Manager.NetworkTickSystem;
            ulong bird = guest.Manager.LocalClientId;
            var shopper = host.Avatars[0];
            var seat = guest.Avatars[bird];
            var motor = host.Avatars[bird].GetComponent<PigeonMotor>();
            var rigs = host.Layout.GetComponentsInChildren<MarketAwning>().OrderBy(rig => rig.Stall).ToArray();
            var scene = market.GetPhysicsScene();
            var key = host.Street.Bodies().Single(row => row.transform == shopper.Shown).body;
            live.TakeOff(bird);

            for (int swap = 1; swap <= 2; ++swap)
            {
                // Nobody else may stand in the way.
                foreach (var walker in host.Crowd.People)
                {
                    walker.Release();
                    walker.Actor.SetActive(false);
                    Object.Destroy(walker.Actor);
                }
                host.Crowd.People.Clear();
                bool rollsUp = swap == 2;
                long exchange = match.Starts + swap * RoundAwnings.Interval;
                // The motor recovers in real time, which the skip below does not touch.
                yield return Until(() => motor.RecoveryLeft <= 0, 4);
                // Skip the quiet part, up to a second before the switch.
                match.Step(match.Id, exchange - Hz);
                yield return Until(() => guest.Street.Cover.Version == swap * 2 - 1, 2);
                var next = host.Street.Cover;
                int stall = rollsUp ? next.Retract : next.Extend;
                Assert.AreEqual(rollsUp, next.Covers(stall));
                var post = OverTheCloth(rigs[stall], scene, out var under);
                Place(shopper, under);
                var result = Rejection.NotPlaying;
                bool released = false;
                // After each host tick, however many of them one slow frame has to catch up on.
                void Release()
                {
                    if (released || match.Now > exchange - 3) return;
                    Hover(motor, post);
                    if (match.Now < exchange - 3) return;
                    result = live.Dive(bird, under + Vector3.up * 1.2f);
                    released = true;
                }
                ticks.Tick += Release;
                try { yield return Until(() => released, 4); }
                finally { ticks.Tick -= Release; }
                Assert.AreEqual(Rejection.None, result);

                if (!rollsUp)
                {
                    yield return Until(() => seat.Own.Misses == 1, 2);
                    Assert.IsTrue(shopper.Alive);
                    Assert.AreEqual(exchange + 3 * Hz, match.ForOwner(bird).AttackAt);
                    yield return Until(() => guest.Street.Cover.Version == 2, 1);
                    Assert.IsTrue(guest.Street.Cover.Covers(stall));
                    Assert.IsTrue(guest.Street.Find(key.Id, key.Generation));
                    yield return new WaitForSeconds(.5f);
                    Assert.IsTrue(OutOfTheCloth(rigs, scene, motor), $"{motor.Current} at {motor.transform.position}");
                    continue;
                }
                yield return Until(() => guest.Room.State.Stage == Phase.Finished, 3);
                Assert.AreEqual(Result.LastHumanDown, guest.Room.State.Outcome);
                Assert.IsFalse(shopper.Alive);
                yield return Until(() => seat.Own.Hits == 1 && !guest.Street.Find(key.Id, key.Generation) &&
                    guest.Street.Cover.Version == 4, 2);
                Assert.IsFalse(guest.Street.Cover.Covers(stall));
                Assert.AreEqual(1, seat.Own.Misses);
                Assert.Zero(guest.Room.State.Mistakes);
            }
        }

        [UnityTest]
        public IEnumerator LiveCoverLetsAShopperChangeOncePerRack()
        {
            yield return OpenKiosk(1);
            var live = OpenLive(null, out var motor, null, RotationWithOpenRack(out int open, out int covered));
            try
            {
                var rack = Crowd.Racks.Single(r => r.Stall == covered);
                var bare = Crowd.Racks.Single(r => r.Stall == open);
                Place(customer, rack.Spot - rack.Face * .8f);
                yield return Until(() => game.Session.Room.Running, 5);
                yield return new WaitForSeconds(.2f);
                bool before = Spare(customer.Body.transform);
                Assert.AreEqual(PlazaAvatar.Offer.Rack, customer.Available);
                AskForRack(1);
                Assert.AreEqual(PlazaAvatar.Refusal.NoOutfit, customer.AtStop.Refusal);
                Assert.AreEqual(PlazaAvatar.Step.None, customer.AtStop.Step);

                Place(customer, bare.Spot - bare.Face * .5f);
                AskForRack(2);
                Assert.AreEqual(PlazaAvatar.Refusal.RackOpen, customer.AtStop.Refusal);

                var donor = Standing(Crowd, customer.Look, !before, Vector3.zero);
                Place(customer, rack.Spot - rack.Face * .8f);
                yield return new WaitForSeconds(.2f);
                AskForRack(3);
                Assert.AreEqual(PlazaAvatar.Step.Changing, customer.AtStop.Step);
                yield return Until(() => customer.Guide?.State == Activity.Changing, 4);
                customer.Drive(Vector3.back, 0, false);
                Assert.AreEqual(Activity.Looking, customer.Guide.State);
                yield return Until(() => customer.Guide == null, 2);
                Assert.AreEqual(before, Spare(customer.Body.transform), "moving away keeps the old clothes");
                Assert.Zero(customer.AtStop.Racks, "and the rack");

                customer.StopInput();
                Place(customer, rack.Spot - rack.Face * .8f);
                yield return new WaitForSeconds(.2f);
                AskForRack(4);
                yield return Until(() => customer.Guide?.State == Activity.Changing, 4);
                long started = live.Match.Now;
                Assert.Less(Vector3.Distance(customer.Body.transform.position, PedestrianVisual.Ground(rack.Spot)), .03f);
                yield return Until(() => Spare(customer.Body.transform) != before, 5);
                Assert.That(live.Match.Now - started, Is.InRange(RoundDisguises.Duration - 1, RoundDisguises.Duration + 2));
                yield return Until(() => customer.Guide == null, 2);
                yield return new WaitForSeconds(.1f);
                Assert.AreEqual(rack.Bit, customer.AtStop.Racks);
                Assert.AreEqual(!before, Spare(donor.Actor.transform), "the neighbour keeps theirs");
                var body = game.Session.Street.Bodies().Single(row => row.transform == customer.Body.transform).body;
                Assert.AreEqual(!before, (body.Hold & PublicBody.Pose.Spare) != 0);
                AskForRack(5);
                Assert.AreEqual(PlazaAvatar.Refusal.RackUsed, customer.AtStop.Refusal);
                Assert.AreEqual(!before, Spare(customer.Body.transform));
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveCoverNeighboursChangeLikePlayersAndKeepTheRackToThemselves()
        {
            yield return OpenKiosk(1);
            var live = OpenLive(null, out var motor, null, RotationWithOpenRack(out _, out int covered));
            try
            {
                var rack = Crowd.Racks.Single(r => r.Stall == covered);
                yield return Until(() => game.Session.Room.Running, 5);
                Assert.IsTrue(Crowd.Offers(rack));
                var visitor = Standing(Crowd, 3, false, rack.Spot - rack.Face * .6f);
                Standing(Crowd, 3, true, Vector3.zero);
                yield return new WaitForSeconds(.2f);
                Assert.IsTrue(visitor.Fit(rack));
                yield return Until(() => visitor.State == Activity.Changing, 4);
                Assert.AreEqual(Walker.Fitting, visitor.Gesture);
                Place(customer, rack.Spot + Quaternion.Euler(0, 90, 0) * rack.Face * 1.1f);
                AskForRack(1);
                Assert.AreNotEqual(PlazaAvatar.Refusal.None, customer.AtStop.Refusal);
                Assert.IsNull(customer.Guide);
                Place(customer, game.Session.Layout.HumanStarts[0].position);
                yield return Until(() => Spare(visitor.Actor.transform), 5);
                yield return Until(() => visitor.State != Activity.Looking, 6);
                Assert.IsTrue(Crowd.Free(rack));
                yield return Until(() => (visitor.Position - rack.Spot).magnitude > 1.5f, 10);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveCoverReachesTheGuestWithTheStreet() => RecoveryPair(GuestDisguise);

        IEnumerator GuestDisguise(PlazaSession guest)
        {
            yield return StartRecoveryDraw(guest, true);
            var host = game.Session;
            ulong id = guest.Manager.LocalClientId;
            var buyer = host.Avatars[id];
            var seat = guest.Avatars[id];
            var match = host.Live.Match;
            Assert.AreEqual(host.Street.Cover.Mask, guest.Street.Cover.Mask);
            var rack = host.Crowd.Racks.OrderByDescending(r => host.Live.Awnings.CoveredUntil(r.Stall)).First();
            Assert.Greater(host.Live.Awnings.CoveredUntil(rack.Stall) - match.Now, 10 * Hz);
            bool before = Spare(buyer.Body.transform);
            Standing(host.Crowd, buyer.Look, !before, Vector3.zero);
            Place(buyer, rack.Spot - rack.Face * .8f);
            var key = host.Street.Bodies().Single(row => row.transform == buyer.Body.transform).body;
            Transform Shown() => guest.Street.Find(key.Id, key.Generation);
            yield return Until(() => Shown() && Vector3.Distance(Shown().position, buyer.Body.transform.position) < .05f, 4);
            foreach (var (body, shown) in guest.Street.Bodies().ToArray())
            {
                var original = host.Street.Find(body.Id, body.Generation);
                if (original) Assert.AreEqual(Spare(original), Spare(shown), "arrival outfit");
            }
            Assert.AreEqual(PlazaAvatar.Offer.Rack, seat.Available);
            seat.ActRpc(PlazaAvatar.Action.Interact, default);
            yield return Until(() => seat.AtStop.Step == PlazaAvatar.Step.Changing, 3);
            yield return Until(() => Shown().GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("ChangeOutfit"), 4);
            Assert.AreEqual(before, Spare(Shown()));
            yield return Until(() => Spare(buyer.Body.transform) != before, 5);
            yield return Until(() => Spare(Shown()) != before, 1);
            yield return Until(() => seat.AtStop.Racks == rack.Bit && seat.AtStop.Step == PlazaAvatar.Step.None, 3);

            // The warning and the exchange arrive in step with the delayed street, on the same clock.
            yield return Until(() => match.Now >= match.Starts + RoundAwnings.Interval - 30, 25);
            Assert.IsTrue(guest.Street.Cover.Warning);
            Assert.AreEqual(host.Street.Cover.Retract, guest.Street.Cover.Retract);
            Assert.AreEqual(host.Street.Cover.Extend, guest.Street.Cover.Extend);
            yield return Until(() => host.Street.Cover.Version == 2, 3);
            yield return Until(() => guest.Street.Cover.Version == 2, 1);
            Assert.AreEqual(host.Street.Cover.Mask, guest.Street.Cover.Mask);
        }
    }
}
