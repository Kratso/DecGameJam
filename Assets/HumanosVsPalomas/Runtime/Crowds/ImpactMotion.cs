using UnityEngine;

namespace HumanosVsPalomas
{
    // A confirmed removal can leave one short performance behind. This actor has
    // no collider, owner, queue, public id or entry in the simulation's target list.
    [DisallowMultipleComponent]
    internal sealed class ImpactMotion : MonoBehaviour
    {
        internal const byte Cue = 254;
        const float Drop = .20f, Floor = Drop + 1.2f, End = Floor + 1.38f;
        static readonly int Hit = Animator.StringToHash("Base Layer.Reactions.Hit");
        static readonly int Fall = Animator.StringToHash("Base Layer.Reactions.Fall");
        static readonly int Down = Animator.StringToHash("Base Layer.Reactions.Down");
        Animator actor;
        float age;
        bool falling;

        // Reserve room behind the shoulders. Decide on the host once so another
        // computer's interpolated crowd cannot choose a different side.
        internal static void Place(ref PublicBody pose, PlazaCrowd crowd)
        {
            var bench = crowd.Lines[(int)Errand.Bench];
            if ((pose.Position - bench.Seat).sqrMagnitude < .35f)
                pose.Position = bench.Front;
            var at = pose.Position + Vector3.up * .39f;
            for (int i = 0; i <= 8; ++i)
            {
                float yaw = pose.Yaw + ((i + 1) / 2) * (i % 2 == 0 ? -45 : 45);
                var back = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                if (Physics.SphereCast(at, .26f, back, out _, 1.21f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                pose.Yaw = yaw;
                break;
            }
        }

        internal static void Play(in PublicBody pose, PlazaCrowd crowd, Transform parent, float elapsed)
        {
            if (elapsed >= End || pose.Look >= crowd.Cast.Count) return;
            var model = PedestrianVisual.Create(crowd.Cast[pose.Look], pose.Position,
                Quaternion.Euler(0, pose.Yaw, 0), parent);
            model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Outfits.Wear(model.gameObject, (pose.Hold & PublicBody.Pose.Spare) != 0);
            var reaction = model.gameObject.AddComponent<ImpactMotion>();
            reaction.actor = model;
            reaction.age = Mathf.Max(0, elapsed);
            reaction.falling = elapsed >= Drop;
            if (elapsed >= Floor)
                model.Play(Down, 0, (elapsed - Floor) / 3.1f);
            else if (reaction.falling)
                model.Play(Fall, 0, (elapsed - Drop) / 1.2f);
            else
                model.Play(Hit, 0, reaction.age);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (!falling && age >= Drop)
            {
                falling = true;
                actor.CrossFadeInFixedTime(Fall, .12f, 0, age - Drop);
            }
            // Fall settles into Down through the authored transition. Defeat never triggers GetUp.
            if (age >= End) Destroy(gameObject);
        }
    }
}
