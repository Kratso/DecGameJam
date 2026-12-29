using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas.Editor
{
    public static class CharacterAnimationChecks
    {
        [MenuItem("Humanos vs Palomas/Legacy/Check character animations")]
        public static void Verify()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                int human = Inspect(preview, "Human01", true, "ReadPaper", "Wait", "Seated", "Down");
                int pigeon = Inspect(preview, "Paloma01", false, "Hover", "Glide", "Perch", "Aim");
                Debug.Log($"Character animations passed. Human01 has {human} clips and Paloma01 has {pigeon}.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static int Inspect(Scene scene, string name, bool human, params string[] otherLoops)
        {
            string folder = $"Assets/Characters/{name}";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{name}Animated.prefab");
            Require(asset, $"Missing {name} animated prefab.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            var animator = model.GetComponent<Animator>();
            Require(animator && !animator.applyRootMotion, $"Expected an in-place Animator on {name}.");
            if (human)
                Require(animator.avatar && animator.avatar.isHuman && animator.avatar.isValid,
                    $"{name} needs a valid Humanoid avatar.");

            var controller = animator.runtimeAnimatorController as AnimatorController;
            Require(controller, $"Missing {name} controller.");
            var root = controller.layers[0].stateMachine;
            Require(root.defaultState && root.defaultState.name == "Ground", $"Check the {name} entry state.");
            var states = States(root).ToArray();
            foreach (var state in states)
            {
                Require(state.motion, $"{name}/{state.name} is missing its motion.");
                Require(state.transitions.Length != 0 && state.transitions.All(t => t && t.destinationState),
                    $"{name}/{state.name} has an invalid exit.");
            }

            var loops = new HashSet<string>(otherLoops) { "Idle", "Walk", "Run", "Fly" };
            var clips = controller.animationClips.Distinct().ToArray();
            var registered = new HashSet<string>(clips.Select(c => c.name));
            Require(registered.IsSupersetOf(loops) && registered.Contains("TakeOff") && registered.Contains("Land"),
                $"Missing required {name} motion.");
            var assets = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder + "/Animations" });
            Require(clips.Length == registered.Count && assets.Length == clips.Length &&
                    assets.All(id => clips.Contains(AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(id)))),
                $"Check {name} for duplicate names or unassigned clips.");

            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            foreach (var clip in clips)
                InspectClip(model, clip, human, loops.Contains(clip.name));
            return clips.Length;
        }

        static IEnumerable<AnimatorState> States(AnimatorStateMachine machine)
        {
            foreach (var child in machine.states)
                yield return child.state;
            foreach (var group in machine.stateMachines)
                foreach (var state in States(group.stateMachine))
                    yield return state;
        }

        static void InspectClip(GameObject model, AnimationClip clip, bool human, bool loop)
        {
            string label = $"{model.name}/{clip.name}";
            Require(!clip.legacy && clip.humanMotion == human && clip.length > 0 && clip.isLooping == loop,
                $"Check rig, length and loop settings for {label}.");
            bool moves = false;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                bool bound = human
                    ? binding.type == typeof(Animator) && binding.path.Length == 0
                    : binding.type == typeof(Transform) && binding.path.Length > 0 && model.transform.Find(binding.path);
                Require(bound, $"Invalid binding in {label} at {binding.path}/{binding.propertyName}.");
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var keys = curve.keys;
                Require(keys.Length > 0 && keys.All(k => float.IsFinite(k.value)),
                    $"Missing or non-finite key in {label}.");
                if (loop)
                    Require(Mathf.Abs(keys[0].value - keys[keys.Length - 1].value) < 0.0001f,
                        $"Loop seam in {label} at {binding.path}/{binding.propertyName}.");
                moves |= keys.Any(k => Mathf.Abs(k.value - keys[0].value) > 0.0001f);
            }
            Require(moves, $"No motion in {label}.");

            var root = model.transform;
            var parts = model.GetComponentsInChildren<Transform>();
            for (int frame = 0; frame <= 8; ++frame)
            {
                clip.SampleAnimation(model, clip.length * frame / 8f);
                Require(root.localPosition.sqrMagnitude < 0.000001f &&
                        Quaternion.Angle(root.localRotation, Quaternion.identity) < 0.01f,
                    $"Root traveled in {label}.");
                foreach (var part in parts)
                    Require(float.IsFinite(part.localPosition.sqrMagnitude) &&
                            float.IsFinite(Quaternion.Dot(part.localRotation, part.localRotation)),
                        $"Non-finite pose in {label} on {part.name}.");
            }
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
