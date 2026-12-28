using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class ProximityVoice
    {
        // A guest sends a sequence and speech. The host adds who spoke and from where, for those in earshot.
        // Neither says which body is theirs.
        internal const string Channel = "hvp.voice.v2";
        const int Header = sizeof(ushort), Origin = sizeof(ulong) + 3 * sizeof(short);
        const float Unit = .01f;
        public const float Range = 18;
        const float ClearRange = 3;

        // A short burst accommodates variable frame times. Limit each authenticated
        // talker independently before looking at compressed data or forwarding it.
        internal sealed class Budget
        {
            const int Burst = 8;
            double allowance = Burst, last;

            public bool Accept(double now)
            {
                allowance = Math.Min(Burst, allowance + (now - last) * (Opus.FramesPerSecond + 2));
                last = now;
                if (allowance < 1)
                    return false;
                allowance--;
                return true;
            }
        }

        readonly PlazaSession session;
        readonly VoiceCapture capture;
        readonly VoiceMutes mutedPeers = new();
        readonly Dictionary<ulong, VoiceSpeaker> speakers = new();
        readonly Dictionary<ulong, Budget> budgets = new();
        readonly List<ulong> expired = new(PlazaSession.Capacity);
        readonly byte[] encoded = new byte[Opus.MaxBytes];
        byte[] received = new byte[Opus.MaxBytes];
        NetworkManager manager;
        Opus.Encoder encoder;
        ushort sequence;
        bool available, muted;

        public ProximityVoice(PlazaSession session)
        {
            this.session = session;
            capture = new VoiceCapture(SendFrame);
        }

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                if (muted)
                    ClearSpeakers();
            }
        }

        // A rejoining player gets a new NGO id. Keep their mute for the
        // lifetime of this lobby using the host's authenticated roster.
        bool TryMember(ulong id, out Member member)
        {
            var room = session.Room;
            if (room)
                for (int i = 0; i < room.Count; ++i)
                {
                    member = room[i];
                    if (member.ClientId == id) return true;
                }
            member = default;
            return false;
        }

        public bool IsMuted(ulong id) => TryMember(id, out var member) && mutedPeers.Contains(member);
        public bool Hearing(ulong id) => speakers.ContainsKey(id);
        public bool Talking => capture.Recording;
        public string Status => !manager ? "Voice offline" : !available ? "Voice off, verify game files" :
            capture.Error ?? (Talking ? "Talking nearby" : "Hold V to talk");

        public void Toggle(ulong id)
        {
            if (TryMember(id, out var member) && mutedPeers.Toggle(member)) Silence(id);
        }

        public void Begin()
        {
            manager = session.Manager;
            mutedPeers.Join(session.Steam.Id);
            available = Opus.Available();
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
        }

        public void Tick(bool canTalk)
        {
            if (!available)
                return;
            bool recording = Talking;
            capture.Tick(canTalk, Input.GetKeyDown(KeyCode.V), Input.GetKey(KeyCode.V));
            if (recording && !Talking) ReleaseEncoder();

            expired.Clear();
            foreach (var pair in speakers)
                if (!pair.Value || !pair.Value.UpdateGain(LocalGain(pair.Key, pair.Value.transform.position)))
                    expired.Add(pair.Key);
            foreach (var id in expired)
                Silence(id);
        }

        public void StopTalking()
        {
            capture.Stop();
            ReleaseEncoder();
        }

        void ReleaseEncoder()
        {
            encoder?.Dispose();
            encoder = null;
        }

        internal void SendFrame(float[] samples)
        {
            if (!available || !manager || !session.InRound ||
                !session.Avatars.TryGetValue(manager.LocalClientId, out var avatar) || avatar.Away)
                return;
            if (encoder == null)
            {
                sequence += VoiceBuffer.Window + 1;
                try { encoder = new Opus.Encoder(); }
                catch (InvalidOperationException) { Disable(); return; }
            }
            int size = encoder.Encode(samples, encoded);
            if (size <= 0)
            {
                Disable();
                return;
            }
            ++sequence;
            if (manager.IsServer)
                Forward(avatar, sequence, encoded, size);
            else
                Send(NetworkManager.ServerClientId, null, sequence, encoded, size);
        }

        static short Pack(float metres) =>
            (short)Mathf.Clamp(Mathf.RoundToInt(metres / Unit), short.MinValue, short.MaxValue);

        void Send(ulong to, PlazaAvatar speaker, ushort seq, byte[] packet, int size)
        {
            using var writer = new FastBufferWriter(Origin + Header + size, Allocator.Temp);
            if (speaker)
            {
                var ear = speaker.Ear;
                writer.WriteValueSafe(speaker.Player);
                writer.WriteValueSafe(Pack(ear.x));
                writer.WriteValueSafe(Pack(ear.y));
                writer.WriteValueSafe(Pack(ear.z));
            }
            writer.WriteValueSafe(seq);
            writer.WriteBytesSafe(packet, size);
            manager.CustomMessagingManager.SendNamedMessage(Channel, to, writer, NetworkDelivery.Unreliable);
        }

        void Receive(ulong sender, FastBufferReader reader)
        {
            int size = reader.Length - reader.Position - Header - (manager.IsServer ? 0 : Origin);
            if (!available || !session.InRound || size < 1 || size > Opus.MaxBytes ||
                !manager.IsServer && sender != NetworkManager.ServerClientId)
                return;
            // The connection says who a guest is. Its message cannot.
            ulong owner = sender;
            var ear = Vector3.zero;
            PlazaAvatar avatar = null;
            if (manager.IsServer)
            {
                if (!session.Avatars.TryGetValue(sender, out avatar) || avatar.IsOwner || avatar.Away)
                    return;
            }
            else
            {
                reader.ReadValueSafe(out owner);
                reader.ReadValueSafe(out short x);
                reader.ReadValueSafe(out short y);
                reader.ReadValueSafe(out short z);
                ear = new Vector3(x, y, z) * Unit;
                if (owner == manager.LocalClientId || !TryMember(owner, out _))
                    return;
            }
            reader.ReadValueSafe(out ushort seq);
            if (!budgets.TryGetValue(owner, out var budget))
                budgets.Add(owner, budget = new Budget());
            if (!budget.Accept(Time.unscaledTimeAsDouble))
                return;
            reader.ReadBytesSafe(ref received, size);
            if (!Opus.ValidPacket(received, size))
                return;
            if (manager.IsServer)
                Forward(avatar, seq, received, size);
            else
                Listen(owner, ear, seq, received, size);
        }

        void Forward(PlazaAvatar speaker, ushort seq, byte[] packet, int size)
        {
            foreach (var pair in session.Avatars)
            {
                if (pair.Key == speaker.Player || pair.Value.Away || Gain(speaker.Ear, pair.Value.Ear) <= 0)
                    continue;
                if (pair.Key == NetworkManager.ServerClientId)
                    Listen(speaker.Player, speaker.Ear, seq, packet, size);
                else
                    Send(pair.Key, speaker, seq, packet, size);
            }
        }

        void Listen(ulong id, Vector3 ear, ushort seq, byte[] packet, int size)
        {
            float volume = LocalGain(id, ear);
            if (volume <= 0)
                return;
            if (!speakers.TryGetValue(id, out var speaker))
                speakers.Add(id, speaker = VoiceSpeaker.Create());
            speaker.transform.position = ear;
            try { speaker.Offer(seq, packet, size, volume); }
            catch (InvalidOperationException) { Disable(); }
        }

        float LocalGain(ulong id, Vector3 ear)
        {
            if (Muted || !session.InRound || !TryMember(id, out var member) || mutedPeers.Contains(member) ||
                !session.Avatars.TryGetValue(manager.LocalClientId, out var listener) || listener.Away)
                return 0;
            return Gain(ear, listener.Ear);
        }

        internal static float Gain(Vector3 from, Vector3 to)
        {
            float distance = Vector3.Distance(from, to);
            return distance < Range ? Mathf.InverseLerp(Range, ClearRange, distance) : 0;
        }

        void Silence(ulong id)
        {
            if (speakers.Remove(id, out var source) && source)
                source.Stop();
        }

        void ClearSpeakers()
        {
            foreach (var source in speakers.Values)
                if (source) source.Stop();
            speakers.Clear();
        }

        public void RemoveAvatar(ulong id)
        {
            Silence(id);
            budgets.Remove(id);
            if (!manager || manager.LocalClientId != id)
                return;
            StopTalking();
            ClearSpeakers();
        }

        void Disable()
        {
            available = false;
            StopTalking();
            ClearSpeakers();
        }

        public void End()
        {
            if (manager)
                manager.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel);
            Disable();
            mutedPeers.Disconnect();
            budgets.Clear();
            manager = null;
        }
    }
}
