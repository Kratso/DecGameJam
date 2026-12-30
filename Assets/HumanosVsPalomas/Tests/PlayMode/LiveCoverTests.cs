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
