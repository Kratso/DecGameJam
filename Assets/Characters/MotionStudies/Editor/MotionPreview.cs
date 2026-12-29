using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.MotionStudies
{
    // One-click playback of the review assets, entirely inside an Editor preview scene.
    // Keep this file independent of the baker so the local review package works too.
    public sealed class MotionPreview : EditorWindow
    {
        const string Folder = "Assets/Characters/MotionStudies/";
        static readonly string[] Cast = { "Alba", "Bruno", "Paloma" };
        static readonly string[] Paces = { "0,93 m/s", "1,40 m/s" };
        int actor, pace, frame;
        bool playing = true, slow, original, stale, fitShoes;
        double start, offset;
        PreviewRenderUtility preview;
        Animator animator;
        AnimationClip expected;
        SkinnedMeshRenderer skin;
        Mesh mesh;
        readonly List<Vector3> vertices = new();
        readonly List<AnimatorClipInfo> clips = new();
        string outfit;
        bool Bird => actor == 2;
        float Duration => Bird ? .8f : 64f / 60 * (pace == 0 ? 1 : .93f / 1.40f);

        [MenuItem("Humanos vs Palomas/Motion studies/Preview in Animator")]
        static void Open()
        {
            var window = GetWindow<MotionPreview>("El Mercado · G2");
            window.minSize = new Vector2(460, 440);
            window.Show();
        }

        void OnDisable() => ReleasePreview();

        void ReleasePreview()
        {
            if (mesh) DestroyImmediate(mesh);
            preview?.Cleanup();
            preview = null;
            animator = null;
            skin = null;
        }

        void LoadActor()
        {
            ReleasePreview();
            frame = Mathf.Min(frame, Bird ? 48 : 63);
            string look = Cast[actor];
            var prefab = original ? null : AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Characters/PaintedCast/Prefabs/{look}.prefab");
            outfit = prefab ? "Pintado" : "Original";
            // The original boots are longer. Fit their soles even at the walk anchor.
            fitShoes = !Bird && (pace != 0 || !prefab);
            if (!prefab) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Bird
                ? "Assets/Characters/Paloma01/Paloma01Animated.prefab"
                : $"Assets/Characters/Neighbours/{look}Animated.prefab");
            string controller = Bird ? "TakeOffReview.overrideController" :
                fitShoes ? "WalkPace.controller" : "WalkReview.overrideController";
            var graph = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Folder + controller);
            expected = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + (Bird ? "TakeOff" : "Walk") + ".anim");
            if (!prefab || !graph || !expected) return;

            var settings = AnimationUtility.GetAnimationClipSettings(expected);
            stale = !Bird && !(settings.loopBlendOrientation && settings.loopBlendPositionY &&
                settings.loopBlendPositionXZ);
            preview = new PreviewRenderUtility();
            var camera = preview.camera;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, camera.gameObject.scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = graph;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            if (Bird) animator.SetBool("Airborne", true);
            else animator.SetFloat("Speed", pace == 0 ? 1 : 1 + .47f / 1.92f);

            var group = model.GetComponentInChildren<LODGroup>();
            skin = group ? group.GetLODs()[0].renderers[0] as SkinnedMeshRenderer :
                model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin)
            {
                // Several scrubs can occur in one Editor frame. Display the exact
                // baked vertices used to measure contact, bypassing cached skinning.
                if (group) group.enabled = false;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    renderer.enabled = false;
                mesh = new Mesh();
                mesh.MarkDynamic();
                var pose = EditorUtility.CreateGameObjectWithHideFlags("Pose", HideFlags.HideAndDontSave);
                preview.AddSingleGO(pose);
                pose.transform.SetParent(skin.transform, false);
                pose.AddComponent<MeshFilter>().sharedMesh = mesh;
                pose.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            }
            camera.orthographic = true;
            camera.orthographicSize = Bird ? .36f : 1.08f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.82f, .79f, .73f);
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 12f;
            var target = Vector3.up * (Bird ? .244f : .93f);
            camera.transform.position = target + (Bird ? new Vector3(.7f, .4f, 1.5f) : Vector3.right * 3);
            camera.transform.LookAt(target);
            preview.ambientColor = new Color(.6f, .6f, .64f);
            preview.lights[0].transform.rotation = Quaternion.Euler(38, -125, 0);
            preview.lights[0].intensity = 1.25f;
            preview.lights[1].transform.rotation = Quaternion.Euler(23, 45, 0);
            preview.lights[1].intensity = .72f;
            RestartClock();
        }

        void RestartClock()
        {
            offset = Duration * frame / (Bird ? 48 : 64);
            start = EditorApplication.timeSinceStartup;
        }

        void Update()
        {
            if (!playing || !animator) return;
            double seconds = offset + (EditorApplication.timeSinceStartup - start) * (slow ? .5 : 1);
            double t = seconds % (Bird ? 1.2 : Duration);
            int next = Mathf.Clamp(Mathf.FloorToInt((float)(t / Duration) * (Bird ? 48 : 64)), 0, Bird ? 48 : 63);
            if (frame == next) return;
            frame = next;
            Repaint();
        }

        float Evaluate()
        {
            // A zero-time seek skips the IK pass. For fitted shoes, start one
            // sample earlier and advance exactly to the requested phase.
            int first = fitShoes ? (frame + 63) % 64 : frame;
            animator.Play(Bird ? "Base Layer.Flight.TakeOff" : "Base Layer.Ground", 0, first / (Bird ? 48f : 64f));
            animator.Update(0);
            if (fitShoes) animator.Update(Duration / 64);
            if (skin) skin.BakeMesh(mesh);
            animator.GetCurrentAnimatorClipInfo(0, clips);
            float weight = 0;
            foreach (var clip in clips)
                if (clip.clip == expected) weight += clip.weight;
            return weight;
        }

        float SoleMillimetres()
        {
            mesh.GetVertices(vertices);
            var matrix = skin.transform.localToWorldMatrix;
            float y = float.MaxValue;
            foreach (var v in vertices) y = Mathf.Min(y, matrix.MultiplyPoint3x4(v).y);
            return 1000 * (y - animator.transform.position.y);
        }

        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            actor = GUILayout.Toolbar(actor, Cast);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Bird) GUILayout.Label("TakeOff · 0,80 s", EditorStyles.centeredGreyMiniLabel);
                else pace = GUILayout.Toolbar(pace, Paces);
                original = GUILayout.Toggle(original, "Modelo original", GUILayout.Width(122));
            }
            if (EditorGUI.EndChangeCheck() || preview == null) LoadActor();
            if (!animator)
            {
                EditorGUILayout.HelpBox("Falta el personaje o algún recurso de MotionStudies.", MessageType.Error);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pausa" : "Reproducir", GUILayout.Width(90)))
                {
                    playing = !playing;
                    RestartClock();
                }
                EditorGUI.BeginChangeCheck();
                frame = EditorGUILayout.IntSlider(frame, 0, Bird ? 48 : 63);
                if (EditorGUI.EndChangeCheck()) playing = false;
                EditorGUI.BeginChangeCheck();
                slow = GUILayout.Toggle(slow, "½×", GUILayout.Width(50));
                if (EditorGUI.EndChangeCheck()) RestartClock();
            }
            Rect area = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
            Rect info = GUILayoutUtility.GetRect(100, 24, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            float weight = Evaluate();
            preview.BeginPreview(area, GUIStyle.none);
            preview.Render();
            GUI.DrawTexture(area, preview.EndPreview());
            if (!Bird)
            {
                float y = area.yMax - area.height * preview.camera.WorldToViewportPoint(Vector3.zero).y;
                EditorGUI.DrawRect(new Rect(area.x, y, area.width, 1), new Color(.12f, .32f, .27f));
            }
            string support = skin && !Bird ? $"  ·  Suela {SoleMillimetres():F2} mm" : "";
            string label = $"{outfit}  ·  {animator.runtimeAnimatorController.name}  ·  {expected.name} {weight:P0}  ·  F{frame:00}";
            if (stale) GUI.Label(info, "Walk de la revisión 01. Actualiza Walk.anim para recuperar los apoyos.", EditorStyles.boldLabel);
            else GUI.Label(info, label + support, EditorStyles.centeredGreyMiniLabel);
        }
    }
}
