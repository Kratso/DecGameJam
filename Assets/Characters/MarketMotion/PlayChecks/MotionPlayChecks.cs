#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    // Test the controller on a real CharacterController and the production motors,
    // away from scene geometry. No network session or changes to the playable prefabs.
    public sealed class MotionPlayChecks
    {
        const string Art = "Assets/Characters/";
        readonly List<GameObject> temporary = new();
        static readonly Vector3 Pad = new(160, 0, 0);
        float previous;

        T Keep<T>(T obj) where T : Component
        {
            temporary.Add(obj.gameObject);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            previous = Time.captureDeltaTime;
            var plane = Keep(new GameObject("Support").AddComponent<BoxCollider>());
            plane.size = new Vector3(150, .4f, 150);
            plane.transform.position = Pad - .2f * Vector3.up;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = previous;
            foreach (var obj in temporary) if (obj) Object.DestroyImmediate(obj);
            temporary.Clear();
        }

        Animator Cast(bool bird)
        {
            string label = bird ? "Paloma" : "Alba";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "PaintedCast/Prefabs/" + label + ".prefab");
            if (!prefab)
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + (bird
                    ? "Paloma01/Paloma01Animated.prefab" : "Neighbours/AlbaAnimated.prefab"));
            var actor = Keep(Object.Instantiate(prefab, Pad, Quaternion.identity).GetComponent<Animator>());
            actor.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                Art + "MarketMotion/" + (bird ? "Pigeon" : "Humans") + ".controller");
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actor.applyRootMotion = false;
            var body = actor.gameObject.AddComponent<CharacterController>();
            body.radius = bird ? .105f : .23f;
            body.height = bird ? .34f : 1.65f;
            body.center = .5f * body.height * Vector3.up;
            body.skinWidth = .005f;
            body.stepOffset = .07f;
            body.minMoveDistance = 0;
            Physics.SyncTransforms();
            return actor;
        }

        static float Weight(Animator a, string name) =>
            a.GetCurrentAnimatorClipInfo(0).Where(c => c.clip.name == name).Sum(c => c.weight);

        [UnityTest]
        public IEnumerator MoveTurnRunStopAndJump([Values(30, 120)] int fps)
        {
            Time.captureDeltaTime = 1f / fps;
            var actor = Cast(false);
            var motor = actor.gameObject.AddComponent<HumanMotor>();
            motor.Move(Vector3.forward, false);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Walk"), .99f);
            Assert.AreEqual(0, Weight(actor, "Run"));
            motor.Move(Vector3.right, true);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Run"), .99f);
            Assert.Greater(Vector3.Dot(actor.transform.forward, Vector3.right), .99f);
            motor.Move(Vector3.zero, false);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Idle"), .99f);
            var parked = actor.transform.position;
            motor.Jump();
            float apex = 0;
            for (int i = 0; i < fps * 1.3f; i++)
            {
                yield return null;
                apex = Mathf.Max(apex, actor.GetBoneTransform(HumanBodyBones.Hips).position.y - parked.y);
                Assert.Less(Vector3.Distance(actor.transform.position, parked), .005f);
            }
            Assert.Greater(apex, .99f);
            Assert.Greater(Weight(actor, "Idle"), .99f);
        }

        [UnityTest]
        public IEnumerator BirdWalkRunStopAndLand([Values(30, 120)] int fps)
        {
            Time.captureDeltaTime = 1f / fps;
            var actor = Cast(true);
            var motor = actor.gameObject.AddComponent<PigeonMotor>();
            motor.Move(Vector3.forward, 0, false);
            var leg = actor.transform.Find("Body/LegLeft");
            float planted = 0, slip = 0;
            int samples = 0;
            bool held = false;
            for (int i = 0; i < fps * 2; i++)
            {
                yield return null;
                if (i < fps) continue;
                Assert.Greater(Weight(actor, "Walk"), .995f);
                float phase = Mathf.Repeat(actor.GetCurrentAnimatorStateInfo(0).normalizedTime, 1);
                // Middle of left support. Exclude both the heel roll and toe-off.
                if (phase < .14f || phase > .36f)
                {
                    held = false;
                    continue;
                }
                if (!held) planted = leg.position.z;
                else
                {
                    slip = Mathf.Max(slip, Mathf.Abs(leg.position.z - planted));
                    ++samples;
                }
                held = true;
            }
            Assert.Greater(samples, 0);
            Assert.Less(slip, .002f, "Left support drift at the motor's walking speed");
            motor.Move(Vector3.forward, 0, true);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Run"), .99f);
            motor.Move(Vector3.zero, 0, false);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Idle"), .99f);
            motor.TakeOff();
            motor.Move(Vector3.forward, 1, false);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(actor.transform.position.y, Pad.y + 1);
            motor.Move(Vector3.zero, -1, false);
            bool land = false;
            for (int i = 0; i < 4 * fps; i++)
            {
                yield return null;
                land |= Weight(actor, "Land") > .85f;
                Assert.GreaterOrEqual(actor.transform.position.y, Pad.y - .005f);
            }
            Assert.IsTrue(land);
            Assert.AreEqual(PigeonMotor.Mode.Ground, motor.Current);
            Assert.Greater(Weight(actor, "Idle"), .99f);
        }

        [UnityTest]
        public IEnumerator PerchTakeOffCircleAimDiveAndRecover([Values(30, 120)] int fps)
        {
            Time.captureDeltaTime = 1f / fps;
            var actor = Cast(true);
            var motor = actor.gameObject.AddComponent<PigeonMotor>();
            var post = Keep(new GameObject("Perch").transform);
            post.position = Pad + Vector3.up * 8.25f;
            motor.PerchAt(post);
            for (int i = 0; i < fps / 2; i++) yield return null;
            Assert.Greater(Weight(actor, "Perch"), .99f);
            var target = Pad + Vector3.forward * 10;
            Assert.IsTrue(motor.Aim(target, out _));
            for (int i = 0; i < fps / 4; i++) yield return null;
            Assert.AreEqual(post.position, actor.transform.position);
            Assert.Greater(Weight(actor, "Perch"), .99f);
            motor.StopAiming();
            motor.TakeOff();
            motor.Move(Vector3.forward, 0, false);
            for (int i = 0; i < fps / 3; i++) yield return null;
            Assert.Greater(Weight(actor, "TakeOff"), .99f);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.IsTrue(actor.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Flight.Fly"));
            motor.Move(Vector3.zero, 0, false);
            for (int i = 0; i < fps; i++) yield return null;
            Assert.Greater(Weight(actor, "Glide"), .97f);
            target = actor.transform.position + 9 * actor.transform.forward;
            target.y = 0;
            for (int i = 0; i < fps / 3; i++)
            {
                Assert.IsTrue(motor.Aim(target, out _));
                yield return null;
            }
            Assert.Greater(Weight(actor, "Aim"), .99f);
            motor.ReleaseDive();
            Assert.AreEqual(PigeonMotor.Mode.Dive, motor.Current);
            bool dive = false, recovering = false;
            for (int i = 0; i < fps * 2; i++)
            {
                yield return null;
                dive |= Weight(actor, "Dive") > .85f;
                recovering |= Weight(actor, "PullUp") > .85f;
                Assert.Greater(actor.transform.position.y, -.01f);
            }
            Assert.IsTrue(dive && recovering);
            Assert.IsFalse(motor.CanAim);
            Assert.AreEqual(1, actor.speed, .001f);
        }
    }
}
#endif
