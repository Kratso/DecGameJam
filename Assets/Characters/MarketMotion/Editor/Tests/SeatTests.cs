using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    public sealed class SeatTests
    {
        // Section through the centre of Bench.fbx at root Z 0.52. The top of
        // the first plank is 0.610 m. The two higher fasteners are off to the sides.
        // Test edges as well as vertices because triangles bridge the bevel.
        static float PlankGap(Mesh baked, Matrix4x4 world, List<Vector3> vertices, int[] triangles)
        {
            const float edge = .1515f, bevel = .021f, high = edge + bevel, end = .2955f;
            float min = float.MaxValue;
            void Contact(float depth, float y)
            {
                if (depth < edge || depth > end + bevel) return;
                float top = .610f - Mathf.Max(0, high - depth) - Mathf.Max(0, depth - end);
                min = Mathf.Min(min, y - top);
            }
            void Cut(Vector3 a, Vector3 b, float depth)
            {
                if ((-a.z < depth) == (-b.z < depth)) return;
                float t = (a.z + depth) / (a.z - b.z);
                Contact(depth, a.y + t * (b.y - a.y));
            }
            baked.GetVertices(vertices);
            for (int i = 0; i < vertices.Count; ++i)
            {
                var p = world.MultiplyPoint3x4(vertices[i]);
                vertices[i] = p;
                Contact(-p.z, p.y);
            }
            for (int i = 0; i < triangles.Length; i++)
            {
                var from = vertices[triangles[i]];
                var to = vertices[triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (Mathf.Min(from.y, to.y) > .66f || Mathf.Max(-from.z, -to.z) < edge) continue;
                Cut(from, to, edge);
                Cut(from, to, high);
                Cut(from, to, end);
                Cut(from, to, end + bevel);
            }
            return min;
        }

        [TestCase("Alba")]
        [TestCase("Bruno")]
        [TestCase(null)]
        public void SitAndFeedReachTheFirstSlatWithoutClippingTheLip(string look)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                foreach (var id in new[] { "H.SitDown", "H.Seated", "H.Feed", "H.StandUp" })
                {
                    var take = Take.Find(id);
                    using var actor = new Performance(take, scene, look);
                    actor.model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var group = actor.model.GetComponentInChildren<LODGroup>();
                    var skin = group ? (SkinnedMeshRenderer)group.GetLODs()[0].renderers[0] :
                        actor.model.GetComponentInChildren<SkinnedMeshRenderer>();
                    int[] indices = null;
                    var frames = take.Name switch
                    {
                        "SitDown" => new[] { take.frames },
                        "StandUp" => new[] { 0 },
                        "Feed" => new[] { 0, 57, 144, 235, 300 },
                        _ => new[] { 0, 28, 96, 144, 228 }
                    };
                    foreach (var frame in frames)
                    {
                        actor.Seek(frame);
                        skin.BakeMesh(mesh);
                        indices ??= mesh.triangles;
                        Assert.IsNotEmpty(indices);
                        float gap = PlankGap(mesh, skin.localToWorldMatrix, vertices, indices);
                        Assert.That(gap, Is.InRange(-.003f, .003f), $"{id} F{frame} on {skin.name}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
