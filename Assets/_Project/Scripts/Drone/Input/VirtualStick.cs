using UnityEngine;

namespace ModernDrone.Drone
{
    /// <summary>
    /// The virtual pitch/roll stick a mouse drives: movement deflects it, and it may be set to drift back to centre.
    /// Plain C# so the rule can be unit-tested.
    ///
    /// A mouse reports movement, never a held position, so a stick that is pulled to centre every frame can only be
    /// held out by moving the mouse without pause. With the old defaults - 0.002 deflection per pixel against 2.5 per
    /// second of return - half deflection needed 625 px/s forever, which is why the mouse could only flick the drone.
    /// The return now defaults to nothing: the stick holds where the pilot leaves it, as one with the springs taken
    /// out, and the middle button centres it.
    /// </summary>
    public static class VirtualStick
    {
        /// <summary>
        /// The stick after one frame. The return is applied to where the stick already was, before this frame's
        /// movement, so a swipe is never partly eaten by it.
        /// </summary>
        public static Vector2 Step(Vector2 stick, Vector2 pixels, float sensitivity, float returnPerSecond, float deltaTime)
        {
            if (returnPerSecond > 0f && deltaTime > 0f)
                stick = Vector2.MoveTowards(stick, Vector2.zero, returnPerSecond * deltaTime);
            stick += pixels * sensitivity;
            return Vector2.ClampMagnitude(stick, 1f);
        }

        /// <summary>
        /// Mouse speed, in pixels per second, needed to hold the stick at <paramref name="deflection"/> against the
        /// return. Infinite deflection is impossible to hold when the return outruns the hand, so this is what the
        /// settings screen warns about.
        /// </summary>
        public static float SpeedToHold(float deflection, float sensitivity, float returnPerSecond) =>
            sensitivity <= 0f ? float.PositiveInfinity : returnPerSecond * Mathf.Clamp01(deflection) / sensitivity;
    }
}
