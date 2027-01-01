// Detached loopback load. Kills, outfit changes and speech run together in two scored draws. The host only
// stages positions, the role order and the end of the clock. Inputs, contacts, racks and voice are the real ones.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HumanosVsPalomas.MarketMotion;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;
using Watch = System.Diagnostics.Stopwatch;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        // Waves with somebody at a rack. Later waves only hunt whoever is left.
        const int RackWaves = 3;
        // Everybody stays within earshot of everybody else, birds included.
        const float Yard = 7;
        static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

        sealed class Wave
        {
            public ulong? Changer;
            public bool Interrupted;
            public readonly List<(ulong bird, ulong target, Vector3 post, Vector3 aim)> Dives = new();
        }

        readonly Dictionary<ulong, float> lastHeard = new();
        readonly Dictionary<ulong, Vector3> posts = new();
        readonly List<string> streetEvents = new();
        readonly List<float> frames = new();
        readonly List<(long tick, Contact kind, ulong target)> impacts = new();
        bool chatting;
        Vector3 yard;

        static string At(Vector3 p) => string.Join(",", new[] { p.x, p.y, p.z }.Select(v => v.ToString("R", Plain)));
        static Vector3 ReadAt(string text)
        {
            var v = text.Split(',').Select(t => float.Parse(t, Plain)).ToArray();
            return new Vector3(v[0], v[1], v[2]);
        }

        // Readers poll for the name, so it must appear with its contents.
        void Publish(string name, string text)
        {
            string path = FileFor(name, 0);
            File.WriteAllText(path + ".part", text);
            File.Move(path + ".part", path);
        }

        IEnumerator BusyCheck(int birds)
        {
            for (int draw = 1; draw <= 2; ++draw)
                yield return BusyDraw(draw, birds);
            yield return CloseSession("busy-offline");
        }

        // Talks all the time, also after death. The game has to refuse it.
        IEnumerator Chatter()
        {
            var tone = Tone();
            float next = Now, jump = 0;
            while (chatting)
            {
                frames.Add(Time.unscaledDeltaTime);
                if (Now >= next)
                {
                    next = Mathf.Max(next + .02f, Now - .1f);
                    session.Voice.SendFrame(tone);
                }
                foreach (ulong id in Peers())
                    if (session.Voice.Hearing(id)) lastHeard[id] = Now;
                // Birds stay in the air. A hit neighbour sends one back to its roof for ten seconds.
                if (session.Room && session.Room.Running && Mine.IsPigeon && Now > jump &&
                    Mine.GetComponent<PigeonMotor>().Current is PigeonMotor.Mode.Perch or PigeonMotor.Mode.Ground)
                {
                    jump = Now + .6f;
                    Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                }
                yield return null;
            }
        }

        IEnumerator Hovering()
        {
            while (chatting)
            {
                if (session.Room && session.Room.Running)
                    foreach (var pair in posts)
                        if (session.Avatars.TryGetValue(pair.Key, out var bird) && Motor(bird).Current == PigeonMotor.Mode.Fly)
                            HoldAt(Motor(bird), pair.Value);
                yield return null;
            }
        }

        static PigeonMotor Motor(PlazaAvatar bird) => bird.GetComponent<PigeonMotor>();

        PlazaAvatar[] Living() => session.Avatars.Values.Where(a => !a.IsPigeon && a.Alive).OrderBy(a => a.Player).ToArray();

        PublicBody BodyOf(PlazaAvatar human) =>
            session.Street.Bodies().Single(b => b.transform == human.Body.transform).body;

        static bool WearsSpare(GameObject body) => body.GetComponent<MarketOutfit>().Changed;

        IEnumerator BusyDraw(int draw, int birds)
        {
            string stage = $"busy-{draw}";
            var room = session.Room;
            var ticks = session.Manager.NetworkTickSystem;
            var work = new List<long>();
            var stamps = new List<long>();
            long before = 0;
            int steps = 0;
            void Begin()
            {
                steps = session.Crowd.HostSteps;
                before = Watch.GetTimestamp();
                stamps.Add(before);
            }
            void End()
            {
                if (steps != session.Crowd.HostSteps)
                    work.Add((Watch.GetTimestamp() - before) * 1000000 / Watch.Frequency);
            }

            Require(!room.State.Active && !Enumerable.Range(0, clients).Any(room.IsReady), "busy reset");
            if (Host) room.SetPigeons(birds);
            yield return Until(() => room.Pigeons == birds, "busy split");
            yield return Barrier(stage + "-lobby");
            if (!Host) room.ReadyRpc(true);
            yield return Until(() => room.CanStart, "busy ready");
            yield return Barrier(stage + "-seated");
            if (Host)
            {
                // The host is a human who dies first in one draw, and a bird in the other.
                bool hostIsBird = draw == 2;
                int seed = 1;
                while (SeatOfHost(seed) < birds != hostIsBird) ++seed;
                room.Shuffle = new System.Random(seed);
                room.Cards = new StationDraw(1);
                ticks.Tick += Begin;
                Require(room.StartMatch(), "busy start");
                ticks.Tick += End;
            }
            yield return Until(() => session.Street.Ready && game.Player && Mine.Shown && room.State.Active, "busy street");
            game.PauseControls();
            yield return Until(() => Mine.Own.Equals(new Score { Assigned = Mine.IsPigeon ? Errands.None : LoadCard }),
                "busy private card");
            Require(room.State.Draw == draw && session.Street.Round == draw && Mine.Alive && Mine.AtStop.Racks == 0 &&
                !FindAnyObjectByType<VoiceSpeaker>() && !session.Voice.Talking, "nothing left from an earlier draw");
            CheckLoadPrivacy(birds);

            streetEvents.Clear();
            frames.Clear();
            lastHeard.Clear();
            posts.Clear();
            impacts.Clear();
            session.Street.Changed += NoteEvent;
            yield return Barrier(stage + "-watching");
            if (Host)
            {
                // Every player listens by now. Compare events from a tick that has not happened yet.
                Publish(stage + "-from", (ticks.LocalTime.Tick + 15).ToString());
                session.Live.Match.ImpactResolved += hit => impacts.Add((session.Live.Match.Now, hit.Kind, hit.Target));
            }
            yield return Until(() => room.Running, "busy play");
            stamps.Clear();
            work.Clear();
            chatting = true;
            var chatter = StartCoroutine(Chatter());
            if (Host) StartCoroutine(Hovering());

            for (int wave = 1; ; ++wave)
            {
                string name = $"{stage}-{wave}";
                if (Host) yield return StageWave(draw, wave, name);
                yield return Until(() => File.Exists(FileFor(name + "-plan", 0)), name + " plan", 110);
                string plan = File.ReadAllText(FileFor(name + "-plan", 0));
                if (plan == "end") break;
                yield return PlayWave(draw, wave, name, plan, birds);
                // Positions must agree while everybody is still talking.
                if (wave == 1) yield return Barrier(stage, true);
                if (room.State.Stage == Phase.Finished) break;
            }
            if (Host && room.State.Stage != Phase.Finished)
            {
                var match = session.Live.Match;
                match.Step(match.Id, match.Deadline - Hz);
            }
            if (Host)
            {
                ticks.Tick -= Begin;
                ticks.Tick -= End;
            }
            yield return Until(() => room.State.Stage == Phase.Finished, "busy finish");
            yield return new WaitForSecondsRealtime(1.2f);
            Require(!session.Voice.Talking && !FindAnyObjectByType<VoiceSpeaker>(), "speech after the result");
            chatting = false;
            yield return chatter;
            CheckLoadPrivacy(birds);

            if (Host)
            {
                double ms = 1000.0 / Watch.Frequency;
                long gap = stamps.Zip(stamps.Skip(1), (a, b) => b - a).Max();
                Debug.Log(string.Format(Plain, "BUSY ticks {0} {1} {2:F1} {3:F1}", draw, stamps.Count,
                    (stamps[^1] - stamps[0]) * ms, gap * ms));
                Debug.Log($"BUSY work {draw} " + string.Join(" ", work));
                foreach (var a in session.Avatars.Values.OrderBy(a => a.Player))
                    Debug.Log($"BUSY seat {draw} {Recap(a)}");
            }
            frames.Sort();
            Debug.Log(string.Format(Plain, "BUSY frames {0} {1} {2:F1} {3:F1} {4:F1}", draw, frames.Count,
                frames.Average() * 1000, frames[(int)(.99f * (frames.Count - 1))] * 1000, frames[^1] * 1000));
            Debug.Log($"BUSY own {draw} {Recap(Mine)}");
            Debug.Log($"BUSY result {draw} {room.State.Outcome} {room.State.Mistakes} {room.State.Elapsed}");
            File.WriteAllLines(FileFor(stage + "-events", index), streetEvents);
            yield return Barrier(stage + "-result");
            if (Host) room.ReturnToLobby();
            yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open && !room.State.Active, "busy lobby");
            Require(room.Count == clients && session.Live == null && session.Crowd.People.Count == 0, "busy cleanup");
            yield return Barrier(stage + "-closed");
        }

        static string Recap(PlazaAvatar a) =>
            $"{a.Player} {(a.IsPigeon ? "bird" : "human")} {a.Own.Hits} {a.Own.Mistakes} {a.Own.Misses} {a.Alive}";

        // The same shuffle as RoundLobby. The host has the first seat.
        int SeatOfHost(int seed)
        {
            var random = new System.Random(seed);
            var order = Enumerable.Range(0, clients).ToArray();
            for (int i = order.Length - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return Array.IndexOf(order, 0);
        }

        void NoteEvent(ushort round, int tick, PlazaStreet.Kind kind, PublicBody b)
        {
            string pose = kind == PlazaStreet.Kind.Hide ? "-" :
                $"{b.Look}.{(int)b.Hold}.{b.Gesture}.{b.Gestures}.{b.ActionTick}.{b.KioskPlace}";
            streetEvents.Add($"{round} {tick} {kind} {b.Id}.{b.Generation} {pose}");
        }

        // ---- Host only, until PlayWave ----

        IEnumerator StageWave(int draw, int wave, string name)
        {
            var match = session.Live.Match;
            var living = Living();
            if (living.Length == 0 || draw == 1 && wave > RackWaves)
            {
                Publish(name + "-plan", "end");
                yield break;
            }
            var birds = session.Avatars.Values.Where(a => a.IsPigeon).OrderBy(a => a.Player).ToArray();
            // Wait here, so that the rack chosen below is still covered when the change is requested.
            yield return Until(() => birds.All(b => Motor(b).Current == PigeonMotor.Mode.Fly), "birds up", 20);
            var plan = new Wave();
            Rack rack = null;
            PlazaAvatar changer = null;
            if (wave <= RackWaves)
            {
                // The last seats change clothes, the first ones are hunted.
                // An awning stays away for up to forty seconds, and a used rack does not come back.
                float end = Now + 60;
                while (rack == null)
                {
                    Require(Now < end, "no covered free rack");
                    foreach (var seat in living.Reverse().OrderBy(a => a.Player == 0))
                    {
                        rack = session.Crowd.Racks.Where(r => (seat.AtStop.Racks & r.Bit) == 0 && session.Crowd.Free(r) &&
                            session.Live.Awnings.CoveredUntil(r.Stall) - match.Now > 10 * Hz)
                            .OrderByDescending(r => session.Live.Awnings.CoveredUntil(r.Stall)).FirstOrDefault();
                        if (rack == null) continue;
                        changer = seat;
                        break;
                    }
                    yield return null;
                }
                yard = rack.Spot;
                plan.Changer = changer.Player;
                plan.Interrupted = draw == 2 && wave == 2 && living.Length > 1;
            }

            // Leave somebody alive, except in the final hunt of the second draw.
            int kills = Mathf.Min(birds.Length, living.Length - (draw == 1 || wave <= RackWaves ? 1 : 0));
            var targets = new List<PlazaAvatar>();
            if (plan.Interrupted) targets.Add(changer);
            targets.AddRange(living.Where(a => a != changer).Take(kills - targets.Count));

            var scene = session.Layout.gameObject.scene.GetPhysicsScene();
            var sweep = new DiveSweep(scene, session.Layout.GetComponentsInChildren<Collider>());
            var taken = new List<Vector3>();
            if (changer)
            {
                StandAt(changer, PedestrianVisual.Ground(rack.Spot - rack.Face * .8f));
                taken.Add(rack.Spot);
            }
            int next = 0;
            foreach (var target in targets)
            {
                List<(Vector3 post, Vector3 aim)> ways;
                if (target == changer)
                    ways = Ways(PedestrianVisual.Ground(rack.Spot), sweep, taken.Skip(1));
                else
                {
                    var spot = FreeSpot(taken, 2.2f, p => Ways(p, sweep, taken).Count > 0);
                    Require(spot.HasValue, "no open spot for a target");
                    ways = Ways(spot.Value, sweep, taken);
                    taken.Add(spot.Value);
                    StandAt(target, spot.Value);
                }
                Require(ways.Count > 0, $"no clear dive at {target.Player}, changer {target == changer}");
                // In the final hunt the spare birds all go for the last person at once.
                int share = wave > RackWaves && target == targets[^1] ? Mathf.Min(3, birds.Length - next) : 1;
                foreach (var way in ways.Take(share))
                    plan.Dives.Add((birds[next++].Player, target.Player, way.post, way.aim));
            }
            foreach (var other in living.Except(targets).Where(a => a != changer))
            {
                var spot = FreeSpot(taken, 2.2f, _ => true) ?? FreeSpot(taken, 1.1f, _ => true);
                Require(spot.HasValue, "no spot for a bystander");
                taken.Add(spot.Value);
                StandAt(other, spot.Value);
            }
            for (int i = 0; i < birds.Length; ++i)
                posts[birds[i].Player] = yard + Vector3.up * 7 + Quaternion.Euler(0, 360f * i / birds.Length, 0) * Vector3.forward * 2;
            foreach (var dive in plan.Dives)
                posts[dive.bird] = dive.post;

            if (changer)
            {
                yield return new WaitForSecondsRealtime(.2f);
                LendOutfit(changer, rack);
            }
            yield return Until(() => birds.All(b => Motor(b).Current == PigeonMotor.Mode.Fly), "birds in the air", 20);
            yield return new WaitForSecondsRealtime(.6f);
            Publish(name + "-plan", $"{(plan.Changer.HasValue ? plan.Changer.Value.ToString() : "-")}|" +
                string.Join(";", plan.Dives.Select(d => $"{d.bird} {d.target} {At(d.post)} {At(d.aim)}")));
            StartCoroutine(Direct(draw, wave, name, plan, rack));
        }

        RoundDisguises.Result Fitting(PlazaAvatar changer, Rack rack)
        {
            var me = BodyOf(changer);
            return session.Live.Wardrobe.Preview(changer.Player, (ushort)(me.Id | me.Generation << 8), rack.Stall);
        }

        // Somebody in the street must wear the other outfit. Change a neighbour when nobody does.
        void LendOutfit(PlazaAvatar changer, Rack rack)
        {
            if (Fitting(changer, rack) != RoundDisguises.Result.NoMatch) return;
            var cast = session.Crowd.Cast;
            var wanted = Outfits.Of(cast[changer.Look].name, changer.Look, !WearsSpare(changer.Body));
            var donor = session.Crowd.People.FirstOrDefault(w => !w.Guided && w.Reserved == null && w.Actor &&
                Outfits.Of(cast[w.Look].name, w.Look, !WearsSpare(w.Actor)) == wanted);
            // All of them can be busy or away for a moment. The next attempt looks again.
            if (donor != null) Outfits.Wear(donor.Actor, !WearsSpare(donor.Actor));
        }

        // A neighbour can take the rack or the last matching outfit first. The player keeps asking, and only the
        // outfit is arranged again. The log explains every step for a failed or a slow change.
        IEnumerator Asking(string name, PlazaAvatar changer, Rack rack, Func<bool> ready)
        {
            float asked = Now, look = Now + 2;
            string last = "";
            while (!ready())
            {
                string now = $"{changer.AtStop.Step} {changer.AtStop.Refusal} {changer.Guide?.State} {changer.Available} " +
                    $"{Fitting(changer, rack)} free {session.Crowd.Free(rack)} " +
                    $"cover {session.Live.Awnings.CoveredUntil(rack.Stall) > session.Live.Match.Now}";
                if (now != last)
                    Debug.Log($"CHANGE {name} {Seconds(asked)} {last = now} " +
                        $"away {Vector3.Distance(changer.transform.position, rack.Spot):F2}");
                // Only somebody with the same look can wear the other outfit. In a small crowd they can all be away,
                // and the awning can leave meanwhile.
                Require(Now < asked + 100, $"{name} change stuck: {now}");
                if (Now > look && changer.AtStop.Step == PlazaAvatar.Step.None)
                {
                    look = Now + 2;
                    LendOutfit(changer, rack);
                }
                yield return null;
            }
        }

        // Hover points with a clear straight dive at somebody standing here.
        List<(Vector3, Vector3)> Ways(Vector3 feet, DiveSweep sweep, IEnumerable<Vector3> people)
        {
            var found = new List<(Vector3, Vector3)>();
            var others = people.ToArray();
            var aim = feet + Vector3.up * 1.2f;
            for (int i = 0; i < 12; ++i)
                foreach (float height in new[] { 1.8f, .8f })
                {
                    var post = aim + Quaternion.Euler(0, 30 * i, 0) * Vector3.forward * 3.2f + Vector3.up * height;
                    var centre = post + Vector3.up * .185f;
                    if (sweep.Cover(centre, aim - centre) <= 1 || others.Any(p => FlatGap(p, post, feet) < 1)) continue;
                    found.Add((post, aim));
                    break;
                }
            return found;
        }

        static float FlatGap(Vector3 p, Vector3 from, Vector3 to)
        {
            p.y = from.y = to.y = 0;
            var way = to - from;
            return Vector3.Distance(p, from + way * Mathf.Clamp01(Vector3.Dot(p - from, way) / way.sqrMagnitude));
        }

        Vector3? FreeSpot(List<Vector3> taken, float gap, Func<Vector3, bool> fits)
        {
            for (float r = 2.5f; r <= Yard; r += .5f)
                for (int i = 0; i < 24; ++i)
                {
                    var p = PedestrianVisual.Ground(yard + Quaternion.Euler(0, 15 * i, 0) * Vector3.forward * r);
                    if (PlazaCrowd.Inside(p) && taken.All(t => Vector3.Distance(t, p) >= gap) &&
                        session.Crowd.RackAt(new Vector3(p.x, 0, p.z)) == null &&
                        session.Crowd.People.All(w => Vector3.Distance(w.Position, p) > 1) &&
                        !Physics.CheckCapsule(p + Vector3.up * .4f, p + Vector3.up * 1.5f, .3f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && fits(p))
                        return p;
                }
            return null;
        }

        // Release the birds while the clothes are changing, then wait for the host's own outcome.
        IEnumerator Direct(int draw, int wave, string name, Wave plan, Rack rack)
        {
            var match = session.Live.Match;
            var changer = plan.Changer.HasValue ? session.Avatars[plan.Changer.Value] : null;
            var targets = plan.Dives.Select(d => session.Avatars[d.target]).Distinct().ToArray();
            long started = match.Now;
            bool old = false;
            PublicBody dressed = default;
            if (changer)
            {
                old = WearsSpare(changer.Body);
                dressed = BodyOf(changer);
                yield return Asking(name, changer, rack, () => changer.Guide?.State == Activity.Changing);
                started = match.Now;
            }
            var killed = targets.Select(BodyOf).ToArray();
            int first = impacts.Count;
            if (plan.Dives.Count > 0)
            {
                // A neighbour may walk through the line. Give them a moment, then let the game decide.
                float patience = Now + 1;
                while (Now < patience && plan.Dives.Any(d => session.Crowd.People.Any(w => FlatGap(w.Position, d.post, d.aim) < 1.4f)))
                    yield return null;
                Publish(name + "-go", "");
                yield return Until(() => targets.All(t => !t.Alive), name + " kills", 45);
            }
            var hits = impacts.Skip(first).Where(i => i.kind == Contact.Human).ToArray();
            Require(hits.Select(h => h.target).Distinct().Count() == hits.Length && hits.Length == targets.Length, "one kill each");
            if (changer && !plan.Interrupted)
            {
                yield return Asking(name, changer, rack, () => changer.AtStop.Step == PlazaAvatar.Step.None &&
                    (changer.AtStop.Racks & rack.Bit) != 0);
                Require(WearsSpare(changer.Body) != old, "outfit after the change");
            }
            bool over = match.Stage == Phase.Finished;
            if (!over)
            {
                var birds = session.Avatars.Values.Where(a => a.IsPigeon).ToArray();
                yield return Until(() => birds.All(b => Motor(b).Current == PigeonMotor.Mode.Fly), "birds back in the air", 20);
                if (plan.Interrupted)
                    yield return Until(() => session.Crowd.Free(rack), "rack released by the kill", 3);
            }
            // Kills that landed inside the three seconds at the rack.
            int during = changer ? hits.Count(h => h.tick >= started && h.tick <= started + RoundDisguises.Duration) : 0;
            string change = !changer ? "none" : plan.Interrupted ? "interrupted" : "changed";
            Debug.Log($"BUSY wave {draw} {wave} {change} {hits.Length} {during}");
            var hearing = over ? new ulong[0] : session.Avatars.Values.Where(a => a.Alive).Select(a => a.Player).OrderBy(i => i).ToArray();
            string outfit = changer && !plan.Interrupted ? $"{dressed.Id}.{dressed.Generation}.{(old ? 0 : 1)}" : "-";
            Publish(name + "-done", outfit + "|" + string.Join(" ", killed.Select(b => $"{b.Id}.{b.Generation}")) +
                "|" + string.Join(" ", hearing));
        }

        // ---- Every player ----

        IEnumerator PlayWave(int draw, int wave, string name, string text, int birds)
        {
            var parts = text.Split('|');
            bool changer = parts[0] == Me.ToString();
            var dives = parts[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(d => d.Split(' ')).ToArray();
            var mine = dives.FirstOrDefault(d => d[0] == Me.ToString());
            bool still = Mine.IsPigeon || changer || dives.Any(d => d[1] == Me.ToString());
            bool go = false, pressed = false;
            byte used = Mine.AtStop.Racks;
            int struck = Mine.Own.Hits;
            float press = 0, end = Now + 200, from = Now;
            while (!File.Exists(FileFor(name + "-done", 0)))
            {
                Require(Now < end && session.InRound, $"{name} did not finish, {Mine.AtStop.Step} {Mine.AtStop.Refusal}");
                go |= mine != null && File.Exists(FileFor(name + "-go", 0));
                if (changer && Now > press && Mine.Alive && Mine.AtStop.Step == PlazaAvatar.Step.None &&
                    Mine.AtStop.Racks == used && Mine.Available == PlazaAvatar.Offer.Rack)
                {
                    press = Now + .8f;
                    pressed = true;
                    Mine.ActRpc(PlazaAvatar.Action.Interact, default);
                }
                // One victim each. A second dive would only send the bird back to its roof, out of earshot.
                if (go && Mine.Own.Hits == struck && Now > press && Motor(Mine).CanAim && Motor(Mine).Current == PigeonMotor.Mode.Fly &&
                    Vector3.Distance(Mine.transform.position, ReadAt(mine[2])) < .35f &&
                    !File.Exists(FileFor(name + "-done", 0)))
                {
                    press = Now + .8f;
                    Mine.ActRpc(PlazaAvatar.Action.Dive, ReadAt(mine[3]));
                }
                // Everybody else paces on the spot, so movement shares the connection too.
                if (!still && Mine.Alive)
                    Mine.Drive((int)((Now - from) * 2) % 2 == 0 ? Vector3.forward : Vector3.back, 0, false);
                yield return null;
            }
            if (!still) Mine.StopInput();
            Require(!changer || pressed, "the change was never requested");

            var done = File.ReadAllText(FileFor(name + "-done", 0)).Split('|');
            if (done[0] != "-")
            {
                var key = done[0].Split('.').Select(byte.Parse).ToArray();
                yield return Until(() => session.Street.Bodies().Any(b => b.body.Id == key[0] && b.body.Generation == key[1] &&
                    WearsSpare(b.transform.gameObject) == (key[2] == 1)), name + " new outfit on this screen", 5);
            }
            foreach (string body in done[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var key = body.Split('.').Select(byte.Parse).ToArray();
                yield return Until(() => !session.Street.Find(key[0], key[1]), name + " victim gone on this screen", 5);
            }
            var hearing = done[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (hearing.Length > 0)
                yield return Until(() => Mine.Alive == hearing.Contains(Me.ToString()), name + " own life", 5);
            yield return Barrier(name + "-seen");
            yield return new WaitForSecondsRealtime(1.1f);
            CheckLoadPrivacy(birds);
            var heard = lastHeard.Where(p => p.Value > Now - .5f).Select(p => p.Key.ToString()).OrderBy(i => int.Parse(i));
            if (Host) Debug.Log($"BUSY living {draw} {wave} {string.Join(" ", hearing)}");
            Debug.Log($"BUSY heard {draw} {wave} {Me} {string.Join(" ", heard)}");
            yield return Barrier(name + "-heard");
        }
    }
}
