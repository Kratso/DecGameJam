#if UNITY_EDITOR || DEBUG
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator LivePairBuysReadsAndFallsOnTheSameDraw() => RecoveryPair(CompareMotion);

        IEnumerator CompareMotion(PlazaSession guest)
        {
            yield return StartRecoveryDraw(guest, false);
            var host = game.Session;
            var draw = host.Live.Match.Id;
            var buyer = host.Avatars[0];
            var key = host.Street.Bodies().Single(row => row.transform == buyer.Shown).body;
            var replica = guest.Street.Find(key.Id, key.Generation);
            var actor = buyer.Body.GetComponent<Animator>();
            var copy = replica.GetComponent<Animator>();
            Assert.AreSame(actor.runtimeAnimatorController, copy.runtimeAnimatorController);
            Assert.AreNotSame(actor, copy);
            Assert.IsFalse(buyer.GetComponent<SoloErrands>());
            game.TogglePreview();
            Assert.IsNull(game.Preview);

            var line = Crowd.Lines[(int)Errand.Paper];
            Place(buyer, line.Tail);
            void Request(ushort sequence, PlazaAvatar.Offer offer) => buyer.RequestRpc(draw, sequence,
                host.Manager.ServerTime.Tick, PlazaAvatar.Action.Interact, default, offer);
            Request(1, PlazaAvatar.Offer.Line);
            Assert.Greater(buyer.AtStop.Ticket, 0);
            bool Shows(Animator a, string prop)
            {
                var t = a.transform.Find(prop + "(Clone)");
                return t && t.gameObject.activeInHierarchy;
            }
            string Report(Animator a) => a ? $"{a.GetCurrentAnimatorStateInfo(0).shortNameHash} " +
                $"fold={Shows(a, "FoldedPaper")} open={Shows(a, "OpenPaper")} active={a.gameObject.activeInHierarchy}" : "missing";
            IEnumerator Check(System.Func<bool> condition, string stage, int seconds)
            {
                float deadline = Time.realtimeSinceStartup + seconds;
                while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
                if (!condition()) Assert.Fail($"{stage} host {Report(actor)}, guest {Report(copy)}, " +
                    $"visit {buyer.AtStop.Step}, carrying {buyer.Carrying}, {buyer.AtStop.Refusal}, " +
                    $"match {host.Live?.Match.Stage}, {line.Count} at kiosk");
            }
            yield return Check(() => buyer.Carrying && Shows(actor, "FoldedPaper") && Shows(copy, "FoldedPaper"), "sale", 35);
            PoseIs(actor, "BuyPaper");
            PoseIs(copy, "BuyPaper");
            Assert.Less(Mathf.Abs(actor.GetCurrentAnimatorStateInfo(0).normalizedTime -
                copy.GetCurrentAnimatorStateInfo(0).normalizedTime), .23f);
            yield return Check(() => buyer.AtStop.Step == PlazaAvatar.Step.None, "exit", 8);
            // Reading requires open pavement. Spawn points can be inside street
            // entrances even when the owner has a folded paper in hand.
            var pavement = new Vector3(-11, 0, 0);
            Assert.IsTrue(Crowd.Paths.AwayFromLine(pavement));
            Place(buyer, pavement);
            yield return null;
            Assert.AreEqual(PlazaAvatar.Offer.Read, buyer.Available);
            Request(2, PlazaAvatar.Offer.Read);
            Assert.AreEqual(PlazaAvatar.Step.Reading, buyer.AtStop.Step, buyer.AtStop.Refusal.ToString());
            yield return Check(() => Shows(actor, "OpenPaper") && Shows(copy, "OpenPaper"), "read", 4);
            Assert.IsFalse(Shows(copy, "FoldedPaper"));
            PoseIs(actor, "ReadPaper");
            PoseIs(copy, "ReadPaper");
            Assert.Less(Vector3.Distance(replica.position, buyer.Body.transform.position), .04f);

            int removals = 0, impacts = 0;
            guest.Street.Changed += (round, _, kind, person) =>
            {
                if (draw != round || person.Id != key.Id || person.Generation != key.Generation) return;
                if (kind == PlazaStreet.Kind.Hide) ++removals;
                if (kind == PlazaStreet.Kind.Change && person.Gesture == ImpactMotion.Cue) ++impacts;
            };
            var street = replica.parent;
            ulong bird = guest.Manager.LocalClientId;
            var motor = host.Avatars[bird].GetComponent<PigeonMotor>();
            host.Live.TakeOff(bird);
            var aim = buyer.Shown.position + 1.16f * Vector3.up;
            Hover(motor, aim + Vector3.up * 3);
            Assert.AreEqual(MatchRound.Rejection.None, host.Live.Dive(bird, aim));
            yield return Check(() => !buyer.Alive && !guest.Street.Find(key.Id, key.Generation), "impact", 4);
            Assert.AreEqual(1, removals);
            Assert.AreEqual(1, impacts);
            yield return new WaitForSeconds(.45f);
            var local = host.GetComponentInChildren<ImpactMotion>();
            var remote = street.GetComponentInChildren<ImpactMotion>();
            Assert.IsTrue(local && remote);
            Assert.AreNotSame(local, remote);
            PoseIs(local.GetComponent<Animator>(), "Fall");
            PoseIs(remote.GetComponent<Animator>(), "Fall");
            Assert.IsFalse(Shows(remote.GetComponent<Animator>(), "OpenPaper"));
            Assert.IsFalse(remote.GetComponent<Collider>());
        }
    }
}
#endif
