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
        readonly MotionSample sample;

        public static GameObject Prefab(Take take, string look)
        {
            if (!string.IsNullOrEmpty(look))
            {
                var painted = AssetDatabase.LoadAssetAtPath<GameObject>(Cast + look + ".prefab");
                if (!painted) throw new InvalidOperationException("Missing painted model " + look);
                return painted;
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
                sample = new MotionSample(animator, take);
                if (take.Name == "ChangeOutfit") fitting = new Fitting(model, look);
            }
            catch
            {
                Object.DestroyImmediate(model);
                throw;
            }
        }

        public void Seek(float frame, bool carry = false)
        {
            sample.Seek(frame, carry);
            // The final preview frame stands for receipt of the host confirmation.
            fitting?.Confirm(frame >= take.frames);
        }

        public void PoseObjects(bool carry) => sample.PoseObjects(carry);

        public void Dispose()
        {
            if (model) Object.DestroyImmediate(model);
        }
    }
}
