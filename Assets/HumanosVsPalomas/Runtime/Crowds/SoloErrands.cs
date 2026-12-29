using UnityEngine;
using HumanosVsPalomas.MarketMotion;

namespace HumanosVsPalomas
{
    // One local body uses the same queue, timing, seat and hand pass as a guided shopper.
    // It never has a network object, score or card. The guide outlives a pause in input.
    [DisallowMultipleComponent]
    internal sealed partial class SoloErrands : MonoBehaviour
    {
        internal PlazaCrowd Crowd { get; set; }
        internal Walker Guide { get; private set; }
        internal bool Carrying { get; private set; }
        HumanMotor motor;
        CharacterController capsule;
        Animator animator;
        ErrandProps hands;
        AnimatorCullingMode initialCulling;
        float putAway, noteUntil;
        string note;
        bool released;
        int originalLayer;
        MarketOutfit outfit;
        Transform fitting;
        float changedAt;
        internal bool Changing => fitting;

        void Awake()
        {
            motor = GetComponent<HumanMotor>();
            capsule = GetComponent<CharacterController>();
            animator = GetComponent<Animator>();
            hands = new ErrandProps(animator);
            outfit = GetComponent<MarketOutfit>();
            initialCulling = animator.cullingMode;
            originalLayer = gameObject.layer;
        }

        bool Solo => Crowd && Crowd.Running && !Crowd.Hosted;
        Vector3 Feet => new(transform.position.x, 0, transform.position.z);
        bool Ready => !animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).fullPathHash == Walker.GroundPath;

        Transform Rail()
        {
            if (outfit)
                foreach (var approach in Crowd.Fittings)
                    if ((Feet - approach.position).sqrMagnitude <= 1.44f)
                        return approach;
            return null;
        }

        // Local wardrobe rehearsal. A network shopper never enters this component.
        internal bool TryFitting()
        {
            if (!Solo || Guide != null || fitting || !Ready) return false;
            fitting = Rail();
            if (!fitting) return false;
            Carrying = false;
            motor.Resume(transform.position, transform.rotation, Vector3.zero);
            animator.SetFloat("Speed", 0);
            animator.SetTrigger("ChangeOutfit");
            changedAt = Time.time + RoundDisguises.Duration / (float)MatchRound.Hz;
            return true;
        }

        internal string Prompt
        {
            get
            {
                if (!Solo) return null;
                if (Guide != null)
                    return Guide.State switch
                    {
                        Activity.Reading => "Reading     /     Move to put the paper away",
                        Activity.InLine => $"In line    {Guide.Place}     /     Move to leave",
                        Activity.SittingDown or Activity.GettingUp or Activity.SteppingOut => null,
                        Activity.Interacting => Stop(Guide.Destination),
                        _ => null
                    };
                if (fitting) return "Trying on clothes    /    Move to cancel";
                if (Time.time < noteUntil) return note;
                if (Rail()) return Crowd.LineAt(Feet, true) != null
                    ? "E   Browse    /    C   Change outfit" : "C   Change outfit";
                var line = Crowd.LineAt(Feet, true);
                if (line == null)
                    return !Carrying ? null : Crowd.Paths.AwayFromLine(Feet)
                        ? "E   Read the newspaper" : "Find a clear spot to read";
                if (!line.HasRoom(false)) return "Line full    /    Wait for a place";
                if (!line.Behind(Feet) || Vector3.Distance(line.Tail, Feet) > PlazaCrowd.Reach)
                    return line.Count > 0 ? "Join at the back of the line" : "Step closer";
                return line.Count > 0 ? "E   Join the line" : "E   " + Stop(line.Kind);
            }
        }

        static string Stop(Errand kind) => kind switch
        {
            Errand.Paper => "Buy a newspaper",
            Errand.Post => "Post a letter",
            Errand.Bench => "Sit down and feed the pigeons",
            _ => "Look in the window"
        };

        // Let the keys held on approach go before interpreting movement as a cancellation.
        internal bool Handle(bool moving, bool interact)
        {
            if (!Solo) return false;
            if (Guide != null)
            {
                if (!moving) released = true;
                if ((interact || moving && released) && Guide.State is Activity.InLine or Activity.Reading)
                    Guide.Cancel();
                return true;
            }
            if (fitting)
            {
                if (!moving && !interact) return true;
                animator.ResetTrigger("ChangeOutfit");
                animator.CrossFadeInFixedTime(Walker.GroundPath, .12f, 0, 0);
                fitting = null;
                animator.cullingMode = initialCulling;
                return false;
            }
            if (!interact || !Ready) return false;
            var at = Feet;
            var line = Crowd.LineAt(at, true);
            if (line == null && !Carrying) return false;
            var reason = PlazaAvatar.Refusal.None;
            Guide = line != null ? Crowd.Queue(gameObject, 0, at, line, out reason) : Crowd.Read(gameObject, 0, at);
            if (Guide == null)
            {
                note = reason switch
                {
                    PlazaAvatar.Refusal.LineFull => "Line full    /    Wait for a place",
                    PlazaAvatar.Refusal.GoToBack => "Join at the back of the line",
                    PlazaAvatar.Refusal.GoToCounter => "Step closer",
                    _ => line == null ? "Find a clear spot to read" : "Make room at the back of the line"
                };
                noteUntil = Time.time + 1;
                return false;
            }

            noteUntil = 0;
            released = !moving;
            Carrying = false;
            capsule.enabled = motor.enabled = false;
            gameObject.layer = 2;
            transform.position = PedestrianVisual.Ground(at);
            return true;
        }

        void LateUpdate()
        {
            if (!Solo || Time.deltaTime <= 0) return;
            if (fitting)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, fitting.rotation, 540 * Time.deltaTime);
                if (Time.time >= changedAt)
                {
                    outfit.Confirm(!outfit.Changed);
                    fitting = null;
                    animator.cullingMode = initialCulling;
                }
            }
            if (Guide != null)
            {
                Carrying |= Guide.Bought;
                if (Guide.Stuck) Guide.Cancel();
                if (Guide.Free)
                {
                    var pace = Guide.Velocity;
                    Release();
                    putAway = Time.time + 10;
                    motor.Resume(transform.position, transform.rotation, pace);
                    capsule.enabled = motor.enabled = true;
                    animator.cullingMode = Carrying ? AnimatorCullingMode.AlwaysAnimate : initialCulling;
                }
            }
            else if (Carrying && Time.time >= putAway)
            {
                Carrying = false;
                animator.cullingMode = initialCulling;
            }
            hands.Pose(Carrying);
        }

        void Release()
        {
            if (Guide == null) return;
            if (Crowd) Crowd.Release(Guide);
            gameObject.layer = originalLayer;
            Guide = null;
        }

        void OnDisable() => Release();
    }
}
