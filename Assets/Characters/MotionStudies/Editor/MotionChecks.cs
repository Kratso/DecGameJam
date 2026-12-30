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

            if (!bird)
            {
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                Assert.IsTrue(settings.loopBlendOrientation && settings.loopBlendPositionY &&
                    settings.loopBlendPositionXZ, "Bake the humanoid root channels into the pose.");
            }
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
                animator.runtimeAnimatorController = Controller(bird);
                animator.Rebind();
                if (bird) animator.SetBool("Airborne", true);
                else
                {
                    animator.SetFloat("Speed", 1f);
                    animator.Play("Base Layer.Ground", 0, 0f);
                }
                var skins = obj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotEmpty(skins);
                var positions = new List<Vector3>();
                var left = bird ? null : animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var right = bird ? null : animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Vector3 reference = default;
                for (int i = 0; i <= (bird ? 96 : 128); ++i)
                {
                    float f = i * .5f;
                    // Sampling the clip alone would miss root extraction by the Animator.
                    if (bird) animator.Play("Base Layer.Flight.TakeOff", 0, f / 48f);
                    animator.Update(bird || i == 0 ? 0f : 1f / 120);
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

        [TestCase(false)]
        [TestCase(true)]
        public void AnimatorKeepsTheAuthoredPose(bool bird)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(bird ? Bird : Alba);
                var actual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var sample = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var animator = actual.GetComponent<Animator>();
                var reference = sample.GetComponent<Animator>();
                animator.runtimeAnimatorController = Controller(bird);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                reference.Rebind();
                var clip = Clip(bird);
                Transform[] Bones(Animator rig) => bird
                    ? new[] { "Body", "Body/Head", "Body/Tail", "Body/WingLeft", "Body/WingRight",
                            "Body/LegLeft", "Body/LegRight" }
                        .Select(p => rig.transform.Find(p)).ToArray()
                    : new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftFoot,
                            HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand }
                        .Select(rig.GetBoneTransform).ToArray();
                var driven = Bones(animator);
                var authored = Bones(reference);
                if (bird) animator.SetBool("Airborne", true);
                else animator.SetFloat("Speed", 1f);
                for (int i = 0; i <= (bird ? 48 : 64); ++i)
                {
                    // Evaluate the isolated state, outside the entrance and exit blends.
                    animator.Play(bird ? "Base Layer.Flight.TakeOff" : "Base Layer.Ground",
                        0, i / (bird ? 48f : 64f));
                    animator.Update(0f);
                    Assert.IsTrue(animator.GetCurrentAnimatorClipInfo(0).Any(c => c.clip == clip && c.weight > .99f));
                    clip.SampleAnimation(sample, i / 60f);
                    for (int j = 0; j < driven.Length; ++j)
                    {
                        string at = $"{driven[j].name} at {i}";
                        Assert.Less(Vector3.Distance(driven[j].position, authored[j].position), .001f, at);
                        Assert.Less(Quaternion.Angle(driven[j].rotation, authored[j].rotation), .15f, at);
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static IEnumerable<string> PaceFigures()
        {
            yield return Alba;
            yield return Lead;
            if (AssetDatabase.IsValidFolder(Painted))
            {
                yield return Painted + "/Alba.prefab";
                yield return Painted + "/Bruno.prefab";
            }
        }

        [TestCaseSource(nameof(PaceFigures))]
        public void GroundPreviewKeepsContactAcrossWalkSpeeds(string path)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var mesh = new Mesh();
            try
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                var animator = obj.GetComponent<Animator>();
                animator.runtimeAnimatorController =
                    AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Folder + "WalkPace.controller");
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                var walk = Clip(false);
                var anchor = new Vector3(-2, .4f, 4);
                obj.transform.SetPositionAndRotation(anchor, Quaternion.Euler(0, 105, 0));
                var skins = obj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotEmpty(skins);
                var vertices = new List<Vector3>();
                const float dt = 1f / 60;
                animator.Play("Base Layer.Ground", 0, 0f);
                foreach (float speed in new[] { .1f, .3f, .61f, .93f, 1.13f, 1.4f, 1.59f, 1.6f, 0f })
                {
                    // Same speed mapping and smoothing as PedestrianVisual.Stride.
                    float blend = speed < .93f ? speed / .93f : 1 + (speed - .93f) / (2.85f - .93f);
                    for (int i = 0; i < 120; ++i)
                    {
                        animator.SetFloat("Speed", blend, .08f, dt);
                        animator.Update(dt);
                        Assert.Less(Vector3.Distance(anchor, obj.transform.position), .00001f);
                        if (i >= 55 && speed >= .93f)
                        {
                            float weight = animator.GetCurrentAnimatorClipInfo(0)
                                .Where(c => c.clip == walk).Sum(c => c.weight);
                            Assert.Greater(weight, .999f, $"Unexpected run blend at {speed}");
                            float seconds = 64f / 60 * .93f / speed;
                            Assert.AreEqual(seconds, animator.GetCurrentAnimatorStateInfo(0).length, .001f);
                        }
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(mesh);
                            mesh.GetVertices(vertices);
                            var matrix = skin.transform.localToWorldMatrix;
                            float low = float.MaxValue;
                            foreach (var pt in vertices)
                                low = Mathf.Min(low, matrix.MultiplyPoint3x4(pt).y);
                            Assert.Less(Mathf.Abs(low - anchor.y), .005f,
                                $"{skin.name} at {speed} m/s, frame {i}");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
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
