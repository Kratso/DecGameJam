using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    // CharacterControllers simulate on the host. A guest owns only the input RPCs and its camera.
    // NetworkTransform and NetworkAnimator present the birds. A human's object exists only on the host and
    // for its player, and stays invisible. Everybody sees the human through PlazaStreet, like any neighbour.
    internal sealed partial class PlazaAvatar : NetworkBehaviour
    {
        internal enum Action : byte { Jump, Perch, Dive, Interact }
        /// <summary>What E would do here.</summary>
        internal enum Offer : byte { None, Street, Line, Read, Post, Bench, Window, Rack }
        internal enum Stage : byte { None, Leaving, Away, Returning }
        internal enum Note : byte { None, Watched, Blocked }
        internal enum Step : byte { None, InLine, Buying, SteppingAside, Reading, Stopping, Changing }
        internal enum Refusal : byte
        {
            None, LineFull, GoToBack, GoToCounter, Blocked, NoRoomToRead, AlreadyQueued,
            RackBusy, RackUsed, RackOpen, RackLate, NoOutfit
        }
        // The private list of a draw without a score. A scored match keeps its own list in Score.
        [System.Flags] internal enum Tasks : byte { None, Street = 1, Paper = 2 }

        // Minimum time out of sight, trip cooldown and retry after a failed departure.
        const float ShortestAway = 5, LongestAway = 10, Rest = 45, Retry = 3;
        // Somebody can stand in the way for as long as they like. Give the player back their legs.
        const float LongestWalk = 25;

        // Hold the most recent remote direction for at most six network ticks.
        const int InputTicks = 6;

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

        // How a trip out of the plaza is going. Until is the return or the end of the rest, in server time.
        internal struct Trip : INetworkSerializable
        {
            public Stage Stage;
            public Note Note;
            public float Until;

            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Stage);
                s.SerializeValue(ref Note);
                s.SerializeValue(ref Until);
            }
        }

        // The player's own view of a stop. Everybody else sees only the pedestrian.
        internal struct Visit : INetworkSerializable, System.IEquatable<Visit>
        {
            public Step Step;
            public Refusal Refusal;
            public byte Place;
            public uint Ticket;
            public bool Paper;
            // Which stop the player is at. Only meaningful during a step.
            public Errand Stop;
            // The racks this player has already changed at, by Rack.Bit.
            public byte Racks;

            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Step);
                s.SerializeValue(ref Refusal);
                s.SerializeValue(ref Place);
                s.SerializeValue(ref Ticket);
                s.SerializeValue(ref Paper);
                s.SerializeValue(ref Stop);
                s.SerializeValue(ref Racks);
            }

            public bool Equals(Visit other) =>
                Step == other.Step && Refusal == other.Refusal && Place == other.Place &&
                Ticket == other.Ticket && Paper == other.Paper && Stop == other.Stop &&
                Racks == other.Racks;
        }

        // Seconds a refusal stays up, and a paper stays in the hand. Neighbours carry one a few metres.
        const float NoteTime = 2.5f, CarryTime = 10;

        static NetworkVariable<T> Private<T>() => new(default, NetworkVariableReadPermission.Owner);

        readonly NetworkVariable<Flight> flight = new();
        // Nobody else receives a human's object at all. The permission is a second lock.
        readonly NetworkVariable<ushort> actor = Private<ushort>();
        readonly NetworkVariable<Trip> trip = Private<Trip>();
        readonly NetworkVariable<Visit> visit = Private<Visit>();
        readonly NetworkVariable<bool> eliminated = Private<bool>();
        readonly NetworkVariable<Score> score = Private<Score>();
        readonly NetworkVariable<Tasks> tasks = Private<Tasks>(), done = Private<Tasks>();
        PlazaSession session;
        HumanMotor human;
        PigeonMotor bird;
        Animator animator;
        float nextSend;
        int? expires;
        ushort sent, received, actions, acted, marks, marked;
        MarkSight cover;
        Transform head;
        PlazaCrowd crowd;
        Walker guide;
        int leftBy;
        bool credit, following, still, moving, paid;
        float walking, noteUntil, carryUntil;
        Refusal refusal;
        ErrandProps props;
        byte gestured, gesture;
        public bool IsPigeon => bird;
        // NGO can hand an object to the host before it despawns after a disconnect.
        internal ulong Player { get; private set; }
        /// <summary>The visible body on the host. It keeps its look for the whole round.</summary>
        internal GameObject Body { get; private set; }
        internal int Look { get; private set; }
        internal Trip Outing => trip.Value;
        internal Tasks ToDo => tasks.Value;
        internal Tasks Done => done.Value;
        internal bool Away => trip.Value.Stage == Stage.Away;
        internal float Left => trip.Value.Until - (float)NetworkManager.ServerTime.Time;
        internal Vector3 Ear => transform.position + Vector3.up * (bird ? .25f : 1.5f);
        /// <summary>What this computer shows for the player, or null while they are away.</summary>
        internal Transform Shown => bird ? transform : !IsServer ?
            session.Street.Find((byte)actor.Value, (byte)(actor.Value >> 8)) :
            Body && Body.activeSelf ? Body.transform : null;
        internal Visit AtStop => visit.Value;
        internal bool Alive => !eliminated.Value;
        internal Score Own => score.Value;
        internal byte KioskPlace => guide?.KioskPlace ?? 0;
        // Public on the host, through PlazaStreet.
        internal bool Carrying { get; private set; }
        internal byte Gesture => guide != null && guide.Gestures != 0 ? guide.Gesture : gesture;
        internal byte Gestures => (byte)(gestured + (guide != null ? guide.Gestures : 0));
        internal bool CanLeave => Available == Offer.Street;
        internal Walker Guide => guide;
        /// <summary>The rack in reach during a scored match. The player's computer uses it for the prompt.</summary>
        internal Rack NearRack
        {
            get
            {
                var body = Shown;
                return body && session.Crowd && session.Room && session.Room.State.Active
                    ? session.Crowd.RackAt(Flat(body.position)) : null;
            }
        }
        /// <summary>The host and the player work this out alike. Only the host knows if a line has room.</summary>
        internal Offer Available
        {
            get
            {
                if (!human || !Alive || trip.Value.Stage != Stage.None || visit.Value.Step != Step.None || !session.Crowd)
                    return Offer.None;
                var body = Shown;
                if (!body)
                    return Offer.None;
                var p = body.position;
                p.y = 0;
                if (NearRack != null)
                    return Offer.Rack;
                // Every stop is open in a scored match, whether or not it is on this player's list.
                var line = session.Crowd.LineAt(p, session.Room && session.Room.State.Active);
                return line != null ? OfferAt(line.Kind) :
                    PlazaCrowd.StreetAt(p) >= 0 && Left <= 0 ? Offer.Street :
                    visit.Value.Paper ? Offer.Read : Offer.None;
            }
        }
        internal static Offer OfferAt(Errand stop) => stop == Errand.Paper ? Offer.Line : (Offer)((int)Offer.Read + (int)stop);
        internal Transform ReservedPerch => bird ? bird.Perch : null;
        internal Transform NearestPerch() => PigeonControls.NearestPerch(bird, session.Perches, session);

        public override void OnNetworkSpawn()
        {
            session = NetworkManager.GetComponent<PlazaSession>();
            human = GetComponent<HumanMotor>();
            bird = GetComponent<PigeonMotor>();
            animator = GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Player = OwnerClientId;
            if (!IsServer)
            {
                if (human) human.enabled = false;
                if (bird) bird.enabled = false;
                GetComponent<CharacterController>().enabled = false;
                if (human) HideSeat();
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
            if (Body)
            {
                Destroy(Body);
                Undress();
            }
            if (session)
                session.RemoveAvatar(this);
        }

        void HideSeat()
        {
            foreach (var part in GetComponentsInChildren<Renderer>(true))
                part.enabled = false;
        }

        /// <summary>Puts the player into a neighbour's body on the host.</summary>
        internal void Dress(PlazaCrowd plaza, int look, Transform parent)
        {
            crowd = plaza;
            Look = look;
            animator = PedestrianVisual.Create(plaza.Cast[look], transform.position, transform.rotation, parent);
            // Stagger the starting stride like the neighbours, without consuming the seeded crowd sequence.
            animator.Play(Walker.GroundPath, 0, Random.value);
            Body = animator.gameObject;
            Body.name = "Pedestrian";
            gameObject.layer = Body.layer;
            HideSeat();
            // Either outfit, like the neighbours. The first one alone would stand out from them.
            Outfits.Wear(Body, Random.Range(0, 2) == 1);
            human.Wear(animator);
            props = new ErrandProps(animator, plaza.gameObject.scene);
            tasks.Value = Tasks.Street | Tasks.Paper;
        }

        /// <summary>The round is over. PlazaStreet destroys the body.</summary>
        internal void Undress()
        {
            EndStations();
            if (!Body)
                return;
            if (guide != null && crowd)
                crowd.Release(guide);
            Body.SetActive(false);
            human.enabled = false;
            Body = null;
            guide = null;
            props = null;
        }

        /// <summary>Host lifecycle hook for #47. A lost life ends a visit without undoing earned tasks.</summary>
        internal void EndLife()
        {
            if (!IsSpawned || !IsServer || !human || !Alive || !Body)
                return;
            eliminated.Value = true;
            EndStations();
            if (guide != null)
                LetGo();
            TakeOver();
            Body.SetActive(false);
            Carrying = false;
            expires = null;
            trip.Value = default;
            visit.Value = default;
        }

        internal void Report(Score now)
        {
            if (!now.Equals(score.Value))
                score.Value = now;
        }

        internal void Bind(byte id, byte generation) => actor.Value = (ushort)(id | generation << 8);

        void ExpireInput()
        {
            if (expires.HasValue && NetworkManager.NetworkTickSystem.LocalTime.Tick >= expires.Value)
            {
                expires = null;
                Apply(Vector3.zero, 0, false, false, default);
            }
        }

        internal void StepHost(float dt)
        {
            if (!IsSpawned || !IsServer || !Alive)
                return;
            ExpireInput();
            if (!Body)
                return;
            human.Step(dt);
            Travel(dt);
            Attend();
        }

        void Update()
        {
            if (!IsSpawned || !human || !IsOwner || !session.Street.Ready)
                return;
            // Hold the last view while the body is out of the plaza or still on its way here.
            var shown = Shown;
            if (shown || following)
                session.Follow(this, shown);
            following |= shown;
        }

        void Set(Stage stage, float seconds = 0, Note note = Note.None) => trip.Value = new Trip
        {
            Stage = stage, Note = note, Until = (float)NetworkManager.ServerTime.Time + seconds
        };

        void LeaveByStreet()
        {
            if (!Body || trip.Value.Stage != Stage.None || Left > 0)
                return;
            var at = transform.position;
            at.y = 0;
            leftBy = PlazaCrowd.StreetAt(at);
            if (leftBy < 0)
                return;
            guide = crowd.LeadOut(Body, Look, at);
            if (guide == null)
            {
                Set(Stage.None, 0, Note.Blocked);
                return;
            }
            TakeOver();
            Carrying = false;
            walking = 0;
            credit = true;
            Set(Stage.Leaving);
        }

        // The neighbours' code moves the body. The player's motor and collider rest.
        void TakeOver()
        {
            GetComponent<CharacterController>().enabled = human.enabled = false;
        }

        void LetGo()
        {
            gesture = Gesture;
            gestured = Gestures;
            crowd.Release(guide);
            guide = null;
        }

        void HandBack()
        {
            var pace = guide.Velocity;
            LetGo();
            // The guide no longer updates the hands, but the folded paper can stay visible.
            if (Carrying)
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            human.Resume(transform.position, transform.rotation, pace);
            GetComponent<CharacterController>().enabled = human.enabled = true;
        }

        void Interact(Offer requested)
        {
            var match = session.Live?.Match;
            if (stations != null && match == null || !Body || !Alive || trip.Value.Stage != Stage.None)
                return;
            if (guide != null)
            {
                if (guide.Ticket != 0 && requested != Offer.Street && requested != Offer.Read)
                    Refuse(Refusal.AlreadyQueued);
                return;
            }
            // E names the intended activity, never a line position, ticket, price or completion.
            // A stale offer cannot turn into a different errand when it reaches the host.
            switch (requested)
            {
                case Offer.Street:
                    if (Available == Offer.Street)
                        LeaveByStreet();
                    return;
                case Offer.Line when match != null && match.HasCard(Player):
                case Offer.Post when match != null:
                case Offer.Bench when match != null:
                case Offer.Window when match != null:
                    // The queue checks the place, the reach and the room for one more.
                    JoinStation(match, match.Id, lastRequest + 1,
                        requested == Offer.Line ? Errand.Paper : (Errand)(requested - Offer.Read));
                    return;
                case Offer.Rack:
                    if (match != null)
                        VisitRack(match);
                    return;
                case Offer.Line:
                    var line = crowd.Lines[(int)Errand.Paper];
                    guide = crowd.Queue(Body, Look, transform.position, line, out refusal);
                    break;
                case Offer.Read:
                    if (!Carrying)
                        return;
                    if (Available != Offer.Read || crowd.LineAt(Flat(transform.position)) != null)
                    {
                        Refuse(Refusal.NoRoomToRead);
                        return;
                    }
                    guide = crowd.Read(Body, Look, transform.position);
                    refusal = guide == null ? Refusal.NoRoomToRead : Refusal.None;
                    break;
                default:
                    return;
            }
            noteUntil = Time.time + NoteTime;
            if (guide == null)
            {
                Report();
                return;
            }
            StartVisit();
        }

        void StartVisit()
        {
            TakeOver();
            // Neighbours open their paper or put it away before they do anything else.
            still = !moving;
            Carrying = paid = false;
            Report();
        }

        static Vector3 Flat(Vector3 p) => new(p.x, 0, p.z);

        bool Visiting => guide != null && trip.Value.Stage == Stage.None;

        void Refuse(Refusal reason)
        {
            refusal = reason;
            noteUntil = Time.time + NoteTime;
            Report();
        }

        // Check before walkers step so a displacement on the contact tick cannot earn progress.
        internal void ValidateVisit()
        {
            if (!Visiting || guide.Line == null || !Body)
                return;
            if (guide.Ticket != 0 && guide.Line.Index(guide) >= 0 &&
                InReach(transform.position, guide.Position) && InReach(Body.transform.position, guide.Position))
                return;
            guide.Cancel();
            Refuse(Refusal.Blocked);
        }

        // Follows the body through a stop, awards the errand and returns control.
        void Attend()
        {
            if (Visiting)
            {
                transform.SetPositionAndRotation(Body.transform.position, Body.transform.rotation);
                SampleStation();
                Collect();
                if (guide.Stuck)
                {
                    guide.Cancel();
                    Refuse(Refusal.Blocked);
                }
                if (guide.Free)
                {
                    HandBack();
                    carryUntil = Time.time + CarryTime;
                }
            }
            else if (guide == null && Carrying && Time.time > carryUntil)
            {
                Carrying = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            if (Time.time > noteUntil)
                refusal = Refusal.None;
            Report();
        }

        // The paper is in the hand at the same moment for everybody. Only this player learns that it counted.
        void Collect()
        {
            if (paid || !guide.Bought)
                return;
            paid = Carrying = true;
            session.Live?.Bought(Player);
            if (stations == null && (tasks.Value & Tasks.Paper) != 0 && (done.Value & Tasks.Paper) == 0)
                done.Value |= Tasks.Paper;
        }

        void Report()
        {
            var step = !Visiting ? Step.None : guide.State switch
            {
                Activity.InLine => Step.InLine,
                Activity.Interacting => Step.Buying,
                Activity.SteppingOut => Step.SteppingAside,
                Activity.Reading => Step.Reading,
                Activity.AtRack or Activity.Changing => Step.Changing,
                _ => Step.Stopping
            };
            var now = new Visit
            {
                Step = step, Refusal = refusal, Paper = Carrying,
                Ticket = guide?.Ticket ?? 0, Place = guide?.Place ?? 0,
                Stop = Visiting && guide.Line != null ? guide.Line.Kind : default,
                Racks = session.Live?.Wardrobe?.UsedBy(Player) ?? 0
            };
            if (!now.Equals(visit.Value))
                visit.Value = now;
        }

        // Moving gives up the place in line or the action. The keys held when pressing E do not count.
        void Interrupt(bool moving)
        {
            if (!Visiting || guide.State == Activity.Looking)
                return;
            if (!moving)
                still = true;
            else if (still)
            {
                Collect();
                guide.Cancel();
            }
        }

        // The same walk, exits and entrances as a neighbour, one leg at a time.
        void Travel(float dt)
        {
            var stage = trip.Value.Stage;
            if (stage == Stage.None)
                return;
            if (stage == Stage.Away)
            {
                if (Left > 0)
                    return;
                guide = crowd.LeadIn(Body, Look, leftBy);
                if (guide == null)
                    return;
                walking = 0;
                Set(Stage.Returning);
            }
            transform.SetPositionAndRotation(Body.transform.position, Body.transform.rotation);
            walking += dt;
            if (stage == Stage.Leaving && (guide.AtExit || walking > LongestWalk))
            {
                if (guide.AtExit && !crowd.Seen(guide.Position, this))
                {
                    LetGo();
                    Body.SetActive(false);
                    Set(Stage.Away, Random.Range(ShortestAway, LongestAway));
                    session.Live?.Observe(Player, ++lastRequest, Errands.Street, ErrandCard.Signal.Begin);
                    return;
                }
                credit = false;
                Set(Stage.Returning, 0, guide.AtExit ? Note.Watched : Note.Blocked);
                crowd.TurnBack(guide);
            }
            else if (stage == Stage.Returning && (PlazaCrowd.Inside(guide.Position) || guide.State != Activity.Walking))
            {
                HandBack();
                if (credit)
                {
                    done.Value |= Tasks.Street;
                    session.Live?.Observe(Player, lastRequest, Errands.Street, ErrandCard.Signal.BackInside);
                }
                Set(Stage.None, credit ? Rest : Retry, trip.Value.Note);
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsServer)
                return;
            if (Body && Body.activeSelf && Time.deltaTime > 0)
                props.Pose(Carrying);
            if (bird && flight.Value.Mode != bird.Current)
                PublishFlight();
            if (!session.Crowd)
                ExpireInput();
        }

        void PublishFlight()
        {
            byte perch = 0;
            var starts = session.Perches;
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
            bird.ShowState(state.Mode, session.Perches[state.Perch],
                state.RecoverUntil - (float)NetworkManager.ServerTime.Time, state.AnimationSpeed);

        bool Playing => Alive && (!session.Room || session.Room.Running) &&
            (session.Crowd ? session.Street.Ready : session.InRound);

        bool CanSend => IsSpawned && IsOwner && Playing && !NetworkManager.ShutdownInProgress;

        // The lifetime of the owned object, the round and the input stream must all agree.
        // Reliable actions and lossy movement have independent sequence spaces.
        internal static bool Fresh(ushort current, ushort round, ushort previous, ushort sequence, int age, int limit) =>
            current == round && unchecked((short)(sequence - previous)) > 0 && age >= -6 && age <= limit;

        bool Accept(ushort round, ushort previous, ushort sequence, int tick, int limit) =>
            IsSpawned && IsServer && Playing && OwnerClientId == Player &&
            Fresh(session.Street.Round, round, previous, sequence, NetworkManager.ServerTime.Tick - tick, limit);

        internal void Drive(Vector3 direction, float climb, bool run, bool aim = false, Vector3 target = default)
        {
            if (!CanSend || !ValidInput(direction, climb, target))
                return;
            if (IsServer)
                Apply(direction, climb, run, aim, target);
            else if (Time.unscaledTime >= nextSend)
            {
                nextSend = Time.unscaledTime + 1f / PlazaSession.TickRate;
                DriveRpc(session.Street.Round, ++sent, session.MovementTick, direction, climb, run, aim, target);
            }
        }

        internal void StopInput()
        {
            if (!CanSend)
                return;
            nextSend = 0;
            if (IsServer)
                Apply(Vector3.zero, 0, false, false, default);
            else
            {
                // A reliable stop can queue behind a retransmission. Also
                // clear input on the ordinary movement channel immediately.
                DriveRpc(session.Street.Round, ++sent, session.MovementTick, Vector3.zero, 0, false, false, default);
                StopRpc(session.Street.Round, sent);
            }
        }

        // No more updates follow a menu opening or lost focus. Deliver the
        // stop reliably but ignore it if play has already resumed.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void StopRpc(ushort round, ushort sequence)
        {
            if (!Accept(round, received, sequence, NetworkManager.ServerTime.Tick, 0))
                return;
            received = sequence;
            expires = null;
            Apply(Vector3.zero, 0, false, false, default);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        void DriveRpc(ushort round, ushort sequence, int tick, Vector3 direction, float climb, bool run, bool aim, Vector3 target)
        {
            if (!Accept(round, received, sequence, tick, 15) ||
                !ValidInput(direction, climb, target))
                return;
            received = sequence;
            expires = NetworkManager.NetworkTickSystem.LocalTime.Tick + InputTicks;
            Apply(direction, climb, run, aim, target);
        }

        // Comparisons fail closed for NaN, infinity and impossible aim coordinates.
        internal static bool ValidInput(Vector3 direction, float climb, Vector3 target) =>
            direction.sqrMagnitude <= 1.01f && Mathf.Abs(climb) <= 1 && target.sqrMagnitude <= 200 * 200;

        void Apply(Vector3 direction, float climb, bool run, bool aim, Vector3 target)
        {
            if (human)
            {
                moving = direction.sqrMagnitude > .01f;
                Interrupt(moving);
                human.Move(direction, run);
            }
            else if (session.Live != null)
                session.Live.Steer(Player, direction, climb, run, aim, target);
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
        internal void ActRpc(Action action, Vector3 target)
        {
            if (CanSend)
                RequestRpc(session.Street.Round, ++actions, NetworkManager.ServerTime.Tick, action, target,
                    action == Action.Interact ? Available : Offer.None);
        }

        /// <summary>Asks to mark whoever this computer shows in the middle of the view.</summary>
        internal void Mark(Ray view)
        {
            if (!bird || !CanSend || !session.Room || !session.Room.State.Active)
                return;
            cover ??= ScoredMarks.Cover(session.Layout);
            if (!head) head = ScoredMarks.Head(bird);
            var eye = ScoredMarks.Eye(head);
            // Skip anybody hidden from the bird here, so that a click never lands on them by accident.
            ushort target = PublicMark.Pick(view, session.Street.Bodies(), feet => cover.Visible(eye, feet));
            if (target != 0)
                MarkRpc(session.Street.Round, ++marks, session.MovementTick, target);
        }

        // Names a pedestrian that everybody can see. The host checks it from its own copy of the bird's eyes.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void MarkRpc(ushort round, ushort sequence, int tick, ushort target)
        {
            if (!bird || session.Live == null || !Accept(round, marked, sequence, tick, 15))
                return;
            marked = sequence;
            session.Live.Mark(Player, sequence, NetworkManager.ServerTime.Tick - tick, target);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RequestRpc(ushort round, ushort sequence, int tick, Action action, Vector3 target, Offer requested)
        {
            if (!Accept(round, acted, sequence, tick, 60) || !ValidInput(default, 0, target) ||
                (byte)action > (byte)Action.Interact || (byte)requested > (byte)Offer.Rack)
                return;
            acted = sequence;
            var live = bird ? session.Live : null;
            switch (action)
            {
                case Action.Jump when live != null: live.TakeOff(Player); break;
                case Action.Perch when live != null: live.Perch(Player); break;
                case Action.Dive when live != null: live.Dive(Player, target); break;
                // Neighbours never jump. Online, neither do the people hiding among them.
                case Action.Jump when bird:
                    bird.TakeOff();
                    break;
                case Action.Interact when human:
                    Interact(requested);
                    break;
                case Action.Perch when bird:
                    // Reserve the point as soon as the approach starts.
                    var closest = NearestPerch();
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
