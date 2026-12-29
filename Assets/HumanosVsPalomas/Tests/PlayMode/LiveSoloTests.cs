using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        SoloErrands OpenSolo()
        {
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            int population = settings.fixedPopulation, seed = settings.seed;
            try
            {
                settings.fixedPopulation = 1;
                settings.seed = 51;
                Crowd.Open();
            }
            finally
            {
                settings.fixedPopulation = population;
                settings.seed = seed;
            }
            foreach (var actor in Crowd.People)
            {
                actor.Release();
                actor.Actor.SetActive(false);
                Object.Destroy(actor.Actor);
            }
            Crowd.People.Clear();
            game.Choose(TeamTest.Team.Human);
            var solo = game.Player.GetComponent<SoloErrands>();
            Assert.IsTrue(solo);
            return solo;
        }

        static void Approach(SoloErrands solo, Vector3 at, Vector3 face)
        {
            var body = solo.GetComponent<CharacterController>();
            Assert.IsTrue(body.enabled);
            body.enabled = false;
            solo.GetComponent<HumanMotor>().Resume(PedestrianVisual.Ground(at), Quaternion.LookRotation(face), Vector3.zero);
            body.enabled = true;
            Physics.SyncTransforms();
        }

        static bool Holding(SoloErrands shopper, string name)
        {
            var prop = shopper.transform.Find(name + "(Clone)");
            return prop && prop.gameObject.activeInHierarchy;
        }

        [UnityTest]
        public IEnumerator LiveSoloPurchaseReadAndCancelReturnTheSameBody()
        {
            var solo = OpenSolo();
            yield return null;
            var line = Crowd.Lines[(int)Errand.Paper];
            Approach(solo, line.Front, line.Face);
            Assert.IsTrue(solo.Handle(false, true), solo.Prompt);
            Assert.IsFalse(solo.GetComponent<CharacterController>().enabled);
            yield return Until(() => solo.Carrying && Holding(solo, "FoldedPaper"), 8);
            Assert.AreSame(solo.gameObject, line.At(0).Actor);
            yield return Until(() => solo.Guide == null, 8);
            Assert.IsTrue(Holding(solo, "FoldedPaper"));
            Assert.IsTrue(solo.GetComponent<HumanMotor>().enabled);
            Assert.Zero(line.Count);

            var spot = Crowd.ReadingSpot(solo.transform.position, line.Side, -line.Face);
            Approach(solo, spot, -line.Face);
            Assert.IsTrue(solo.Handle(false, true), solo.Prompt);
            Assert.AreEqual(Activity.Reading, solo.Guide.State);
            yield return Until(() => Holding(solo, "OpenPaper"), 3);
            Assert.IsFalse(Holding(solo, "FoldedPaper"));
            Assert.IsTrue(solo.Handle(true, false));
            yield return Until(() => solo.Guide == null, 3);
            yield return null;
            Assert.IsFalse(Holding(solo, "OpenPaper") || Holding(solo, "FoldedPaper"));
            Assert.IsFalse(solo.GetComponent<CapsuleCollider>());
            Assert.IsTrue(solo.GetComponent<CharacterController>().enabled);
            Assert.AreSame(solo.gameObject, game.Player);
        }

        [UnityTest]
        public IEnumerator LiveSoloLetterSeatCrumbsAndWindowUseTheStationMarkers()
        {
            var solo = OpenSolo();
            yield return null;
            float prior = Time.timeScale;
            try
            {
                Time.timeScale = 2;
                foreach (var stop in new[] { Errand.Post, Errand.Bench, Errand.Window })
                {
                    var line = Crowd.Lines[(int)stop];
                    Approach(solo, line.Front, stop == Errand.Bench ? -line.Face : line.Face);
                    Assert.IsTrue(solo.Handle(false, true), solo.Prompt);
                    yield return Until(() => solo.Guide?.Aligned == true, 8);
                    var anim = solo.GetComponent<Animator>();
                    yield return Until(() => anim.GetCurrentAnimatorStateInfo(0).shortNameHash ==
                        Walker.Triggers[(int)stop], 4);
                    if (stop == Errand.Post) yield return Until(() => Holding(solo, "StampedLetter"), 2);
                    if (stop == Errand.Bench) yield return Until(() => Holding(solo, "Crumb"), 4);
                    yield return Until(() => solo.Guide == null, 10);
                    yield return null;
                    Assert.IsFalse(Holding(solo, "StampedLetter") || Holding(solo, "Crumb"));
                    Assert.Zero(line.Count);
                    Assert.IsTrue(solo.GetComponent<HumanMotor>().enabled);
                }
            }
            finally { Time.timeScale = prior; }
        }

        [UnityTest]
        public IEnumerator LiveSoloSwitchingTeamsReleasesTheTicket()
        {
            var solo = OpenSolo();
            yield return null;
            var line = Crowd.Lines[(int)Errand.Paper];
            Approach(solo, line.Front, line.Face);
            Assert.IsTrue(solo.Handle(true, true));
            var guide = solo.Guide;
            Assert.IsNotNull(guide);
            game.Choose(TeamTest.Team.Paloma);
            Assert.Zero(line.Count);
            Assert.IsFalse(Crowd.People.Contains(guide));
            Assert.IsFalse(game.Player.GetComponent<SoloErrands>());
            yield return null;
            Assert.IsFalse(solo);
        }
    }
}
