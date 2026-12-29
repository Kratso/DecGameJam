#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HumanosVsPalomas.MarketMotion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator LivePreviewUsesEveryRealClipAndRestoresSoloVisit()
        {
            var solo = OpenSolo();
            yield return null;
            var line = Crowd.Lines[(int)Errand.Paper];
            Approach(solo, line.Front, line.Face);
            Assert.IsTrue(solo.Handle(false, true));
            var guide = solo.Guide;
            var ticket = guide.Ticket;
            var clock = Time.timeScale;
            var view = Camera.main;
            var viewport = view.rect;
            var fov = view.fieldOfView;
            var pose = new Pose(view.transform.position, view.transform.rotation);
            var prior = AudioListener.pause;
            // The headless runner pauses controls on focus loss. Enter from live play explicitly.
            game.ShowMenu(false);
            Assert.IsFalse(game.MenuOpen);
            var seen = new HashSet<string>();
            game.TogglePreview();
            var room = game.Preview;
            try
            {
                Assert.Zero(Time.timeScale);
                Assert.IsFalse(view.GetComponent<ThirdPersonCamera>().enabled);
                for (int i = 0; i < MotionRoom.Shots.Length; ++i)
                {
                    room.Select(i, i);
                    var item = room.Current.Motion;
                    Assert.IsTrue(seen.Add(item.id), item.id);
                    room.Seek(.42f * item.frames);
                    var actor = room.Actor;
                    Assert.IsFalse(actor.applyRootMotion);
                    Assert.IsFalse(actor.GetComponentsInChildren<Collider>().Any(c => c.enabled));
                    Assert.AreEqual(Animator.StringToHash(item.state),
                        actor.GetCurrentAnimatorStateInfo(0).fullPathHash, item.id);
                    Assert.Greater(actor.GetCurrentAnimatorClipInfo(0)
                        .Where(c => c.clip.name == item.Name).Sum(c => c.weight), .99f, item.id);
                    if (item.Name == "ChangeOutfit")
                    {
                        var clothes = actor.GetComponent<MarketOutfit>();
                        Assert.IsFalse(clothes.Changed);
                        room.Seek(item.frames);
                        Assert.IsTrue(clothes.Changed);
                        room.Seek(0);
                        Assert.IsFalse(clothes.Changed);
                    }
                    if (item.Name == "ReadPaper")
                        Assert.IsTrue(actor.transform.Find("OpenPaper(Clone)").gameObject.activeSelf);
                    if (item.Name == "Feed")
                    {
                        room.Seek(80);
                        Assert.IsTrue(actor.transform.Find("Crumb(Clone)").gameObject.activeSelf);
                        room.Seek(0);
                        Assert.IsFalse(actor.transform.Find("Crumb(Clone)").gameObject.activeSelf);
                    }
                    yield return null;
                    Assert.AreSame(guide, solo.Guide);
                    Assert.AreEqual(ticket, guide.Ticket);
                }
                CollectionAssert.AreEquivalent(Take.All.Select(t => t.id), seen);
            }
            finally
            {
                if (game.Preview != null) game.TogglePreview();
            }
            Assert.IsFalse(game.MenuOpen);
            Assert.AreEqual(clock, Time.timeScale);
            Assert.AreEqual(prior, AudioListener.pause);
            Assert.AreEqual(viewport, view.rect);
            Assert.AreEqual(fov, view.fieldOfView);
            Assert.AreEqual(pose.position, view.transform.position);
            Assert.AreEqual(pose.rotation, view.transform.rotation);
            Assert.IsTrue(view.GetComponent<ThirdPersonCamera>().enabled);
            Assert.IsTrue(solo.GetComponent<HumanControls>().enabled);
            Assert.IsTrue(solo.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff));
            yield return Until(() => solo.Carrying && Holding(solo, "FoldedPaper"), 8);
        }

        [UnityTest]
        public IEnumerator LivePreviewAlsoReturnsToMenuAndPigeon()
        {
            game.TogglePreview();
            Assert.AreEqual("H.ReadPaper", game.Preview.Current.Motion.id);
            game.TogglePreview();
            Assert.IsTrue(game.MenuOpen);
            game.Choose(TeamTest.Team.Paloma);
            var bird = game.Player;
            game.TogglePreview();
            Assert.AreEqual("P.TakeOff", game.Preview.Current.Motion.id);
            yield return null;
            game.TogglePreview();
            Assert.IsTrue(bird.GetComponent<PigeonControls>().enabled);
            Assert.AreEqual(PigeonMotor.Mode.Perch, bird.GetComponent<PigeonMotor>().Current);
        }
    }
}
#endif
