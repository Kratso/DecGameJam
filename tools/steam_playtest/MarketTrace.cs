// Copied with PlazaCheck into the detached player only. These DTOs are the report allowlist.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class MarketTrace
    {
        [Serializable] sealed class Checkpoint
        {
            public string kind;
            public int round, seq, sampleMs, seed, scene;
            public Body[] avatars;
            public bool enabled;
            public int target, count;
            public LookCount[] histogram;
            public Visitor[] walkers;
            public Line[] lines;
        }

        [Serializable] sealed class Body
        {
            public string actor, look, mode;
            public int gen;
            public int[] cm;
        }

        [Serializable] sealed class Visitor
        {
            public string local, look, action;
            public int[] cm;
        }

        [Serializable] sealed class LookCount
        {
            public string look;
            public int count;
        }

        [Serializable] sealed class Line
        {
            public string station;
            public int count;
            public string[] looks;
        }

        readonly string file;
        readonly PlazaCrowd crowd = UnityEngine.Object.FindAnyObjectByType<PlazaCrowd>();
        readonly CrowdSettings settings = Resources.Load<CrowdSettings>("PlazaCrowd");
        readonly Dictionary<Walker, string> locals = new();
        readonly Dictionary<PlazaAvatar, string> actors = new();
        int round, seq;

        public MarketTrace(string folder, bool host)
        {
            file = Path.Combine(folder, host ? "host.jsonl" : "guest.jsonl");
        }

        // Draw numbers are diagnostic. Only the rank within this draw leaves this process.
        public void Draw(PlazaSession session)
        {
            ++round;
            seq = 0;
            actors.Clear();
            foreach (var avatar in session.Avatars.Values.OrderBy(a => a.NetworkObjectId))
                actors.Add(avatar, $"v{actors.Count + 1}");
        }

        static int[] Centimetres(Vector3 p) => new[]
        {
            Mathf.RoundToInt(p.x * 100), Mathf.RoundToInt(p.y * 100), Mathf.RoundToInt(p.z * 100)
        };

        Body Avatar(PlazaAvatar avatar) => new()
        {
            actor = actors[avatar], gen = 1, cm = Centimetres(avatar.transform.position),
            look = avatar.IsPigeon ? "Paloma01" : "Human01",
            mode = avatar.IsPigeon ? avatar.GetComponent<PigeonMotor>().Current.ToString() : "Pedestrian"
        };

        // Walker names have a local spawn suffix. Only export a known prefab look.
        string Look(Walker walker) => settings.neighbours.First(p =>
            walker.Actor.name.StartsWith(p.name + " ", StringComparison.Ordinal)).name;

        Visitor Observe(Walker walker)
        {
            if (!locals.TryGetValue(walker, out string alias))
                locals.Add(walker, alias = $"w{locals.Count + 1}");
            return new Visitor
            {
                local = alias, look = Look(walker), action = walker.State.ToString(),
                cm = Centimetres(walker.Actor.transform.position)
            };
        }

        public void Record(string kind, PlazaSession session = null)
        {
            var walkers = crowd.People.Select(Observe).ToArray();
            var row = new Checkpoint
            {
                kind = kind, round = round, seq = ++seq,
                sampleMs = Mathf.RoundToInt(Time.realtimeSinceStartup * 1000),
                seed = settings.seed, scene = crowd.gameObject.scene.buildIndex,
                avatars = session ? session.Avatars.Values.Select(Avatar)
                    .OrderBy(a => a.actor).ToArray() : Array.Empty<Body>(),
                enabled = crowd.isActiveAndEnabled, target = crowd.Target, count = walkers.Length,
                histogram = walkers.GroupBy(w => w.look).OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new LookCount { look = g.Key, count = g.Count() }).ToArray(),
                walkers = walkers,
                lines = crowd.Lines.Select(line => new Line
                {
                    station = line.Kind.ToString(), count = line.Count,
                    looks = Enumerable.Range(0, line.Count).Select(i => Look(line.At(i))).ToArray()
                }).ToArray()
            };
            File.AppendAllText(file, JsonUtility.ToJson(row) + "\n");
        }
    }
}
