using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    // A removable visual ruler. It has no collider and never modifies a pose.
    sealed class SupportPlane : IDisposable
    {
        readonly GameObject plane;
        readonly Material grid;
        readonly Transform left, right, centre;
        readonly Vector3 sole;
        readonly float unit;

        public SupportPlane(Performance actor, Scene scene)
        {
            bool bird = actor.take.Avian;
            unit = bird ? .2f : 1;
            var animator = actor.animator;
            if (bird)
            {
                var body = actor.model.transform.Find("Body");
                left = body.Find("LegLeft");
                right = body.Find("LegRight");
                centre = body.Find("Head");
                if (left) sole = new Vector3(0, -left.position.y, .012f);
            }
            else
            {
                left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                centre = animator.GetBoneTransform(HumanBodyBones.Hips);
                sole = actor.model.GetComponentInChildren<LODGroup>()
                    ? new Vector3(.047544f, .140744f, -.052300f)
                    : new Vector3(.042573f, .148881f, -.046820f);
            }
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Take.Folder + "Editor/Support.shader");
            if (!shader || !left || !right || !centre) throw new InvalidOperationException("Missing support reference");
            grid = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            grid.SetFloat("_Unit", unit);
            plane = new GameObject("Support", typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(plane, scene);
            plane.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            plane.GetComponent<MeshRenderer>().sharedMaterial = grid;
            plane.transform.rotation = Quaternion.Euler(90, 0, 0);
            plane.transform.localScale = Vector3.one * (5 * unit);
        }

        public void Sample(bool visible)
        {
            if (plane.activeSelf != visible) plane.SetActive(visible);
            if (!visible) return;
            grid.SetVector("_Left", left.TransformPoint(sole) / unit);
            grid.SetVector("_Right", right.TransformPoint(sole) / unit);
            grid.SetVector("_Centre", centre.position / unit);
        }

        public void Dispose()
        {
            if (plane) Object.DestroyImmediate(plane);
            if (grid) Object.DestroyImmediate(grid);
        }
    }
}
