using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class ProximityVoice
    {
        const string Channel = "hvp.voice.v1";
        const int Header = sizeof(ulong) + sizeof(ushort);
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
        readonly HashSet<ulong> mutedPeers = new();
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
        ulong MuteKey(ulong id)
        {
            var room = session.Room;
            if (room)
                for (int i = 0; i < room.Count; ++i)
                {
                    var member = room[i];
                    if (member.ClientId == id && member.SteamId != 0)
                        return member.SteamId;
                }
            return id;
        }

        public bool IsMuted(ulong id) => mutedPeers.Count != 0 && mutedPeers.Contains(MuteKey(id));
        public bool Hearing(ulong id) => speakers.ContainsKey(id);
        public bool Talking => capture.Recording;
        public string Status => !available ? "Voice unavailable" :
            capture.Error ?? (Talking ? "Talking nearby" : "Hold V to talk");

        public void Toggle(ulong id)
        {
            ulong key = MuteKey(id);
            if (mutedPeers.Add(key))
                Silence(id);
            else
                mutedPeers.Remove(key);
        }

        public void Begin()
        {
            manager = session.Manager;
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
                if (!pair.Value || !pair.Value.UpdateGain(LocalGain(pair.Key)))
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
                !session.Avatars.TryGetValue(manager.LocalClientId, out var avatar))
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
                Send(NetworkManager.ServerClientId, avatar.NetworkObjectId, sequence, encoded, size);
        }

        void Send(ulong to, ulong objectId, ushort seq, byte[] packet, int size)
        {
            using var writer = new FastBufferWriter(Header + size, Allocator.Temp);
            writer.WriteValueSafe(objectId);
            writer.WriteValueSafe(seq);
            writer.WriteBytesSafe(packet, size);
            manager.CustomMessagingManager.SendNamedMessage(Channel, to, writer, NetworkDelivery.Unreliable);
        }

        void Receive(ulong sender, FastBufferReader reader)
        {
            int size = reader.Length - reader.Position - Header;
            if (!available || !session.InRound || size < 1 || size > Opus.MaxBytes ||
                !manager.IsServer && sender != NetworkManager.ServerClientId)
                return;
            reader.ReadValueSafe(out ulong objectId);
            reader.ReadValueSafe(out ushort seq);
            if (!manager.SpawnManager.SpawnedObjects.TryGetValue(objectId, out var obj) ||
                !session.Avatars.TryGetValue(obj.OwnerClientId, out var avatar) ||
                avatar.NetworkObjectId != objectId || avatar.IsOwner)
                return;
            ulong owner = avatar.OwnerClientId;
            if (manager.IsServer && sender != owner)
                return;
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
                Listen(avatar, seq, received, size);
        }

        void Forward(PlazaAvatar speaker, ushort seq, byte[] packet, int size)
        {
            foreach (var pair in session.Avatars)
            {
                if (pair.Key == speaker.OwnerClientId ||
                    Gain(speaker.transform.position, pair.Value.transform.position) <= 0)
                    continue;
                if (pair.Key == NetworkManager.ServerClientId)
                    Listen(speaker, seq, packet, size);
                else
                    Send(pair.Key, speaker.NetworkObjectId, seq, packet, size);
            }
        }

        void Listen(PlazaAvatar avatar, ushort seq, byte[] packet, int size)
        {
            ulong id = avatar.OwnerClientId;
            float volume = LocalGain(id);
            if (volume <= 0)
                return;
            if (!speakers.TryGetValue(id, out var speaker))
                speakers.Add(id, speaker = VoiceSpeaker.Create(avatar));
            try { speaker.Offer(seq, packet, size, volume); }
            catch (InvalidOperationException) { Disable(); }
        }

        float LocalGain(ulong id)
        {
            if (Muted || IsMuted(id) || !session.Avatars.TryGetValue(id, out var speaker) ||
                !session.Avatars.TryGetValue(manager.LocalClientId, out var listener))
                return 0;
            return Gain(speaker.transform.position, listener.transform.position);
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
            if (manager && manager.LocalClientId == id)
                StopTalking();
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
            mutedPeers.Clear();
            budgets.Clear();
            manager = null;
        }
    }
}
