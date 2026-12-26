// Copied into the isolated three-map playtest by prepare.py. Never starts in ordinary play.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HumanosVsPalomas.TeamTest;

namespace HumanosVsPalomas
{
    sealed class CrowdCheck : MonoBehaviour
    {
        static readonly string[] Args = Environment.GetCommandLineArgs();
        static readonly string[] Clips = { "Wait", "BuyPaper", "PostLetter", "SitDown", "Seated", "Feed",
            "StandUp", "WindowShop", "ReadPaper" };
        static readonly int[] Hashes = Clips.Select(Animator.StringToHash).ToArray();
        static readonly string[] Maps = { "ElMercado", "LaRotonda", "LasGemelas" };
        static int Value(string key, int fallback)
        {
            int i = Array.IndexOf(Args, key);
            return i < 0 ? fallback : int.Parse(Args[i + 1]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Configure()
        {
            if (!Args.Contains("-crowdCheck"))
                return;
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            settings.seed = Value("-crowdSeed", 35);
            settings.fixedPopulation = Value("-crowdCount", 0);
            var go = new GameObject("Crowd checks");
            DontDestroyOnLoad(go);
            go.AddComponent<CrowdCheck>();
        }

        sealed class Observation
        {
            public Vector3 start, previous, anchor;
            public Animator animator;
            public int queue = -1, orders, lastClip;
            public float still, walked, inPlace;
            public Activity state;
            public ErrandLine line;
        }

        readonly Dictionary<Walker, Observation> history = new();
        readonly int[] played = new int[Clips.Length], completed = new int[4], advanced = new int[4];
        readonly HashSet<string> reported = new();
        int problems, min, max, initial, moved, entered, departed;
        float closest, maxHold;
        string map;

        void Require(bool good, string description)
        {
            if (good || !reported.Add(description))
                return;
            ++problems;
            Debug.LogError($"Crowd check {map} at {Time.timeSinceLevelLoad:F2}s: {description}");
        }

        void Observe(Walker person, float dt)
        {
            Vector3 p = person.Position;
            if (!history.TryGetValue(person, out var h))
            {
                h = new Observation { animator = person.Actor.GetComponent<Animator>(), start = p, previous = p, anchor = p };
                history.Add(person, h);
                Require(h.animator && h.animator.runtimeAnimatorController && h.animator.avatar.isValid, "missing animator");
            }
            float step = Vector3.Distance(h.previous, p);
            Require(step <= 2.86f * dt + .001f, "warp " + person.Actor.name);
            if (person.State == Activity.Walking && h.state == Activity.Walking && (p - h.anchor).sqrMagnitude < .18f)
            {
                h.still += dt;
                maxHold = Mathf.Max(maxHold, h.still);
                if (h.still >= 4 && h.still - dt < 4)
                {
                    var all = FindAnyObjectByType<PlazaCrowd>().People;
                    string neighbours = string.Join(", ", all.Where(w => w != person && (w.Position - p).sqrMagnitude < 6)
                        .Select(w => $"{w.Actor.name} {w.State} {w.Position:F1}"));
                    Debug.Log($"Crowd hold {map} {person.Actor.name} {person.Destination} {p:F1}, nearby {neighbours}");
                }
                Require(h.still < 6, $"stalled {person.Actor.name} near {h.anchor:F1} heading for {person.Destination}");
            }
            else
            {
                h.still = 0;
                h.anchor = p;
            }
            h.walked += step;
            h.previous = p;

            var line = person.Line;
            if (line != null)
            {
                int spot = line.Index(person);
                Require(spot >= 0 && (h.line == null || (h.line == line && spot <= h.queue)), "line order");
                if (h.line == line && spot < h.queue)
                    ++advanced[(int)line.Kind];
                h.inPlace = (h.line == line && spot == h.queue) ? h.inPlace + dt : 0;
                if (h.inPlace >= 18 && h.inPlace - dt < 18)
                {
                    var all = FindAnyObjectByType<PlazaCrowd>().People;
                    string neighbours = string.Join(", ", all.Where(w => w.Line == line || (w.Position - p).sqrMagnitude < 6)
                        .Select(w => $"{w.Actor.name} {w.State}[{line.Index(w)}] {w.Position:F1}"));
                    Require(false, $"{line.Kind} stalled at position {spot}: {neighbours}");
                }
                for (int other = 0; other < line.Count; ++other)
                    if (other < spot)
                        Require(Vector3.Dot(line.At(other).Position - p, line.Face) > .25f,
                            $"cut in line at {line.Kind} by {person.Actor.name}");
                if (person.State != Activity.InLine)
                    Require(spot == 0, "served before turn");
                if (person.State == Activity.SteppingOut && h.state != Activity.SteppingOut)
                {
                    ++completed[(int)line.Kind];
                    ++h.orders;
                }
                h.queue = spot;
            }
            if (line == null && h.line != null)
                Require(h.state == Activity.SteppingOut && (p - h.line.Front).magnitude > 1, "line released early");
            h.line = line;
            h.state = person.State;

            var hash = h.animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (h.lastClip != hash)
            {
                int clip = Array.IndexOf(Hashes, hash);
                if (clip >= 0)
                    ++played[clip];
                h.lastClip = hash;
            }
            if (hash == Hashes[5] && line != null)
                Require((p - line.Seat).magnitude < .03f &&
                    Vector3.Dot(person.Actor.transform.forward, line.Face) < -.99f, "bench alignment");
            if (person.State == Activity.Walking)
                Require(!Physics.CheckCapsule(p + Vector3.up * .43f, p + Vector3.up * 1.44f, .27f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "obstacle contact " + person.Actor.name);
        }

        void Sample(PlazaCrowd crowd, float dt)
        {
            int count = crowd.People.Count;
            min = Mathf.Min(min, count);
            max = Mathf.Max(max, count);
            for (int i = 0; i < count; ++i)
            {
                var person = crowd.People[i];
                Observe(person, dt);
                for (int j = 0; j < i; ++j)
                    closest = Mathf.Min(closest, (person.Position - crowd.People[j].Position).sqrMagnitude);
            }
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            int seconds = Value("-crowdSeconds", 180), fps = Value("-crowdRate", 12);
            Time.captureDeltaTime = 1f / fps;
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            Debug.Log($"Crowd check seed={settings.seed} fixed={settings.fixedPopulation} seconds={seconds} fps={fps}");
            yield return null;
            yield return null;
            for (int index = 0; index < Maps.Length; ++index)
            {
                map = SceneManager.GetActiveScene().name;
                var crowd = FindAnyObjectByType<PlazaCrowd>();
                var driver = FindAnyObjectByType<TeamTest>();
                Require(map == Maps[index] && driver && crowd && crowd.enabled &&
                    FindObjectsByType<PlazaCrowd>().Length == 1, "one active crowd and menu");
                if (!crowd || !driver || !crowd.enabled)
                    break;
                initial = min = max = crowd.People.Count;
                closest = 100;
                maxHold = 0;
                history.Clear();
                Array.Clear(played, 0, played.Length);
                Array.Clear(completed, 0, completed.Length);
                Array.Clear(advanced, 0, advanced.Length);
                Require(crowd.People.Select(w => w.Actor.name.Split(' ')[0]).Distinct().Count() == 12, "cast coverage");

                if (index == 0)
                    Require(driver.MenuOpen, "start paused");
                else
                    Require(driver.Current == Team.Paloma && !driver.MenuOpen, "carry team");
                driver.Choose(Team.Human);
                yield return null;
                var kiosk = crowd.Lines[0];
                var waiting = kiosk.At(1);
                var player = driver.Player.GetComponent<HumanMotor>();
                bool block = Args.Contains("-crowdBlock");
                if (block)
                {
                    driver.Player.GetComponent<HumanControls>().enabled = false;
                    var body = player.GetComponent<CharacterController>();
                    body.enabled = false;
                    player.transform.position = kiosk.Front - kiosk.Face * .42f;
                    body.enabled = true;
                }
                for (int f = 0; f < fps * seconds; ++f)
                {
                    if (f == 3 * fps)
                    {
                        Time.timeScale = 0;
                        Vector3[] paused = crowd.People.Select(w => w.Position).ToArray();
                        for (int tick = 0; tick < 10; ++tick)
                            yield return null;
                        Require(paused.SequenceEqual(crowd.People.Select(w => w.Position)), "moved during pause");
                        Time.timeScale = 1;
                    }
                    if (block && f == 7 * fps)
                    {
                        Require(waiting.State == Activity.InLine && kiosk.Index(waiting) == 0,
                            "did not yield to the human in line");
                        player.Move(kiosk.Side, true);
                    }
                    if (block && f == 8 * fps)
                    {
                        Require(Vector3.Distance(player.transform.position, kiosk.Front) > 1, "human could not leave the queue");
                        driver.Choose(Team.Human);
                    }
                    if (block && f == 15 * fps)
                        Require(kiosk.Index(waiting) < 0, "counter did not resume after the human moved");
                    if (f == fps * seconds / 2)
                        driver.Choose(Team.Paloma);
                    yield return null;
                    if (block && f < 8 * fps)
                        foreach (var walker in crowd.People)
                            Require(Vector3.Distance(walker.Position, player.transform.position) >= .53f, "human overlap");
                    Sample(crowd, 1f / fps);
                }

                moved = history.Values.Count(h => h.walked > 2);
                entered = history.Count - initial;
                departed = history.Count - crowd.People.Count;
                int low = settings.fixedPopulation > 0 ? settings.fixedPopulation : 20 + 4 * settings.startingHumans;
                Require(min >= low && max <= (settings.fixedPopulation > 0 ? low : low + 10), "population limits");
                Require(Mathf.Sqrt(closest) >= .64f, "pedestrian overlap");
                Require(moved >= initial * .75f, "insufficient movement");
                Require(completed.Min() >= 2 && advanced.Min() > 0, "FIFO service");
                Require(played.Min() > 0, "missing action");
                if (seconds >= 90)
                {
                    Require(entered > 4 && departed > 4, "turnover");
                    Require(history.Values.Any(h => h.orders >= 2), "no successive errands");
                }
                Debug.Log($"Crowd result {map} start={initial} range={min}-{max} arrived={entered} departed={departed} " +
                    $"walked={moved} closest={Mathf.Sqrt(closest):F3} longestHold={maxHold:F2} " +
                    $"completed={string.Join(",", completed)} advanced={string.Join(",", advanced)} " +
                    $"clips={string.Join(",", played)} chain={history.Values.Max(h => h.orders)}");
                if (index + 1 < Maps.Length)
                {
                    driver.Travel(index + 1);
                    for (int f = 0; f < 4; ++f)
                        yield return null;
                }
            }
            Debug.Log($"Crowd check complete, failures={problems}");
            Application.Quit(problems == 0 ? 0 : 2);
        }
    }
}
