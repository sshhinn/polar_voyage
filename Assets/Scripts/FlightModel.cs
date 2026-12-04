using System;

namespace PolarRun
{
    public enum FlightPhase { Ready, Flying, Paused, Complete }
    public enum GateResult { Ahead, Cleared, Missed }

    public sealed class FlightModel
    {
        public const int RequiredGates = 6;
        public const float TimeLimit = 45f;
        public const float LaneWidth = 3.2f;
        public const float FinishDistance = 496f;
        private const float CruiseSpeed = 15f;
        private const float GateTolerance = 1.37f;

        private static readonly int[] GateLanes = { 0, -1, 1, 0, 1, -1, 0, 1 };
        private readonly GateResult[] results = new GateResult[GateLanes.Length];

        public FlightPhase Phase { get; private set; }
        public float Position { get; private set; }
        public float Side { get; private set; }
        public float Speed { get; private set; }
        public float TimeLeft { get; private set; } = TimeLimit;
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public int Lane { get; private set; }
        public int GatesCleared { get; private set; }
        public int NextGate { get; private set; }
        public bool Delivered => Phase == FlightPhase.Complete && Position >= FinishDistance && GatesCleared >= RequiredGates;

        public static int GateCount => GateLanes.Length;
        public static float GateZ(int index) => 44f + 57f * index;
        public static float GateX(int index) => GateLanes[index] * LaneWidth;
        public GateResult Result(int index) => results[index];

        public void Start()
        {
            Array.Clear(results, 0, results.Length);
            Phase = FlightPhase.Flying;
            Position = Side = Speed = Pitch = Roll = 0f;
            Lane = GatesCleared = NextGate = 0;
            TimeLeft = TimeLimit;
        }

        public void SetPaused(bool paused)
        {
            if (Phase == FlightPhase.Flying && paused)
            {
                Phase = FlightPhase.Paused;
                Pitch = Roll = 0f;
            }
            else if (Phase == FlightPhase.Paused && !paused)
            {
                Phase = FlightPhase.Flying;
            }
        }

        public void ChangeLane(int direction)
        {
            if (Phase == FlightPhase.Flying)
                Lane = Math.Max(-1, Math.Min(1, Lane + Math.Sign(direction)));
        }

        public void Tick(float deltaTime, int throttle)
        {
            if (Phase != FlightPhase.Flying || deltaTime <= 0f)
                return;

            float dt = Math.Min(deltaTime, TimeLeft);
            float previousPosition = Position;
            float previousSide = Side;
            float previousSpeed = Speed;
            float targetSpeed = CruiseSpeed + (throttle > 0 ? 8f : throttle < 0 ? -5f : 0f);
            Speed = MoveTowards(Speed, targetSpeed, (targetSpeed < Speed ? 11f : 8f) * dt);
            Side = MoveTowards(Side, Lane * LaneWidth, 6.5f * dt);
            Position = Math.Min(FinishDistance, Position + Speed * dt);
            TimeLeft = Math.Max(0f, TimeLeft - dt);

            while (NextGate < GateCount && GateZ(NextGate) <= Position)
            {
                float fraction = (GateZ(NextGate) - previousPosition) / (Position - previousPosition);
                float crossingSide = previousSide + (Side - previousSide) * fraction;
                bool cleared = Math.Abs(crossingSide - GateX(NextGate)) <= GateTolerance;
                results[NextGate++] = cleared ? GateResult.Cleared : GateResult.Missed;
                if (cleared)
                    GatesCleared++;
            }

            float acceleration = (Speed - previousSpeed) / dt;
            float sideSpeed = (Side - previousSide) / dt;
            Pitch = MoveTowards(Pitch, Math.Max(-9f, Math.Min(9f, -acceleration)), 40f * dt);
            Roll = MoveTowards(Roll, Math.Max(-12f, Math.Min(12f, -sideSpeed * 1.8f)), 48f * dt);

            if (Position >= FinishDistance || TimeLeft <= 0f)
            {
                Phase = FlightPhase.Complete;
                Pitch = Roll = 0f;
            }
        }

        private static float MoveTowards(float value, float target, float maxDelta)
        {
            return value + Math.Sign(target - value) * Math.Min(Math.Abs(target - value), maxDelta);
        }
    }
}
