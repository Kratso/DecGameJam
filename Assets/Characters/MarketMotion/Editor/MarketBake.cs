using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    // Writes to the same clips and controllers used by players and the crowd.
    public static class MarketBake
    {
        [Serializable] public sealed class Bone
        {
            public string name;
            public Vector3 p;
            public Quaternion r;
        }

        [Serializable] public sealed class Frame { public Bone[] bones; }
        [Serializable] public sealed class Chart { public int fps; public bool loop; public Frame[] frames; }

        [MenuItem("Humanos vs Palomas/Market motion/Rebuild from Blender charts")]
        static void FromFiles()
        {
            var folder = EditorUtility.OpenFolderPanel("Blender pose samples", "", "");
            if (string.IsNullOrEmpty(folder)) return;
            foreach (var take in Take.All.Where(t => !t.Pilot)) Read(folder, take);
            if (!EditorUtility.DisplayDialog("Rebuild the live market animations?",
                "Replace 48 clips used in the game and relink both live controllers. Walk and TakeOff stay intact.",
                "Bake", "Cancel")) return;
            foreach (var take in Take.All.Where(t => !t.Pilot)) Bake(folder, take);
            Relink(false);
            Relink(true);
            AssetDatabase.SaveAssets();
        }

        static Chart Read(string input, Take take)
        {
            var source = Path.Combine(input, take.id + ".json");
            var chart = JsonUtility.FromJson<Chart>(File.ReadAllText(source));
            if (chart.fps != 60 || chart.frames.Length != take.frames + 1 || chart.loop != take.cycle)
                throw new InvalidDataException(take.id + " requires its 60 Hz clock, loop flag and end pose.");
            return chart;
        }

        public static AnimationClip Bake(string input, Take take)
        {
            if (take.Pilot) throw new InvalidOperationException("G2 pilots are read-only.");
            string title = take.Name;
            bool bird = take.Avian;
            var chart = Read(input, take);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(bird ? Take.Bird : Take.Alba);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                var animator = model.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                var clip = new AnimationClip { name = title, frameRate = chart.fps };
                var tracks = new Tracks(chart);
                if (bird)
                    Avian(tracks, chart);
                else
                    Human(tracks, chart, animator);
                tracks.Write(clip, chart.loop);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = chart.loop;
                settings.loopBlend = false;
                // Human body curves include the sway, rise and counter-rotation of the step.
                // With root motion off, the Animator discards these channels unless baked
                // into the pose. Sampling the clip directly bypasses that extraction.
                settings.loopBlendOrientation = !bird;
                settings.loopBlendPositionY = !bird;
                settings.loopBlendPositionXZ = !bird;
                settings.keepOriginalOrientation = true;
                settings.keepOriginalPositionY = true;
                settings.keepOriginalPositionXZ = true;
                settings.startTime = 0;
                settings.stopTime = (chart.frames.Length - 1) / (float)chart.fps;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                var path = take.ClipPath;
                var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (old)
                {
                    EditorUtility.CopySerialized(clip, old);
                    Object.DestroyImmediate(clip);
                    EditorUtility.SetDirty(old);
                    return old;
                }
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        public static IEnumerable<AnimatorState> States(AnimatorStateMachine graph)
        {
            foreach (var child in graph.states) yield return child.state;
            foreach (var nested in graph.stateMachines)
                foreach (var state in States(nested.stateMachine)) yield return state;
        }

        // Copy the graph once, preserving its parameters, interrupts, exit windows and nested paths.
        // Subsequent bakes replace only the motion references and the supported walk band.
        public static AnimatorController Relink(bool bird)
        {
            string path = Take.Controller(bird);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(bird ? Take.Bird : Take.Alba);
                var graph = asset.GetComponent<Animator>().runtimeAnimatorController;
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(graph), path))
                    throw new IOException("Cannot copy " + graph.name);
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            }
            AnimationClip Replacement(Motion old)
            {
                var take = Take.Find((bird ? "P." : "H.") + old.name);
                return take.Clip ? take.Clip : throw new FileNotFoundException(take.ClipPath);
            }

            var layers = controller.layers;
            foreach (var state in States(layers[0].stateMachine))
            {
                if (state.motion is BlendTree tree)
                {
                    if (AssetDatabase.GetAssetPath(tree) != path)
                        throw new InvalidOperationException("Unexpected external tree " + tree.name);
                    if (state.name == "Ground")
                    {
                        tree.useAutomaticThresholds = false;
                        tree.children = WalkingBand(bird);
                    }
                    else
                    {
                        var nodes = tree.children;
                        for (int i = 0; i < nodes.Length; i++)
                            nodes[i].motion = Replacement(nodes[i].motion);
                        tree.children = nodes;
                    }
                    EditorUtility.SetDirty(tree);
                }
                else if (state.motion)
                    state.motion = Replacement(state.motion);
                // An outgoing state owns the blended feet until the transition ends.
                // This also covers walking straight out of reading or waiting.
                if (!bird && !state.behaviours.Any(b => b is SoleContact))
                    state.AddStateMachineBehaviour<SoleContact>();
                if (!bird && (state.name is "Seated" or "Feed" or "SitDown" or "StandUp") &&
                    !state.behaviours.Any(b => b is SeatContact))
                    state.AddStateMachineBehaviour<SeatContact>();
                EditorUtility.SetDirty(state);
            }
            layers[0].iKPass = !bird;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static ChildMotion[] WalkingBand(bool bird)
        {
            ChildMotion Node(string name, float threshold, float rate) => new()
            {
                motion = Take.Find((bird ? "P." : "H.") + name).Clip, threshold = threshold, timeScale = rate,
                directBlendParameter = "Speed"
            };
            var nodes = new List<ChildMotion> { Node("Idle", 0, 1) };
            // The motors report a normalized speed above 1 even at their default walk.
            // Change cadence before entering the run. Extra samples keep the support
            // interval accurate between the two native clip speeds.
            float walk = bird ? .21f : .93f;
            float run = bird ? .58f : 2.85f;
            var speeds = bird ? new[] { .21f, .245f, .28f, .315f, .35f, .37f }
                              : new[] { .93f, 1.13f, 1.25f, 1.40f, 1.50f, 1.60f };
            foreach (float speed in speeds)
                nodes.Add(Node("Walk", 1 + (speed - walk) / (run - walk), speed / walk));
            nodes.Add(Node("Run", 2, 1));
            if (nodes.Any(node => !node.motion)) throw new InvalidDataException("Missing ground clip.");
            return nodes.ToArray();
        }

        static void Human(Tracks tracks, Chart chart, Animator animator)
        {
            // Derive muscle space from a posed mannequin, never from another animation.
            var parts = animator.GetComponentsInChildren<Transform>();
            var bones = chart.frames[0].bones.Select(b => parts.Single(t => t.name == b.name)).ToArray();
            var bind = bones.Select(b => b.rotation).ToArray();
            var muscles = HumanTrait.MuscleName;
            var pose = new HumanPose();
            using var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            for (int i = 0; i < chart.frames.Length; i++)
            {
                var sample = chart.frames[i].bones;
                for (int j = 0; j < bones.Length; j++)
                {
                    if (sample[j].name != bones[j].name) throw new InvalidDataException("Bone order changed.");
                    if (bones[j].name == "Hip") bones[j].position = sample[j].p;
                    bones[j].rotation = sample[j].r * bind[j];
                }
                handler.GetHumanPose(ref pose);
                tracks.Position(i, "", "RootT", pose.bodyPosition);
                tracks.Rotation(i, "", "RootQ", pose.bodyRotation);
                for (int m = 0; m < muscles.Length; m++)
                {
                    int bone = HumanTrait.BoneFromMuscle(m);
                    if (bone < 0 || !animator.GetBoneTransform((HumanBodyBones)bone)) continue;
                    tracks.Add(i, "", muscles[m], pose.muscles[m]);
                }
            }
        }

        static void Avian(Tracks tracks, Chart chart)
        {
            for (int i = 0; i < chart.frames.Length; i++)
            {
                var bones = chart.frames[i].bones;
                var body = bones.Single(b => b.name == "Body");
                var unwind = Quaternion.Inverse(body.r);
                foreach (var b in bones)
                {
                    if (b.name == "BeakLower")
                    {
                        // This optional child exists on the painted bird. Paloma01 keeps a fixed bill.
                        var head = bones.Single(h => h.name == "Head");
                        tracks.Rotation(i, "Body/Head/BeakLower", "m_LocalRotation",
                            Quaternion.Inverse(head.r) * b.r);
                        continue;
                    }
                    bool main = b == body;
                    var path = main ? "Body" : "Body/" + b.name;
                    tracks.Rotation(i, path, "m_LocalRotation", main ? b.r : unwind * b.r);
                    if (b.name != "Head" && b.name != "Tail")
                        tracks.Position(i, path, "m_LocalPosition", main ? b.p : unwind * (b.p - body.p));
                }
            }
        }

        sealed class Tracks
        {
            readonly int count, fps;
            readonly Dictionary<EditorCurveBinding, float[]> values = new();
            readonly Dictionary<string, Quaternion> previous = new();

            public Tracks(Chart chart)
            {
                count = chart.frames.Length;
                fps = chart.fps;
            }

            public void Add(int i, string path, string name, float value)
            {
                if (!float.IsFinite(value)) throw new InvalidDataException(name);
                var type = path.Length == 0 ? typeof(Animator) : typeof(Transform);
                var key = EditorCurveBinding.FloatCurve(path, type, name);
                if (!values.TryGetValue(key, out var track))
                    values.Add(key, track = new float[count]);
                track[i] = value;
            }

            public void Position(int i, string path, string name, Vector3 v)
            {
                Add(i, path, name + ".x", v.x);
                Add(i, path, name + ".y", v.y);
                Add(i, path, name + ".z", v.z);
            }

            public void Rotation(int i, string path, string name, Quaternion q)
            {
                q = q.normalized;
                if (previous.TryGetValue(path, out var last) && Quaternion.Dot(q, last) < 0)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                previous[path] = q;
                Position(i, path, name, new Vector3(q.x, q.y, q.z));
                Add(i, path, name + ".w", q.w);
            }

            // Remove redundant knots, bounding interpolation error between authored frames too.
            static AnimationCurve Reduce(Keyframe[] keys, float tolerance)
            {
                var full = new AnimationCurve(keys);
                var kept = new List<Keyframe> { keys[0] };
                void Fit(int first, int last)
                {
                    if (first + 1 < last)
                    {
                        var segment = new AnimationCurve(keys[first], keys[last]);
                        float worst = tolerance;
                        int split = -1;
                        for (int q = 1; q < (last - first) * 4; q++)
                        {
                            float u = q * .25f / (last - first);
                            float t = Mathf.Lerp(keys[first].time, keys[last].time, u);
                            float error = Mathf.Abs(segment.Evaluate(t) - full.Evaluate(t));
                            if (error <= worst) continue;
                            worst = error;
                            split = Mathf.Clamp(first + Mathf.RoundToInt(q * .25f), first + 1, last - 1);
                        }
                        if (split != -1)
                        {
                            Fit(first, split);
                            Fit(split, last);
                            return;
                        }
                    }
                    kept.Add(keys[last]);
                }
                Fit(0, keys.Length - 1);
                return new AnimationCurve(kept.ToArray());
            }

            public void Write(AnimationClip clip, bool loop)
            {
                var bindings = values.Keys.ToArray();
                var curves = new AnimationCurve[bindings.Length];
                for (int k = 0; k < bindings.Length; k++)
                {
                    var v = values[bindings[k]];
                    if (loop) v[count - 1] = v[0];
                    var keys = new Keyframe[count];
                    for (int f = 0; f < count; f++)
                    {
                        float a = v[f] - v[f == 0 ? (loop ? count - 2 : 0) : f - 1];
                        float b = v[f == count - 1 ? (loop ? 1 : f) : f + 1] - v[f];
                        float slope = a * b <= 0 ? 0 : fps * 2 * a * b / (a + b);
                        keys[f] = new Keyframe(f / (float)fps, v[f], slope, slope);
                    }
                    var property = bindings[k].propertyName;
                    float tolerance = property.StartsWith("Root", StringComparison.Ordinal) ||
                                      property.StartsWith("m_LocalPosition", StringComparison.Ordinal)
                        ? 0.000035f : 0.00014f;
                    curves[k] = Reduce(keys, tolerance);
                }
                AnimationUtility.SetEditorCurves(clip, bindings, curves);
            }
        }
    }
}
