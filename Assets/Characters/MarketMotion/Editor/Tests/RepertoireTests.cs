using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    public sealed class RepertoireTests
    {
        Scene stage;

        [SetUp]
        public void Open() => stage = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void Close() => EditorSceneManager.ClosePreviewScene(stage);

        [TestCase(true, 24)]
        [TestCase(false, 26)]
        public void WholeControllerIsRelinked(bool pigeon, int count)
        {
            var takes = Take.All.Where(t => t.Avian == pigeon).ToArray();
            Assert.AreEqual(count, takes.Length);
            Assert.AreEqual(1, takes.Count(t => t.Pilot));
            var original = Performance.Prefab(takes[0], null).GetComponent<Animator>();
            var source = original.runtimeAnimatorController;
            var review = AssetDatabase.LoadAssetAtPath<AnimatorController>(Take.Controller(pigeon));
            Assert.AreNotSame(source, review);
            CollectionAssert.AreEquivalent(source.animationClips.Select(c => c.name).Distinct(),
                takes.Select(t => t.Name));
            CollectionAssert.AreEquivalent(takes.Select(t => t.Clip), review.animationClips.Distinct());
            Assert.IsFalse(source.animationClips.Intersect(review.animationClips).Any());
            foreach (var t in takes)
            {
                var clip = t.Clip;
                Assert.IsTrue(clip && clip.isHumanMotion != pigeon, t.id);
                Assert.AreEqual(t.Name, clip.name);
                Assert.AreEqual(60, clip.frameRate);
                Assert.AreEqual(t.frames, clip.length * 60, .001, t.id);
                Assert.AreEqual(t.cycle, clip.isLooping, t.id);
                Assert.IsEmpty(clip.events, "No local gameplay events on " + t.id);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                if (!pigeon)
                    Assert.IsTrue(settings.loopBlendOrientation && settings.loopBlendPositionY &&
                        settings.loopBlendPositionXZ, "Preserve hip travel through the Animator on " + t.id);
                var bindings = AnimationUtility.GetCurveBindings(clip);
                Assert.IsNotEmpty(bindings);
                foreach (var binding in bindings)
                {
                    if (pigeon)
                    {
                        Assert.AreEqual(typeof(Transform), binding.type);
                        bool jaw = t.id == "P.Peck" && binding.path == "Body/Head/BeakLower";
                        Assert.IsTrue(jaw || (binding.path.Length > 0 && original.transform.Find(binding.path)),
                            binding.path);
                        Assert.IsFalse(binding.path.Contains("Key") || binding.propertyName.Contains("Scale"));
                    }
                    else
                    {
                        Assert.AreEqual(typeof(Animator), binding.type);
                        Assert.AreEqual("", binding.path);
                    }
                    if (!t.cycle) continue;
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    Assert.AreEqual(curve.Evaluate(0), curve.Evaluate(clip.length), .0002, t.id);
                }
            }
        }

        [Test]
        public void RealAnimatorVisitsEveryTakeWithoutMovingTheMotor()
        {
            var layers = new List<AnimatorClipInfo>();
            foreach (var t in Take.All)
            {
                using var a = new Performance(t, stage, t.Avian ? "Paloma" : "Alba");
                var origin = new Vector3(3.2f, .85f, -7.3f);
                var turn = Quaternion.Euler(0, 62, 0);
                var root = a.model.transform;
                root.SetPositionAndRotation(origin, turn);
                a.Seek(.41f * t.frames);
                Assert.IsTrue(a.animator.GetCurrentAnimatorStateInfo(0).IsName(t.state), t.id);
                a.animator.GetCurrentAnimatorClipInfo(0, layers);
                var expected = t.Clip;
                Assert.Greater(layers.Where(p => p.clip == expected).Sum(p => p.weight), .999f, t.id);
                Assert.Less(Vector3.Distance(origin, root.position), .0001f, t.id);
                Assert.Less(Quaternion.Angle(root.rotation, turn), .05f, t.id);
            }
        }

        // Raw SampleAnimation omits seat, sole, hair and bag corrections. Sample the live
        // state through the Animator and include the short landing and fall overshoots.
        [TestCase("Alba")]
        [TestCase("Bruno")]
        [TestCase("Ines")]
        [TestCase("Lena")]
        [TestCase("Nico")]
        [TestCase("Rosa")]
        [TestCase("Paloma")]
        public void AnimatedMeshesStayInsideTheirBoundsAndClearTheGround(string look)
        {
            bool bird = look == "Paloma";
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                foreach (var t in Take.All.Where(t => t.Avian == bird))
                {
                    if (!bird && look != "Alba" && look != "Bruno" &&
                        t.Name != "Fall" && t.Name != "Down" && t.Name != "GetUp") continue;
                    using var actor = new Performance(t, stage, look);
                    var lods = actor.model.GetComponent<LODGroup>().GetLODs();
                    int steps = bird || t.Name == "Fall" ? t.frames : 8;
                    for (int step = 0; step <= steps; step++)
                    {
                        actor.Seek(t.frames * step / (float)steps);
                        foreach (var lod in lods)
                        {
                            var skin = (SkinnedMeshRenderer)lod.renderers.Single();
                            skin.BakeMesh(mesh);
                            mesh.RecalculateBounds();
                            var bounds = mesh.bounds;
                            if (!skin.localBounds.Contains(bounds.min) || !skin.localBounds.Contains(bounds.max))
                                Assert.Fail($"{skin.name} {t.id} at {step}/{steps} extends from " +
                                    $"{bounds.min:F4} to {bounds.max:F4} outside {skin.localBounds:F4}");
                            var matrix = skin.localToWorldMatrix;
                            mesh.GetVertices(vertices);
                            foreach (var v in vertices)
                                if (matrix.MultiplyPoint3x4(v).y < -.005f)
                                    Assert.Fail($"{skin.name} {t.id} at {step}/{steps} below the floor.");
                        }
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [TestCase(.93f)]
        [TestCase(1.40f)]
        [TestCase(2.85f)]
        public void GroundSpeedChoosesExpectedGaitAndClearsTheFloor(float velocity)
        {
            var t = Take.Find(velocity < 2 ? "H.Walk" : "H.Run");
            using var a = new Performance(t, stage, "Alba");
            var animator = a.animator;
            animator.SetFloat("Speed", 1 + (velocity - .93f) / (2.85f - .93f));
            var lods = a.model.GetComponentInChildren<LODGroup>();
            var skin = lods ? (SkinnedMeshRenderer)lods.GetLODs()[0].renderers[0] :
                a.model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            var clip = t.Clip;
            try
            {
                for (int i = 0; i < t.frames; ++i)
                {
                    a.Seek(i);
                    var sample = animator.GetCurrentAnimatorClipInfo(0);
                    Assert.Greater(sample.Where(c => c.clip == clip).Sum(c => c.weight), .999f);
                    skin.BakeMesh(mesh);
                    mesh.GetVertices(verts);
                    var world = skin.transform.localToWorldMatrix;
                    float floor = float.MaxValue;
                    foreach (var v in verts) floor = Mathf.Min(floor, world.MultiplyPoint3x4(v).y);
                    Assert.GreaterOrEqual(floor, -.005f, t.id + " frame " + i);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [TestCase("Reading", 20)]
        [TestCase("Reading", 120)]
        [TestCase("Waiting", 30)]
        [TestCase("Waiting", 60)]
        public void WalkingOutOfAnErrandKeepsTheBlendedShoeAboveThePaving(string gesture, int fps)
        {
            using var a = new Performance(Take.Find("H.Walk"), stage, "Alba");
            var lods = a.model.GetComponentInChildren<LODGroup>();
            var skin = lods ? (SkinnedMeshRenderer)lods.GetLODs()[0].renderers[0] :
                a.model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            try
            {
                a.Seek(18);
                float low = float.MaxValue;
                for (int step = 0; step < 2 * fps; step++)
                {
                    bool busy = step >= fps / 6 && step < fps;
                    a.animator.SetBool(gesture, busy);
                    a.animator.SetFloat("Speed", busy ? 0 : 1);
                    a.animator.Update(1f / fps);
                    a.PoseObjects(!busy && gesture == "Reading");
                    skin.BakeMesh(mesh);
                    mesh.GetVertices(verts);
                    var world = skin.transform.localToWorldMatrix;
                    foreach (var vertex in verts)
                        low = Mathf.Min(low, world.MultiplyPoint3x4(vertex).y);
                }
                Assert.GreaterOrEqual(low, -.005f, "Check IK on both ends of " + gesture);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TerminalFallStaysDownUntilExplicitGalleryRecovery()
        {
            using var a = new Performance(Take.Find("H.Fall"), stage);
            a.Seek(45);
            for (int i = 0; i < 170; ++i) a.animator.Update(1f / 30);
            Assert.IsTrue(a.animator.GetCurrentAnimatorStateInfo(0).IsName(Take.Find("H.Down").state));
            a.animator.SetTrigger("GetUp");
            for (int i = 0; i < 16; ++i) a.animator.Update(1f / 30);
            Assert.IsTrue(a.animator.GetCurrentAnimatorStateInfo(0).IsName(Take.Find("H.GetUp").state));
        }

        [TestCase(20)]
        [TestCase(120)]
        public void FlightAndLandingUseTheExistingPaths(int fps)
        {
            using var a = new Performance(Take.Find("P.Idle"), stage, "Paloma");
            var ai = a.animator;
            void Advance(float seconds)
            {
                for (int j = 0; j < Mathf.RoundToInt(fps * seconds); ++j) ai.Update(1f / fps);
            }
            void At(string key) => Assert.IsTrue(ai.GetCurrentAnimatorStateInfo(0).IsName(Take.Find("P." + key).state), key);
            a.Seek(0);
            ai.SetBool("Perched", true);
            Advance(.32f);
            ai.SetBool("Aiming", true);
            Advance(.38f);
            At("Perch");
            ai.SetBool("Perched", false);
            ai.SetBool("Aiming", false);
            ai.SetBool("Airborne", true);
            Advance(.3f);
            At("TakeOff");
            Advance(.8f);
            At("Fly");
            ai.SetBool("Aiming", true);
            Advance(.3f);
            At("Aim");
            ai.SetBool("Aiming", false);
            Advance(.3f);
            At("Fly");
            ai.SetBool("Airborne", false);
            Advance(.3f);
            At("Land");
            Advance(.95f);
            At("Idle");
        }
    }
}
