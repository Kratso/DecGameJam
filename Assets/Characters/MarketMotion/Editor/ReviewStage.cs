using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    // One disposable set inside a preview scene. No scene save, prefab edits or gameplay callbacks.
    public sealed class ReviewStage : IDisposable
    {
        const string Art = "Assets/HumanosVsPalomas/";
        public readonly Performance actor;
        readonly List<GameObject> pieces = new();
        readonly List<(SkinnedMeshRenderer skin, Mesh mesh)> skins = new();
        readonly List<AnimatorClipInfo> weights = new();
        readonly Scene scene;
        readonly AnimationClip clip;
        readonly SupportPlane guide;
        GameObject crumb;
        public bool ShowFloor { get; set; } = true;
        public float Weight { get; private set; }

        public ReviewStage(Take take, string look, Scene scene)
        {
            this.scene = scene;
            actor = new Performance(take, scene, look);
            clip = take.Clip;
            try
            {
                actor.model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                BuildSet(take);
                PrepareSkins();
                guide = new SupportPlane(actor, scene);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Two repaints can fall in one Editor update. Bake into a temporary display mesh so
        // a cached skinned renderer cannot show the previous pose under a moving prop.
        void PrepareSkins()
        {
            var group = actor.model.GetComponentInChildren<LODGroup>();
            var live = group ? group.GetLODs()[0].renderers : null;
            if (group) group.enabled = false;
            foreach (var s in actor.model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                s.enabled = false;
                if (live != null && !live.Contains(s)) continue;
                var proxy = new GameObject("Current pose");
                SceneManager.MoveGameObjectToScene(proxy, scene);
                proxy.transform.SetParent(s.transform, false);
                var mesh = new Mesh();
                mesh.MarkDynamic();
                skins.Add((s, mesh));
                proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                proxy.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
            }
        }

        void Block(string material, Vector3 position, Vector3 size)
        {
            var block = new GameObject(material, typeof(MeshFilter), typeof(MeshRenderer));
            pieces.Add(block);
            SceneManager.MoveGameObjectToScene(block, scene);
            block.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            block.GetComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/" + material + ".mat");
            block.transform.position = position;
            block.transform.localScale = size;
        }

        void BuildSet(Take take)
        {
            switch (take.Name)
            {
                case "BuyPaper":
                    Block("Teal", new(0, .53f, 1.24f), new(3.8f, 1.06f, 1.1f));
                    Block("Cream", new(-.8f, 1.2f, 1.24f), new(1.3f, .28f, .8f));
                    Block("Cream", new(.8f, 1.14f, 1.24f), new(1.3f, .16f, .8f));
                    break;
                case "PostLetter":
                    Block("Ink", new(0, .5f, 1), new(.28f, 1, .28f));
                    Block("Paprika", new(0, 1.28f, 1), new(1.15f, 1, .78f));
                    Block("Ink", new(0, 1.50f, .60f), new(.78f, .14f, .06f));
                    break;
                case "SitDown":
                case "Seated":
                case "Feed":
                case "StandUp":
                    var bench = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Woodwork/Models/Bench.fbx");
                    var seat = (GameObject)PrefabUtility.InstantiatePrefab(bench, scene);
                    pieces.Add(seat);
                    seat.transform.position = new Vector3(0, 0, -.52f);
                    foreach (var r in seat.GetComponentsInChildren<MeshRenderer>())
                        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "Woodwork/PaintedWood.mat");
                    break;
                case "WindowShop":
                case "ChangeOutfit":
                    Block("Teal", new(0, 1.55f, 1.35f), new(6, 3, .54f));
                    break;
                case "Peck":
                    crumb = Object.Instantiate(Resources.Load<GameObject>("ErrandProps/Crumb"), actor.model.transform);
                    crumb.transform.localPosition = new Vector3(0, .0142f, .136f);
                    crumb.transform.localScale = Vector3.one * .64f;
                    break;
                case "Perch":
                case "Scan":
                case "Mark":
                    Block("Teal", new(0, -.06f, -.19f), new(1.22f, .12f, .62f));
                    break;
            }
        }

        public void Sample(int frame)
        {
            actor.Seek(frame);
            guide.Sample(ShowFloor);
            if (crumb) crumb.SetActive(frame < 45);
            foreach (var p in skins) p.skin.BakeMesh(p.mesh);
            actor.animator.GetCurrentAnimatorClipInfo(0, weights);
            Weight = 0;
            foreach (var c in weights)
                if (c.clip == clip) Weight += c.weight;
        }

        public void Dispose()
        {
            foreach (var p in skins) Object.DestroyImmediate(p.mesh);
            foreach (var prop in pieces)
                if (prop) Object.DestroyImmediate(prop);
            guide?.Dispose();
            actor.Dispose();
        }
    }
}
