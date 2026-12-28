using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator FittedMarketLeavesBothExitsOfEveryLineAndAllRacksReachable()
        {
            var layout = game.Session.Layout;
            var traffic = layout.GetComponent<PlazaCrowd>();
            Assert.IsTrue(traffic.Running);
            var path = new List<Vector3>();
            var crossing = new Vector3(2f, 0, -1.2f);
            void Reach(Vector3 p) => Assert.IsTrue(traffic.Paths.Route(crossing, p, path), p.ToString());
            foreach (var line in traffic.Lines)
            {
                Reach(line.Entrance);
                Reach(line.Exit(-1));
                Reach(line.Exit(1));
            }

            var rows = layout.GetComponentsInChildren<MarketAwning>().OrderBy(a => a.Stall).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(0, 6), rows.Select(a => a.Stall));
            foreach (var row in rows)
            {
                int i = row.Stall;
                Assert.That(row.transform.position.x, Is.EqualTo((i % 3 - 1) * 26.6f).Within(.01f));
                Assert.That(row.transform.position.z, Is.EqualTo(i < 3 ? 13.5f : -13.5f).Within(.01f));
                var rack = row.GetComponentsInChildren<Transform>().SingleOrDefault(t => t.name == "ClothesRack");
                Assert.AreEqual(i == 0 || i == 2 || i == 4, rack != null);
                if (rack) Reach(rack.Find("Approach").position);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FittedMarketKeepsTheHandAndSeatContacts()
        {
            var map = game.Session.Layout;
            var art = MarketHandProps.In(map.gameObject.scene);
            foreach (string key in new[] { "FoldedPaper", "OpenPaper", "StampedLetter", "Crumb" })
                Assert.IsNotNull(art.Model(key), key);
            var lines = map.GetComponent<PlazaCrowd>().Lines;
            Vector3 Front(Errand kind) => lines.Single(l => l.Kind == kind).Slot(0);
            void Check(Transform marker, string name, Vector3 position)
            {
                var socket = marker.parent.Find(name);
                Assert.IsNotNull(socket, name);
                Assert.Less(Vector3.Distance(socket.position, position), .001f, name);
            }

            Check(map.Newsstand, "Paper contact",
                Front(Errand.Paper) + map.Newsstand.rotation * new Vector3(-.13f, 1.08f, .766f));
            Check(map.Mailbox, "Mail slot",
                Front(Errand.Post) + map.Mailbox.rotation * new Vector3(.02f, 1.475f, .83f));
            Check(map.Bench, "Seated feet", lines.Single(l => l.Kind == Errand.Bench).Seat);
            var camera = market.GetRootGameObjects().Single(o => o.CompareTag("MainCamera"));
            Assert.IsTrue(camera.GetComponent<MarketFinish>().enabled);
            yield return null;
        }
    }
}
