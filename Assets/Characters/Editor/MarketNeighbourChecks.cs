using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HumanosVsPalomas.Editor
{
    public static class MarketNeighbourChecks
    {
        const string Folder = "Assets/Characters/Neighbours";
        const string Player = "Assets/Characters/Human01/Human01Animated.prefab";

        [MenuItem("Humanos vs Palomas/Legacy/Check market neighbours")]
        public static void Verify()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(Player).GetComponent<Animator>();
            var clips = player.runtimeAnimatorController.animationClips.Distinct().ToArray();
            Require(clips.Length >= 26 && clips.All(c => c && c.humanMotion), "Check the human clip library.");

            var enamel = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/NeighbourEnamel.mat");
            Require(enamel && enamel.shader && !ShaderUtil.ShaderHasError(enamel.shader) &&
                    enamel.GetTexture("_MainTex") && enamel.GetTexture("_BumpMap"),
                "Check the neighbour material, shader and grain textures.");

            var models = new HashSet<Mesh>();
            var vertices = new List<Vector3>();
            var start = new List<Vector3>();
            var scene = EditorSceneManager.NewPreviewScene();
            var baked = new Mesh();
            try
            {
                foreach (var id in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(id);
                    if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var figure = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                    var animator = figure.GetComponent<Animator>();
                    Require(animator && animator.enabled && !animator.applyRootMotion && animator.avatar == player.avatar &&
                            animator.isHuman && animator.avatar.isValid &&
                            animator.runtimeAnimatorController == player.runtimeAnimatorController,
                        $"{path} needs the player's in-place Animator and round-hand avatar.");

                    var skins = figure.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Require(skins.Length == 1 && skins[0].enabled && skins[0].gameObject.activeInHierarchy &&
                            skins[0].sharedMaterial == enamel,
                        $"Check the skinned mesh and material on {path}.");
                    var skin = skins[0];
                    var mesh = skin.sharedMesh;
                    Require(mesh && models.Add(mesh) && mesh.subMeshCount == 1 &&
                            mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                            mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0),
                        $"Missing or reused mesh, paint or UVs on {path}.");
                    Require(skin.bones.Length == mesh.bindposeCount && skin.bones.All(t => t && t.IsChildOf(figure.transform)),
                        $"Check the bone references on {path}.");

                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    foreach (var clip in clips)
                        CheckMotion(figure, skin, clip, baked, vertices, start);
                }

                Require(models.Count >= 12, $"Only found {models.Count} neighbours.");
                Debug.Log($"Market neighbours passed. {models.Count} unique models, {clips.Length} clips each.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void CheckMotion(GameObject figure, SkinnedMeshRenderer skin, AnimationClip clip,
            Mesh baked, List<Vector3> vertices, List<Vector3> start)
        {
            var label = $"{figure.name}/{clip.name}";
            var bounds = skin.localBounds;
            bool grounded = clip.name == "Idle" || clip.name == "Walk";
            bool moves = false;
            for (int i = 0; i <= 8; ++i)
            {
                clip.SampleAnimation(figure, clip.length * i / 8f);
                Require(figure.transform.position.sqrMagnitude < 0.000001f &&
                        Quaternion.Angle(figure.transform.rotation, Quaternion.identity) < 0.01f,
                    $"Root motion in {label}.");

                skin.BakeMesh(baked);
                baked.GetVertices(vertices);
                if (i == 0)
                    baked.GetVertices(start);
                var matrix = skin.transform.localToWorldMatrix;
                float floor = float.MaxValue;
                float top = float.MinValue;
                for (int j = 0; j < vertices.Count; ++j)
                {
                    var vertex = vertices[j];
                    if (!float.IsFinite(vertex.sqrMagnitude) || !bounds.Contains(vertex))
                        throw new InvalidOperationException($"Invalid vertex or clipping bounds in {label}.");
                    if (!moves && (vertex - start[j]).sqrMagnitude > 0.00000001f)
                        moves = true;
                    float y = matrix.MultiplyPoint3x4(vertex).y;
                    floor = Mathf.Min(floor, y);
                    top = Mathf.Max(top, y);
                }
                Require(floor >= -0.005f && (!grounded || floor <= 0.005f),
                    $"Check ground contact in {label} at sample {i}. Lowest vertex at {floor:F4} m.");
                if (clip.name == "Idle")
                    Require(top > 1.55f && top < 1.9f, $"Unexpected height in {label}.");
            }
            Require(moves, $"No mesh deformation in {label}.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
