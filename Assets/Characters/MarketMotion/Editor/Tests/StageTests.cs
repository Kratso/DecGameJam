using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas.MarketMotion
{
    public sealed class StageTests
    {
        Scene stageScene;

        [SetUp]
        public void SetUp() => stageScene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(stageScene);

        [Test]
        public void BothBuildsStartInTheFittedSquareWithTheLiveCast() => ProductionMarket.Verify();

        [TestCase("HumanosVsPalomas.Editor.CharacterAnimationChecks")]
        [TestCase("HumanosVsPalomas.Editor.MarketNeighbourChecks")]
        public void ReferenceModelsStillPass(string check)
        {
            // Assembly-CSharp-Editor is intentionally outside the review assembly.
            var type = Type.GetType(check + ", Assembly-CSharp-Editor", true);
            type.GetMethod("Verify").Invoke(null, null);
        }

        [Test]
        public void InspectorCanBeCreatedOnDomainReload()
        {
            var window = ScriptableObject.CreateInstance<MarketPreview>();
            try
            {
                Assert.IsTrue(window);
                var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(Take.Folder + "Editor/Support.shader");
                Assert.IsTrue(shader);
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
                Assert.AreEqual(Take.All.Count, Take.All.Select(t => t.label).Distinct().Count());
                Assert.IsTrue(Take.All.All(t => t.label.Split('/').Length == 3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void ScrubbingLeavesNoActorsPropsOrExtraMeshes()
        {
            foreach (var t in Take.All)
            {
                using (var stage = new ReviewStage(t, t.Avian ? "Paloma" : "Alba", stageScene))
                {
                    stage.Sample(t.frames / 3);
                    Assert.Greater(stage.Weight, .999f, t.id);
                    stage.Sample(t.frames);
                    stage.Sample(0);
                    foreach (var o in stageScene.GetRootGameObjects())
                    foreach (var mesh in o.GetComponentsInChildren<MeshFilter>(true))
                        Assert.IsTrue(mesh.sharedMesh && mesh.sharedMesh.vertexCount > 0, mesh.name);
                }
                Assert.AreEqual(0, stageScene.rootCount, t.id);
            }
        }

        [Test]
        public void TheOptionalJawDoesNotMoveTheToolSocket()
        {
            var take = Take.Find("P.Peck");
            using var a = new Performance(take, stageScene, "Paloma");
            var bindings = AnimationUtility.GetCurveBindings(take.Clip);
            Assert.IsTrue(bindings.Any(b => b.path == "Body/Head/BeakLower"));
            Assert.IsFalse(bindings.Any(b => b.path == "Body/Head/BeakSocket"));
            var head = a.model.transform.Find("Body/Head");
            var jaw = head.Find("BeakLower");
            if (!jaw) return;
            var socket = head.Find("BeakSocket");
            var marker = socket.localPosition;
            a.Seek(42);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, jaw.localRotation), 12f);
            a.Seek(46);
            Assert.Less(Quaternion.Angle(Quaternion.identity, jaw.localRotation), .1f);
            Assert.Less(Vector3.Distance(marker, socket.localPosition), .00001f);
        }
    }
}
