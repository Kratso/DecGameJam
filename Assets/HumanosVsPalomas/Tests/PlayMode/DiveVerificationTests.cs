using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator DiveStopsAtBothCanvasPanelsOfEveryMarketStall()
        {
            var layout = game.Session.Layout;
            var stalls = layout.GetComponentsInChildren<Transform>().Where(t => t.name == "CoveredStalls").ToArray();
            Assert.AreEqual(6, stalls.Length);
            var solids = layout.GetComponentsInChildren<Collider>();
            var cover = MarketCover();
            foreach (var stall in stalls)
            {
                var panels = stall.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "Canvas").ToArray();
                Assert.AreEqual(2, panels.Length, $"Stall at {stall.position}");
                foreach (var panel in panels)
                {
                    var point = panel.transform.TransformPoint(panel.center);
                    var feet = new Vector3(point.x, stall.position.y, point.z);
                    var buyer = new[] { new DiveBody(1, 1, 0, feet, feet) };
                    var start = point + Vector3.up * 2;

                    Recap Drop(DiveSweep map)
                    {
                        var match = DivingRound(1);
                        var dives = new RoundDives(match, map);
                        Assert.AreEqual(Rejection.None, dives.Release(new Dive(1, 1, 1), PigeonMotor.Mode.Fly,
                            start, 0, feet));
                        for (int i = 0; i < 12 && dives.ActiveCount > 0; ++i)
                            dives.Step(match.Now + 1, buyer);
                        Assert.Zero(dives.ActiveCount, $"No hit at {point}");
                        var bird = match.ForOwner(1);
                        Assert.AreEqual(bird.LastContact == Contact.Human, match.ForOwner(0).Eliminated);
                        Assert.AreEqual(match.Now + (bird.LastContact == Contact.Human ? 60 : 90), bird.AttackAt);
                        return bird;
                    }

                    Assert.AreEqual(Contact.Miss, Drop(cover).LastContact, $"Exposed buyer at {point}");
                    // Exclude just this panel from the query. Leave the actual scene intact.
                    var open = new DiveSweep(market.GetPhysicsScene(), solids.Where(c => c != panel));
                    Assert.AreEqual(Contact.Human, Drop(open).LastContact, $"Another obstacle at {point}");
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DiveSurvivesFocusLossButHeldAimAndQueuedReleasesDoNot()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var ground = session.Layout.HumanStarts[0].position;
            var start = ground + Vector3.up * 5;
            var bird = Object.Instantiate(session.Pigeon, start, Quaternion.identity);
            bird.NetworkObject.SpawnAsPlayerObject(0, true);
            session.Street.OpenRound(Crowd, new List<PlazaAvatar>());
            var controls = bird.GetComponent<PigeonControls>();
            var motor = bird.GetComponent<PigeonMotor>();
            Assert.IsTrue(controls.enabled && session.Street.Ready && !game.MenuOpen);
            motor.TakeOff();

            // Two simulated humans keep play open for the entire recovery.
            ushort id = session.Street.Round;
            var seats = new ulong[] { 0, 1, 2 };
            var match = new MatchRound(id, 0, seats, 1, null);
            foreach (var seat in seats) match.Loaded(id, seat, 0);
            match.Step(id, match.Starts);
            var dives = new RoundDives(match, MarketCover());
            var target = new[] { new DiveBody(1, 1, 1, ground, ground) };
            int impacts = 0;
            match.ImpactResolved += _ => ++impacts;
            Rejection Release(ushort sequence, Vector3 aim) =>
                dives.Release(new Dive(id, 0, sequence), motor.Current, start, 0, aim);

            Assert.AreEqual(Rejection.None, Release(1, ground));
            dives.Step(match.Now + 1, target);
            Assert.AreEqual(1, dives.ActiveCount);
            var other = ground + Vector3.right * 2;
            Assert.IsTrue(motor.Aim(other, out _));
            bird.Drive(Vector3.right, 1, true, true, other);

            // Exercise the same pause as PlazaSession on focus loss without switching OS windows.
            game.PauseControls();
            match.SetMenu(id, 0, game.MenuOpen);
            Assert.IsFalse(controls.enabled || match.CanMove(0) || match.CanTransmit(0));
            Assert.AreEqual(Rejection.Menu, Release(2, other));
            for (int i = 0; i < 10 && dives.ActiveCount > 0; ++i)
                dives.Step(match.Now + 1, target);
            Assert.AreEqual(1, impacts);
            Assert.IsTrue(match.ForOwner(1).Eliminated && match.CanMove(2));
            Assert.AreEqual(1, match.ForOwner(0).LastImpact);
            long unlock = match.Now + 60;
            Assert.AreEqual(unlock, match.ForOwner(0).AttackAt);
            dives.Step(unlock - 1, target);
            Assert.IsFalse(match.CanMove(0) || match.CanTransmit(0));

            game.ShowMenu(false);
            match.SetMenu(id, 0, game.MenuOpen);
            Assert.IsTrue(controls.enabled && match.CanMove(0) && match.CanTransmit(0));
            motor.ReleaseDive();
            Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current, "Old aim survived focus loss");
            Assert.AreEqual(Rejection.Recovering, Release(3, other));
            dives.Step(unlock, target);
            Assert.AreEqual(Rejection.Stale, Release(2, other));
            Assert.AreEqual(Rejection.Stale, Release(3, other));
            Assert.Zero(dives.ActiveCount);
            Assert.AreEqual(Rejection.None, Release(4, other));
            Assert.AreEqual(1, dives.ActiveCount);
            Assert.AreEqual(1, impacts);
            match.Abort(Stop.Cancelled);
        }
    }
}
