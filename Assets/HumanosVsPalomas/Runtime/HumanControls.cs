using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Keyboard and mouse for a human player.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(HumanMotor))]
    public sealed class HumanControls : MonoBehaviour
    {
        public const string Help = "WASD  walk\nShift  run\nSpace  jump\nMouse  look around";

        public ThirdPersonCamera View { get; set; }
        HumanMotor motor;

        void Awake() => motor = GetComponent<HumanMotor>();
        void OnDisable() => motor.Move(Vector3.zero, false);

        void Update()
        {
            motor.Move(View.ToWorld(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
                Input.GetKey(KeyCode.LeftShift));
            if (Input.GetKeyDown(KeyCode.Space))
                motor.Jump();
        }
    }
}
