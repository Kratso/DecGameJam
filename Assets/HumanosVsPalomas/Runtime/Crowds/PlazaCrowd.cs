using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas
{
    /// <summary>
    /// One simulation per loaded plaza. It runs alone in solo play and on the host online.
    /// Guests keep it closed and show the host's crowd through PlazaStreet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlazaCrowd : MonoBehaviour
    {
        internal readonly List<Walker> People = new(74);
        internal readonly List<Vector3> Players = new();
        internal ErrandLine[] Lines { get; private set; }
        internal PlazaPaths Paths { get; private set; }
        internal int Target => population?.Target ?? 0;
        internal bool Running { get; private set; }
        internal int HostTick { get; private set; }
        internal int HostSteps { get; private set; }
        internal bool Hosted => watchers != null;
        internal IReadOnlyList<GameObject> Cast => settings.neighbours;
        internal IReadOnlyList<Transform> Fittings => fittings;
        readonly List<Transform> fittings = new();
        internal readonly List<Rack> Racks = new(3);
        /// <summary>The racks' rules during a scored match on the host. Neighbours leave them alone otherwise.</summary>
        internal LiveDisguises Wardrobe { get; set; }

        // Metres from a player to the place they ask for.
        internal const float Reach = 1.5f;
        readonly List<Vector3> doors = new();
        readonly List<int> sides = new();
        readonly List<GameObject> bag = new();
        CrowdSettings settings;
        // Clothes have their own sequence, so that they leave a seeded crowd's routes alone.
        System.Random random, wardrobe;
        CharacterController[] controls;
        Camera view;
        // Online, distance from a point to the nearest other player with a clear line to it, or infinity.
        System.Func<Vector3, PlazaAvatar, float> watchers;
        StreetPopulation population;
        int[] lookCounts;
        int serial, guided;
        float arrival, refresh;
        bool ready;
        Transform group;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Enter;
            SceneManager.sceneLoaded += Enter;
        }

        static void Enter(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var layout = root.GetComponentInChildren<MarketLayout>();
                if (!layout || layout.TryGetComponent<PlazaCrowd>(out _))
                    continue;
                var preset = Resources.Load<CrowdSettings>("PlazaCrowd");
                if (preset && preset.neighbours.Length > 0)
                    layout.gameObject.AddComponent<PlazaCrowd>().Populate(layout, preset);
                break;
            }
        }

        internal float Between(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
        internal int Pick(int count) => random.Next(count);
        internal bool Chance(float probability) => random.NextDouble() < probability;

        void Populate(MarketLayout layout, CrowdSettings preset)
        {
            settings = preset;
            view = Camera.main;
            group = new GameObject("Neighbours").transform;
            group.SetParent(transform, false);
            Lines = BuildLines(layout);
            // The fitted market provides one Approach per clothes rail. Other layouts
            // can still show the solo costume change in front of their shop window.
            foreach (var marker in layout.GetComponentsInChildren<Transform>())
                if (marker.name == "Approach" && marker.parent && marker.parent.name == "ClothesRack")
                {
                    fittings.Add(marker);
                    var awning = marker.GetComponentInParent<MarketAwning>();
                    if (awning)
                        Racks.Add(new Rack(marker, awning));
                }
            if (fittings.Count == 0) fittings.Add(layout.ShopWindow);
            Physics.SyncTransforms();
            Paths = new PlazaPaths(layout, Lines);
            foreach (var line in Lines)
                if (!Paths.Clear(line.Entrance) || (!Paths.Clear(line.Exit(-1)) && !Paths.Clear(line.Exit(1))))
                {
                    Debug.LogError($"No clear approach to {line.Kind} in {gameObject.scene.name}.", layout);
                    enabled = false;
                    return;
                }

            // The fitted street ends turn behind the facades. The early blockout stops at the plaza edge.
            AddDoors(Vector3.forward, 35);
            AddDoors(Vector3.back, 35);
            AddDoors(Vector3.left, 50);
            AddDoors(Vector3.right, 50);
            ready = true;
            Open();
        }

        static ErrandLine[] BuildLines(MarketLayout layout) => new[]
        {
            new ErrandLine(Errand.Paper, layout.Newsstand, 4),
            new ErrandLine(Errand.Post, layout.Mailbox, 3),
            new ErrandLine(Errand.Bench, layout.Bench, 2),
            new ErrandLine(Errand.Window, layout.ShopWindow, 3)
        };

        /// <summary>
        /// Fills the plaza. Solo play uses the preset. The host passes the round's starting humans,
        /// where they stand and who can see a point.
        /// </summary>
        internal void Open(int humans = 0, IEnumerable<Vector3> starts = null, System.Func<Vector3, PlazaAvatar, float> watched = null)
        {
            if (!ready)
                return;
            Close();
            random = settings.seed == 0 ? new System.Random() : new System.Random(settings.seed + gameObject.scene.buildIndex);
            wardrobe = settings.seed == 0 ? new System.Random() : new System.Random(settings.seed + 7919);
            population = new StreetPopulation(humans > 0 ? humans : settings.startingHumans,
                settings.fixedPopulation, random);
            lookCounts = new int[settings.neighbours.Length];
            watchers = watched;
            serial = 0;
            arrival = refresh = 0;
            if (starts != null)
                Players.AddRange(starts);
            Running = true;

            // Start in mid-routine. A shuffled bag gives each of the twelve looks a turn.
            int[] queues = { 4, 3, 2, 2 };
            for (int i = 0; i < Lines.Length; ++i)
                for (int j = 0; j < queues[i] && People.Count < Target; ++j)
                    Spawn(Lines[i].Slot(j), Lines[i]);
            while (People.Count < Target)
                Spawn(Spot(2.4f), null);
        }

        /// <summary>
        /// Places for the round's humans anywhere in the empty plaza, each facing along a route. No neighbour
        /// ever stands on the map's own human starts, so beginning there would tell the pigeons who is who.
        /// </summary>
        internal List<Pose> Starts(int humans)
        {
            var starts = new List<Pose>();
            if (!ready)
                return starts;
            random ??= new System.Random();
            Players.Clear();
            var route = new List<Vector3>();
            while (starts.Count < humans)
            {
                var point = Spot(2.4f);
                var ahead = Vector3.zero;
                for (int i = 0; i < 8 && ahead.sqrMagnitude < 25; ++i)
                    if (Paths.Route(point, Spot(1.65f), route))
                        ahead = route[0] - point;
                Players.Add(point);
                starts.Add(new Pose(point, ahead == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(ahead)));
            }
            return starts;
        }

        /// <summary>Removes everybody. The surveyed paths stay for the next opening.</summary>
        internal void Close()
        {
            Running = false;
            HostTick = HostSteps = 0;
            foreach (var walker in People)
                if (!walker.Guided)
                    Discard(walker.Actor);
            People.Clear();
            foreach (var line in Lines)
                line.Clear();
            Players.Clear();
            bag.Clear();
            controls = System.Array.Empty<CharacterController>();
            watchers = null;
            population = null;
            guided = 0;
        }

        // Destroy waits until the end of the frame. Hide the body and its collider at once.
        static void Discard(GameObject actor)
        {
            if (!actor)
                return;
            actor.SetActive(false);
            Destroy(actor);
        }

        void AddDoors(Vector3 outward, float limit)
        {
            var tangent = Vector3.Cross(Vector3.up, outward);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var point = outward * (limit + 3.2f) + tangent * (12.7f * sign);
                if (!Paths.Clear(point))
                    point = outward * (limit - 1) + tangent * (6 * sign);
                if (Paths.Clear(point))
                {
                    doors.Add(point);
                    sides.Add(Side(point));
                }
            }
        }

        static int Side(Vector3 p) => Mathf.Abs(p.z) - 35 > Mathf.Abs(p.x) - 50 ? (p.z > 0 ? 0 : 1) : p.x < 0 ? 2 : 3;

        /// <summary>The street whose opening a pedestrian stands in, or -1. Guests use it for the prompt.</summary>
        internal static int StreetAt(Vector3 p)
        {
            int side = Side(p);
            float outward = side < 2 ? 35 - Mathf.Abs(p.z) : 50 - Mathf.Abs(p.x);
            return outward < 5 && Mathf.Abs(side < 2 ? p.x : p.z) < 8 ? side : -1;
        }

        internal static bool Inside(Vector3 p) => Mathf.Abs(p.x) < 46 && Mathf.Abs(p.z) < 31;

        /// <summary>Walks a player's body out by the street it stands in, exactly as a neighbour leaves.</summary>
        internal Walker LeadOut(GameObject actor, int look, Vector3 at)
        {
            int side = StreetAt(at);
            var route = new List<Vector3>();
            for (int i = 0, first = Pick(doors.Count); i < doors.Count; ++i)
            {
                int door = (first + i) % doors.Count;
                if (sides[door] == side && Paths.Route(at, doors[door], route))
                    return Guide(actor, look, at, doors[door], Errand.Leave);
            }
            return null;
        }

        /// <summary>Brings a player's body back by another street. Null while every other street is in view.</summary>
        internal Walker LeadIn(GameObject actor, int look, int from)
        {
            int door = FreeDoor(from);
            if (door < 0)
                return null;
            actor.transform.SetPositionAndRotation(doors[door], Quaternion.LookRotation(-doors[door]));
            actor.SetActive(true);
            return Guide(actor, look, doors[door], Spot(1.65f), Errand.Stroll);
        }

        /// <summary>Turns a player's body round when somebody would see it disappear.</summary>
        internal void TurnBack(Walker walker) => walker.Head(Spot(1.65f), Errand.Stroll);

        Walker Guide(GameObject actor, int look, Vector3 at, Vector3 goal, Errand errand)
        {
            var walker = Guide(actor, look, at);
            walker.Head(goal, errand);
            return walker;
        }

        Walker Guide(GameObject actor, int look, Vector3 at)
        {
            at.y = 0;
            var walker = new Walker(this, actor, at, false, true) { Look = look };
            ++guided;
            People.Add(walker);
            return walker;
        }

        /// <summary>The line E would join here. Draws without errand cards only serve players at the kiosk.</summary>
        internal ErrandLine LineAt(Vector3 point, bool everyStop = false)
        {
            ErrandLine best = null;
            float nearest = Reach;
            foreach (var line in Lines)
            {
                float distance = line.Distance(point, true);
                if (distance > nearest || !everyStop && line.Kind != Errand.Paper)
                    continue;
                best = line;
                nearest = distance;
            }
            return best;
        }

        /// <summary>
        /// Puts a player's body at the end of a line. From there it moves, waits and is served like the
        /// neighbours around it. Null with a reason if it cannot join.
        /// </summary>
        internal Walker Queue(GameObject actor, int look, Vector3 at, ErrandLine line, out PlazaAvatar.Refusal refusal)
        {
            at.y = 0;
            if (!Running || line == null || (uint)line.Kind >= Lines.Length || line != Lines[(int)line.Kind])
            {
                refusal = PlazaAvatar.Refusal.Blocked;
                return null;
            }
            if (People.Exists(walker => walker.Actor == actor))
            {
                refusal = PlazaAvatar.Refusal.AlreadyQueued;
                return null;
            }
            var way = line.Tail - at;
            if (line.Distance(at, true) > Reach)
            {
                refusal = line.Count == 0 ? PlazaAvatar.Refusal.GoToCounter : PlazaAvatar.Refusal.GoToBack;
                return null;
            }
            if (!line.HasRoom(false))
            {
                refusal = PlazaAvatar.Refusal.LineFull;
                return null;
            }
            if (!line.Behind(at) || way.sqrMagnitude > Reach * Reach)
            {
                refusal = line.Count == 0 ? PlazaAvatar.Refusal.GoToCounter : PlazaAvatar.Refusal.GoToBack;
                return null;
            }
            // The navigation grid deliberately reserves the lane against through traffic.
            // A customer checks the actual short step into the lane instead.
            if (way.sqrMagnitude > 0 &&
                Physics.CapsuleCast(at + Vector3.up * .5f, at + Vector3.up * 1.4f, .23f, way.normalized, way.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                refusal = PlazaAvatar.Refusal.Blocked;
                return null;
            }
            refusal = PlazaAvatar.Refusal.None;
            var walker = Guide(actor, look, at);
            if (walker.Queue(line))
                return walker;
            Release(walker);
            refusal = PlazaAvatar.Refusal.Blocked;
            return null;
        }

        /// <summary>Lets a player read their paper here. Null in a line or too close to a wall.</summary>
        internal Walker Read(GameObject actor, int look, Vector3 at)
        {
            at.y = 0;
            if (!Paths.AwayFromLine(at))
                return null;
            var walker = Guide(actor, look, at);
            walker.Read();
            return walker;
        }

        /// <summary>The rack in reach of a point, on every computer.</summary>
        internal Rack RackAt(Vector3 point)
        {
            foreach (var rack in Racks)
                if ((point - rack.Spot).sqrMagnitude <= Rack.Reach * Rack.Reach)
                    return rack;
            return null;
        }

        internal bool Free(Rack rack) => !People.Exists(walker => walker.Reserved == rack);

        internal bool Offers(Rack rack) => rack != null && Wardrobe != null && Free(rack) && Wardrobe.Offers(rack.Stall);

        /// <summary>A free rack whose awning stays long enough to walk there, or null.</summary>
        internal Rack OpenRack()
        {
            if (Wardrobe == null || Racks.Count == 0)
                return null;
            for (int i = 0, first = Pick(Racks.Count); i < Racks.Count; ++i)
            {
                var rack = Racks[(first + i) % Racks.Count];
                if (Offers(rack))
                    return rack;
            }
            return null;
        }

        /// <summary>Walks a player's body up to a rack, like a neighbour. Null if somebody or something is in the way.</summary>
        internal Walker Fit(GameObject actor, int look, Vector3 at, Rack rack)
        {
            at.y = 0;
            if (!Running || !Free(rack) || People.Exists(walker => walker.Actor == actor))
                return null;
            var way = rack.Spot - at;
            if (way.sqrMagnitude > 0 &&
                Physics.CapsuleCast(at + Vector3.up * .5f, at + Vector3.up * 1.4f, .23f, way.normalized, way.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return null;
            var walker = Guide(actor, look, at);
            walker.Fit(rack);
            return walker;
        }

        /// <summary>Hands the body back to its player.</summary>
        internal void Release(Walker walker)
        {
            if (walker == null || !walker.Guided || !People.Remove(walker))
                return;
            --guided;
            walker.Release();
        }

        // A casualty leaves a vacancy, never a request to spawn at the impact point.
        // The next host steps refill it through the same streets as ordinary traffic.
        internal bool RetireNeighbour(Walker walker)
        {
            if (!Hosted || walker == null || walker.Guided || !People.Remove(walker))
                return false;
            walker.Release();
            Discard(walker.Actor);
            return true;
        }

        /// <summary>Whether a player can see somebody at this point. A player on their way out does not count.</summary>
        internal bool Seen(Vector3 point, PlazaAvatar self = null) =>
            watchers != null ? !float.IsPositiveInfinity(watchers(point, self)) : InSight(point);

        int FreeDoor(int except = -1)
        {
            int first = Pick(doors.Count);
            for (int i = 0; i < doors.Count; ++i)
            {
                int k = (first + i) % doors.Count;
                if (sides[k] != except && Empty(doors[k], 1.65f) && !Seen(doors[k]))
                    return k;
            }
            // Distance is never proof of concealment. Try again on a later tick.
            return -1;
        }

        internal Vector3 Spot(float clearance)
        {
            for (int i = 0; i < 160; ++i)
            {
                var point = new Vector3(Between(-41, 41), 0, Between(-26, 26));
                if (Paths.AwayFromLine(point) && Empty(point, clearance))
                    return point;
            }
            return Lines[Pick(Lines.Length)].Entrance;
        }

        internal Vector3 ReadingSpot(Vector3 from, Vector3 side, Vector3 away)
        {
            // Reserve room to open the paper. Look beyond both the queue and the customer's exit.
            for (int i = 0; i < 12; ++i)
            {
                var point = from + side * Between(1.35f, 4.5f) + away * Between(1.8f, 5);
                if (Paths.AwayFromLine(point) && Empty(point, 2.1f) && Paths.Straight(from, point))
                    return point;
            }
            return Spot(2.1f);
        }

        bool Empty(Vector3 point, float distance)
        {
            foreach (var other in People)
                if ((other.Position - point).sqrMagnitude < distance * distance || other.PlansToStop(point, distance))
                    return false;
            foreach (var player in Players)
                if ((player - point).sqrMagnitude < distance * distance)
                    return false;
            return true;
        }

        // Count only neighbours. A player's choice of clothes must not influence arrivals.
        int ArrivalLook()
        {
            System.Array.Clear(lookCounts, 0, lookCounts.Length);
            foreach (var walker in People)
                if (!walker.Guided)
                    ++lookCounts[walker.Look];
            int first = Pick(lookCounts.Length), best = first;
            for (int offset = 1; offset < lookCounts.Length; ++offset)
            {
                int i = (first + offset) % lookCounts.Length;
                if (lookCounts[i] < lookCounts[best])
                    best = i;
            }
            return best;
        }

        bool LastLook(Walker leaving)
        {
            if (!Hosted || population.Minimum < Cast.Count)
                return false;
            foreach (var other in People)
                if (!other.Guided && other != leaving && other.Look == leaving.Look)
                    return false;
            return true;
        }

        void Spawn(Vector3 point, ErrandLine line, bool entering = false)
        {
            int look;
            if (entering && Hosted)
                look = ArrivalLook();
            else
            {
                if (bag.Count == 0)
                    bag.AddRange(settings.neighbours);
                int i = Pick(bag.Count);
                look = System.Array.IndexOf(settings.neighbours, bag[i]);
                bag.RemoveAt(i);
            }
            var prefab = settings.neighbours[look];
            var actor = PedestrianVisual.Create(prefab, point, Quaternion.identity, group).gameObject;
            actor.name = $"{prefab.name} {++serial:00}";
            Outfits.Wear(actor, wardrobe.Next(2) == 1);
            var person = new Walker(this, actor, point, !entering && People.Count % 3 == 0) { Look = look };
            People.Add(person);
            person.Begin(line, entering);
        }

        internal Vector3 Door(Vector3 from, bool across)
        {
            Vector3 best = from;
            float score = float.MinValue;
            foreach (var door in doors)
            {
                float distance = (door - from).magnitude;
                float value = (across ? distance : -distance) + Between(0, 17);
                if (value > score)
                {
                    best = door;
                    score = value;
                }
            }
            return best;
        }

        bool InSight(Vector3 point)
        {
            if (!view)
                return false;
            var eye = point + Vector3.up * 1.65f;
            var screen = view.WorldToViewportPoint(eye);
            return screen.z > 0 && screen.x > -.08f && screen.x < 1.08f && screen.y > -.12f && screen.y < 1.2f
                && !Physics.Linecast(view.transform.position, eye, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        bool EnterStreet()
        {
            int free = FreeDoor();
            if (free < 0)
                return false;
            var door = doors[free];
            Spawn(door, null, true);
            // Occasionally arrive together and split up once their plans take them inside.
            if (Neighbours < Target && Chance(.32f))
            {
                var lane = Mathf.Abs(door.x) > Mathf.Abs(door.z)
                    ? Vector3.forward * Mathf.Sign(door.z) : Vector3.right * Mathf.Sign(door.x);
                var beside = door - lane * 1.75f;
                if (Paths.Clear(beside) && Empty(beside, 1.5f) && !Seen(beside))
                    Spawn(beside, null, true);
            }
            return true;
        }

        // Players on their way out or in are walkers too, but never fill a neighbour's place.
        int Neighbours => People.Count - guided;

        void LateUpdate()
        {
            if (Time.deltaTime > 0)
                foreach (var walker in People)
                    walker.Pose();
        }

        void Update()
        {
            // Only solo follows the render clock. The host can catch up several ticks in one frame.
            if (Running && watchers == null && Time.deltaTime > 0)
                Step(Time.deltaTime);
        }

        internal void StepHost(int tick)
        {
            if (!Running || watchers == null)
                return;
            HostTick = tick;
            ++HostSteps;
            Step(1f / PlazaSession.TickRate);
        }

        void Step(float dt)
        {
            if ((refresh -= dt) <= 0)
            {
                controls = FindObjectsByType<CharacterController>();
                refresh = .3f;
            }
            Players.Clear();
            foreach (var body in controls)
                if (body && body.enabled && body.transform.position.y < 1.8f)
                {
                    var p = body.transform.position;
                    p.y = 0;
                    Players.Add(p);
                }

            population.Step(dt);
            if ((arrival -= dt) <= 0 && Neighbours < Target && EnterStreet())
                arrival = Between(.7f, 1.8f);

            for (int i = People.Count - 1; i >= 0; --i)
            {
                var walker = People[i];
                walker.Tick(dt);
                // PlazaAvatar decides what happens to a player at the end of the street.
                if (!walker.AtExit || walker.Guided)
                    continue;

                // If a player follows somebody down the street, let them turn back in view.
                if (Seen(walker.Position) || LastLook(walker) ||
                    (Neighbours <= population.Minimum && !EnterStreet()))
                    walker.Begin(null, true);
                else if (Hosted)
                    RetireNeighbour(walker);
                else
                {
                    People.RemoveAt(i);
                    Destroy(walker.Actor);
                }
            }
        }
    }
}
