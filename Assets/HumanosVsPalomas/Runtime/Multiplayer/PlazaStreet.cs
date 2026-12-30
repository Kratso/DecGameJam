using System;
using System.Collections.Generic;
using Unity.Collections;
using HumanosVsPalomas.MarketMotion;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Publishes every pedestrian from the host and shows them to the guests. Players and neighbours travel in
    /// the same records at the same rate. Who controls a body is known only to the host and to that player.
    /// </summary>
    internal sealed class PlazaStreet
    {
        const string Channel = "hvp.street.v3";
        // Show the guests a steady moment slightly in the past. Covers a few late or lost packets.
        internal const float Delay = .1f;
        const float Step = 1f / PlazaSession.TickRate;
        // Full records in each motion packet. Repairs all 85 pedestrians in about a second.
        const int Repairs = 3;

        internal enum Kind : byte { Begin, Show, Hide, Change, Motion, End, Bound, Play, Marks }
        // Reliable changes only. A motion repair must never announce a second event.
        internal event Action<ushort, int, Kind, PublicBody> Changed;

        /// <summary>One pedestrian on the host.</summary>
        sealed class Source
        {
            public PublicBody Body;
            public GameObject Actor;
            public Animator Animator;
            public MarketOutfit Outfit;
            public Walker Walker;
            public PlazaAvatar Player;
            public bool Present, Hit;
            // Feet at the previous and current host tick, for contacts with moving people.
            public Vector3 From;
        }

        readonly PlazaSession session;
        readonly Dictionary<GameObject, Source> sources = new();
        readonly List<Source> sorted = new();
        readonly List<Source> gone = new();
        readonly StreetView view = new();
        readonly HashSet<ulong> waiting = new();
        readonly List<PublicMark> marks = new();
        NetworkManager manager;
        PlazaCrowd crowd;
        BodyIds ids;
        MarketRoofs roofs;
        Transform group;
        ushort round;
        int repair, sentBytes, baseline;
        float deadline;
        bool open, acknowledged;

        public PlazaStreet(PlazaSession session) => this.session = session;

        public bool Open => open || view.Open;
        public bool Ready { get; private set; }
        public int Count => open ? sources.Count : view.Count;
        public ushort Round => round;
        /// <summary>Bytes offered to each guest so far, for the traffic checks.</summary>
        public int SentBytes => sentBytes;
        public int MotionGaps => view.MotionGaps;

        /// <summary>The visible body with an ID, or null while it is away or has not arrived.</summary>
        public Transform Find(byte id, byte generation)
        {
            if (!open)
                return view.Find(id, generation);
            foreach (var source in sources.Values)
                if (source.Body.Id == id && source.Body.Generation == generation)
                    return source.Actor.transform;
            return null;
        }

        /// <summary>Bodies as this computer shows them, for tests and diagnostics.</summary>
        public IEnumerable<(PublicBody body, Transform transform)> Bodies()
        {
            if (!open)
                return view.Bodies();
            var list = new List<(PublicBody, Transform)>();
            foreach (var source in sorted)
                list.Add((source.Body, source.Actor.transform));
            return list;
        }

        /// <summary>What the pigeon at this computer shares with the others. Empty for a human.</summary>
        public void Marks(List<PublicMark> output)
        {
            if (!open)
                view.Marks(output);
            else if (session.Live != null)
                session.Live.MarksFor(NetworkManager.ServerClientId, output);
            else
                output.Clear();
        }

        /// <summary>The awnings as this computer shows them. The mask is empty without a scored market.</summary>
        internal RoundAwnings.Frame Cover => open ? session.Live?.Cover ?? default : view.Cover;

        public void Begin()
        {
            manager = session.Manager;
            roofs = MarketRoofs.In(session.Layout);
            view.Forget();
            round = 0;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
        }

        /// <summary>Leaves nothing behind: bodies, neighbours, subscriptions or old rounds.</summary>
        public void End()
        {
            Close();
            view.Forget();
            if (manager)
                manager.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel);
            manager = null;
        }

        /// <summary>Starts the round's only crowd on the host, around the players already in place.</summary>
        public void OpenRound(PlazaCrowd plaza, List<PlazaAvatar> humans, ushort number = 0)
        {
            Close();
            crowd = plaza;
            ids = new BodyIds(new System.Random());
            group = new GameObject("Players in the street").transform;
            group.SetParent(session.transform, false);
            var starts = new List<Vector3>();
            foreach (var human in humans)
            {
                human.Dress(plaza, UnityEngine.Random.Range(0, plaza.Cast.Count), group);
                starts.Add(human.transform.position);
            }
            plaza.Open(humans.Count, starts, NearestWatcher);
            // A scored round brings its own number. Other draws count on from the last one.
            if (number != 0)
                round = number;
            else if (++round == 0)
                ++round;
            open = true;
            repair = sentBytes = 0;
            Collect(false);
            foreach (ulong id in manager.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId)
                    waiting.Add(id);
            deadline = Time.unscaledTime + 20;
            SendBegin();
            manager.NetworkTickSystem.Tick += Publish;
            if (waiting.Count == 0)
                Release();
        }

        void Release()
        {
            using var writer = Message(Kind.Play, 0);
            Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
            Ready = true;
            session.Live?.Begin(manager.ConnectedClientsIds);
            session.Room?.Report();
            session.GiveControl();
        }

        /// <summary>On the host, everybody in the plaza and how far they moved in the last tick.</summary>
        internal void Targets(List<DiveBody> people)
        {
            people.Clear();
            foreach (var source in sorted)
            {
                if (!source.Actor)
                    continue;
                var now = source.Actor.transform.position;
                people.Add(new DiveBody(source.Body.Id, source.Body.Generation,
                    source.Player ? source.Player.Player : null, source.From, now));
                source.From = now;
            }
        }

        /// <summary>On the host, everybody who could use or lend an outfit.</summary>
        internal void Visitors(List<LiveDisguises.Visitor> output)
        {
            output.Clear();
            foreach (var source in sorted)
                if (source.Actor && source.Actor.activeSelf)
                    output.Add(new LiveDisguises.Visitor
                    {
                        Visit = (ushort)(source.Body.Id | source.Body.Generation << 8), Look = source.Body.Look,
                        Outfit = source.Outfit, Player = source.Player,
                        Walker = source.Player ? source.Player.Guide : source.Walker
                    });
        }

        public void Close()
        {
            Changed = null;
            waiting.Clear();
            Ready = acknowledged = false;
            baseline = 0;
            deadline = 0;
            if (Open)
            {
                session.ReleaseControl();
                if (!session.SharesHost)
                    roofs?.Rest();
            }
            view.Clear();
            if (!open)
                return;
            open = false;
            if (manager && manager.NetworkTickSystem != null)
                manager.NetworkTickSystem.Tick -= Publish;
            if (manager && manager.IsListening && !manager.ShutdownInProgress)
            {
                using var writer = Message(Kind.End, 0);
                Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
            if (crowd)
                crowd.Close();
            foreach (var avatar in session.Avatars.Values)
                if (avatar)
                    avatar.Undress();
            sources.Clear();
            sorted.Clear();
            gone.Clear();
            if (group)
            {
                group.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(group.gameObject);
            }
            group = null;
            ids = null;
            crowd = null;
        }

        // From any player's eyes, in every direction. The host does not know where a guest is looking.
        float NearestWatcher(Vector3 point, PlazaAvatar self)
        {
            float nearest = float.PositiveInfinity;
            var target = point + Vector3.up * 1.65f;
            foreach (var avatar in session.Avatars.Values)
            {
                if (!avatar || avatar == self || avatar.Away || !avatar.Alive)
                    continue;
                var eye = avatar.Ear;
                float distance = Vector3.Distance(eye, target);
                if (distance < nearest && !Physics.Linecast(eye, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    nearest = distance;
            }
            return nearest;
        }

        public void Tick()
        {
            if (open && !Ready && Time.unscaledTime >= deadline && session.Room)
                session.Room.ReturnToLobby(MatchRound.Stop.LoadTimeout);
            if (open)
                session.Live?.Animate();
            if (!view.Open)
                return;
            view.Tick(Time.unscaledTimeAsDouble, Time.deltaTime, session.Crowd);
            if (view.Cover.Mask != 0 && !session.SharesHost)
                roofs?.Show(view.Cover, view.HostTick);
            // Spawn, owner-only binding and baseline can arrive on different frames.
            if (acknowledged || view.Count != baseline || !session.Bound)
                return;
            acknowledged = true;
            using var writer = Message(Kind.Bound, 0);
            manager.CustomMessagingManager.SendNamedMessage(Channel, NetworkManager.ServerClientId, writer,
                NetworkDelivery.ReliableFragmentedSequenced);
        }

        public void Pose() => view.Pose();

        static PublicBody.Pose Hold(Source source)
        {
            var animator = source.Animator;
            var hold = PublicBody.Pose.None;
            if (animator.GetBool(Walker.Waiting)) hold |= PublicBody.Pose.Waiting;
            if (animator.GetBool(Walker.Reading)) hold |= PublicBody.Pose.Reading;
            if (animator.GetBool(Walker.Sitting)) hold |= PublicBody.Pose.Sitting;
            if (source.Walker != null ? source.Walker.Carrying : source.Player.Carrying) hold |= PublicBody.Pose.Carrying;
            if (source.Outfit && source.Outfit.Changed) hold |= PublicBody.Pose.Spare;
            return hold;
        }

        void Visit(GameObject actor, int look, Walker walker, PlazaAvatar player, bool announce)
        {
            if (!sources.TryGetValue(actor, out var source))
            {
                var (id, generation) = ids.Take();
                source = new Source
                {
                    Actor = actor, Animator = actor.GetComponent<Animator>(),
                    Outfit = actor.GetComponent<MarketOutfit>(), Walker = walker, Player = player,
                    Body = new PublicBody { Id = id, Generation = generation, Look = (byte)look }
                };
                source.From = actor.transform.position;
                sources.Add(actor, source);
                int at = sorted.FindIndex(other => other.Body.Id > id);
                sorted.Insert(at < 0 ? sorted.Count : at, source);
                Read(source);
                if (player)
                    player.Bind(id, generation);
                if (announce)
                {
                    using var writer = Message(Kind.Show, PublicBody.FullBytes);
                    source.Body.WriteFull(writer);
                    Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
                    Changed?.Invoke(round, manager.NetworkTickSystem.LocalTime.Tick, Kind.Show, source.Body);
                }
            }
            source.Present = true;
        }

        void Read(Source source)
        {
            ref var body = ref source.Body;
            byte before = body.Gestures;
            var t = source.Actor.transform;
            body.Position = t.position;
            body.Yaw = t.eulerAngles.y;
            body.Hold = Hold(source);
            if (source.Walker != null)
            {
                body.Gesture = source.Walker.Gesture;
                body.Gestures = source.Walker.Gestures;
                body.KioskPlace = source.Walker.KioskPlace;
            }
            else
            {
                body.Gesture = source.Player.Gesture;
                body.Gestures = source.Player.Gestures;
                body.KioskPlace = source.Player.KioskPlace;
            }
            if (before != body.Gestures)
                body.ActionTick = manager.NetworkTickSystem.LocalTime.Tick;
            var clip = source.Animator.GetCurrentAnimatorStateInfo(0);
            body.Clip = clip.fullPathHash;
            body.ClipTime = clip.normalizedTime;
        }

        // Only a resolved hit may leave a visual behind. An ordinary departure,
        // disconnection, change of street or round reset never calls this.
        internal void Struck(Transform body)
        {
            if (open && body && sources.TryGetValue(body.gameObject, out var source))
                source.Hit = true;
        }

        void React(Source source)
        {
            var pose = source.Body;
            if (source.Actor)
            {
                pose.Position = source.Actor.transform.position;
                pose.Yaw = source.Actor.transform.eulerAngles.y;
            }
            ImpactMotion.Place(ref pose, crowd);
            pose.Hold &= PublicBody.Pose.Spare;
            pose.Gesture = ImpactMotion.Cue;
            ++pose.Gestures;
            pose.KioskPlace = 0;
            pose.Clip = 0;
            pose.ClipTime = 0;
            pose.ActionTick = manager.NetworkTickSystem.LocalTime.Tick;
            ImpactMotion.Play(pose, crowd, group, 0);
            // Send AFTER the ordinary Hide on the same reliable stream. Clients
            // that do not recognise the optional gesture already removed the visit.
            using var writer = Message(Kind.Change, PublicBody.FullBytes);
            pose.WriteFull(writer);
            Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
            Changed?.Invoke(round, pose.ActionTick, Kind.Change, pose);
        }

        /// <summary>Compares the street with the last tick. Announces arrivals, departures and changes of pose.</summary>
        void Collect(bool announce)
        {
            foreach (var source in sorted)
                source.Present = false;
            foreach (var walker in crowd.People)
                if (!walker.Guided)
                    Visit(walker.Actor, walker.Look, walker, null, announce);
            foreach (var avatar in session.Avatars.Values)
                if (avatar.Body && avatar.Body.activeSelf)
                    Visit(avatar.Body, avatar.Look, null, avatar, announce);

            gone.Clear();
            foreach (var source in sorted)
            {
                if (!source.Present)
                {
                    gone.Add(source);
                    continue;
                }
                var before = source.Body;
                Read(source);
                if (!announce || source.Body.SamePose(before))
                    continue;
                using var writer = Message(Kind.Change, PublicBody.FullBytes);
                source.Body.WriteFull(writer);
                Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
                Changed?.Invoke(round, manager.NetworkTickSystem.LocalTime.Tick, Kind.Change, source.Body);
            }
            foreach (var source in gone)
            {
                // The object may already be destroyed. Its reference is still the key.
                sources.Remove(source.Actor);
                sorted.Remove(source);
                ids.Return(source.Body.Id);
                if (source.Player)
                    source.Player.Bind(0, 0);
                using var writer = Message(Kind.Hide, 2);
                writer.WriteValueSafe(source.Body.Id);
                writer.WriteValueSafe(source.Body.Generation);
                Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
                Changed?.Invoke(round, manager.NetworkTickSystem.LocalTime.Tick, Kind.Hide, source.Body);
                if (source.Hit) React(source);
            }
        }

        void Publish()
        {
            if (!open || !Ready || !crowd)
                return;
            // A paused diagnostic host keeps publishing the stationary street for comparison.
            // A scored round holds everybody still during the countdown and behind the results.
            if (Time.timeScale > 0 && (session.Live == null || session.Live.Step()))
            {
                foreach (var avatar in session.Avatars.Values)
                    avatar.ValidateVisit();
                crowd.StepHost(manager.NetworkTickSystem.LocalTime.Tick);
                foreach (var avatar in session.Avatars.Values)
                    avatar.StepHost(Step);
                session.Live?.Wardrobe?.Step();
            }
            session.Room?.Report();
            Collect(true);
            session.Live?.Watch();
            int full = Mathf.Min(Repairs, sorted.Count);
            using var writer = Message(Kind.Motion, 2 + full * PublicBody.FullBytes + sorted.Count * PublicBody.MoveBytes + MarketRoofs.Bytes);
            writer.WriteValueSafe((byte)full);
            for (int i = 0; i < full; ++i)
                sorted[repair++ % sorted.Count].Body.WriteFull(writer);
            repair %= Mathf.Max(1, sorted.Count);
            writer.WriteValueSafe((byte)sorted.Count);
            foreach (var source in sorted)
                source.Body.WriteMove(writer);
            // Every tick as well. A lost warning or switch is put right by the next packet, without a second cue.
            MarketRoofs.Write(writer, Cover, session.Live?.Match.Now ?? 0);
            Send(writer, NetworkDelivery.UnreliableSequenced);
            ShareMarks();
        }

        // Every tick, empty or not, so that a lost packet cannot leave an old mark up. Humans get nothing at all.
        void ShareMarks()
        {
            if (session.Live == null)
                return;
            foreach (var avatar in session.Avatars.Values)
            {
                if (!avatar.IsPigeon || avatar.Player == NetworkManager.ServerClientId)
                    continue;
                session.Live.MarksFor(avatar.Player, marks);
                using var writer = Message(Kind.Marks, 1 + marks.Count * PublicMark.Bytes);
                writer.WriteValueSafe((byte)marks.Count);
                foreach (var mark in marks)
                    mark.Write(writer);
                manager.CustomMessagingManager.SendNamedMessage(Channel, avatar.Player, writer,
                    NetworkDelivery.UnreliableSequenced);
            }
        }

        void SendBegin()
        {
            using var writer = Message(Kind.Begin, 1 + sorted.Count * PublicBody.FullBytes);
            writer.WriteValueSafe((byte)sorted.Count);
            foreach (var source in sorted)
                source.Body.WriteFull(writer);
            Send(writer, NetworkDelivery.ReliableFragmentedSequenced);
        }

        FastBufferWriter Message(Kind kind, int size)
        {
            var writer = new FastBufferWriter(1 + sizeof(ushort) + sizeof(int) + size, Allocator.Temp);
            writer.WriteValueSafe((byte)kind);
            writer.WriteValueSafe(round);
            writer.WriteValueSafe(manager.NetworkTickSystem.LocalTime.Tick);
            return writer;
        }

        void Send(FastBufferWriter writer, NetworkDelivery delivery)
        {
            sentBytes += writer.Length;
            foreach (ulong id in manager.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId)
                    manager.CustomMessagingManager.SendNamedMessage(Channel, id, writer, delivery);
        }

        // Validate the entire packet before replacing the previous round or acknowledging any part of it.
        internal static bool ReadBaseline(FastBufferReader reader, int looks, out PublicBody[] bodies)
        {
            bodies = null;
            if (reader.Position >= reader.Length)
                return false;
            reader.ReadValueSafe(out byte count);
            if (count == 0 || count > 85 || reader.Length - reader.Position != count * PublicBody.FullBytes)
                return false;
            var seen = new HashSet<byte>();
            var records = new PublicBody[count];
            for (int i = 0; i < count; ++i)
            {
                var body = Full(reader);
                if (body.Id == 0 || body.Generation == 0 || body.Look >= looks || body.KioskPlace > 4 || !seen.Add(body.Id))
                    return false;
                records[i] = body;
            }
            bodies = records;
            return true;
        }

        void Receive(ulong sender, FastBufferReader reader)
        {
            if ((!manager.IsServer && sender != NetworkManager.ServerClientId) || reader.Length - reader.Position < 7)
                return;
            try
            {
                reader.ReadValueSafe(out byte type);
                reader.ReadValueSafe(out ushort number);
                reader.ReadValueSafe(out int tick);
                var kind = (Kind)type;
                if (manager.IsServer)
                {
                    if (kind == Kind.Bound && reader.Position == reader.Length && open && number == round &&
                        waiting.Remove(sender) && waiting.Count == 0)
                        Release();
                    return;
                }
                if (kind == Kind.Begin)
                {
                    if (!session.Crowd || !ReadBaseline(reader, session.Crowd.Cast.Count, out var bodies) ||
                        !view.Start(number, tick, Time.unscaledTimeAsDouble))
                        return;
                    Ready = acknowledged = false;
                    round = number;
                    baseline = bodies.Length;
                    foreach (var body in bodies)
                        view.Show(tick, body);
                    return;
                }
                // An old round's packets can overtake or trail the new one's baseline.
                if (!view.Open || number != view.Round)
                    return;
                switch (kind)
                {
                    case Kind.Play:
                        if (acknowledged && !Ready && session.Bound)
                        {
                            Ready = true;
                            session.GiveControl();
                        }
                        break;
                    case Kind.Show:
                    case Kind.Change:
                        var record = Full(reader);
                        if (record.Look < session.Crowd.Cast.Count &&
                            (kind == Kind.Show ? view.Show(tick, record) : view.Change(tick, record)))
                            Changed?.Invoke(round, tick, kind, record);
                        break;
                    case Kind.Hide:
                        reader.ReadValueSafe(out byte id);
                        reader.ReadValueSafe(out byte generation);
                        if (view.Hide(tick, id, generation))
                            Changed?.Invoke(round, tick, kind, new PublicBody { Id = id, Generation = generation });
                        break;
                    case Kind.End: Close(); break;
                    case Kind.Marks:
                        if (PublicMark.TryRead(reader, out var shared))
                            view.Mark(tick, shared);
                        break;
                    case Kind.Motion:
                        if (!view.Advance(tick, Time.unscaledTimeAsDouble))
                            return;
                        reader.ReadValueSafe(out byte repairs);
                        for (int i = 0; i < repairs; ++i)
                            view.Repair(tick, Full(reader));
                        reader.ReadValueSafe(out byte moves);
                        for (int i = 0; i < moves; ++i)
                        {
                            var body = new PublicBody();
                            body.ReadMove(reader);
                            view.Move(tick, body);
                        }
                        if (MarketRoofs.TryRead(reader, number, tick, out var cover))
                            view.Shelter(tick, cover);
                        break;
                }
            }
            catch (OverflowException)
            {
                Debug.LogWarning("Ignored a short street message.");
            }
        }

        static PublicBody Full(FastBufferReader reader)
        {
            var body = new PublicBody();
            body.ReadFull(reader);
            return body;
        }
    }
}
