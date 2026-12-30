using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas.MarketMotion
{
    // Deliberately measure after the original late prop pass and visual fitting.
    public sealed class ObjectContactTests
    {
        Scene stage;

        [SetUp]
        public void Open() => stage = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void Close() => EditorSceneManager.ClosePreviewScene(stage);

        static Transform ObjectOf(Performance a, string name) =>
            a.model.transform.Find(name + "(Clone)");

        static Vector3 Centre(Performance a, bool left)
        {
            var wrist = a.animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var elbow = a.animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            return wrist.position + (wrist.position - elbow.position).normalized * .038f;
        }

        static int Visible(Performance a, string name) =>
            a.model.GetComponentsInChildren<Transform>().Count(c => c.name == name + "(Clone)");

        static void Stop(Performance a, bool keep = false)
        {
            a.animator.SetBool("Reading", false);
            a.animator.SetBool("Sitting", false);
            a.animator.Play("Base Layer.Ground", 0, 0);
            a.animator.Update(.001f);
            a.PoseObjects(keep);
        }

        [TestCase("Alba")]
        [TestCase("Bruno")]
        public void OpenPaperTouchesBothRimsEvenLookingOverThePage(string look)
        {
            using var a = new Performance(Take.Find("H.ReadPaper"), stage, look);
            a.model.transform.SetPositionAndRotation(new Vector3(3, .7f, -8), Quaternion.Euler(0, -117, 0));
            for (int f = 0; f < a.take.frames; ++f)
            {
                a.Seek(f, true);
                var sheet = ObjectOf(a, "OpenPaper");
                Assert.IsTrue(sheet && sheet.gameObject.activeSelf);
                Assert.IsFalse(ObjectOf(a, "FoldedPaper").gameObject.activeSelf);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 grip = sheet.InverseTransformPoint(Centre(a, side < 0));
                    Vector3 rim = new Vector3(side * .2655f, -.041f, -.054f);
                    Assert.AreEqual(.073f, Vector3.Distance(grip, rim), .003f, "Grip at " + f);
                }
            }
        }

        [TestCase(20)]
        [TestCase(60)]
        [TestCase(120)]
        public void WalkingToReadingAndBackShowsOneCopy(int fps)
        {
            using var a = new Performance(Take.Find("H.Walk"), stage, "Alba");
            a.Seek(18, true);
            foreach (bool reading in new[] { true, false })
            {
                a.animator.SetBool("Reading", reading);
                a.animator.SetFloat("Speed", reading ? 0 : 1);
                for (int i = 0; i < fps / 2; i++)
                {
                    a.animator.Update(1f / fps);
                    a.PoseObjects(!reading);
                    Assert.AreEqual(1, Visible(a, "OpenPaper") + Visible(a, "FoldedPaper"));
                }
                Assert.AreEqual(reading ? 1 : 0, Visible(a, "OpenPaper"));
                var prop = ObjectOf(a, reading ? "OpenPaper" : "FoldedPaper");
                Assert.Less((prop.localScale - Vector3.one).sqrMagnitude, .00001f);
            }
            Stop(a);
            Assert.AreEqual(0, Visible(a, "FoldedPaper"));
        }

        [Test]
        public void PurchaseClearsBothPilesAndWaitsForTheExternalCarryDecision()
        {
            using var a = new Performance(Take.Find("H.BuyPaper"), stage, "Alba");
            var folded = new Bounds(Vector3.zero, new Vector3(.268f, .241f, .0168f));
            for (int f = 0; f <= 126; f++)
            {
                a.Seek(f);
                Transform prop = ObjectOf(a, "FoldedPaper");
                Assert.IsTrue(prop && prop.gameObject.activeSelf);
                if (f >= 66)
                {
                    float reach = Mathf.Sqrt(folded.SqrDistance(prop.InverseTransformPoint(Centre(a, true))));
                    Assert.That(reach, Is.InRange(.060f, .079f), "Frame " + f);
                }
                foreach (int side in new[] { -1, 1 })
                foreach (int edge in new[] { -1, 1 })
                {
                    var p = prop.TransformPoint(side * .134f, edge * .1205f, 0);
                    Assert.IsTrue(p.z < .84f || Mathf.Abs(p.x) < .15f ||
                        p.y > (p.x < 0 ? 1.34f : 1.22f), "Touches a stack at " + f);
                }
            }
            a.Seek(65);
            Stop(a);
            Assert.AreEqual(0, Visible(a, "FoldedPaper"));
            a.Seek(66);
            Stop(a, true);
            Assert.AreEqual(1, Visible(a, "FoldedPaper"));
        }

        [Test]
        public void EnvelopeReachesSlotBeforeReleaseAndCleansUpOnExit()
        {
            using var a = new Performance(Take.Find("H.PostLetter"), stage, "Bruno");
            a.Seek(35);
            Stop(a);
            Assert.AreEqual(0, Visible(a, "StampedLetter"));
            a.Seek(63);
            var letter = ObjectOf(a, "StampedLetter");
            Assert.IsTrue(letter.gameObject.activeSelf);
            Assert.AreEqual(1.475f, letter.localPosition.y, .012f);
            Assert.Greater(letter.localPosition.z + .0825f, .57f);
            Assert.Greater(Vector3.Dot(letter.forward, Vector3.down), .99f);
            a.Seek(82);
            Assert.AreEqual(1, Visible(a, "StampedLetter"));
            Assert.Greater(letter.localPosition.z - .0825f, .61f);
            a.Seek(83);
            Assert.AreEqual(0, Visible(a, "StampedLetter"));
            Stop(a);
            Assert.AreEqual(0, Visible(a, "StampedLetter"));
        }

        [TestCase(57f)]
        [TestCase(144f)]
        [TestCase(235.2f)]
        public void FeedLaunchesFromTheWristAndCleansUpEvenWhenScrubbed(float frame)
        {
            using var a = new Performance(Take.Find("H.Feed"), stage, "Bruno");
            a.Seek(frame - 1);
            Assert.AreEqual(0, Visible(a, "Crumb"));
            a.Seek(frame + .3f);
            var piece = ObjectOf(a, "Crumb");
            var wrist = a.animator.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.IsTrue(piece && piece.gameObject.activeSelf);
            Assert.Less(Vector3.Distance(piece.position, wrist.position), .05f);
            a.Seek(frame + 12);
            Assert.AreEqual(8, Visible(a, "Crumb"));
            a.Seek(0);
            Assert.AreEqual(0, Visible(a, "Crumb"));
            a.Seek(frame + 12);
            Assert.AreEqual(8, Visible(a, "Crumb"));
            Stop(a);
            Assert.AreEqual(0, Visible(a, "Crumb"));
        }

        [Test]
        public void WardrobeRequiresOneCompleteConfirmation()
        {
            using var a = new Performance(Take.Find("H.ChangeOutfit"), stage, "Alba");
            var before = a.model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => s.sharedMesh).ToArray();
            Mesh[] Meshes() => a.model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Select(s => s.sharedMesh).ToArray();
            a.Seek(179);
            Stop(a);
            CollectionAssert.AreEqual(before, Meshes());
            a.Seek(180);
            if (a.fitting.Available)
            {
                Assert.AreEqual(3, before.Length);
                Assert.IsFalse(before.Intersect(Meshes()).Any());
            }
            else CollectionAssert.AreEqual(before, Meshes());
            a.fitting.Confirm(false);
            CollectionAssert.AreEqual(before, Meshes());
        }
    }
}
