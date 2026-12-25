using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    // CharacterControllers simulate on the host. A guest owns only the input
    // RPCs and its camera. NetworkTransform and NetworkAnimator present the result.
    internal sealed class PlazaAvatar : NetworkBehaviour
    {
        internal enum Action : byte { Jump, Perch, Dive }

        struct Flight : INetworkSerializable
        {
            public PigeonMotor.Mode Mode;
            public byte Perch;
            public float RecoverUntil, AnimationSpeed;

            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Mode);
                s.SerializeValue(ref Perch);
                s.SerializeValue(ref RecoverUntil);
                s.SerializeValue(ref AnimationSpeed);
            }
        }

        readonly NetworkVariable<Flight> flight = new();
        PlazaSession session;
        HumanMotor human;
        PigeonMotor bird;
        Animator animator;
        float nextSend, expires;
        ushort sent, received;
        bool hasInput;
        public bool IsPigeon => bird;

        public override void OnNetworkSpawn()
        {
            session = NetworkManager.GetComponent<PlazaSession>();
            human = GetComponent<HumanMotor>();
            bird = GetComponent<PigeonMotor>();
            animator = GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!IsServer)
            {
                if (human) human.enabled = false;
                if (bird) bird.enabled = false;
                GetComponent<CharacterController>().enabled = false;
            }
            if (bird)
            {
                if (IsServer)
                    PublishFlight();
                else
                {
                    flight.OnValueChanged += DisplayFlight;
                    DisplayFlight(default, flight.Value);
                }
            }
            session.AddAvatar(this);
        }

        public override void OnNetworkDespawn()
        {
            flight.OnValueChanged -= DisplayFlight;
            if (session)
                session.RemoveAvatar(this);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsServer)
                return;
            if (bird && flight.Value.Mode != bird.Current)
                PublishFlight();
            if (hasInput && Time.unscaledTime >= expires)
            {
                hasInput = false;
                Apply(Vector3.zero, 0, false, false, default);
            }
        }

        void PublishFlight()
        {
            byte perch = 0;
            var starts = session.Layout.PigeonPerches;
            for (int i = 0; i < starts.Count; ++i)
                if (starts[i] == bird.Perch)
                    perch = (byte)i;
            flight.Value = new Flight
            {
                Mode = bird.Current,
                Perch = perch,
                RecoverUntil = (float)NetworkManager.ServerTime.Time + bird.RecoveryLeft,
                AnimationSpeed = animator.speed
            };
        }

        void DisplayFlight(Flight _, Flight state) =>
            bird.ShowState(state.Mode, session.Layout.PigeonPerches[state.Perch],
                state.RecoverUntil - (float)NetworkManager.ServerTime.Time, state.AnimationSpeed);

        internal void Drive(Vector3 direction, float climb, bool run, bool aim = false, Vector3 target = default)
        {
            if (!IsSpawned || !IsOwner)
                return;
            if (IsServer)
                Apply(direction, climb, run, aim, target);
            else if (Time.unscaledTime >= nextSend)
            {
                nextSend = Time.unscaledTime + 1f / PlazaSession.TickRate;
                DriveRpc(++sent, direction, climb, run, aim, target);
            }
        }

        internal void StopInput()
        {
            nextSend = 0;
            Drive(Vector3.zero, 0, false);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        void DriveRpc(ushort sequence, Vector3 direction, float climb, bool run, bool aim, Vector3 target)
        {
            if (hasInput && unchecked((short)(sequence - received)) <= 0 ||
                !ValidInput(direction, climb, target))
                return;
            hasInput = true;
            received = sequence;
            expires = Time.unscaledTime + 0.35f;
            Apply(direction, climb, run, aim, target);
        }

        // Comparisons fail closed for NaN, infinity and impossible aim coordinates.
        internal static bool ValidInput(Vector3 direction, float climb, Vector3 target) =>
            direction.sqrMagnitude <= 1.01f && Mathf.Abs(climb) <= 1 && target.sqrMagnitude <= 200 * 200;

        void Apply(Vector3 direction, float climb, bool run, bool aim, Vector3 target)
        {
            if (human)
                human.Move(direction, run);
            else
            {
                bird.Move(direction, climb, run);
                if (aim)
                    bird.Aim(target, out _);
                else
                    bird.StopAiming();
            }
        }

        // Edge inputs must survive packet loss. Include the release target since
        // the last unreliable aim packet may arrive later or not at all.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void ActRpc(Action action, Vector3 target)
        {
            if (!ValidInput(default, 0, target))
                return;
            switch (action)
            {
                case Action.Jump:
                    if (human) human.Jump();
                    else bird.TakeOff();
                    break;
                case Action.Perch when bird:
                    var closest = PigeonControls.NearestPerch(bird, session.Layout.PigeonPerches);
                    if (closest) bird.TryPerch(closest);
                    break;
                case Action.Dive when bird:
                    bird.Aim(target, out _);
                    bird.ReleaseDive();
                    break;
            }
        }
    }
}
