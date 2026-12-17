using ModernDrone.UI;
using NUnit.Framework;
using UnityEngine;

namespace ModernDrone.Tests
{
    /// <summary>
    /// The campaign map: the launch point at the bottom, north up the screen, every task where its targets stand.
    /// </summary>
    public class CampaignMapTests
    {
        static readonly Rect Map = new Rect(100f, 50f, 800f, 600f);

        [Test]
        public void LaunchSitsOnTheBottomMarginAndTheFarthestTargetOnTheTopOne()
        {
            var view = new CampaignMapView(Map, 1500f);
            float margin = Map.height * CampaignMapView.MarginShare;

            Assert.AreEqual(Map.center.x, view.Launch.x, 0.01f, "the launch point is on the axis of approach");
            Assert.AreEqual(Map.yMax - margin, view.Launch.y, 0.01f, "and a margin above the bottom edge");
            Assert.AreEqual(Map.y + margin, view.Place(0f, 1500f).y, 0.01f, "the farthest target fits with the same margin");
        }

        [Test]
        public void EastAndNorthShareTheSameScale()
        {
            var view = new CampaignMapView(Map, 1000f);
            var north = view.Place(0f, 200f);
            var east = view.Place(200f, 0f);

            Assert.AreEqual(view.Launch.y - north.y, east.x - view.Launch.x, 0.01f, "200 m is 200 m in both directions");
        }

        [Test]
        public void NorthIsUpAndEastIsRight()
        {
            var view = new CampaignMapView(Map, 1000f);
            var p = view.Place(100f, 300f);

            Assert.Less(p.y, view.Launch.y, "north is towards the top of the screen");
            Assert.Greater(p.x, view.Launch.x, "east is towards the right");
            Assert.AreEqual(view.Place(0f, 400f).y, view.Ring(400f), 0.01f, "a ring is drawn at that distance");
        }

        [Test]
        public void RingsAreRoundNumbers()
        {
            Assert.AreEqual(100f, CampaignMapView.RingStep(330f), "a short sector is read in hundreds of metres");
            Assert.AreEqual(500f, CampaignMapView.RingStep(1464f), "the whole campaign in halves of a kilometre");
            Assert.AreEqual(2000f, CampaignMapView.RingStep(8000f));
        }

        [Test]
        public void PinsOnTheSameGroundArePushedApartButStayNear()
        {
            // Four tasks are fought along the same tree line about 330 m out.
            var raw = new[]
            {
                new Vector2(500f, 300f), new Vector2(505f, 302f), new Vector2(498f, 297f),
                new Vector2(512f, 305f), new Vector2(200f, 500f),
            };
            var spread = CampaignMapPins.Spread(raw, 40f);

            for (int i = 0; i < spread.Length; i++)
            for (int j = i + 1; j < spread.Length; j++)
                Assert.GreaterOrEqual(Vector2.Distance(spread[i], spread[j]), 39.9f, $"pins {i} and {j} can be told apart");

            Assert.AreEqual(raw[4], spread[4], "a task on its own is not moved");
            for (int i = 0; i < 4; i++)
                Assert.Less(Vector2.Distance(raw[i], spread[i]), 60f, $"pin {i} stays near its real place");
        }

        [Test]
        public void NoPinIsPushedOffTheMap()
        {
            // Four tasks crowded against the left edge: parting them must not send one outside.
            var raw = new[]
            {
                new Vector2(Map.x + 5f, Map.y + 5f), new Vector2(Map.x + 7f, Map.y + 6f),
                new Vector2(Map.x + 4f, Map.y + 8f), new Vector2(Map.xMax - 3f, Map.yMax - 4f),
            };
            var held = CampaignMapPins.Clamp(CampaignMapPins.Spread(raw, 90f), Map, 20f);

            foreach (var p in held)
            {
                Assert.GreaterOrEqual(p.x, Map.x + 19.9f);
                Assert.LessOrEqual(p.x, Map.xMax - 19.9f);
                Assert.GreaterOrEqual(p.y, Map.y + 19.9f);
                Assert.LessOrEqual(p.y, Map.yMax - 19.9f);
            }
        }

        [Test]
        public void TwoPinsInExactlyTheSameSpotStillPartCompany()
        {
            var spread = CampaignMapPins.Spread(new[] { new Vector2(10f, 10f), new Vector2(10f, 10f) }, 30f);
            Assert.GreaterOrEqual(Vector2.Distance(spread[0], spread[1]), 29.9f);
        }

