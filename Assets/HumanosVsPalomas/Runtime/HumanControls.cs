using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Keyboard and mouse for a human player.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(HumanMotor))]
    public sealed class HumanControls : MonoBehaviour
    {
        public const string Help = "WASD  walk\nShift  run\nSpace  jump\nMouse  look around";

        public ThirdPersonCamera View { get; set; }
        internal SoloErrands Solo { get; set; }
        HumanMotor motor;

        PlazaAvatar online;

        void Awake()
        {
            motor = GetComponent<HumanMotor>();
            online = GetComponent<PlazaAvatar>();
        }

        void OnDisable()
        {
            if (online) online.StopInput();
            else motor.Move(Vector3.zero, false);
        }

        void Update()
        {
            var direction = View.ToWorld(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            bool moving = direction.sqrMagnitude > .01f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Solo && Solo.Gesture(SoloGestures.Pressed(), moving)) return;
#endif
            if (Solo && !moving && Input.GetKeyDown(KeyCode.C) && Solo.TryFitting())
                return;
            if (Solo && Solo.Handle(moving, Input.GetKeyDown(KeyCode.E)))
                return;
            bool run = Input.GetKey(KeyCode.LeftShift);
            if (online)
                online.Drive(direction, 0, run);
            else
                motor.Move(direction, run);
            if (online)
            {
                if (Input.GetKeyDown(KeyCode.E) && online.Available != PlazaAvatar.Offer.None)
                    online.ActRpc(PlazaAvatar.Action.Interact, default);
            }
            else if (Input.GetKeyDown(KeyCode.Space))
                motor.Jump();
        }
    }
}
