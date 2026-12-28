using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.Tests
{
    public sealed class MarkTests
    {
        const ushort Id = 51;
        const ulong A = 10, B = 27, Human = 35, Other = 42;
        static readonly ulong[] Roster = { A, B, Human, Other };
        static readonly Vector3 Left = new(-5, 6, 0), Right = new(5, 6, 0);

        MatchRound game;
        RoundMarks marks;
        Dictionary<ulong, Vector3> eyes;
        List<RoundMarks.Marker> output;
        HashSet<Vector3> blocked;
        DiveBody player, neighbour;

        static DiveBody Body(byte id, float x, ulong? player = null, byte generation = 1) =>
            new(id, generation, player, Vector3.zero, new Vector3(x, 0, 1));

        [SetUp]
        public void SetUp()
        {
            eyes = new Dictionary<ulong, Vector3> { [A] = Left, [B] = Right };
            blocked = new HashSet<Vector3>();
            output = new List<RoundMarks.Marker>();
            player = Body(1, 1, Human);
            neighbour = Body(2, 2);
            game = new MatchRound(Id, 0, Roster, 2, null);
            marks = new RoundMarks(game, Roster, (eye, _) => !blocked.Contains(eye));
            foreach (ulong seat in Roster) game.Loaded(Id, seat, 0);
            game.Step(Id, game.Starts);
        }

        void Observe(params DiveBody[] bodies) =>
            Assert.IsTrue(marks.Observe(Id, game.Now, eyes, bodies));

        void Advance(long ticks, params DiveBody[] bodies)
        {
            game.Step(Id, game.Now + ticks);
            Observe(bodies);
        }

        bool Select(ulong owner, ushort sequence, DiveBody body) =>
            marks.Select(Id, owner, sequence, game.Now, body.Visit);

        List<RoundMarks.Marker> View(ulong viewer)
        {
            marks.ForViewer(viewer, output);
            return output;
        }

        [Test]
        public void SelectWithOwnEyesFollowWithEitherAndReplaceOnlyOnSuccess()
        {
            blocked.Add(Left);
            Observe(player, neighbour);
            Assert.IsFalse(Select(A, 1, player));
            Assert.IsTrue(Select(B, 1, player));
            Assert.AreEqual(player.To, View(A).Single().Point);
            Assert.IsFalse(Select(A, 2, neighbour));
            Assert.IsTrue(Select(B, 2, neighbour));
            Assert.AreEqual(neighbour.To, View(A).Single().Point);

            blocked.Clear();
            blocked.Add(Right);
            var moved = Body(2, 3);
            Advance(1, player, moved);
            Assert.IsFalse(Select(A, 2, player), "replay of blocked selection");
            Assert.IsTrue(Select(A, 3, moved));
            Assert.IsFalse(Select(B, 3, player));
            Assert.AreEqual(2, View(B).Count);
            CollectionAssert.AreEqual(new byte[] { 0, 1 }, output.Select(m => m.Slot));
            Assert.IsTrue(output.All(m => m.Point == moved.To && m.Live));
            Assert.IsTrue(Select(A, 4, player));
            Assert.AreEqual(player.To, View(B)[0].Point);
            Assert.AreEqual(moved.To, output[1].Point);
        }

        [TestCase(89, true)]
        [TestCase(90, false)]
        [TestCase(91, false)]
        public void TheFirstHiddenTickStartsAnExclusiveThreeSecondWindow(int age, bool resumes)
        {
            Observe(player);
            Assert.IsTrue(Select(A, 1, player));
            blocked.Add(Left);
            var last = Body(1, 2, Human);
            Advance(1, last);
            Assert.IsTrue(View(B).Single().Live);
            blocked.Add(Right);
            long lost = game.Now + 1;
            for (int i = 0; i < age; ++i)
            {
                Advance(1, Body(1, 50 + i, Human));
                foreach (ulong viewer in new[] { A, B })
                {
                    if (i >= 90)
                    {
                        Assert.IsEmpty(View(viewer));
                        continue;
                    }
                    var marker = View(viewer).Single();
                    Assert.AreEqual(last.To, marker.Point);
                    Assert.IsFalse(marker.Live);
                    Assert.AreEqual(lost + 90, marker.Expires);
                }
            }

            blocked.Remove(Right);
            var returned = Body(1, 30, Human);
            Advance(1, returned);
            Assert.AreEqual(lost + age, game.Now);
            Assert.AreEqual(resumes ? 1 : 0, View(A).Count);
            if (!resumes)
            {
                Assert.IsFalse(Select(A, 2, returned));
                Assert.IsTrue(Select(B, 1, returned));
            }
            Assert.IsTrue(View(A).Single().Live);
            Assert.AreEqual(returned.To, output[0].Point);
            blocked.Add(Right);
            Advance(1, player);
            Assert.AreEqual(game.Now + 90, View(B).Single().Expires);
            Assert.AreEqual(returned.To, output[0].Point);
        }

        [Test]
        public void HiddenVisitsCannotSurviveDepartureOrIdReuse()
        {
            Observe(player, neighbour);
            Assert.IsTrue(Select(A, 1, player));
            Assert.IsTrue(Select(B, 1, neighbour));
            blocked.UnionWith(eyes.Values);
            Advance(1, player, neighbour);
            Assert.AreEqual(2, View(B).Count);
            var next = Body(1, 8, null, 2);
            Advance(1, next); // same low byte, different generation. The other visit left.
            Assert.IsEmpty(View(B));
            blocked.Clear();
            Advance(1, next);
            Assert.IsEmpty(View(A));
            Assert.IsFalse(Select(A, 2, player));
            Assert.IsTrue(Select(A, 3, next));
            Advance(1);
            Assert.IsEmpty(View(A));
            Advance(1, next);
            Assert.IsEmpty(View(A));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OneCasualtyClearsBothSuspicionsAndARoofLockAllowsMarking(bool innocent)
        {
            var target = innocent ? neighbour : player;
            var survivor = innocent ? player : neighbour;
            Observe(player, neighbour);
            Assert.IsTrue(Select(A, 1, target));
            Assert.IsTrue(Select(B, 1, target));
            var first = new Dive(Id, A, 1);
            var second = new Dive(Id, B, 1);
            Assert.AreEqual(Rejection.None, game.Release(second));
            Assert.AreEqual(Rejection.None, game.Release(first));
            var kind = innocent ? Contact.Neighbour : Contact.Human;
            ulong victim = innocent ? target.Visit : Human;
            blocked.UnionWith(eyes.Values);
            game.Step(Id, game.Now + 1, new[]
            {
                new Impact(second, kind, victim), new Impact(first, kind, victim)
            });
            Observe(player, neighbour); // still present in movement, already dead in the round
            Assert.IsEmpty(View(A));
            Assert.AreEqual(kind, game.ForOwner(A).LastContact);
            Assert.AreEqual(Contact.Miss, game.ForOwner(B).LastContact);
            Assert.AreEqual(innocent ? 1 : 0, game.Mistakes);
            Assert.AreEqual(innocent ? 2 : 1, game.Survivors);

            blocked.Clear();
            Advance(1, player, neighbour);
            Assert.IsFalse(Select(A, 2, target));
            Assert.IsTrue(Select(A, 3, survivor));
            Assert.AreEqual(survivor.To, View(B).Single().Point);
            Assert.IsTrue(game.CanMove(B));
            Assert.AreEqual(!innocent, game.CanMove(A));
            if (innocent)
            {
                Assert.IsFalse(game.TakeOff(Id, A));
                Assert.AreEqual(Rejection.Recovering, game.Release(new Dive(Id, A, 2)));
            }
        }

        [Test]
        public void OnlyCurrentFiniteHostSamplesCanBeSelected()
        {
            var bodies = new[] { player, Body(0, 1), Body(2, 2, null, 0), Body(3, float.NaN), Body(4, 4, A) };
            eyes[B] = new Vector3(float.PositiveInfinity, 0, 0);
            Assert.IsFalse(Select(A, 1, player));
            Assert.IsFalse(marks.Observe(0, game.Now, eyes, bodies));
            Assert.IsFalse(marks.Observe(Id, game.Now + 1, eyes, bodies));
            Observe(bodies);
            ushort sequence = 0;
            foreach (var invalid in bodies.Skip(1))
                Assert.IsFalse(Select(A, ++sequence, invalid));
            Assert.IsFalse(Select(B, 1, player));
            eyes[B] = Right;
            bodies[0] = neighbour;
            Assert.IsFalse(marks.Observe(Id, game.Now, eyes, bodies));
            Assert.IsFalse(Select(B, 2, player));
            Assert.IsTrue(Select(A, 1000, player));
            Assert.AreEqual(player.To, View(A).Single().Point);
            game.Step(Id, game.Now + 1);
            Assert.IsEmpty(View(A), "old sample cannot follow an unobserved tick");
            Assert.IsFalse(Select(A, 1001, player));
            Advance(90, player);
            Assert.IsEmpty(View(A), "a sample gap cannot extend the window");
        }

        [Test]
        public void OnlyBirdsReceivePositionAndExpiryAndAnOldMenuPressCannotReplay()
        {
            Observe(player);
            Assert.IsFalse(Select(Human, 1, player));
            Assert.IsFalse(Select(999, 1, player));
            Assert.IsFalse(marks.Select(Id - 1, A, 1, game.Now, player.Visit));
            Assert.IsFalse(marks.Select(Id, A, 1, game.Now - 1, player.Visit));
            Assert.IsFalse(marks.Select(Id, A, 1, game.Now + 7, player.Visit));
            Assert.IsTrue(Select(A, 1, player));
            Assert.IsNotEmpty(View(A));
            Assert.IsEmpty(View(Human));
            Assert.IsNotEmpty(View(B));
            Assert.IsEmpty(View(999));
            CollectionAssert.AreEquivalent(new[] { "Slot", "Point", "Expires" },
                typeof(RoundMarks.Marker).GetFields().Select(f => f.Name));
            game.SetMenu(Id, A, true);
            Assert.IsFalse(Select(A, 2, player));
            game.SetMenu(Id, A, false);
            Assert.IsFalse(Select(A, 2, player));
            Advance(20, player);
            Assert.IsFalse(marks.Select(Id, A, 3, game.Now - 16, player.Visit));
            Assert.IsTrue(marks.Select(Id, A, 4, game.Now - 15, player.Visit));
            Assert.IsFalse(Select(A, 3, player));
            game.Abort(Stop.Departure);
            Assert.IsEmpty(View(B));
            Assert.IsFalse(Select(B, 1, player));
        }

        [Test]
        public void ElevenBirdsHaveIndependentSlotsAndNoMarkerSurvivesResults()
        {
            var roster = Enumerable.Range(0, 12).Select(i => (ulong)i).ToArray();
            game = new MatchRound(Id, 0, roster, 11, null);
            marks = new RoundMarks(game, roster, (_, _) => true);
            foreach (var id in roster)
            {
                eyes[id] = new Vector3(id, 3, 0);
                game.Loaded(Id, id, 0);
            }
            var people = Enumerable.Range(1, 11).Select(i => Body((byte)i, i)).ToArray();
            Assert.IsFalse(marks.Observe(Id, 0, eyes, people));
            game.Step(Id, game.Starts);
            Observe(people);
            for (int i = 0; i < people.Length; ++i)
                Assert.IsTrue(Select((ulong)i, 1, people[i]));
            foreach (ulong bird in roster.Take(11))
                CollectionAssert.AreEqual(people.Select(body => body.To), View(bird).Select(m => m.Point));
            Assert.IsEmpty(View(11));
            game.Step(Id, game.Deadline);
            Assert.IsEmpty(View(0));
            Assert.IsFalse(Select(0, 2, player));
        }
    }
}