        [Test]
        public void TheSticksGoWhereThePilotIsLooking()
        {
            // Screen coordinates: y grows downwards, so a task further north has a smaller y.
            var places = new[]
            {
                new Vector2(400f, 500f),   // 0: near, middle
                new Vector2(600f, 500f),   // 1: near, right
                new Vector2(400f, 200f),   // 2: far, middle
                new Vector2(200f, 500f),   // 3: near, left
            };

            Assert.AreEqual(1, CampaignMapNav.Step(places, 0, Vector2.right));
            Assert.AreEqual(3, CampaignMapNav.Step(places, 0, Vector2.left));
            Assert.AreEqual(2, CampaignMapNav.Step(places, 0, Vector2.down), "'up the screen' is -y");
            Assert.AreEqual(0, CampaignMapNav.Step(places, 2, Vector2.up));
        }

        [Test]
        public void NothingThatWayLeavesTheChoiceAlone()
        {
            var places = new[] { new Vector2(0f, 0f), new Vector2(100f, 0f) };
            Assert.AreEqual(1, CampaignMapNav.Step(places, 1, Vector2.right), "nothing further right");
            Assert.AreEqual(1, CampaignMapNav.Step(places, 1, Vector2.up), "nothing above either");
            Assert.AreEqual(0, CampaignMapNav.Step(places, 1, Vector2.left));
        }

        [Test]
        public void AMissionsRangeAndCentreComeFromItsObjectivesOnly()
        {
            var entry = new MissionMapEntry();
            entry.marks.Add(new MissionMark { east = -40f, north = 327f, label = "Танк №1", objective = true });
            entry.marks.Add(new MissionMark { east = 60f, north = 323f, label = "Танк №2", objective = true });
            entry.marks.Add(new MissionMark { east = 20f, north = 900f, label = "Огневая группа", objective = false });

            Assert.AreEqual(329.4f, entry.Range, 0.5f, "the far edge of the objectives, not of everything on the map");
            Assert.AreEqual(10f, entry.Centre.x, 0.01f);
            Assert.AreEqual(325f, entry.Centre.y, 0.01f);
            Assert.AreEqual(new[] { "Огневая группа" }, entry.Threats, "what covers the targets is listed once");
        }

        [Test]
        public void AMissionWithNoMarksReadsAsEmptyInsteadOfThrowing()
        {
            var entry = new MissionMapEntry();
            Assert.AreEqual(0f, entry.Range);
            Assert.AreEqual(Vector2.zero, entry.Centre);
            Assert.IsEmpty(entry.Threats);
        }

        // ---------------------------------------------------------------- labels

        [Test]
        public void Labels_PushApartOnlyWhatOverlaps()
        {
            var tags = new[]
            {
                new Rect(0f, 100f, 80f, 20f),
                new Rect(40f, 104f, 80f, 20f),   // crosses the first
                new Rect(400f, 100f, 80f, 20f),  // far away, left alone
            };
            var push = CampaignMapLabels.Stack(tags, 20f);
            Assert.AreEqual(0f, push[0]);
            Assert.AreEqual(20f, push[1]);
            Assert.AreEqual(0f, push[2]);
        }

        [Test]
        public void Labels_StackThreeOnTopOfEachOther()
        {
            var tags = new[]
            {
                new Rect(0f, 100f, 80f, 20f),
                new Rect(0f, 101f, 80f, 20f),
                new Rect(0f, 102f, 80f, 20f),
            };
            var push = CampaignMapLabels.Stack(tags, 20f);
            Assert.AreEqual(0f, push[0]);
            Assert.AreEqual(20f, push[1]);
            Assert.AreEqual(40f, push[2]);
            for (int i = 0; i < tags.Length; i++)
                for (int j = i + 1; j < tags.Length; j++)
                {
                    var a = new Rect(tags[i].x, tags[i].y + push[i], tags[i].width, tags[i].height);
                    var b = new Rect(tags[j].x, tags[j].y + push[j], tags[j].width, tags[j].height);
                    Assert.IsFalse(a.Overlaps(b), $"{i} still crosses {j}");
                }
        }

        [Test]
        public void Labels_OrderDoesNotDependOnTheArrayOrder()
        {
            var tags = new[] { new Rect(0f, 110f, 80f, 20f), new Rect(0f, 100f, 80f, 20f) };
            var push = CampaignMapLabels.Stack(tags, 20f);
            Assert.AreEqual(20f, push[0], "the lower label gives way");
            Assert.AreEqual(0f, push[1]);
        }
    }
}
