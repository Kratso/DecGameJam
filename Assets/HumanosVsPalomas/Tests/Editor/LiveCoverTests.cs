using System.Linq;
using HumanosVsPalomas.MarketMotion;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    internal sealed class LiveCoverTests
    {
        [Test]
        public void TheOutfitTableMatchesTheSpareMeshesOfTheWholeCast()
        {
            var names = new[] { ("Sail", Outfits.Sail), ("SailCap", Outfits.SailCap), ("Track", Outfits.Track), ("TrackStraw", Outfits.TrackStraw) };
            var cast = Resources.Load<CrowdSettings>("PlazaCrowd").neighbours;
            for (int look = 0; look < cast.Length; ++look)
            {
                var actor = Object.Instantiate(cast[look]);
                try
                {
                    Outfits.Wear(actor, true);
                    var skin = (SkinnedMeshRenderer)actor.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
                    string file = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(skin.sharedMesh));
                    string outfit = file.Substring(file.IndexOf('_') + 1);
                    Assert.AreEqual(names.Single(row => row.Item1 == outfit).Item2, Outfits.Of(cast[look].name, look, true), file);
                }
                finally { Object.DestroyImmediate(actor); }
                Assert.AreNotEqual(Outfits.Of(cast[look].name, look, true), Outfits.Of(cast[look].name, look, false));
            }
            Assert.AreEqual(12, cast.Select((prefab, look) => Outfits.Of(prefab.name, look, false)).Distinct().Count());
        }

        static bool Send(RoundAwnings.Frame frame, long now, int tick, out RoundAwnings.Frame read)
        {
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            MarketRoofs.Write(writer, frame, now);
            Assert.AreEqual(MarketRoofs.Bytes, writer.Length);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            return MarketRoofs.TryRead(reader, 9, tick, out read);
        }

        [Test]
        public void TheAwningPacketMovesTheSwitchToTheStreetClockAndRejectsNonsense()
        {
            Assert.IsTrue(Send(new RoundAwnings.Frame(9, 1, 57, 4, 1, 700), 600, 5000, out var read));
            Assert.AreEqual((9, 1, 57, 4, 1, 5100L),
                ((int)read.Round, (int)read.Version, (int)read.Mask, read.Retract, read.Extend, read.SwitchAt));
            Assert.IsTrue(Send(new RoundAwnings.Frame(9, 2, 43, 4, 1, 700), 760, 5160, out read));
            Assert.AreEqual(5100, read.SwitchAt);
            Assert.IsTrue(Send(new RoundAwnings.Frame(9, 0, 57, -1, -1, 0), 90, 4000, out read));
            Assert.AreEqual((-1, -1), (read.Retract, read.Extend));
            Assert.IsFalse(Send(default, 0, 1, out _), "no awnings in this round");
            Assert.IsFalse(Send(new RoundAwnings.Frame(9, 2, 63, 4, 1, 1), 0, 1, out _));
            Assert.IsFalse(Send(new RoundAwnings.Frame(9, 2, 113, 4, 1, 1), 0, 1, out _));
            Assert.IsFalse(Send(new RoundAwnings.Frame(9, 2, 57, 2, 2, 1), 0, 1, out _));
            Assert.IsFalse(Send(new RoundAwnings.Frame(9, 2, 57, 6, 1, 1), 0, 1, out _));
            Assert.IsFalse(Send(new RoundAwnings.Frame(9, 2, 57, -1, -1, 1), 0, 1, out _));
        }

        [Test]
        public void ABodyOnlyChangesIntoItsOwnSpareWhileANeighbourWearsIt()
        {
            var seats = new ulong[] { 0, 2 };
            var match = new MatchRound(5, 0, seats, 1, null);
            foreach (ulong seat in seats) match.Loaded(5, seat, 0);
            match.Step(5, match.Starts);
            var rules = new RoundDisguises(match, _ => match.Deadline);
            RoundDisguises.Shopper Me() => new(0x010A, 2, 0, (1, 1), 4, false, (2, 2));
            var other = new RoundDisguises.Shopper(0x010B, null, 0, (3, 3));
            var donor = new RoundDisguises.Shopper(0x010C, null, 0, (2, 2));

            Assert.IsTrue(rules.Observe(5, match.Now, new[] { Me(), other }));
            Assert.AreEqual(RoundDisguises.Result.NoMatch, rules.Preview(2, 0x010A, 4), "somebody else's clothes do not fit");
            Assert.AreEqual(RoundDisguises.Result.Ignored, rules.Preview(0, 0x010A, 4));
            match.Step(5, match.Now + 1);
            Assert.IsTrue(rules.Observe(5, match.Now, new[] { Me(), other, donor }));
            Assert.AreEqual(RoundDisguises.Result.Started, rules.Preview(2, 0x010A, 4));
            Assert.AreEqual(RoundDisguises.Result.Ignored, rules.OutcomeFor(2), "asking first changes nothing");
            Assert.AreEqual(RoundDisguises.Result.Started, rules.Begin(5, match.Now, 2, 0x010A, 1, 4));
            Assert.AreEqual(RoundDisguises.Result.Busy, rules.Preview(2, 0x010A, 4));
            for (int i = 0; i < RoundDisguises.Duration; ++i)
            {
                match.Step(5, match.Now + 1);
                Assert.IsTrue(rules.Observe(5, match.Now, new[] { Me(), other, donor }));
            }
            Assert.IsTrue(rules.TryPose(0x010A, out var pose));
            Assert.AreEqual(((byte)2, (byte)2), pose.Clothes);
            Assert.AreEqual(RoundDisguises.Result.Spent, rules.Preview(2, 0x010A, 4));
            Assert.AreEqual(4, rules.UsedBy(2));
        }
    }
}
