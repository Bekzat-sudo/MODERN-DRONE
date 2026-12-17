using ModernDrone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace ModernDrone.Tests
{
    public class ControlSettingsTests
    {
        [Test]
        public void GamepadLabels_AreShortPadNames()
        {
            Assert.AreEqual("RB", ModernDrone.Drone.ControlInput.GamepadLabel("<Gamepad>/rightShoulder", null));
            Assert.AreEqual("LB", ModernDrone.Drone.ControlInput.GamepadLabel("<Gamepad>/leftShoulder", null));
            Assert.AreEqual("Menu", ModernDrone.Drone.ControlInput.GamepadLabel("<Gamepad>/startButton", null));
            Assert.AreEqual("A", ModernDrone.Drone.ControlInput.GamepadLabel("<Gamepad>/buttonSouth", null));
            Assert.IsNull(ModernDrone.Drone.ControlInput.GamepadLabel("<Keyboard>/space", null));
        }

        [Test]
        public void Bipolar_UsesSeparateScaleEachSideOfCentre()
        {
            // Typical RC axis reported 0..1 with an off-centre neutral.
            var a = new AxisCalibration("stick/x") { min = 0f, center = 0.4f, max = 1f };
            Assert.AreEqual(0f, a.NormalizeBipolar(0.4f), 1e-5f);
            Assert.AreEqual(1f, a.NormalizeBipolar(1f), 1e-5f);
            Assert.AreEqual(-1f, a.NormalizeBipolar(0f), 1e-5f);
            Assert.AreEqual(0.5f, a.NormalizeBipolar(0.7f), 1e-5f);
            Assert.AreEqual(-0.5f, a.NormalizeBipolar(0.2f), 1e-5f);
        }

        [Test]
        public void Bipolar_InvertFlipsSign_AndClampsOutOfRange()
        {
            var a = new AxisCalibration("y") { min = -1f, center = 0f, max = 1f, invert = true };
            Assert.AreEqual(-1f, a.NormalizeBipolar(2f), 1e-5f);
            Assert.AreEqual(0.5f, a.NormalizeBipolar(-0.5f), 1e-5f);
        }

        [Test]
        public void Unipolar_MapsRangeToZeroOne_WithInvert()
        {
            var t = new AxisCalibration("z") { min = -0.9f, max = 0.9f };
            Assert.AreEqual(0f, t.NormalizeUnipolar(-0.9f), 1e-5f);
            Assert.AreEqual(1f, t.NormalizeUnipolar(0.9f), 1e-5f);
            t.invert = true;
            Assert.AreEqual(1f, t.NormalizeUnipolar(-0.9f), 1e-5f);
        }

        [Test]
        public void Json_RoundTripKeepsCalibrationAndBindings()
        {
            var s = new ControlSettings { device = ControlDevice.Gamepad, gpThrottleMode = GamepadThrottleMode.Trigger };
            s.jsRoll.center = 0.37f;
            s.Binding(PilotAction.Arm).gamepad = "<Gamepad>/buttonNorth";

            var back = JsonUtility.FromJson<ControlSettings>(JsonUtility.ToJson(s));
            Assert.AreEqual(ControlDevice.Gamepad, back.device);
            Assert.AreEqual(GamepadThrottleMode.Trigger, back.gpThrottleMode);
            Assert.AreEqual(0.37f, back.jsRoll.center, 1e-5f);
            Assert.AreEqual("<Gamepad>/buttonNorth", back.Binding(PilotAction.Arm).gamepad);
        }

        [Test]
        public void MissingBinding_FallsBackToDefault()
        {
            var s = new ControlSettings { bindings = new ActionBinding[0] };
            Assert.AreEqual("<Keyboard>/space", s.Binding(PilotAction.Arm).keyboard);
            Assert.AreEqual(1, s.bindings.Length, "fallback is stored so edits persist");
        }

        [Test]
        public void DefaultBindings_CoverEveryAction()
        {
            var defaults = ControlSettings.DefaultBindings();
            foreach (PilotAction a in System.Enum.GetValues(typeof(PilotAction)))
                Assert.IsTrue(System.Array.Exists(defaults, b => b.action == a), $"no default for {a}");
        }
    
        // ---- mouse as a virtual stick

        [Test]
        public void MouseStick_WithoutReturn_HoldsWhereThePilotLeavesIt()
        {
            var stick = VirtualStick.Step(Vector2.zero, new Vector2(250f, 0f), 0.002f, 0f, 1f / 60f);
            Assert.AreEqual(0.5f, stick.x, 1e-4f);
            // No movement for a whole second: the stick stays out.
            for (int i = 0; i < 60; i++) stick = VirtualStick.Step(stick, Vector2.zero, 0.002f, 0f, 1f / 60f);
            Assert.AreEqual(0.5f, stick.x, 1e-4f);
        }

        [Test]
        public void MouseStick_ReturnDoesNotEatTheFrameItArrivesIn()
        {
            // The return is spent on where the stick already was, so a swipe from centre lands in full.
            var stick = VirtualStick.Step(Vector2.zero, new Vector2(250f, 0f), 0.002f, 2.5f, 1f / 60f);
            Assert.AreEqual(0.5f, stick.x, 1e-4f);
        }

        [Test]
        public void MouseStick_ReturnPullsAStillMouseBackToCentre()
        {
            var stick = new Vector2(0.5f, 0f);
            for (int i = 0; i < 13; i++) stick = VirtualStick.Step(stick, Vector2.zero, 0.002f, 2.5f, 1f / 60f);
            Assert.AreEqual(0f, stick.x, 1e-4f);
        }

        [Test]
        public void MouseStick_NeverLeavesTheCircle()
        {
            var stick = VirtualStick.Step(Vector2.zero, new Vector2(5000f, 5000f), 0.002f, 0f, 1f / 60f);
            Assert.LessOrEqual(stick.magnitude, 1f + 1e-4f);
        }

        [Test]
        public void MouseStick_SpeedToHold_ShowsWhyTheOldReturnWasUnusable()
        {
            // The shipped 2.5 per second asked for 625 px/s without pause just to hold half deflection.
            Assert.AreEqual(625f, VirtualStick.SpeedToHold(0.5f, 0.002f, 2.5f), 1e-3f);
            Assert.AreEqual(0f, VirtualStick.SpeedToHold(0.5f, 0.002f, 0f), 1e-3f);
        }

        [Test]
        public void Settings_DefaultToAStickThatHoldsItsPosition()
        {
            Assert.AreEqual(0f, new ControlSettings().mouseReturn, 1e-6f);
        }
}
}
