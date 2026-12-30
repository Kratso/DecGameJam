// The detached asmref lets this passive observer use NGO's internal message hooks.
// No message contents except for the sync tick are read or retained.
using System;

namespace Unity.Netcode
{
    public static class SyncProbe
    {
        public readonly struct Observation
        {
            public readonly ulong Client;
            public readonly int Tick;
            public readonly NetworkDelivery Delivery;
            public readonly double ServerError, LocalError, Threshold, Rtt, Buffer;

            internal Observation(ulong client, int tick, NetworkDelivery delivery, NetworkTimeSystem clock)
            {
                Client = client;
                Tick = tick;
                Delivery = delivery;
                Threshold = clock.HardResetThresholdSec;
                Buffer = clock.ServerBufferSec;
                Rtt = clock.LastSyncedRttSec;
                // Sync just set both desired offsets. Advance compares each to its current offset.
                ServerError = clock.LastSyncedServerTimeSec - Buffer - clock.ServerTime;
                LocalError = clock.LastSyncedServerTimeSec + clock.LastSyncedHalfRttSec +
                    clock.LocalBufferSec - clock.LocalTime;
            }
        }

        public static IDisposable Listen(NetworkManager manager, Action<Observation> record) =>
            new Listener(manager, record);

        sealed class Listener : INetworkHooks, IDisposable
        {
            readonly NetworkManager manager;
            readonly Action<Observation> record;

            public Listener(NetworkManager manager, Action<Observation> record)
            {
                this.manager = manager;
                this.record = record;
                manager.MessageManager.Hook(this);
            }

            public void Dispose() => manager.MessageManager.Unhook(this);

            public void OnAfterSendMessage<T>(ulong client, ref T message, NetworkDelivery delivery, int bytes)
                where T : INetworkMessage
            {
                if (typeof(T) == typeof(TimeSyncMessage))
                    record(new Observation(client, ((TimeSyncMessage)(object)message).Tick, delivery,
                        manager.NetworkTimeSystem));
            }

            public void OnAfterHandleMessage<T>(ref T message, ref NetworkContext context) where T : INetworkMessage
            {
                if (typeof(T) == typeof(TimeSyncMessage))
                    record(new Observation(manager.LocalClientId, ((TimeSyncMessage)(object)message).Tick,
                        default, manager.NetworkTimeSystem));
            }

            public bool OnVerifyCanSend(ulong id, Type type, NetworkDelivery delivery) => true;
            public bool OnVerifyCanReceive(ulong id, Type type, FastBufferReader reader, ref NetworkContext context) => true;
            public void OnBeforeSendMessage<T>(ulong id, ref T message, NetworkDelivery delivery) where T : INetworkMessage {}
            public void OnBeforeHandleMessage<T>(ref T message, ref NetworkContext context) where T : INetworkMessage {}
            public void OnBeforeReceiveMessage(ulong id, Type type, int bytes) {}
            public void OnAfterReceiveMessage(ulong id, Type type, int bytes) {}
            public void OnBeforeSendBatch(ulong id, int count, int bytes, NetworkDelivery delivery) {}
            public void OnAfterSendBatch(ulong id, int count, int bytes, NetworkDelivery delivery) {}
            public void OnBeforeReceiveBatch(ulong id, int count, int bytes) {}
            public void OnAfterReceiveBatch(ulong id, int count, int bytes) {}
        }
    }
}
