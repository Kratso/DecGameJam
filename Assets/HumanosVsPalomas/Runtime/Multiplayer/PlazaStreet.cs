using System;
using System.Collections.Generic;
using Unity.Collections;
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
        const string Channel = "hvp.street.v1";
        // Show the guests a steady moment slightly in the past. Covers a few late or lost packets.
        internal const float Delay = .1f;
        const float Step = 1f / PlazaSession.TickRate;
        // Full records in each motion packet. Repairs all 85 pedestrians in about a second.
        const int Repairs = 3;

        enum Kind : byte { Begin, Show, Hide, Change, Motion, End }

        /// <summary>One pedestrian on the host.</summary>
        sealed class Source
        {
            public PublicBody Body;
            public GameObject Actor;
            public Animator Animator;
            public Walker Walker;
            public PlazaAvatar Player;
            public bool Present;
        }

        readonly PlazaSession session;
        readonly Dictionary<GameObject, Source> sources = new();
        readonly List<Source> sorted = new();
        readonly List<Source> gone = new();
        readonly StreetView view = new();
        NetworkManager manager;
        PlazaCrowd crowd;
        BodyIds ids;
        Transform group;
        ushort round;
        int repair, sentBytes;
        bool open;

        public PlazaStreet(PlazaSession session) => this.session = session;

        public bool Open => open || view.Open;
        public int Count => open ? sources.Count : view.Count;
        public ushort Round => round;
        /// <summary>Bytes offered to each guest so far, for the traffic checks.</summary>
        public int SentBytes => sentBytes;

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

        public void Begin()
        {
            manager = session.Manager;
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
        public void OpenRound(PlazaCrowd plaza, List<PlazaAvatar> humans)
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
            if (++round == 0)
                ++round;
            open = true;
            repair = sentBytes = 0;
            Collect(false);
            SendBegin();
            manager.NetworkTickSystem.Tick += Publish;
        }

        public void Close()
        {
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
            if (group)
                UnityEngine.Object.Destroy(group.gameObject);
        }

        // From any player's eyes, in every direction. The host does not know where a guest is looking.
        float NearestWatcher(Vector3 point, PlazaAvatar self)
        {
            float nearest = float.PositiveInfinity;
            var target = point + Vector3.up * 1.65f;
            foreach (var avatar in session.Avatars.Values)
            {
                if (!avatar || avatar == self || avatar.Away)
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
            if (view.Open)
                view.Tick(Time.unscaledTimeAsDouble, Time.deltaTime, session.Crowd);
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
            return hold;
        }

        void Visit(GameObject actor, int look, Walker walker, PlazaAvatar player, bool announce)
        {
            if (!sources.TryGetValue(actor, out var source))
            {
                var (id, generation) = ids.Take();
                source = new Source
                {
                    Actor = actor, Animator = actor.GetComponent<Animator>(), Walker = walker, Player = player,
                    Body = new PublicBody { Id = id, Generation = generation, Look = (byte)look }
                };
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
                }
            }
            source.Present = true;
        }

        static void Read(Source source)
        {
            ref var body = ref source.Body;
            var t = source.Actor.transform;
            body.Position = t.position;
            body.Yaw = t.eulerAngles.y;
            body.Hold = Hold(source);
            if (source.Walker != null)
            {
                body.Gesture = source.Walker.Gesture;
                body.Gestures = source.Walker.Gestures;
            }
            else
            {
                body.Gesture = source.Player.Gesture;
                body.Gestures = source.Player.Gestures;
            }
            var clip = source.Animator.GetCurrentAnimatorStateInfo(0);
            body.Clip = clip.fullPathHash;
            body.ClipTime = clip.normalizedTime;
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
            }
        }

        void Publish()
        {
            if (!open || !crowd)
                return;
            Collect(true);
            int full = Mathf.Min(Repairs, sorted.Count);
            using var writer = Message(Kind.Motion, 2 + full * PublicBody.FullBytes + sorted.Count * PublicBody.MoveBytes);
            writer.WriteValueSafe((byte)full);
            for (int i = 0; i < full; ++i)
                sorted[repair++ % sorted.Count].Body.WriteFull(writer);
            repair %= Mathf.Max(1, sorted.Count);
            writer.WriteValueSafe((byte)sorted.Count);
            foreach (var source in sorted)
                source.Body.WriteMove(writer);
            Send(writer, NetworkDelivery.UnreliableSequenced);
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

        void Receive(ulong sender, FastBufferReader reader)
        {
            if (manager.IsServer || sender != NetworkManager.ServerClientId)
                return;
            try
            {
                reader.ReadValueSafe(out byte type);
                reader.ReadValueSafe(out ushort number);
                reader.ReadValueSafe(out int tick);
                var kind = (Kind)type;
                if (kind == Kind.Begin)
                {
                    if (!view.Start(number, tick, Time.unscaledTimeAsDouble))
                        return;
                    round = number;
                    reader.ReadValueSafe(out byte count);
                    for (int i = 0; i < count; ++i)
                        view.Show(tick, Full(reader));
                    return;
                }
                // An old round's packets can overtake or trail the new one's baseline.
                if (!view.Open || number != view.Round)
                    return;
                switch (kind)
                {
                    case Kind.Show: view.Show(tick, Full(reader)); break;
                    case Kind.Change: view.Change(tick, Full(reader)); break;
                    case Kind.Hide:
                        reader.ReadValueSafe(out byte id);
                        reader.ReadValueSafe(out byte generation);
                        view.Hide(tick, id, generation);
                        break;
                    case Kind.End: view.Clear(); break;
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
