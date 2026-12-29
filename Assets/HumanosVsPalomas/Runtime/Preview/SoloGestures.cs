#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace HumanosVsPalomas
{
    // Optional keys on the local character. Human flight stays on the review stage.
    // No network object or game action is created by these gestures.
    internal static class SoloGestures
    {
        internal static KeyCode Pressed()
        {
            if (Input.GetKeyDown(KeyCode.Q)) return KeyCode.Q;
            if (Input.GetKeyDown(KeyCode.R)) return KeyCode.R;
            if (Input.GetKeyDown(KeyCode.T)) return KeyCode.T;
            if (Input.GetKeyDown(KeyCode.Z)) return KeyCode.Z;
            if (Input.GetKeyDown(KeyCode.X)) return KeyCode.X;
            if (Input.GetKeyDown(KeyCode.F)) return KeyCode.F;
            return KeyCode.None;
        }

        internal static GameObject Crumb(Transform actor)
        {
            var crumb = Object.Instantiate(Resources.Load<GameObject>("ErrandProps/Crumb"), actor);
            crumb.transform.localPosition = new Vector3(0, .0142f, .136f);
            crumb.transform.localScale = Vector3.one * .64f;
            return crumb;
        }
    }

    internal sealed partial class SoloErrands
    {
        static readonly int Down = Animator.StringToHash("Base Layer.Reactions.Down");
        bool rehearsing, fallen;

        internal bool Gesture(KeyCode key, bool moving)
        {
            if (!Solo || Guide != null || fitting || Carrying) return false;
            if (rehearsing)
            {
                if (Ready) rehearsing = fallen = false;
                else if (fallen)
                {
                    if ((moving || key == KeyCode.F) && !animator.IsInTransition(0) &&
                        animator.GetCurrentAnimatorStateInfo(0).fullPathHash == Down)
                        animator.SetTrigger("GetUp");
                    return true;
                }
                else if (moving)
                {
                    animator.CrossFadeInFixedTime(Walker.GroundPath, .11f, 0, 0);
                    rehearsing = false;
                    return false;
                }
                else return true;
            }
            if (key == KeyCode.None || moving || !Ready) return false;
            var trigger = key switch
            {
                KeyCode.Q => "Wave", KeyCode.R => "Point", KeyCode.T => "Celebrate",
                KeyCode.Z => "DodgeLeft", KeyCode.X => "DodgeRight", KeyCode.F => "Fall", _ => null
            };
            if (trigger == null) return false;
            motor.Resume(transform.position, transform.rotation, Vector3.zero);
            animator.SetTrigger(trigger);
            rehearsing = true;
            fallen = key == KeyCode.F;
            return true;
        }
    }

    public sealed partial class PigeonMotor
    {
        GameObject morsel;

        internal bool Gesture(KeyCode key)
        {
            if (key == KeyCode.None || networkAnimator || aiming || RecoveryLeft > 0 || accent != 0) return false;
            if (Current == Mode.Perch && InPose(Watching) || Current == Mode.Fly && InPose(Flying))
            {
                if (key != KeyCode.Q) return false;
                Accent(Current == Mode.Perch ? "Mark" : "MarkAir");
                return true;
            }
            if (Current != Mode.Ground || direction.sqrMagnitude > .001f || !InPose(Floor)) return false;
            string trigger = key switch
            {
                KeyCode.Q => "Mark", KeyCode.R => "WindUp", KeyCode.T => "Celebrate",
                KeyCode.Z => "Ruffle", KeyCode.X => "Hop", KeyCode.F => "Peck", _ => null
            };
            if (trigger == null) return false;
            if (key == KeyCode.F) morsel = SoloGestures.Crumb(transform);
            Accent(trigger);
            return true;
        }

        void LateUpdate()
        {
            if (!morsel || Time.deltaTime <= 0) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (Current != Mode.Ground || accent == 0 || direction.sqrMagnitude > .001f ||
                state.IsName("Base Layer.Ground actions.Peck") && state.normalizedTime * 76 >= 45)
            {
                morsel.SetActive(false);
                Destroy(morsel);
                morsel = null;
            }
        }
    }
}
#endif
