using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    sealed partial class Walker
    {
        const float Space = .68f;
        const float Acceleration = 9;
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly float[] Turns = { 0, 25, -25, 50, -50, 80, -80, 110, -110 };
        readonly List<Vector3> path = new(12);
        readonly List<Walker> nearby = new(8);
        // The first steps from a standstill are too short to measure at a high frame rate. Remember the speed instead.
        Vector3 drive;
        Vector3 velocity, goal, lastFree;
        float held;
        bool sidestepping;
        float progress;
        int corner;

        public Vector3 Position { get; private set; }
        public Vector3 Velocity => velocity;

        public bool PlansToStop(Vector3 point, float radius) =>
            State == Activity.Walking && (readNext || Destination == Errand.Stroll) && (goal - point).sqrMagnitude < radius * radius;

        bool At(Vector3 p) => (Position - p).sqrMagnitude < .0004f;

        bool Face(Vector3 direction, float dt)
        {
            var t = Actor.transform;
            var target = Quaternion.LookRotation(direction);
            t.rotation = Quaternion.RotateTowards(t.rotation, target, 600 * dt);
            return Quaternion.Angle(t.rotation, target) < 1;
        }

        // Same walk and run clip speeds as the player. A hold in traffic settles back to idle.
        internal static void Stride(Animator animator, float actual, float dt)
        {
            float blend = actual < .93f ? actual / .93f : 1 + Mathf.InverseLerp(.93f, 2.85f, actual);
            animator.SetFloat(Speed, blend, .08f, dt);
        }

        void Animate(Vector3 start, float dt)
        {
            velocity = (Position - start) / dt;
            float actual = velocity.magnitude;
            Stride(animator, actual, dt);
            if (actual > 0)
                Actor.transform.position = Position + Vector3.up * PlazaPaths.Height(Position);
        }

        bool Occupied(Vector3 point)
        {
            foreach (var other in crowd.People)
                if (other != this && (point - other.Position).sqrMagnitude < Space * Space)
                    return true;
            foreach (var player in crowd.Players)
                if ((point - player).sqrMagnitude < Space * Space)
                    return true;
            return false;
        }

        // A player can stand closer than neighbours do. Always let the two move apart.
        bool Bumps(Vector3 next, Vector3 other)
        {
            float distance = (next - other).sqrMagnitude;
            return distance < Space * Space && distance <= (Position - other).sqrMagnitude;
        }

        bool Obstructed(Vector3 next)
        {
            foreach (var other in crowd.People)
                if (other != this && Bumps(next, other.Position))
                    return true;
            foreach (var player in crowd.Players)
                if (Bumps(next, player))
                    return true;
            return false;
        }

        // Exact short moves in the reserved lane. Never pass the customer in front.
        void Advance(Vector3 target, float dt, bool backwards = false)
        {
            var next = Vector3.MoveTowards(Position, target, dt * (backwards ? .8f : 1.34f));
            if (!backwards)
                Face(target - Position, dt);
            if (Obstructed(next))
                blocked += dt;
            else
            {
                blocked = 0;
                Position = next;
            }
        }

        void Travel(Vector3 point)
        {
            Change(Activity.Walking);
            goal = point;
            drive = velocity;
            lastFree = Position;
            held = 0;
            Repath(false);
        }

        void Repath(bool detour)
        {
            if (!crowd.Paths.Route(Position, goal, path, detour ? crowd.People : null))
            {
                Debug.LogError($"No route for {Actor.name} from {Position} to {goal}.", Actor);
                return;
            }
            corner = 0;
            sidestepping = false;
            progress = (path[0] - Position).magnitude;
            blocked = 0;
        }

        // A meeting at a corner or the back of a queue can leave two walkers
        // yielding to each other. Step into a free pocket before rejoining the route.
        void MakeRoom()
        {
            float best = float.MinValue;
            Vector3 pocket = Position;
            var forward = (goal - Position).normalized;
            for (int i = 0; i < 16; ++i)
            {
                var heading = Quaternion.Euler(0, i * 22.5f, 0) * forward;
                var point = Position + heading * 1.65f;
                if (!crowd.Paths.Clear(point) || !crowd.Paths.Straight(Position, point) ||
                    Occupied(point) || Occupied(Position + heading * .68f))
                    continue;

                float space = 4;
                foreach (var other in crowd.People)
                    if (other != this)
                        space = Mathf.Min(space, (point - other.Position).sqrMagnitude);
                float score = space + Vector3.Dot(heading, forward) + crowd.Between(0, .35f);
                if (score > best)
                {
                    best = score;
                    pocket = point;
                }
            }
            if (pocket != Position && crowd.Paths.Route(pocket, goal, path))
            {
                path.Insert(0, pocket);
                sidestepping = true;
                progress = 1.65f;
                corner = 0;
                blocked = 0;
            }
            held = 0;
        }

        bool Follow(float dt)
        {
            if (path.Count == 0)
                return false;
            // A whole person can join the back. Do not funnel everyone through the same point.
            float remaining = (goal - Position).sqrMagnitude;
            if (PlansToStop(Position, 1.65f) && held > .8f && crowd.Paths.AwayFromLine(Position))
                return true;
            if (remaining < .49f && (corner + 1 == path.Count || crowd.Paths.Straight(Position, goal)))
                return true;
            if (!readNext && Destination < Errand.Stroll && remaining < 5)
            {
                var line = crowd.Lines[(int)Destination];
                if (!line.HasRoom(hurry) || (line.Count > 0 && held > .7f && remaining < 1.44f))
                    return true;
            }
            while (corner + 1 < path.Count && (path[corner] - Position).sqrMagnitude < .08f)
            {
                ++corner;
                sidestepping = false;
                progress = (path[corner] - Position).magnitude;
                blocked = 0;
            }
            if ((Position - lastFree).sqrMagnitude > .45f)
            {
                lastFree = Position;
                held = 0;
            }
            else if ((held += dt) > 1.65f)
                MakeRoom();

            var delta = path[corner] - Position;
            float distance = delta.magnitude;
            if (distance < progress - .24f)
            {
                progress = distance;
                blocked = 0;
            }
            if ((blocked += dt) > 1.15f)
            {
                Repath(true);
                return false;
            }
            nearby.Clear();
            foreach (var other in crowd.People)
                if (other != this && (Position - other.Position).sqrMagnitude < 16)
                    nearby.Add(other);

            Vector3 direction = delta.normalized;
            float desired = Mathf.Min(speed, Mathf.Sqrt(2 * Acceleration * distance));
            // Commit to an agreed sidestep instead of immediately turning back towards the blockage.
            // Safe still checks every footstep for a collision or a player entering the gap.
            Vector3 move = sidestepping ? direction * Mathf.Min(pace, desired) : Steer(direction, desired, distance);
            drive = Vector3.MoveTowards(drive, move, Acceleration * dt);
            var step = Vector3.ClampMagnitude(drive * dt, distance);
            if (!Safe(step))
            {
                drive = move;
                step = Vector3.ClampMagnitude(drive * dt, distance);
            }
            if (drive.sqrMagnitude > .000001f && Safe(step))
            {
                Face(drive, dt);
                Position += step;
            }
            else
                drive = Vector3.zero;
            return false;
        }

        bool Safe(Vector3 step)
        {
            var next = Position + step;
            if (!crowd.Paths.Clear(next))
                return false;
            foreach (var other in nearby)
                if (Bumps(next, other.Position))
                    return false;
            foreach (var player in crowd.Players)
                if (Bumps(next, player))
                    return false;
            return true;
        }

        // Sample headings against predicted closest approaches. Prefer a small rightward
        // pass when both sides are equally good, so oncoming pedestrians agree.
        Vector3 Steer(Vector3 forward, float desired, float distance)
        {
            var best = Vector3.zero;
            float bestScore = -1;
            float horizon = Mathf.Min(.85f, distance / desired + .1f);
            foreach (float angle in Turns)
            {
                var heading = Quaternion.Euler(0, angle, 0) * forward;
                var ahead = heading * Mathf.Min(.52f, distance);
                if (!crowd.Paths.Clear(Position + ahead) || !crowd.Paths.Clear(Position + .5f * ahead))
                    continue;

                var proposal = heading * desired;
                float score = Vector3.Dot(heading, forward) + .18f * Vector3.Dot(heading, velocity.normalized);
                foreach (var other in nearby)
                    score -= Risk(other.Position - Position, proposal - other.velocity, horizon);
                foreach (var player in crowd.Players)
                    score -= Risk(player - Position, proposal, horizon);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = proposal;
                }
                if (angle == 0 && score >= 1)
                    break;
            }
            return best;
        }

        static float Risk(Vector3 offset, Vector3 closing, float horizon)
        {
            float approach = Vector3.Dot(offset, closing);
            if (approach <= 0)
                return 0;
            float time = Mathf.Min(horizon, approach / closing.sqrMagnitude);
            float clearance = (offset - time * closing).magnitude;
            return 3 * Mathf.Clamp01((1.05f - clearance) / .48f) * (1 - .5f * time);
        }
    }
}
