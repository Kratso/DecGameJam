using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.PaintedCast
{
    public static class PaintedCastLibrary
    {
        public const string Root = "Assets/Characters/PaintedCast";
        public static readonly string[] Names = {
            "Base", "Alba", "Bruno", "Dani", "Hugo", "Ines", "Iris",
            "Lena", "Leo", "Nico", "Paco", "Rosa", "Violeta", "Paloma"
        };
        public static string Model(string name) => $"{Root}/Models/{name}.fbx";
        public static string Prefab(string name) => $"{Root}/Prefabs/{name}.prefab";
        public static Material Wood => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Surfaces/PaintedWood.mat");
        public static RuntimeAnimatorController Controller(bool bird)
        {
            string path = MarketMotion.Take.Controller(bird);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (!controller) throw new FileNotFoundException(path);
            return controller;
        }

        // Retain the bind avatar and hinge references independently of the live controllers.
        public static Animator Reference(bool bird)
        {
            string model = bird ? "Paloma01" : "Human01";
            return AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Characters/{model}/{model}Animated.prefab").GetComponent<Animator>();
        }

        [MenuItem("Humanos vs Palomas/Painted cast/Rebuild library variants")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Rebuild outside Play Mode.");
            if (!Wood || !Wood.shader || ShaderUtil.ShaderHasError(Wood.shader))
                throw new InvalidOperationException("Check PaintedWood before rebuilding.");
            if (!AssetDatabase.IsValidFolder($"{Root}/Prefabs"))
                AssetDatabase.CreateFolder(Root, "Prefabs");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (string name in Names)
                {
                    bool bird = name == "Paloma";
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model(name));
                    if (!model)
                        throw new FileNotFoundException(Model(name));
                    var root = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                    root.name = name;
                    var source = Reference(bird);
                    if (bird)
                    {
                        // Strip the FBX axis carrier so the pivot hierarchy starts at Body.
                        // Keep the imported mesh references and all world bind transforms.
                        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                        var carrier = root.transform.Find("PigeonRig");
                        var body = carrier.Find("Body");
                        body.SetParent(root.transform, true);
                        body.localRotation = Quaternion.identity;
                        Object.DestroyImmediate(carrier.gameObject);
                    }
                    var animator = root.GetComponent<Animator>();
                    if (!animator)
                        animator = root.AddComponent<Animator>();
                    animator.avatar = source.avatar;
                    animator.runtimeAnimatorController = Controller(bird);
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    var lods = root.AddComponent<LODGroup>();
                    var levels = new LOD[3];
                    var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var tags = new[] { "_Near", "_Mid", "_Far" };
                    float[] thresholds = { .20f, .075f, .002f };
                    if (skins.Length != levels.Length)
                        throw new InvalidOperationException($"Unexpected skin count on {name}");
                    for (int i = 0; i < levels.Length; ++i)
                    {
                        var skin = skins.Single(s => s.name.EndsWith(tags[i], StringComparison.Ordinal));
                        skin.enabled = true;
                        skin.sharedMaterial = Wood;
                        skin.shadowCastingMode = ShadowCastingMode.On;
                        skin.receiveShadows = true;
                        skin.updateWhenOffscreen = false;
                        // Blender's local Z is vertical. Leave room for the pigeon celebration
                        // above the old 0.625 m limit without changing LOD thresholds.
                        var center = skin.transform.InverseTransformPoint(new Vector3(0,bird ? .17f : .89f,0));
                        var size = bird ? new Vector3(.91f, .91f, 1f) : Vector3.one * 2.85f;
                        skin.localBounds = new Bounds(center, size);
                        levels[i] = new LOD(thresholds[i], new Renderer[] { skin });
                    }
                    lods.SetLODs(levels);
                    lods.localReferencePoint = Vector3.up * (bird ? .175f : .875f);
                    lods.size = bird ? .35f : 1.75f;
                    if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab(name)))
                        throw new InvalidOperationException($"Failed to save {name}.");
                    Object.DestroyImmediate(root);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
