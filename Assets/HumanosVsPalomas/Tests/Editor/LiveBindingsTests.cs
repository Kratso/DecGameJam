using System.Linq;
using HumanosVsPalomas.MarketMotion;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Unity.Netcode.Components;

namespace HumanosVsPalomas.Tests
{
    public sealed class LiveBindingsTests
    {
        const string Art = "Assets/Characters/";
        const string Game = "Assets/HumanosVsPalomas/";

        static void Validate(GameObject prefab, bool pigeon)
        {
            var animator = prefab.GetComponent<Animator>();
            Assert.IsTrue(animator, prefab.name);
            if (pigeon)
                Assert.IsNull(animator.avatar, "The bird is animated directly through transform paths");
            else
                Assert.IsTrue(animator.avatar && animator.avatar.isValid && animator.avatar.isHuman, prefab.name);
            Assert.IsFalse(animator.applyRootMotion);
            var controller = animator.runtimeAnimatorController;
            Assert.AreEqual(Take.Controller(pigeon), AssetDatabase.GetAssetPath(controller));
            var clips = Take.All.Where(t => t.Avian == pigeon).Select(t => t.Clip).ToArray();
            Assert.AreEqual(pigeon ? 24 : 26, clips.Length);
            CollectionAssert.AreEquivalent(clips, controller.animationClips.Distinct(), prefab.name);
            if (pigeon)
                foreach (var clip in clips)
                {
                    Assert.IsFalse(clip.humanMotion);
                    var paths = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform))
                        .Select(b => b.path).Where(p => p.Length > 0).Distinct().ToArray();
                    Assert.IsNotEmpty(paths, clip.name);
                    foreach (var path in paths) Assert.IsTrue(prefab.transform.Find(path), clip.name + " " + path);
                }
            var lods = prefab.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length);
            foreach (var level in lods)
            {
                var skin = (SkinnedMeshRenderer)level.renderers.Single();
                Assert.AreEqual(skin.bones.Length, skin.sharedMesh.bindposeCount);
                Assert.IsTrue(skin.bones.All(bone => bone && bone.IsChildOf(prefab.transform)));
                Assert.IsTrue(skin.sharedMaterials.All(m => m && m.shader));
            }
        }

        [Test]
        public void BothSoloAndConnectedRolesUseLiveModelsWithoutChangingTheirCapsules()
        {
            foreach (bool bird in new[] { false, true })
            {
                string role = bird ? "Pigeon" : "Human";
                var solo = AssetDatabase.LoadAssetAtPath<GameObject>(Game + "Prefabs/Players/" + role + ".prefab");
                var online = Resources.Load<GameObject>("Online" + role);
                Validate(solo, bird);
                Validate(online, bird);
                var a = solo.GetComponent<CharacterController>();
                var b = online.GetComponent<CharacterController>();
                Assert.AreEqual(a.radius, b.radius);
                Assert.AreEqual(a.center, b.center);
                Assert.AreEqual(a.height, b.height);
                var network = online.GetComponent<NetworkAnimator>();
                Assert.AreEqual(online.GetComponent<Animator>(), network.Animator);
                Assert.AreEqual(network.Animator.avatar, solo.GetComponent<Animator>().avatar);
                Assert.AreEqual(solo.GetComponent<LODGroup>().GetLODs()[0].renderers[0].name,
                    online.GetComponent<LODGroup>().GetLODs()[0].renderers[0].name);
            }
        }

        [Test]
        public void EveryVisitorCanChangeAllThreeMeshesAndReturnToTheirOwnLook()
        {
            var cast = Resources.Load<CrowdSettings>("PlazaCrowd").neighbours;
            Assert.AreEqual(12, cast.Distinct().Count());
            Assert.AreEqual(12, cast.Length);
            foreach (var prefab in cast)
            {
                Validate(prefab, false);
                Assert.AreEqual(Art + "Live/" + prefab.name + ".prefab", AssetDatabase.GetAssetPath(prefab));
                Assert.IsFalse(prefab.GetComponentInChildren<Collider>());
                var model = Object.Instantiate(prefab);
                try
                {
                    var outfit = model.GetComponent<MarketOutfit>();
                    var skins = model.GetComponent<LODGroup>().GetLODs()
                        .Select(l => (SkinnedMeshRenderer)l.renderers.Single()).ToArray();
                    var original = skins.Select(r => r.sharedMesh).ToArray();
                    outfit.Confirm(true);
                    outfit.Confirm(true);
                    for (int i = 0; i < skins.Length; ++i)
                    {
                        var replacement = skins[i].sharedMesh;
                        Assert.AreNotSame(original[i], replacement);
                        string path = AssetDatabase.GetAssetPath(replacement);
                        StringAssert.StartsWith(Art + "MarketFittings/" + prefab.name + "_", path);
                        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path)
                            .GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.sharedMesh == replacement);
                        CollectionAssert.AreEqual(source.bones.Select(b => b.name), skins[i].bones.Select(b => b.name));
                        var before = original[i].bindposes;
                        var after = replacement.bindposes;
                        Assert.AreEqual(before.Length, after.Length);
                        for (int bone = 0; bone < before.Length; ++bone)
                            for (int k = 0; k < 16; ++k)
                                Assert.AreEqual(before[bone][k], after[bone][k], .0001f, path);
                    }
                    outfit.Confirm(false);
                    CollectionAssert.AreEqual(original, skins.Select(r => r.sharedMesh));
                }
                finally { Object.DestroyImmediate(model); }
            }
        }
    }
}
