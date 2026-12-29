using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static HumanosVsPalomas.PaintedCast.PaintedCastLibrary;

namespace HumanosVsPalomas.PaintedCast
{
    public sealed class PaintedCastChecks
    {
        [Test]
        public void SharedSurfaces()
        {
            var wood = Wood;
            Assert.IsTrue(wood && wood.shader && !ShaderUtil.ShaderHasError(wood.shader));
            foreach (string key in new[] { "_MainTex", "_BumpMap" })
            {
                var image = (Texture2D)wood.GetTexture(key);
                Assert.IsTrue(image);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(image));
                Assert.AreEqual(key == "_BumpMap" ? TextureImporterType.NormalMap : TextureImporterType.Default,
                    importer.textureType);
                Assert.IsTrue(importer.mipmapEnabled && !importer.isReadable);
                Assert.AreEqual(2048, image.width);
                Assert.AreEqual(2048, image.height);
            }
        }

        [TestCaseSource(typeof(PaintedCastLibrary), nameof(Names))]
        public void ImportedFigure(string name)
        {
            bool bird = name == "Paloma";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(name));
            Assert.IsTrue(asset, name);
            var scene = EditorSceneManager.NewPreviewScene();
            var temp = new Mesh();
            try
            {
                var figure = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                var animator = figure.GetComponent<Animator>();
                Assert.IsTrue(animator && animator.enabled && !animator.applyRootMotion);
                Assert.AreEqual(Controller(bird), animator.runtimeAnimatorController);
                Assert.AreEqual(Reference(bird).avatar, animator.avatar);
                Assert.AreEqual(Vector3.one, figure.transform.localScale);
                Assert.AreEqual(Vector3.zero, figure.transform.position);
                Assert.Less(Quaternion.Angle(Quaternion.identity, figure.transform.rotation), .01f);
                var importer = (ModelImporter)AssetImporter.GetAtPath(Model(name));
                Assert.IsTrue(importer && !importer.importAnimation && !importer.isReadable);
                Assert.That(importer.globalScale, Is.EqualTo(1f).Within(.0001f));
                var group = figure.GetComponent<LODGroup>();
                Assert.That(group.size, Is.EqualTo(bird ? .35f : 1.75f).Within(.0001f));
                var levels = group.GetLODs();
                Assert.AreEqual(3, levels.Length);
                Assert.AreEqual(3, figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
                var max = bird ? new[] { 9000, 4000, 2400 } : new[] { 22000, 9000, 5000 };
                // Keep the original poses as fixed geometry and bind-rig fixtures.
                // RepertoireTests exercises the live controller with its contact corrections.
                var poses = Reference(bird).runtimeAnimatorController.animationClips.Distinct().ToArray();
                Assert.AreEqual(bird ? 24 : 26, poses.Length);
                float lastScreen = 1;
                uint lastCount = uint.MaxValue;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                for (int i = 0; i < levels.Length; ++i)
                {
                    Assert.Less(levels[i].screenRelativeTransitionHeight, lastScreen);
                    lastScreen = levels[i].screenRelativeTransitionHeight;
                    var skin = (SkinnedMeshRenderer)levels[i].renderers.Single();
                    Assert.AreEqual(Wood, skin.sharedMaterials.Single());
                    Assert.IsTrue(skin.enabled && skin.receiveShadows &&
                        skin.shadowCastingMode == ShadowCastingMode.On);
                    var mesh = skin.sharedMesh;
                    Assert.AreEqual(Model(name), AssetDatabase.GetAssetPath(mesh));
                    Assert.AreEqual(1, mesh.subMeshCount);
                    Assert.AreEqual(bird ? 10 : 78, mesh.bindposeCount);
                    Assert.AreEqual(mesh.bindposeCount, skin.bones.Length);
                    Assert.IsTrue(skin.bones.All(t => t && t.IsChildOf(figure.transform)));
                    foreach (var channel in new[] { VertexAttribute.Color, VertexAttribute.Normal,
                             VertexAttribute.Tangent, VertexAttribute.TexCoord0 })
                        Assert.IsTrue(mesh.HasVertexAttribute(channel), $"{name}/{i} missing {channel}");
                    uint tris = mesh.GetIndexCount(0) / 3;
                    Assert.Less(tris, lastCount);
                    Assert.LessOrEqual(tris, (uint)max[i]);
                    lastCount = tris;
                    var uv = new List<Vector2>();
                    mesh.GetUVs(0, uv);
                    Assert.IsTrue(uv.All(p => p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1));
                    var paint = new List<Color32>();
                    mesh.GetColors(paint);
                    Assert.IsTrue(paint.Any(p => p.a > 165) && paint.Any(p => p.a < 125), "Finish alpha");
                    if (bird)
                        CheckHinge(figure.transform, skin, temp);
                }
                for (int i = 0; i < levels.Length; ++i)
                {
                    var skin = (SkinnedMeshRenderer)levels[i].renderers.Single();
                    CheckPoses(name, skin, figure, poses, temp, i);
                }
            }
            finally
            {
                Object.DestroyImmediate(temp);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void CheckHinge(Transform root, SkinnedMeshRenderer skin, Mesh temp)
        {
            var source = Reference(true).transform;
            foreach (string path in new[] { "Body", "Body/Head", "Body/Key", "Body/WingLeft", "Body/WingRight",
                                       "Body/LegLeft", "Body/LegRight", "Body/Tail" })
            {
                var joint = root.Find(path);
                Assert.IsTrue(joint, path);
                Assert.That(Vector3.Distance(joint.localPosition, source.Find(path).localPosition),
                    Is.LessThan(.0002f), path);
            }
            var lower = root.Find("Body/Head/BeakLower");
            var outlet = root.Find("Body/Head/BeakSocket");
            Assert.IsTrue(lower && outlet);
            Assert.IsTrue(outlet.position.z > lower.position.z);
            Assert.IsTrue(Vector3.Dot(outlet.forward, Vector3.forward) > .999f);
            var original = lower.localRotation;
            skin.BakeMesh(temp);
            var before = temp.vertices;
            lower.localRotation = Quaternion.Euler(27, 0, 0);
            skin.BakeMesh(temp);
            var after = temp.vertices;
            int moving = 0;
            float opening = 0;
            for (int i = 0; i < after.Length; ++i)
            {
                if ((before[i] - after[i]).sqrMagnitude <= 1e-8f)
                    continue;
                moving++;
                opening = Mathf.Max(opening, skin.transform.TransformVector(before[i] - after[i]).y);
                Assert.Less(Vector3.Distance(skin.transform.TransformPoint(before[i]), lower.position), .051f);
            }
            Assert.Greater(moving, 5);
            Assert.Greater(opening, .012f, "The lower beak must swing down");
            Assert.That(Vector3.Dot(outlet.forward, Vector3.forward), Is.GreaterThan(.999f));
            lower.localRotation = original;
        }

        static void CheckPoses(string name, SkinnedMeshRenderer skin, GameObject figure,
            AnimationClip[] clips, Mesh temp, int level)
        {
            bool bird = name == "Paloma";
            var positions = new List<Vector3>();
            var start = new List<Vector3>();
            var bounds = skin.localBounds;
            // Sample the fixed fit poses on the actual mesh at this LOD.
            foreach (var clip in clips)
            {
                if (level != 0 && clip.name != "Idle" && clip.name != "Walk" &&
                    clip.name != "Seated" && clip.name != "Down" && clip.name != "ChangeOutfit" &&
                    clip.name != "Perch" && clip.name != "Fly")
                    continue;
                bool moves = false;
                int intervals = clip.name == "Walk" ? 32 : 8;
                for (int step = 0; step <= intervals; step++)
                {
                    clip.SampleAnimation(figure, clip.length * step / intervals);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, figure.transform.rotation), .01f);
                    Assert.Less(figure.transform.position.sqrMagnitude, 1e-6f);
                    skin.BakeMesh(temp);
                    temp.GetVertices(positions);
                    if (step == 0)
                        temp.GetVertices(start);
                    float floor = float.MaxValue;
                    float top = float.MinValue;
                    var matrix = skin.transform.localToWorldMatrix;
                    for (int j = 0; j < positions.Count; j++)
                    {
                        var v = matrix.MultiplyPoint3x4(positions[j]);
                        if (!moves && (positions[j] - start[j]).sqrMagnitude > 1e-8f)
                            moves = true;
                        if (!float.IsFinite(v.sqrMagnitude) || !bounds.Contains(positions[j]))
                            Assert.Fail($"Invalid pose on {name}/{clip.name}/{level}");
                        floor = Mathf.Min(floor, v.y);
                        top = Mathf.Max(top, v.y);
                    }
                    Assert.GreaterOrEqual(floor, -.005f, $"{name}/{clip.name}/{level} below ground");
                    if (clip.name == "Idle" || clip.name == "Walk" || clip.name == "Perch")
                        Assert.LessOrEqual(floor, .005f, $"{name}/{clip.name}/{level} above ground");
                    if (clip.name == "Idle")
                        Assert.That(top, Is.InRange(bird ? .326f : 1.68f, bird ? .37f : 1.91f),
                            $"{name}/height/{level}");
                }
                Assert.IsTrue(moves, $"No vertex moved in {name}/{clip.name}/{level}");
            }
        }
    }
}
