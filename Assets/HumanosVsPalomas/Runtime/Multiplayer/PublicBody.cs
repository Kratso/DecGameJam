using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Everything the players may know about one pedestrian. It has no field that tells a player from a neighbour.
    /// The ID lasts for one visit. Reusing it raises the generation.
    /// </summary>
    internal struct PublicBody
    {
        // Spare is the look's second outfit. It travels with the pose, so a repair restores it silently.
        [System.Flags] public enum Pose : byte { None, Waiting = 1, Reading = 2, Sitting = 4, Carrying = 8, Spare = 16 }

        // Two millimetres over the 100 x 70 m plaza and its side streets.
        const float Unit = .002f;
        public const int MoveBytes = 8, FullBytes = 22;
        public const int PaperTicks = 33;

        public byte Id, Generation, Look, Gesture, Gestures, KioskPlace;
        public Pose Hold;
        public Vector3 Position;
        public float Yaw;
        // The host tick at which this gesture began, also available in a later repair.
        public int ActionTick;
        // The clip the host is playing, for a guest that has to catch up.
        public int Clip;
        public float ClipTime;

        public bool SamePose(in PublicBody other) =>
            Hold == other.Hold && Gestures == other.Gestures && KioskPlace == other.KioskPlace;

        internal static short Pack(float metres) => (short)Mathf.Clamp(Mathf.RoundToInt(metres / Unit), short.MinValue, short.MaxValue);

        // Guests stand everything on their own copy of the pavement.
        internal static Vector3 Unpack(short x, short z) => new(x * Unit, 0, z * Unit);

        public void WriteMove(FastBufferWriter writer)
        {
            writer.WriteValueSafe(Id);
            writer.WriteValueSafe(Generation);
            writer.WriteValueSafe(Pack(Position.x));
            writer.WriteValueSafe(Pack(Position.z));
            writer.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(Yaw, 360) / 360 * 65535));
        }

        public void ReadMove(FastBufferReader reader)
        {
            reader.ReadValueSafe(out Id);
            reader.ReadValueSafe(out Generation);
            reader.ReadValueSafe(out short x);
            reader.ReadValueSafe(out short z);
            reader.ReadValueSafe(out ushort turn);
            Position = Unpack(x, z);
            Yaw = turn * (360f / 65535);
        }

        public void WriteFull(FastBufferWriter writer)
        {
            WriteMove(writer);
            writer.WriteValueSafe(Look);
            writer.WriteValueSafe((byte)Hold);
            writer.WriteValueSafe(Gesture);
            writer.WriteValueSafe(Gestures);
            writer.WriteValueSafe(ActionTick);
            writer.WriteValueSafe(KioskPlace);
            writer.WriteValueSafe(Clip);
            writer.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Repeat(ClipTime, 1) * 255));
        }

        public void ReadFull(FastBufferReader reader)
        {
            ReadMove(reader);
            reader.ReadValueSafe(out Look);
            reader.ReadValueSafe(out byte hold);
            Hold = (Pose)hold;
            reader.ReadValueSafe(out Gesture);
            reader.ReadValueSafe(out Gestures);
            reader.ReadValueSafe(out ActionTick);
            reader.ReadValueSafe(out KioskPlace);
            reader.ReadValueSafe(out Clip);
            reader.ReadValueSafe(out byte time);
            ClipTime = time / 255f;
        }
    }

    /// <summary>Hands out IDs in a new random order every round, so a number says nothing about its owner.</summary>
    internal sealed class BodyIds
    {
        readonly Queue<byte> free = new(255);
        readonly byte[] generations = new byte[256];

        public BodyIds(System.Random random)
        {
            var order = new byte[255];
            for (int i = 0; i < order.Length; ++i)
            {
                int j = random.Next(i + 1);
                order[i] = order[j];
                order[j] = (byte)(i + 1);
            }
            foreach (byte id in order)
                free.Enqueue(id);
        }

        // Zero is never a valid ID or generation. The least recently used number goes out first.
        public (byte id, byte generation) Take()
        {
            byte id = free.Dequeue();
            if (++generations[id] == 0)
                ++generations[id];
            return (id, generations[id]);
        }

        public void Return(byte id) => free.Enqueue(id);
    }
}
