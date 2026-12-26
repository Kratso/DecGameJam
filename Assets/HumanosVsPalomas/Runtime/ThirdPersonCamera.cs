using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Orbits a character with the mouse and moves closer when something blocks the view.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        const float Radius = 0.15f;

        Transform target;
        Vector3 last;
        Pose overview;
        bool orthographic;
        float fieldOfView, near;
        float height, distance, reach, yaw, pitch;

        public float Yaw => yaw;
        public Vector3 Pivot => (target ? target.position : last) + Vector3.up * height;

        void Awake()
        {
            var lens = GetComponent<Camera>();
            overview = new Pose(transform.position, transform.rotation);
            orthographic = lens.orthographic;
            fieldOfView = lens.fieldOfView;
            near = lens.nearClipPlane;
        }

        internal void Overview()
        {
            target = null;
            transform.SetPositionAndRotation(overview.position, overview.rotation);
            var lens = GetComponent<Camera>();
            lens.orthographic = orthographic;
            lens.fieldOfView = fieldOfView;
            lens.nearClipPlane = near;
        }

        public void Follow(Transform character, float pivotHeight, float orbitDistance)
        {
            // The maps start on an overview, which can be orthographic.
            var lens = GetComponent<Camera>();
            lens.orthographic = false;
            lens.fieldOfView = 60;
            lens.nearClipPlane = 0.1f;

            target = character;
            height = pivotHeight;
            distance = reach = orbitDistance;
            yaw = character.eulerAngles.y;
            pitch = 15;
        }

        /// <summary>Moves the orbit to another body without turning the view. Null holds the last view.</summary>
        internal void Retarget(Transform character) => target = character;

        public void Look(float yawDelta, float pitchDelta)
        {
            yaw = Mathf.Repeat(yaw + yawDelta, 360);
            pitch = Mathf.Clamp(pitch + pitchDelta, -40, 80);
        }

        /// <summary>Turns input on the ground plane into a world direction as seen from the camera.</summary>
        public Vector3 ToWorld(float right, float forward) =>
            Vector3.ClampMagnitude(Quaternion.Euler(0, yaw, 0) * new Vector3(right, 0, forward), 1);

        void LateUpdate()
        {
            if (!target)
                return;
            last = target.position;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var back = rotation * Vector3.back;
            float free = Sweep.Cast(target, Pivot, Radius, back, distance, out var hit) ? hit.distance : distance;
            // Close in at once and ease back out.
            reach = free < reach ? free : Mathf.MoveTowards(reach, free, 6 * Time.deltaTime);
            transform.SetPositionAndRotation(Pivot + back * reach, rotation);
        }
    }
}
