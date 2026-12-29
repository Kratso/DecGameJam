using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas.MarketMotion
{
    // Review a disposable character through the Animator and the project's actual late prop pass.
    // No network object, command, award, movement driver or shared scene is required.
    public sealed class Performance : IDisposable
    {
        public readonly GameObject model;
        public readonly Animator animator;
        public readonly Take take;
        public readonly Fitting fitting;
        public const string Cast = "Assets/Characters/PaintedCast/Prefabs/";
        readonly Action<bool> props;
        readonly PaperGrip grip;
        int burst = -1;
        static readonly float[] Toss = { 57, 144, 235.2f };

        public static GameObject Prefab(Take take, string look)
        {
            if (!string.IsNullOrEmpty(look))
            {
                var painted = AssetDatabase.LoadAssetAtPath<GameObject>(Cast + look + ".prefab");
                if (painted) return painted;
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(take.Avian ? Take.Bird : Take.Alba);
        }

        public Performance(Take take, Scene scene, string look = null, RuntimeAnimatorController graph = null)
        {
            this.take = take;
            model = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(take, look), scene);
            try
            {
                animator = model.GetComponent<Animator>();
                animator.runtimeAnimatorController = graph ? graph :
                    AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(take.ControllerPath);
                if (!animator.runtimeAnimatorController) throw new InvalidOperationException(take.ControllerPath);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.Rebind();
                take.Prepare(animator);
                animator.SetBool("Airborne", take.state.Contains(".Flight.") && take.Name != "Land");
                if (!take.Avian)
                {
                    animator.SetBool("Reading", take.Name == "ReadPaper");
                    animator.SetBool("Waiting", take.Name == "Wait");
                    animator.SetBool("Sitting", take.Name is "SitDown" or "Seated" or "Feed");
                    // ErrandProps is internal to the runtime assembly. Bind once per preview actor.
                    var type = Type.GetType("HumanosVsPalomas.ErrandProps, HumanosVsPalomas", true);
                    var handler = Activator.CreateInstance(type, new object[] { animator });
                    grip = new PaperGrip(animator);
                    if (take.Name == "ChangeOutfit") fitting = new Fitting(model, look);
                    props = (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), handler, type.GetMethod("Pose"));
                }
                else
                {
                    animator.SetBool("Perched", take.Name == "Perch");
                    animator.SetBool("Aiming", take.Name == "Aim");
                }
            }
            catch
            {
                Object.DestroyImmediate(model);
                throw;
            }
        }

        void Evaluate(float frame)
        {
            // A zero-duration seek alone can skip the IK pass.
            float step = Mathf.Min(.125f, Mathf.Max(0, frame));
            animator.Play(take.state, 0, Mathf.Clamp((frame - step) / take.frames, 0, .999999f));
            animator.Update(0);
            animator.Update(Mathf.Max(.000001f, step / 60f));
        }

        // Recreate the actual launch position when scrubbing a ballistic arc out of order.
        public void Seek(float frame, bool carry = false)
        {
            if (take.Name == "Feed")
            {
                int next = frame < Toss[0] ? -1 : frame < Toss[1] ? 0 : frame < Toss[2] ? 1 : 2;
                if (next != burst)
                {
                    Evaluate(0);
                    foreach (var t in model.GetComponentsInChildren<Transform>(true))
                        if (t.name == "Crumb(Clone)") t.gameObject.SetActive(false);
                    if (next >= 0)
                    {
                        Evaluate(Toss[next] + .0002f);
                        props(false);
                    }
                    burst = next;
                }
            }
            Evaluate(frame);
            PoseObjects(carry);
            // In the isolated preview the final frame stands for receipt of the host confirmation.
            fitting?.Confirm(frame >= take.frames);
        }

        public void PoseObjects(bool carry)
        {
            if (grip == null) return;
            carry |= grip.LiftingToRead;
            props(carry);
            grip.Fit(carry);
        }
        public void Dispose()
        {
            if (model) Object.DestroyImmediate(model);
        }
    }
}
