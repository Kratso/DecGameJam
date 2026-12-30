using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    public sealed class PublicMarkTests
    {
        static bool Read(byte[] data, out PublicMark[] marks)
        {
            using var reader = new FastBufferReader(data, Allocator.Temp);
            return PublicMark.TryRead(reader, out marks);
        }

        static byte[] Packet(params PublicMark[] marks)
        {
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe((byte)marks.Length);
            foreach (var mark in marks) mark.Write(writer);
            return writer.ToArray();
        }

        static PublicMark At(byte slot, float x, byte left = 0) =>
            new() { Slot = slot, Point = new Vector3(x, 0, -x), Left = left };

        [Test]
        public void ThePacketKeepsEveryMarkAndRejectsBrokenOnes()
        {
            Assert.IsTrue(Read(Packet(), out var marks));
            Assert.IsEmpty(marks);
            var full = new PublicMark[11];
            for (byte i = 0; i < full.Length; ++i) full[i] = At(i, i * 4.5f, (byte)(i * 9));
            var data = Packet(full);
            Assert.AreEqual(1 + 11 * PublicMark.Bytes, data.Length);
            Assert.IsTrue(Read(data, out marks));
            for (int i = 0; i < full.Length; ++i)
            {
                Assert.AreEqual(full[i].Slot, marks[i].Slot);
                Assert.AreEqual(full[i].Left, marks[i].Left);
                Assert.Less(Vector3.Distance(full[i].Point, marks[i].Point), .003f);
                Assert.AreEqual(i == 0, marks[i].Live);
            }
            Assert.IsFalse(Read(data[..^1], out marks));
            Assert.IsNull(marks);
            Assert.IsFalse(Read(Packet(At(11, 1)), out _));
            Assert.IsFalse(Read(Packet(At(1, 1, 91)), out _));
            Assert.IsFalse(Read(Packet(At(1, 1), At(1, 2)), out _));
        }

        [Test]
        public void ExpiryBecomesTheTicksThatAreLeft()
        {
            Assert.IsTrue(new PublicMark(new RoundMarks.Marker(2, Vector3.one, 0), 500).Live);
            Assert.AreEqual(90, new PublicMark(new RoundMarks.Marker(2, Vector3.one, 590), 500).Left);
            Assert.AreEqual(1, new PublicMark(new RoundMarks.Marker(2, Vector3.one, 501), 500).Left);
        }

        [Test]
        public void ThePointerSelectsTheNearestVisibleBodyUnderIt()
        {
            var street = new List<(PublicBody, Transform)>();
            ushort Add(byte id, Vector3 feet)
            {
                var actor = new GameObject("Shopper").transform;
                actor.position = feet;
                street.Add((new PublicBody { Id = id, Generation = 3 }, actor));
                return (ushort)(id | 3 << 8);
            }
            try
            {
                ushort far = Add(1, new Vector3(0, 0, 20)), near = Add(2, new Vector3(.1f, 0, 10)),
                    beside = Add(3, new Vector3(3, 0, 10));
                Add(4, new Vector3(0, 0, -5));
                var level = new Ray(Vector3.up, Vector3.forward);
                Assert.AreEqual(near, PublicMark.Pick(level, street, _ => true));
                Assert.AreEqual(far, PublicMark.Pick(level, street, feet => feet.z > 15), "the near one is covered");
                Assert.Zero(PublicMark.Pick(level, street, _ => false));
                Ray Towards(Vector3 point) => new(level.origin, (point - level.origin).normalized);
                Assert.AreEqual(beside, PublicMark.Pick(Towards(new Vector3(3, 1, 10)), street, _ => true));
                // A little beside the body still counts. Two metres away does not.
                Assert.AreEqual(beside, PublicMark.Pick(Towards(new Vector3(3.45f, 1, 10)), street, _ => true));
                Assert.Zero(PublicMark.Pick(Towards(new Vector3(5, 1, 10)), street, _ => true));
                // Straight down from a hover, and over somebody's head.
                Assert.AreEqual(beside, PublicMark.Pick(new Ray(new Vector3(3, 9, 10), Vector3.down), street, _ => true));
                Assert.Zero(PublicMark.Pick(new Ray(new Vector3(3, 4, 0), Vector3.forward), street, _ => true));
                street[1].Item2.gameObject.SetActive(false);
                Assert.AreEqual(far, PublicMark.Pick(level, street, _ => true));
            }
            finally { foreach (var (_, actor) in street) Object.DestroyImmediate(actor.gameObject); }
        }
    }
}
