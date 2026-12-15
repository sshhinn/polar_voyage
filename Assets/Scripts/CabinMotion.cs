using System;

namespace PolarRun
{
    // One motion cue drives the visual cabin and the FutuRift output.
    public sealed class CabinMotion
    {
        public const float MaxPitch = 10f;
        public const float MaxRoll = 10f;
        public const float PitchSlew = 40f;
        public const float RollSlew = 34f;
        private const float ContactDuration = 0.62f;
        private float contactTime = ContactDuration;
        private float strength;
        private float contactSide;

        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public float Shake { get; private set; }
        public bool Settling => contactTime < ContactDuration || Math.Abs(Pitch) + Math.Abs(Roll) > 0.01f;

        public void Impact(float intensity, float side)
        {
            strength = Clamp(intensity, 0f, 1f);
            contactSide = Clamp(side, -1f, 1f);
            contactTime = 0f;
        }

        public void CancelImpact() => contactTime = ContactDuration;

        internal void Reset()
        {
            CancelImpact();
            Pitch = Roll = Shake = 0f;
        }

        public void Tick(float dt, bool flying, float elapsed, float speed, float acceleration,
            float lateralSpeed, bool throttle, bool rough)
        {
            dt = Clamp(dt, 0f, 0.05f);
            contactTime = Math.Min(ContactDuration, contactTime + dt);
            float contact = contactTime / ContactDuration;
            float kick = strength * (1f - contact) * (float)Math.Sin(contact * 2f * Math.PI);
            float power = flying ? Clamp(speed / FlightModel.MaxSpeed, 0f, 1f) : 0f;
            float sway = (float)Math.Sin(elapsed * 6.4f);
            float roughness = rough ? 1.8f : 0.5f;
            float pitch = flying ? Clamp(acceleration * 0.65f, -6.4f, 5.4f) + (throttle ? 3.4f : 0f) : 0f;
            float roll = flying ? -lateralSpeed * 1.22f : 0f;
            Pitch = MoveToward(Pitch, Clamp(pitch + power * sway * roughness * 0.5f + 12f * kick, -MaxPitch, MaxPitch), dt * PitchSlew);
            Roll = MoveToward(Roll, Clamp(roll + power * sway * roughness - 6.5f * kick * contactSide, -MaxRoll, MaxRoll), dt * RollSlew);
            Shake = power * sway * (rough ? 0.013f : 0.004f) + 0.035f * kick;
        }

        private static float MoveToward(float value, float target, float delta) =>
            value + Math.Sign(target - value) * Math.Min(Math.Abs(target - value), delta);

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
