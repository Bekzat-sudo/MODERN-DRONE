using System;
using ModernDrone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace ModernDrone.Tests
{
    /// <summary>The OSD layout: three profiles of elements placed on the 30 x 16 character grid, as in Betaflight.</summary>
    public class OsdLayoutTests
    {
        static int ItemCount => Enum.GetValues(typeof(OsdItem)).Length;

        [Test]
        public void Profiles_HoldEveryElement_AndStayInsideTheGrid()
        {
            var osd = new OsdSettings();
            osd.EnsureProfiles();

            Assert.AreEqual(3, osd.ProfileCount, "strike, recon and racing");
            for (int i = 0; i < osd.ProfileCount; i++)
            {
                osd.SelectProfile(i);
                Assert.AreEqual(ItemCount, osd.Active.Count, $"profile {i} lists every element once");
                foreach (var e in osd.Active)
                {
                    Assert.That(e.col, Is.InRange(0, OsdSettings.Cols - 1));
                    Assert.That(e.row, Is.InRange(0, OsdSettings.Rows - 1));
                    Assert.That(e.size, Is.InRange(1, 2));
                }
            }
        }

        [Test]
        public void SavedSlotLayout_BecomesCells()
        {
            // A file written before the grid: positions are slots, with two elements sharing the top-left one.
            var osd = new OsdSettings
            {
                entries =
                {
                    new OsdEntry(OsdItem.FlightMode, OsdSlot.TopLeft),
                    new OsdEntry(OsdItem.Link, OsdSlot.TopLeft),
                    new OsdEntry(OsdItem.Throttle, OsdSlot.MiddleRight),
                    new OsdEntry(OsdItem.Voltage, OsdSlot.Off),
                }
            };
            // The slot constructor already fills in the cell, so clear it to look like the old saved shape.
            foreach (var e in osd.entries) { e.col = 0; e.row = 0; }

            osd.MigrateSlots();

            var mode = osd.Entry(OsdItem.FlightMode);
            var link = osd.Entry(OsdItem.Link);
            var voltage = osd.Entry(OsdItem.Voltage);
            Assert.IsTrue(mode.on);
            Assert.AreEqual(OsdSettings.CellOf(OsdSlot.TopLeft), new Vector2Int(mode.col, mode.row));
            Assert.AreEqual(mode.row + 1, link.row, "elements that shared a slot are stacked, as they were drawn");
            Assert.IsFalse(voltage.on, "an element that was off stays off");
        }

        [Test]
        public void Preset_ReplacesTheLayoutOfTheProfileInUse()
        {
            var osd = new OsdSettings();
            osd.EnsureProfiles();
            osd.SelectProfile(0);
            osd.Apply(OsdSettings.Full());
            osd.SelectProfile(1);
            osd.Apply(OsdSettings.Minimal());

            Assert.AreEqual(ItemCount, osd.Active.Count);
            Assert.IsTrue(osd.IsOn(OsdItem.FlightMode));
            Assert.IsFalse(osd.IsOn(OsdItem.Current), "the minimal layout shows only the few elements a strike needs");

            osd.SelectProfile(0);
            Assert.IsTrue(osd.IsOn(OsdItem.Current), "the other profile keeps its own layout");
        }

        [Test]
        public void Move_ClampsToTheGrid()
        {
            var osd = new OsdSettings();
            osd.Move(OsdItem.Timer, 99, -4);
            var e = osd.Entry(OsdItem.Timer);
            Assert.AreEqual(OsdSettings.Cols - 1, e.col);
            Assert.AreEqual(0, e.row);
        }

        [Test]
        public void Json_RoundTripKeepsProfilesAndPlacement()
        {
            var osd = new OsdSettings();
            osd.EnsureProfiles();
            osd.SelectProfile(2);
            osd.Move(OsdItem.Speed, 7, 11);
            osd.Entry(OsdItem.Speed).color = 3;
            osd.Entry(OsdItem.Speed).size = 2;

            var back = JsonUtility.FromJson<OsdSettings>(JsonUtility.ToJson(osd));

            Assert.AreEqual(2, back.profile);
            var e = back.Entry(OsdItem.Speed);
            Assert.AreEqual(7, e.col);
            Assert.AreEqual(11, e.row);
            Assert.AreEqual(3, e.color);
            Assert.AreEqual(2, e.size);
        }

        [Test]
        public void Palette_NamesEveryColour()
        {
            Assert.AreEqual(OsdPalette.Colors.Length, OsdPalette.Names.Length);
            Assert.AreEqual(OsdPalette.Colors[0], OsdPalette.Get(-5), "index is clamped, never out of range");
        }
    }
}
