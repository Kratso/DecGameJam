using UnityEngine;

namespace HumanosVsPalomas
{
    sealed partial class Walker
    {
        const float ReactionRadius = 6;
        const int ShortRun = 2 * MatchRound.Hz;
        const int LongRun = 4 * MatchRound.Hz;

        Vector3 danger, laneCentre, laneSide;
        bool standingUp;
        int runUntil;

        // Only the host knows why a pedestrian left a queue. The street continues
        // to send ordinary pose changes and footsteps, with no bystander flag.
        internal bool Fleeing => runUntil > crowd.HostSteps;

        internal void Scatter(Vector3 point)
        {
            if (Guided || !crowd.Hosted) return;
            // Subtracting two world positions can round an exact six metres up by a few microns.
            float distance = Vector3.Distance(Position, point);
            if (distance > ReactionRadius && !Mathf.Approximately(distance, ReactionRadius))
                return;

            danger = point;
            runUntil = crowd.HostSteps + ShortRun + crowd.Pick(LongRun - ShortRun + 1);
            if (Line != null)
            {
                laneSide = Line.Side;
                if (Vector3.Dot(laneSide, Position - danger) < 0) laneSide = -laneSide;
                standingUp = Line.Kind == Errand.Bench && Vector3.Dot(Position - Line.Front, Line.Face) > 0;
                laneCentre = standingUp ? Line.Front : Position;
            }
            bool seated = animator.GetBool(Sitting);
            Cancel();
            animator.SetBool(Sitting, false);
            if (seated) animator.CrossFade(GroundPath, .15f, 0, 0);
            readNext = across = false;
            plan.Clear();
            Destination = Errand.Stroll;
        }

        // A service lane is intentionally outside the route grid. Step out before
        // asking for a path, even if a long obstruction outlasts the reaction.
        void ClearLane(float dt)
        {
            // The seated pose is behind the standing point. As in a normal
            // get-up, clear the bench itself before attempting a side exit.
            if (standingUp)
            {
                if (!At(laneCentre))
                {
                    Advance(laneCentre, dt);
                    return;
                }
                standingUp = false;
            }
            if (laneSide == Vector3.zero)
            {
                laneSide = Actor.transform.right;
                laneCentre = Position;
            }
            // Keep both exits fixed in the lane. Extending the target with every
            // step can put it inside the next stall and reverse a half-finished exit.
            // A customer moving up may block just the next step. Commit to the
            // other side instead of trying the original direction every tick.
            if (!StepOut(laneCentre + laneSide * 1.64f, dt) &&
                StepOut(laneCentre - laneSide * 1.64f, dt))
                laneSide = -laneSide;
        }

        bool StepOut(Vector3 point, float dt)
        {
            if (!CanExit(point)) return false;
            var before = Position;
            Advance(point, dt);
            return Position != before;
        }

        void React(float dt)
        {
            if (!crowd.Paths.Clear(Position))
            {
                ClearLane(dt);
                return;
            }
            if (!Fleeing)
            {
                runUntil = 0;
                laneSide = Vector3.zero;
                standingUp = false;
                Next();
                return;
            }
            if (State == Activity.Walking && !Follow(dt)) return;

            // Prefer a clear route away. At a wall, fan out in both directions.
            // Use the ordinary walker route and steering to yield to other bodies.
            var away = (Position - danger).normalized;
            if (away == Vector3.zero) away = Actor.transform.forward;
            var heading = Quaternion.Euler(0, crowd.Between(-25, 25), 0) * away;
            for (int i = 0; i < 12; ++i)
            {
                int turn = (i % 2 == 0 ? -1 : 1) * ((i + 1) / 2) * 30;
                var point = Position + Quaternion.Euler(0, turn, 0) * heading * ReactionRadius;
                if (!crowd.Paths.AwayFromLine(point) || !crowd.Paths.Straight(Position, point) ||
                    Occupied(point)) continue;
                speed = 2.85f;
                Travel(point);
                return;
            }
            // In a narrow pocket the best route may bend around the corner.
            speed = 2.85f;
            Travel(crowd.Spot(1.65f));
        }
    }
}
