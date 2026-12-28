using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator EveryCanvasBlocksTheHighEyeWhileASideEyeCanKeepTheMark()
        {
            var layout = game.Session.Layout;
            var scene = market.GetPhysicsScene();
            Physics.SyncTransforms();
            var solids = layout.GetComponentsInChildren<Collider>();
            var sight = new MarkSight(scene, solids);
            var view = new List<RoundMarks.Marker>();
            var stalls = layout.GetComponentsInChildren<Transform>().Where(t => t.name == "CoveredStalls").ToArray();
            Assert.AreEqual(6, stalls.Length);
            foreach (var stall in stalls)
            {
                var panels = stall.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "Canvas").ToArray();
                Assert.AreEqual(2, panels.Length);
                foreach (var panel in panels)
                {
                    Vector3 middle = panel.bounds.center;
                    var feet = new Vector3(middle.x, stall.position.y, middle.z);
                    var high = middle + Vector3.up * 2;
                    var side = feet + Vector3.up * 1.6f + stall.right;
                    Assert.IsFalse(sight.Visible(high, feet), $"high eye at {middle}");
                    Assert.IsTrue(sight.Visible(side, feet), $"side eye at {middle}");
                    var withoutPanel = new MarkSight(scene, solids.Where(c => c != panel));
                    Assert.IsTrue(withoutPanel.Visible(high, feet), $"panel control at {middle}");

                    var seats = new ulong[] { 1, 2, 0 };
                    var match = new MatchRound(1, 0, seats, 2, null);
                    foreach (ulong seat in seats) match.Loaded(1, seat, 0);
                    match.Step(1, match.Starts);
                    var marks = new RoundMarks(match, seats, sight.Visible);
                    var eyes = new Dictionary<ulong, Vector3> { [1] = high, [2] = side };
                    var shopper = new DiveBody(1, 1, 0, feet, feet);
                    Assert.IsTrue(marks.Observe(1, match.Now, eyes, new[] { shopper }));
                    Assert.IsFalse(marks.Select(1, 1, 1, match.Now, shopper.Visit));
                    Assert.IsTrue(marks.Select(1, 2, 1, match.Now, shopper.Visit));
                    marks.ForViewer(1, view);
                    Assert.AreEqual(feet, view.Single().Point);
                    eyes[2] = high;
                    match.Step(1, match.Now + 1);
                    var moved = feet + stall.forward * .1f;
                    var hidden = new DiveBody(1, 1, 0, feet, moved);
                    Assert.IsTrue(marks.Observe(1, match.Now, eyes, new[] { hidden }));
                    marks.ForViewer(2, view);
                    Assert.AreEqual(match.Now + 90, view.Single().Expires);
                    Assert.AreEqual(feet, view[0].Point);
                    eyes[1] = side;
                    match.Step(1, match.Now + 1);
                    Assert.IsTrue(marks.Observe(1, match.Now, eyes, new[] { hidden }));
                    marks.ForViewer(2, view);
                    Assert.IsTrue(view.Single().Live);
                    Assert.AreEqual(moved, view[0].Point);
                    match.Abort(MatchRound.Stop.Cancelled);
                    marks.ForViewer(2, view);
                    Assert.IsEmpty(view);
                }
            }
            yield return null;
        }
    }

    public sealed class MarkSightTests
    {
        Scene scene;

        [SetUp]
        public void Open() => scene = SceneManager.CreateScene("Sight tests",
            new CreateSceneParameters(LocalPhysicsMode.Physics3D));

        [UnityTearDown]
        public IEnumerator Close()
        {
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        BoxCollider Panel(Vector3 centre)
        {
            var go = new GameObject("Sight panel");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = centre;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(.1f, 4, 2);
            return box;
        }

        [Test]
        public void AnOrbitCameraPeekingPastTheEdgeCannotGrantSight()
        {
            var panel = Panel(new Vector3(2, 1, 0));
            var sight = new MarkSight(scene.GetPhysicsScene(), new[] { panel });
            Physics.SyncTransforms();
            var eye = new Vector3(4, 1.55f, 0);
            Assert.IsFalse(sight.Visible(eye, Vector3.zero));
            Assert.IsTrue(sight.Visible(eye + Vector3.forward * 3, Vector3.zero));
            Assert.IsFalse(sight.Visible(panel.bounds.center, Vector3.zero));
            Assert.IsFalse(sight.Visible(Vector3.positiveInfinity, Vector3.zero));
            Assert.IsFalse(sight.Visible(eye, new Vector3(0, 0, float.NaN)));

            // A low counter hides the lower sample but leaves the head visible.
            panel.size = new Vector3(.1f, .8f, 2);
            Physics.SyncTransforms();
            Assert.IsTrue(sight.Visible(eye, Vector3.zero));
        }

        [Test]
        public void FullRayAndOverlapBuffersCannotHideTheOnlySolid()
        {
            var eye = new Vector3(12, 1.5f, 0);
            var trigger = Panel(new Vector3(3, 1, 0));
            trigger.isTrigger = true;
            var helper = Panel(new Vector3(5, 1, 0));
            helper.gameObject.layer = 2;
            for (int i = 0; i < 24; ++i)
            {
                Panel(new Vector3(1 + .25f * i, 1, 0));
                Panel(eye);
            }
            var wall = Panel(new Vector3(8, 1, 0));
            var sight = new MarkSight(scene.GetPhysicsScene(), new[] { wall, trigger, helper });
            Physics.SyncTransforms();
            Assert.IsFalse(sight.Visible(eye, Vector3.zero));
            wall.transform.position = eye;
            Physics.SyncTransforms();
            Assert.IsFalse(sight.Visible(eye, Vector3.zero));
            wall.enabled = false;
            Physics.SyncTransforms();
            Assert.IsTrue(sight.Visible(eye, Vector3.zero));
        }
    }
}
