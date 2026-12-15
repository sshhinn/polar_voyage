using UnityEngine;
using UnityEngine.XR;

namespace PolarRun
{
    internal sealed class TwoHandYoke
    {
        private float centeredRoll;
        private float centeredDepth;

        public bool Held { get; private set; }
        public bool LeftGrip { get; private set; }
        public bool RightGrip { get; private set; }
        public float Steer { get; private set; }
        public float Throttle { get; private set; }

        public void Update(InputDevice left, InputDevice right, Quaternion seatedYaw)
        {
            LeftGrip = TrackedGrip(left, out Vector3 leftPosition);
            RightGrip = TrackedGrip(right, out Vector3 rightPosition);
            Vector3 across = seatedYaw * (rightPosition - leftPosition);
            if (!LeftGrip || !RightGrip || across.sqrMagnitude < 0.035f)
            {
                Reset();
                return;
            }

            float angle = Mathf.Atan2(-across.y, Mathf.Abs(across.x)) * Mathf.Rad2Deg;
            float depth = (seatedYaw * ((leftPosition + rightPosition) * 0.5f)).z;
            if (!Held)
            {
                centeredRoll = angle;
                centeredDepth = depth;
                Held = true;
            }
            Steer = Mathf.Clamp(Mathf.DeltaAngle(centeredRoll, angle) / 32f, -1f, 1f);
            Throttle = Mathf.Clamp((depth - centeredDepth) / 0.14f, -1f, 1f);
        }

        public void Reset()
        {
            Held = false;
            Steer = Throttle = 0f;
        }

        public static bool Tracked(InputDevice hand) =>
            hand.isValid && (!hand.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked);

        private static bool TrackedGrip(InputDevice hand, out Vector3 position)
        {
            position = Vector3.zero;
            if (!Tracked(hand) || !hand.TryGetFeatureValue(CommonUsages.devicePosition, out position))
                return false;
            return hand.TryGetFeatureValue(CommonUsages.gripButton, out bool held) && held ||
                hand.TryGetFeatureValue(CommonUsages.grip, out float strength) && strength >= 0.65f;
        }

        public static void Pulse(InputDevice hand, float amplitude, float duration)
        {
            if (hand.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                hand.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }
}
