using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas
{
    /// <summary>One local simulation per loaded plaza. All the actors belong to that scene.</summary>
    [DisallowMultipleComponent]
    public sealed class PlazaCrowd : MonoBehaviour
    {
        internal readonly List<Walker> People = new(74);
        internal readonly List<Vector3> Players = new();
        internal ErrandLine[] Lines { get; private set; }
        internal PlazaPaths Paths { get; private set; }
        internal int Target { get; private set; }

        readonly List<Vector3> doors = new();
        readonly List<GameObject> bag = new();
        CrowdSettings settings;
        System.Random random;
        CharacterController[] controls;
        Camera view;
        int minimum, serial;
        float reroll, arrival, refresh;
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
            random = settings.seed == 0 ? new System.Random() : new System.Random(settings.seed + gameObject.scene.buildIndex);
            minimum = settings.fixedPopulation > 0 ? settings.fixedPopulation : 20 + 4 * settings.startingHumans;
            Roll();
            view = Camera.main;
            group = new GameObject("Neighbours").transform;
            group.SetParent(transform, false);

            Lines = new[]
            {
                new ErrandLine(Errand.Paper, layout.Newsstand, 4),
                new ErrandLine(Errand.Post, layout.Mailbox, 3),
                new ErrandLine(Errand.Bench, layout.Bench, 2),
                new ErrandLine(Errand.Window, layout.ShopWindow, 3)
            };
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

            // Start in mid-routine. A shuffled bag gives each of the twelve looks a turn.
            int[] queues = { 4, 3, 2, 2 };
            for (int i = 0; i < Lines.Length; ++i)
                for (int j = 0; j < queues[i] && People.Count < Target; ++j)
                    Spawn(Lines[i].Slot(j), Lines[i]);
            while (People.Count < Target)
                Spawn(Spot(2.4f), null);
        }

        void Roll()
        {
            Target = settings.fixedPopulation > 0 ? minimum : minimum + Pick(11);
            reroll = Between(30, 45);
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
                    doors.Add(point);
            }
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

        void Spawn(Vector3 point, ErrandLine line, bool entering = false)
        {
            if (bag.Count == 0)
                bag.AddRange(settings.neighbours);
            int i = Pick(bag.Count);
            var prefab = bag[i];
            bag.RemoveAt(i);
            var actor = Instantiate(prefab, point + Vector3.up * PlazaPaths.Height(point), Quaternion.identity, group);
            actor.name = $"{prefab.name} {++serial:00}";
            var person = new Walker(this, actor, point, !entering && People.Count % 3 == 0);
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
            int first = Pick(doors.Count);
            for (int i = 0; i < doors.Count; ++i)
            {
                var door = doors[(first + i) % doors.Count];
                if (!Empty(door, 1.65f) || InSight(door))
                    continue;
                Spawn(door, null, true);
                // Occasionally arrive together and split up once their plans take them inside.
                if (People.Count < Target && Chance(.32f))
                {
                    var lane = Mathf.Abs(door.x) > Mathf.Abs(door.z)
                        ? Vector3.forward * Mathf.Sign(door.z) : Vector3.right * Mathf.Sign(door.x);
                    var beside = door - lane * 1.75f;
                    if (Paths.Clear(beside) && Empty(beside, 1.5f) && !InSight(beside))
                        Spawn(beside, null, true);
                }
                return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (Time.deltaTime > 0)
                foreach (var walker in People)
                    walker.Pose();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;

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

            if ((reroll -= dt) <= 0)
                Roll();
            if ((arrival -= dt) <= 0 && People.Count < Target && EnterStreet())
                arrival = Between(.7f, 1.8f);

            for (int i = People.Count - 1; i >= 0; --i)
            {
                var walker = People[i];
                walker.Tick(dt);
                if (!walker.AtExit)
                    continue;

                // If a player follows somebody down the street, let them turn back in view.
                if (InSight(walker.Position) || (People.Count <= minimum && !EnterStreet()))
                    walker.Begin(null, true);
                else
                {
                    People.RemoveAt(i);
                    Destroy(walker.Actor);
                }
            }
        }
    }
}
