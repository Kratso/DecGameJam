using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        static MatchRound AwningDraw()
        {
            var match = new MatchRound(52, 127, new ulong[] { 1, 2, 0 }, 2, null);
            foreach (ulong seat in new ulong[] { 0, 1, 2 }) match.Loaded(match.Id, seat, 127);
            match.Step(match.Id, match.Starts);
            return match;
        }

        [UnityTest]
        public IEnumerator AwningMaskControlsAllTwelveCanvasPanelsAndLeavesSideSightOpen()
        {
            // Operate on this test's scene instances only. Team 2 owns the moving art.
            var layout = game.Session.Layout;
            var rows = layout.GetComponentsInChildren<Transform>().Where(t => t.name == "CoveredStalls")
                .OrderByDescending(t => t.position.z).ToArray();
            Assert.AreEqual(6, rows.Length);
            var stalls = rows.Take(3).OrderBy(t => t.position.x)
                .Concat(rows.Skip(3).OrderBy(t => t.position.x)).ToArray();
            var cloth = stalls.Select(stall => stall.GetComponentsInChildren<BoxCollider>()
                .Where(c => c.name == "Canvas").ToArray()).ToArray();
            var original = cloth.SelectMany(row => row).ToDictionary(c => c, c => c.enabled);
            var solids = layout.GetComponentsInChildren<Collider>();
            var sight = new MarkSight(market.GetPhysicsScene(), solids);
            var sweep = new DiveSweep(market.GetPhysicsScene(), solids);
            var match = AwningDraw();
            var roofs = new RoundAwnings(match, 53);
            try
            {
                for (int step = 0; step <= 8; ++step)
                {
                    match.Step(match.Id, match.Starts + step * 600);
                    Assert.IsTrue(roofs.TrySample(match.Now, out var pose));
                    for (int i = 0; i < stalls.Length; ++i)
                    {
                        Assert.AreEqual(2, cloth[i].Length);
                        foreach (var panel in cloth[i]) panel.enabled = pose.Covers(i);
                    }
                    Physics.SyncTransforms();
                    for (int i = 0; i < stalls.Length; ++i)
                    {
                        bool covered = roofs.CoveredUntil(i) > match.Now;
                        foreach (var panel in cloth[i])
                        {
                            var centre = panel.transform.TransformPoint(panel.center);
                            var feet = new Vector3(centre.x, stalls[i].position.y, centre.z);
                            var above = centre + Vector3.up * 2;
                            var side = feet + Vector3.up * 1.6f + stalls[i].right;
                            Assert.AreEqual(!covered, sight.Visible(above, feet), $"eye {i} on swap {step}");
                            Assert.IsTrue(sight.Visible(side, feet), $"side {i} on swap {step}");
                            Assert.AreEqual(covered, sweep.Cover(above, Vector3.down * 2.4f) <= 1,
                                $"sweep {i} on swap {step}");
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                foreach (var item in original) item.Key.enabled = item.Value;
                Physics.SyncTransforms();
            }
        }

        [UnityTest]
        public IEnumerator AwningChangeInterceptsOneCommittedDiveAndOpensTheOther()
        {
            var scene = SceneManager.CreateScene("Switch tick", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try
            {
                var match = AwningDraw();
                var roofs = new RoundAwnings(match, 53);
                long exchange = match.Starts + 600;
                match.Step(match.Id, exchange - 2);
                var panels = new BoxCollider[2];
                var targets = new DiveBody[2];
                int[] stalls = { 4, 1 };
                Assert.IsTrue(roofs.TrySample(match.Now, out var opening));
                for (int i = 0; i < 2; ++i)
                {
                    var feet = Vector3.right * (i * 10);
                    targets[i] = new DiveBody((byte)(i + 1), 1, null, feet, feet);
                    var go = new GameObject("Temporary canvas");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = feet + Vector3.up * 3;
                    var box = panels[i] = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(4, .1f, 4);
                    box.enabled = opening.Covers(stalls[i]);
                }
                Physics.SyncTransforms();
                var sight = new MarkSight(scene.GetPhysicsScene(), panels);
                var dives = new RoundDives(match, new DiveSweep(scene.GetPhysicsScene(), panels));
                for (int i = 0; i < 2; ++i)
                {
                    var feet = targets[i].To;
                    Assert.AreEqual(i == 1, sight.Visible(feet + Vector3.up * 5, feet));
                    Assert.AreEqual(Rejection.None, dives.Release(new Dive(match.Id, (ulong)i + 1, 1),
                        PigeonMotor.Mode.Fly, feet + Vector3.up * 4, 0, feet));
                }
                dives.Step(exchange - 1, targets);
                Assert.AreEqual(2, dives.ActiveCount);
                Assert.IsTrue(roofs.TrySample(exchange, out var change));
                for (int i = 0; i < 2; ++i) panels[i].enabled = change.Covers(stalls[i]);
                Physics.SyncTransforms();
                dives.Step(exchange, targets);
                Assert.AreEqual(Contact.Miss, match.ForOwner(2).LastContact);
                Assert.AreEqual(1, dives.ActiveCount);
                Assert.IsTrue(roofs.TrySample(match.Now, out var after));
                Assert.AreEqual(change, after);
                for (int i = 0; i < 2; ++i)
                {
                    var feet = targets[i].To;
                    Assert.AreEqual(i == 0, sight.Visible(feet + Vector3.up * 5, feet));
                    Assert.AreEqual(i == 1, roofs.CoveredUntil(stalls[i]) > match.Now);
                }
                for (int step = 1; step <= 4; ++step) dives.Step(exchange + step, targets);
                Assert.AreEqual(Contact.Neighbour, match.ForOwner(1).LastContact);
                Assert.AreEqual(1, match.Mistakes);
                Assert.Zero(dives.ActiveCount);
            }
            finally
            {
                SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }
    }
}
