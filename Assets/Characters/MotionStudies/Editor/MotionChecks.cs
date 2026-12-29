using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using static HumanosVsPalomas.MotionStudies.MotionBake;

namespace HumanosVsPalomas.MotionStudies
{
    // Tests exercise review variants only. Existing scene and prefab references stay unchanged.
    public sealed class MotionChecks
    {
        const string Painted = "Assets/Characters/PaintedCast/Prefabs";
        const string Neighbours = "Assets/Characters/Neighbours";
        const string Lead = "Assets/Characters/Human01/Human01Animated.prefab";

        static AnimationClip Clip(bool bird) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + (bird ? "TakeOff" : "Walk") + ".anim");

        static AnimatorOverrideController Controller(bool bird) =>
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                Folder + (bird ? "TakeOff" : "Walk") + "Review.overrideController");

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyThePilotIsReplaced(bool bird)
        {
            var clip = Clip(bird);
            Assert.IsTrue(clip && clip.humanMotion != bird && clip.isLooping != bird && !clip.legacy);
            Assert.AreEqual(60, clip.frameRate);
            Assert.AreEqual(bird ? 48 : 64, Mathf.RoundToInt(clip.length * clip.frameRate));
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(bird ? Bird : Alba);
            var controller = Controller(bird);
            var live = source.GetComponent<Animator>().runtimeAnimatorController;
            Assert.AreEqual(live, controller.runtimeAnimatorController);
            var entries = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(entries);
            var entry = entries.Single(k => k.Value != null);
            Assert.AreEqual(clip, entry.Value);
            Assert.AreEqual(clip.name, entry.Key.name);
            Assert.AreNotSame(entry.Key, clip);

            var bindings = AnimationUtility.GetCurveBindings(clip);
            Assert.IsNotEmpty(bindings);
            foreach (var binding in bindings)
            {
                if (bird)
                {
                    Assert.AreEqual(typeof(Transform), binding.type);
                    Assert.IsTrue(binding.path == "Body" || binding.path.StartsWith("Body/"));
                    Assert.IsTrue(source.transform.Find(binding.path), binding.path);
                    Assert.IsFalse(binding.propertyName.StartsWith("m_LocalScale"));
                }
                else
                {
                    Assert.AreEqual(typeof(Animator), binding.type);
                    Assert.IsEmpty(binding.path);
                }
                var keys = AnimationUtility.GetEditorCurve(clip, binding).keys;
                Assert.IsTrue(keys.All(k => float.IsFinite(k.value)));
                if (bird) continue;
                Assert.AreEqual(keys[0].value, keys[^1].value, .0001f, binding.propertyName);
                Assert.AreEqual(keys[0].outTangent, keys[^1].inTangent, .001f, binding.propertyName);
            }
        }

        static IEnumerable<string> Figures()
        {
            yield return Lead;
            foreach (string folder in new[] { Neighbours, Painted })
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                    yield return AssetDatabase.GUIDToAssetPath(guid);
            }
        }

        [TestCaseSource(nameof(Figures))]
        public void ContactsAndBounds(string path)
        {
            bool bird = path.EndsWith("/Paloma.prefab");
            bool painted = path.StartsWith(Painted);
            var scene = EditorSceneManager.NewPreviewScene();
            var mesh = new Mesh();
            try
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                var animator = obj.GetComponent<Animator>();
                Assert.IsFalse(animator.applyRootMotion);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                var clip = Clip(bird);
                var skins = obj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotEmpty(skins);
                var positions = new List<Vector3>();
                var left = bird ? null : animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var right = bird ? null : animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Vector3 reference = default;
                for (int i = 0; i <= (bird ? 96 : 128); ++i)
                {
                    float f = i * .5f;
                    clip.SampleAnimation(obj, f / 60);
                    Assert.Less(obj.transform.localPosition.sqrMagnitude, 1e-8f);
                    Assert.Less(Quaternion.Angle(obj.transform.localRotation, Quaternion.identity), .01f);
                    if (!bird)
                    {
                        // Each half-cycle has a flat part. Feet cancel exactly the travel of the motor.
                        var foot = f < 32 ? left : right;
                        float step = f % 32;
                        var plant = foot.position + Vector3.forward * (.93f * step / 60f);
                        if (step == 5) reference = plant;
                        if (step >= 5 && step <= 25)
                            Assert.Less(Vector3.Distance(plant, reference), .002f, $"Sliding shoe at {f}");
                    }
                    if (!painted && path != Alba && path != Lead && i % 4 != 0) continue;
                    foreach (var skin in skins)
                    {
                        skin.BakeMesh(mesh);
                        mesh.GetVertices(positions);
                        var bounds = skin.localBounds;
                        var toWorld = skin.transform.localToWorldMatrix;
                        float low = float.MaxValue;
                        foreach (var point in positions)
                        {
                            if (!float.IsFinite(point.sqrMagnitude) || !bounds.Contains(point))
                                Assert.Fail($"Invalid vertex or clipping bounds in {skin.name} at {f}");
                            low = Mathf.Min(low, toWorld.MultiplyPoint3x4(point).y);
                        }
                        Assert.GreaterOrEqual(low, -.005f, $"{skin.name} under floor at {f}");
                        if (!bird || f <= 8) Assert.LessOrEqual(low, .005f, $"{skin.name} floats at {f}");
                        if (bird && f >= 16) Assert.Greater(low, .05f, $"Lost lift at {f}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void WalkPlaysAtTheMotorAnchor()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Alba), scene);
                var anim = obj.GetComponent<Animator>();
                anim.runtimeAnimatorController = Controller(false);
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind();
                anim.SetFloat("Speed", 1f);
                anim.Play("Base Layer.Ground", 0, 0f);
                anim.Update(0f);
                var walk = Clip(false);
                var foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var origin = foot.position;
                float high = origin.y;
                for (int i = 0; i < 64; ++i)
                {
                    anim.Update(1f / 60);
                    high = Mathf.Max(high, foot.position.y);
                    Assert.Less(obj.transform.localPosition.sqrMagnitude, 1e-8f);
                    Assert.IsTrue(anim.GetCurrentAnimatorClipInfo(0).Any(c => c.clip == walk && c.weight > .99f));
                }
                Assert.Greater(high - origin.y, .02f, "No passing foot");
                Assert.Less(Vector3.Distance(foot.position, origin), .002f, "Unexpected stride duration");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase("Left")]
        [TestCase("Right")]
        public void RigidWingClearsPavement(string side)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Bird), scene);
                var wing = obj.transform.Find("Body/Wing" + side);
                var leg = obj.transform.Find("Body/Leg" + side);
                var vertices = wing.GetComponent<MeshFilter>().sharedMesh.vertices;
                Assert.IsNotEmpty(vertices);
                var clip = Clip(true);
                clip.SampleAnimation(obj, 0);
                var folded = wing.localRotation;
                var planted = leg.position;
                float high = 0;
                for (int i = 0; i <= 96; i++)
                {
                    clip.SampleAnimation(obj, i / 120f);
                    var toWorld = wing.localToWorldMatrix;
                    float low = float.MaxValue;
                    foreach (var vertex in vertices) low = Mathf.Min(low, toWorld.MultiplyPoint3x4(vertex).y);
                    Assert.Greater(low, 0f, $"Wing below ground at {i * .5f}");
                    high = Mathf.Max(high, Quaternion.Angle(wing.localRotation, folded));
                    if (i <= 16) Assert.Less(Vector3.Distance(leg.position, planted), .001f);
                    if (i == 32) Assert.Greater(leg.position.y - planted.y, .05f);
                }
                Assert.Greater(high, 90f, "Wing stayed folded");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(false, 30)]
        [TestCase(true, 30)]
        [TestCase(false, 60)]
        [TestCase(true, 60)]
        public void LaunchToFlight(bool perch, int fps)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Bird), scene);
                var anim = obj.GetComponent<Animator>();
                anim.runtimeAnimatorController = Controller(true);
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind();
                anim.SetBool("Perched", perch);
                for (int i = 0; i < fps; i++) anim.Update(1f / fps);
                Assert.AreEqual(Animator.StringToHash(perch ? "Perch" : "Ground"),
                    anim.GetCurrentAnimatorStateInfo(0).shortNameHash);
                anim.SetBool("Airborne", true);
                anim.SetBool("Perched", false);
                var pilot = Clip(true);
                bool takeoff = false;
                for (int i = 0; i < fps; i++)
                {
                    anim.Update(1f / fps);
                    takeoff |= anim.GetCurrentAnimatorClipInfo(0).Any(c => c.clip == pilot);
                    Assert.Less(obj.transform.position.sqrMagnitude, 1e-8f);
                }
                Assert.IsTrue(takeoff);
                Assert.AreEqual(Animator.StringToHash("Fly"), anim.GetCurrentAnimatorStateInfo(0).shortNameHash);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
