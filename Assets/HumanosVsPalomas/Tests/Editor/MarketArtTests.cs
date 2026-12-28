using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    public sealed class MarketArtTests
    {
        const string Prefabs = "Assets/HumanosVsPalomas/Market/Prefabs/";
        const string Stalls = Prefabs + "Stalls/";

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            Assert.IsNotNull(asset, path);
            return asset;
        }

        static Mesh[] Parts(Transform stall, string path)
        {
            var part = stall.Find(path);
            Assert.IsNotNull(part, path);
            return part.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
        }

        [Test]
        public void SixTradesShareOneFrameAndOnePaintedAtlas()
        {
            var common = Load(Stalls + "Stall Base");
            var meshes = Parts(common.transform, "Joinery");
            var roofs = Parts(common.transform, "Roof");
            var counter = Parts(common.transform, "South/Counter");
            var colours = new HashSet<Color>();
            Texture atlas = null;
            foreach (string trade in new[] { "P01 Fruit", "P02 Flowers", "P03 Bakery",
                "P04 Clothing", "P05 Pottery", "P06 Cheese" })
            {
                var asset = Load(Stalls + trade);
                Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(asset));
                Assert.AreEqual(common, PrefabUtility.GetCorrespondingObjectFromSource(asset), trade);
                var t = asset.transform;
                CollectionAssert.AreEqual(meshes, Parts(t, "Joinery"), trade);
                CollectionAssert.AreEqual(roofs, Parts(t, "Roof"), trade);
                CollectionAssert.AreEqual(counter, Parts(t, "South/Counter"), trade);
                bool rack = trade.StartsWith("P04");
                Assert.AreEqual(!rack, t.Find("South/Counter").gameObject.activeSelf);
                Assert.IsNotNull(rack ? t.Find("South/ClothesRack") : t.Find("South/Display").GetChild(0));

                var paint = t.Find("Roof").GetComponentsInChildren<Renderer>(true)
                    .Select(r => r.sharedMaterial).Distinct().Single();
                if (!atlas) atlas = paint.mainTexture;
                Assert.IsNotNull(atlas);
                Assert.AreEqual(atlas, paint.mainTexture);
                Assert.IsTrue(colours.Add(paint.GetColor("_Stripe")), trade);
            }
        }

        [Test]
        public void BothWingsCrossTheCentreOnTheCoverTick()
        {
            var prefab = Load(Stalls + "CoveredStalls");
            var row = Object.Instantiate(prefab);
            try
            {
                var rig = row.GetComponent<MarketAwning>();
                var panels = row.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "Canvas").ToArray();
                var edges = row.GetComponentsInChildren<Transform>().Where(t => t.name == "Hem").ToArray();
                Assert.AreEqual(2, panels.Length);
                Assert.AreEqual(6, edges.Length);

                // Covering 0, 3, 4 and 5, followed by 1, 3, 4 and 5.
                var warning = new RoundAwnings.Frame(1, 1, 57, 0, 1, 600);
                var exchange = new RoundAwnings.Frame(1, 2, 58, 0, 1, 600);
                foreach (int tick in new[] { 450, 520, 598, 599, 600, 601, 615, 630, 599 })
                {
                    bool deployed = tick < 600;
                    rig.Apply(deployed ? warning : exchange, tick);
                    Assert.IsTrue(panels.All(c => c.enabled == deployed), $"panels at {tick}");
                    foreach (var edge in edges)
                        Assert.AreEqual(deployed, -edge.localPosition.z >= 3.5f, $"hem at {tick}");
                }
            }
            finally
            {
                Object.DestroyImmediate(row);
            }
        }

        [Test]
        public void FourGroundMaterialsUseFlatSurfacesAndHaveReliefData()
        {
            var paving = Load(Prefabs + "Dressing/Paving");
            var planes = paving.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(4, planes.Length);
            Assert.AreEqual(4, planes.Select(p => p.sharedMaterial).Distinct().Count());
            foreach (var plane in planes)
            {
                var bounds = plane.GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.That(bounds.size.y, Is.LessThan(.0001f), plane.name);
                var mat = plane.sharedMaterial;
                Assert.IsTrue(mat.IsKeywordEnabled("MARKET_FLOOR"), plane.name);
                foreach (string map in new[] { "_MainTex", "_BumpMap", "_Surface" })
                    Assert.IsNotNull(mat.GetTexture(map), plane.name + " " + map);
                Assert.Greater(mat.GetFloat("_Parallax"), 0, plane.name);
            }
        }
    }
}
