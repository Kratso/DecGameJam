using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// All that a pigeon learns about one mark: whose it is, where to draw it and how long it lasts.
    /// It never names the pedestrian, so a hidden one cannot be followed.
    /// </summary>
    internal struct PublicMark
    {
        public const int Bytes = 6;

        public byte Slot;
        public Vector3 Point;
        /// <summary>Host ticks until a last-seen spot disappears. Zero while somebody still sees the target.</summary>
        public byte Left;
        public bool Live => Left == 0;

        public PublicMark(RoundMarks.Marker marker, long now)
        {
            Slot = marker.Slot;
            Point = marker.Point;
            Left = marker.Live ? (byte)0 : (byte)Math.Clamp(marker.Expires - now, 1, RoundMarks.MemoryTicks);
        }

        public void Write(FastBufferWriter writer)
        {
            writer.WriteValueSafe(Slot);
            writer.WriteValueSafe(PublicBody.Pack(Point.x));
            writer.WriteValueSafe(PublicBody.Pack(Point.z));
            writer.WriteValueSafe(Left);
        }

        /// <summary>Checks the whole list before anything is shown.</summary>
        public static bool TryRead(FastBufferReader reader, out PublicMark[] marks)
        {
            marks = null;
            if (reader.Position >= reader.Length)
                return false;
            reader.ReadValueSafe(out byte count);
            if (count >= PlazaSession.Capacity || reader.Length - reader.Position != count * Bytes)
                return false;
            var list = new PublicMark[count];
            for (int i = 0; i < count; ++i)
            {
                reader.ReadValueSafe(out byte slot);
                reader.ReadValueSafe(out short x);
                reader.ReadValueSafe(out short z);
                reader.ReadValueSafe(out byte left);
                // The host lists each bird once, in order.
                if (slot >= PlazaSession.Capacity - 1 || left > RoundMarks.MemoryTicks || i > 0 && slot <= list[i - 1].Slot)
                    return false;
                list[i] = new PublicMark { Slot = slot, Point = PublicBody.Unpack(x, z), Left = left };
            }
            marks = list;
            return true;
        }

        /// <summary>
        /// The visit in the middle of the view, or zero. Only positions count, so players and neighbours are
        /// equally easy to select. A body under the pointer beats one beside it, and then the closer one wins.
        /// </summary>
        public static ushort Pick(Ray view, IEnumerable<(PublicBody body, Transform transform)> street,
            Func<Vector3, bool> visible)
        {
            const float Low = .25f, High = 1.5f, Radius = .3f;
            const float Slack = 1.5f * Mathf.Deg2Rad;
            ushort best = 0;
            float nearestMiss = Slack, nearest = float.PositiveInfinity;
            foreach (var (body, actor) in street)
            {
                if (!actor || !actor.gameObject.activeInHierarchy) continue;
                var feet = actor.position;
                // The closest point of the upright body to the line of sight.
                var from = feet + Vector3.up * Low - view.origin;
                var side = Vector3.ProjectOnPlane(from, view.direction);
                var up = Vector3.ProjectOnPlane(Vector3.up, view.direction);
                float height = up.sqrMagnitude < .0001f ? 0 :
                    Mathf.Clamp(-Vector3.Dot(side, up) / up.sqrMagnitude, 0, High - Low);
                float depth = Vector3.Dot(from + Vector3.up * height, view.direction);
                if (depth <= 0) continue;
                float miss = Mathf.Max(0, Mathf.Atan2((side + up * height).magnitude - Radius, depth));
                if (miss > nearestMiss || miss == nearestMiss && depth >= nearest || !visible(feet)) continue;
                best = (ushort)(body.Id | body.Generation << 8);
                nearestMiss = miss;
                nearest = depth;
            }
            return best;
        }
    }
}
