using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    enum Activity { Walking, InLine, SittingDown, Interacting, GettingUp, SteppingOut, Reading, Looking, Gone, AtRack, Changing }

    /// <summary>Short itineraries and the real animator transitions that complete each errand.</summary>
    sealed partial class Walker
    {
        static readonly int Ground = Animator.StringToHash("Ground");
        static readonly int Seated = Animator.StringToHash("Seated");
        internal static readonly int Waiting = Animator.StringToHash("Waiting");
        internal static readonly int Reading = Animator.StringToHash("Reading");
        internal static readonly int Sitting = Animator.StringToHash("Sitting");
        internal static readonly int[] Triggers =
        {
            Animator.StringToHash("BuyPaper"), Animator.StringToHash("PostLetter"),
            Animator.StringToHash("Feed"), Animator.StringToHash("WindowShop"),
            Animator.StringToHash("ChangeOutfit")
        };

        internal static readonly int GroundPath = Animator.StringToHash("Base Layer.Ground");
        /// <summary>The gesture that ends another one early.</summary>
        internal const byte Stop = byte.MaxValue;
        // A player can stand in a line without joining it. Whoever cannot move up for this long gives up.
        const float LongestBlock = 6;

        readonly PlazaCrowd crowd;
        readonly Animator animator;
        // A player's body has its own, because the paper stays when this walker is gone.
        ErrandProps props;
        readonly Queue<Errand> plan = new(4);
        readonly float pace, phase;
        public readonly bool Regular;
        Errand last = Errand.Stroll;
        bool hurry, readNext, across;
        float age, stay, elapsed, pause, blocked, speed, waitingFor;
        Vector3 exit;

        public readonly GameObject Actor;
        public Errand Destination { get; private set; }
        public Activity State { get; private set; }
        public ErrandLine Line { get; private set; }
        public uint Ticket { get; internal set; }
        public int ServiceTick { get; private set; }
        public byte Place => Ticket != 0 && Line != null ? (byte)(Line.Index(this) + 1) : (byte)0;
        public byte KioskPlace => Line?.Kind == Errand.Paper ? Place : (byte)0;
        public bool Aligned => State == Activity.Interacting && Place == 1 &&
            At(Destination == Errand.Bench ? Line.Seat : Line.Slot(0)) &&
            (Actor.transform.position - PedestrianVisual.Ground(Position)).sqrMagnitude < .0004f &&
            Vector3.Dot(Actor.transform.forward, Destination == Errand.Bench ? -Line.Face : Line.Face) > .999f;
        public bool AtExit => State == Activity.Gone;
        // The rest is what everyone may see. PlazaStreet copies it to the guests.
        public int Look { get; set; }
        /// <summary>Counts the gestures, so that a guest plays each one once.</summary>
        public byte Gestures { get; private set; }
        public byte Gesture { get; private set; }
        /// <summary>Whether the paper has reached the hand in this purchase.</summary>
        public bool Bought { get; private set; }
        /// <summary>A guided body that has finished, or stopped, and can go back to its player.</summary>
        public bool Free => Guided && State == Activity.Looking && Settled(Ground);
        public bool Stuck => (State == Activity.InLine || State == Activity.SteppingOut ||
            State == Activity.SittingDown || State == Activity.GettingUp || State == Activity.AtRack) && blocked > LongestBlock;
        public bool Carrying => readNext || Bought;
        /// <summary>A player's body, led along a street for its owner.</summary>
        public readonly bool Guided;
        readonly CapsuleCollider body;

        public Walker(PlazaCrowd crowd, GameObject actor, Vector3 position, bool regular, bool guided = false)
        {
            Guided = guided;
            this.crowd = crowd;
            Regular = regular;
            Actor = actor;
            Position = position;
            animator = actor.GetComponent<Animator>();
            phase = crowd.Between(0, 1);
            if (!guided)
                animator.Play(GroundPath, 0, phase);
            pace = crowd.Between(1.13f, 1.59f);
            body = actor.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, .895f, 0);
            body.height = 1.75f;
            body.radius = .28f;
        }

        /// <summary>Walks straight to a point, with no plan of its own afterwards.</summary>
        public void Head(Vector3 point, Errand errand)
        {
            plan.Clear();
            across = true;
            Destination = errand;
            speed = pace;
            Travel(point);
        }

        /// <summary>Takes the next place in a line. The caller has checked that there is one.</summary>
        public bool Queue(ErrandLine line)
        {
            if (Ticket != 0)
                return false;
            Destination = line.Kind;
            speed = pace;
            return Join(line);
        }

        /// <summary>Opens the paper on the spot, for as long as a neighbour would read.</summary>
        public void Read()
        {
            Destination = Errand.Stroll;
            Change(Activity.Reading);
            animator.SetBool(Reading, true);
            pause = crowd.Between(3.8f, 7.6f);
        }

        /// <summary>Gives up the place in line and stops the action. The body is free once it stands still.</summary>
        public void Cancel()
        {
            if (Line != null)
                Line.Release(this);
            Line = null;
            Bought = false;
            if (Destination == Errand.Bench)
                animator.SetBool(Sitting, false);
            LeaveRack();
            if (State == Activity.Interacting || State == Activity.Changing)
            {
                animator.ResetTrigger(Triggers[Gesture]);
                if (!Settled(Ground))
                    animator.CrossFade(GroundPath, .15f, 0, 0);
                Gesture = Stop;
                ++Gestures;
            }
            animator.SetBool(Waiting, false);
            animator.SetBool(Reading, false);
            Change(Activity.Looking);
        }

        public void Release()
        {
            Line?.Release(this);
            Line = null;
            LeaveRack();
            animator.SetBool(Waiting, false);
            Object.Destroy(body);
        }

        public void Begin(ErrandLine line, bool entering)
        {
            age = 0;
            stay = entering ? crowd.Between(56, 90) : crowd.Between(12, 72);
            plan.Clear();
            if (line != null)
            {
                Destination = line.Kind;
                Join(line);
                Actor.transform.forward = line.Face;
                if (line.Index(this) > 0 && phase > .45f)
                {
                    waitingFor = 4;
                    animator.SetBool(Waiting, true);
                    animator.Play("Base Layer.Market.Wait", 0, phase);
                }
            }
            else
            {
                if (entering && crowd.Chance(.26f))
                {
                    across = true;
                    if (crowd.Chance(.52f))
                        plan.Enqueue(Errand.Post);
                    plan.Enqueue(Errand.Leave);
                }
                else if (!entering && !Regular && stay < 24)
                    plan.Enqueue(Errand.Leave);
                Next();
                if (!entering && path.Count > 0)
                    Actor.transform.forward = (path[0] - Position).normalized;
            }
        }

        void Change(Activity state)
        {
            State = state;
            // Keep the hands current during an errand even when the camera is looking away.
            bool holding = readNext || state == Activity.Reading || state == Activity.Interacting ||
                state == Activity.Changing || (state == Activity.SteppingOut && Destination == Errand.Paper);
            animator.cullingMode = holding ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            elapsed = blocked = 0;
        }

        void MakePlan()
        {
            across = false;
            hurry = crowd.Chance(.19f);
            if (!hurry && crowd.Chance(.32f))
                plan.Enqueue(Errand.Stroll);
            // Neighbours use the racks as well, so that a change of clothes gives nobody away.
            if (crowd.Wardrobe != null && !hurry && crowd.Chance(.1f))
                plan.Enqueue(Errand.Rack);
            if (!hurry && last != Errand.Window && crowd.Chance(.14f))
            {
                plan.Enqueue(Errand.Window);
                plan.Enqueue(Errand.Paper);
                plan.Enqueue(Errand.Bench);
                return;
            }

            var previous = last;
            int visits = hurry ? 2 : 1 + crowd.Pick(3);
            for (int i = 0; i < visits; ++i)
            {
                // Short visits can handle more footfall than the bench or the window.
                Errand task;
                do
                {
                    int roll = crowd.Pick(10);
                    task = roll < 4 ? Errand.Paper : roll < 7 ? Errand.Post :
                        roll < 8 ? Errand.Bench : Errand.Window;
                } while (task == previous);
                plan.Enqueue(task);
                previous = task;
            }
        }

        void Next()
        {
            if (!Regular && age >= stay - 24 && !across)
            {
                plan.Clear();
                plan.Enqueue(Errand.Leave);
            }
            if (plan.Count == 0)
                MakePlan();
            Destination = plan.Dequeue();
            if (Destination == Errand.Rack && (aim = crowd.OpenRack()) == null)
                Destination = Errand.Stroll;
            speed = hurry ? 2.85f : pace;
            Vector3 goal = Destination switch
            {
                Errand.Stroll => crowd.Spot(1.65f),
                Errand.Leave => crowd.Door(Position, across),
                Errand.Rack => aim.Spot,
                _ => crowd.Lines[(int)Destination].Entrance
            };
            Travel(goal);
        }

        void Arrived()
        {
            if (readNext)
            {
                readNext = false;
                Change(Activity.Reading);
                animator.SetBool(Reading, true);
                pause = crowd.Between(3.8f, 7.6f);
            }
            else if (Destination == Errand.Leave)
                Change(Activity.Gone);
            else if (Destination == Errand.Rack)
            {
                if (!crowd.Offers(aim) || !Fit(aim))
                    Next();
            }
            else if (Destination == Errand.Stroll)
            {
                Change(Activity.Looking);
                pause = crowd.Between(.55f, 2.6f);
                animator.SetBool(Waiting, true);
            }
            else
            {
                last = Destination;
                if (!Join(crowd.Lines[(int)Destination]))
                    Next();
            }
        }

        bool Join(ErrandLine line)
        {
            if (!line.Join(this, hurry))
                return false;
            Line = line;
            last = Destination;
            pause = crowd.Between(.12f, .65f);
            waitingFor = 0;
            Change(Activity.InLine);
            return true;
        }

        bool Settled(int state) => !animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).shortNameHash == state;

        void TakeTurn(float dt)
        {
            int place = Line.Index(this);
            Vector3 spot = Line.Slot(place);
            if (Stuck && !Guided)
            {
                GiveUp();
                return;
            }
            if (!At(spot))
            {
                waitingFor = 0;
                animator.SetBool(Waiting, false);
                if (Settled(Ground))
                    Advance(spot, dt);
                return;
            }

            blocked = 0;
            if (place != 0)
            {
                Face(Line.Face, dt);
                waitingFor += dt;
                animator.SetBool(Waiting, waitingFor > phase * 3.8f);
                return;
            }

            animator.SetBool(Waiting, false);
            var direction = Destination == Errand.Bench ? -Line.Face : Line.Face;
            if (!Face(direction, dt) || !Settled(Ground) || (pause -= dt) > 0)
                return;
            if (Destination == Errand.Bench)
                Change(Activity.SittingDown);
            else
                Act();
        }

        void Act()
        {
            ServiceTick = crowd.HostTick;
            Bought = false;
            if (Destination != Errand.Window && !Guided && props == null)
                props = new ErrandProps(animator);
            animator.SetTrigger(Triggers[(int)Destination]);
            Gesture = (byte)Destination;
            ++Gestures;
            pause = Destination == Errand.Window ? crowd.Between(.35f, 4.5f) : crowd.Between(.12f, .55f);
            Change(Activity.Interacting);
        }

        void Interact(float dt)
        {
            // Only a live front ticket at the counter can receive the paper. Neither elapsed
            // render time nor the end of a clip can complete an online purchase.
            if (Destination == Errand.Paper && !Bought)
            {
                if (Ticket == 0 || Line == null || Line.Index(this) != 0 || !At(Line.Slot(0)))
                {
                    Cancel();
                    return;
                }
                if (crowd.Hosted ? crowd.HostTick - ServiceTick < PublicBody.PaperTicks :
                    elapsed < ErrandProps.PaperContact)
                    return;
                Bought = true;
            }
            // A short presentation clip may finish before the host's contact.
            // Keep the guided customer in service through the last sample.
            if (Guided && crowd.Hosted && Destination != Errand.Paper &&
                crowd.HostTick - ServiceTick <= ErrandCard.Duration(Line.Destination))
                return;
            bool bench = Destination == Errand.Bench;
            // Wait for the one-shot clip to finish and return to its source state.
            if (elapsed < .6f || !Settled(bench ? Seated : Ground) || (pause -= dt) > 0)
                return;
            if (bench)
            {
                animator.SetBool(Sitting, false);
                Change(Activity.GettingUp);
            }
            else
                StepAside();
        }

        void StepAside()
        {
            int side = crowd.Chance(.5f) ? 1 : -1;
            exit = Line.Exit(side);
            if (!CanExit(exit) && CanExit(Line.Exit(-side)))
                exit = Line.Exit(-side);
            Change(Activity.SteppingOut);
        }

        // The surveyed map is static. A customer or a new obstacle can now block the side
        // that was open at the beginning of service.
        bool CanExit(Vector3 point)
        {
            if (!crowd.Paths.Clear(point) || Occupied(point))
                return false;
            var delta = point - Position;
            return !Physics.CapsuleCast(Position + Vector3.up * .5f, Position + Vector3.up * 1.4f, .23f,
                delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        // The lane itself is off limits to the route finder. Step out sideways first.
        void GiveUp()
        {
            var side = crowd.Lines[(int)last].Side;
            foreach (float across in new[] { 1.64f, -1.64f, 2.4f, -2.4f })
            {
                var point = Position + side * across;
                if (!CanExit(point))
                    continue;
                exit = point;
                Line?.Release(this);
                Line = null;
                animator.SetBool(Waiting, false);
                Destination = Errand.Stroll;
                Change(Activity.SteppingOut);
                return;
            }
        }

        void ClearSpot(float dt)
        {
            if (!At(exit))
            {
                if (Line != null && !CanExit(exit))
                {
                    int side = Vector3.Dot(exit - Line.Front, Line.Side) > 0 ? -1 : 1;
                    var other = Line.Exit(side);
                    if (!CanExit(other))
                    {
                        // Keep the front reserved through a brief obstruction. A prolonged
                        // one gives the player control or sends a neighbour to a wider gap.
                        blocked += dt;
                        if (Stuck && !Guided)
                            GiveUp();
                        return;
                    }
                    exit = other;
                }
                Advance(exit, dt);
                if (Line == null && blocked > 1)
                    GiveUp();
                return;
            }
            var stop = Line;
            Line?.Release(this);
            Line = null;
            Bought = false;
            if (Guided)
                Change(Activity.Looking);
            else if (Destination == Errand.Paper && !hurry && crowd.Chance(.8f))
            {
                // Read a few paces away from the counter, out of the next customer's way.
                readNext = true;
                var side = (exit - stop.Front).normalized;
                speed = pace;
                Travel(crowd.ReadingSpot(exit, side, -stop.Face));
            }
            else
                Next();
        }

        public void Pose() => props?.Pose(Carrying);

        public void Tick(float dt)
        {
            age += dt;
            elapsed += dt;
            var start = Position;
            if (runUntil != 0)
            {
                React(dt);
                Animate(start, dt);
                return;
            }
            switch (State)
            {
                case Activity.Walking:
                    if (Follow(dt))
                        Arrived();
                    break;
                case Activity.InLine:
                    TakeTurn(dt);
                    break;
                case Activity.SittingDown:
                    // Back up to the authored bench pose (local Z .52), facing out.
                    if (!At(Line.Seat))
                        Advance(Line.Seat, dt, true);
                    else
                    {
                        animator.SetBool(Sitting, true);
                        if (Settled(Seated))
                            Act();
                    }
                    break;
                case Activity.Interacting:
                    Interact(dt);
                    break;
                case Activity.GettingUp:
                    if (Settled(Ground))
                    {
                        if (!At(Line.Front))
                            Advance(Line.Front, dt);
                        else
                            StepAside();
                    }
                    break;
                case Activity.SteppingOut:
                    ClearSpot(dt);
                    break;
                case Activity.AtRack:
                    StandAtRack(dt);
                    break;
                case Activity.Looking:
                case Activity.Reading:
                    if (Guided && State == Activity.Looking)
                        break;
                    if (elapsed >= pause)
                    {
                        animator.SetBool(Waiting, false);
                        animator.SetBool(Reading, false);
                        if (Guided)
                            Change(Activity.Looking);
                        else if (Settled(Ground))
                            Next();
                    }
                    break;
            }
            Animate(start, dt);
        }
    }
}
