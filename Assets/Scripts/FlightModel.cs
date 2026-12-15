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
        public const int GateCount = 8;
        private const float CruiseSpeed = 15f;
        private const float IceSlowdown = 2.2f;
        private const float IceTolerance = 1.2f;

        private readonly GateResult[] results = new GateResult[GateCount];
        private float iceTime;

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
        public int Sector { get; private set; }
        public int NextIce { get; private set; }
        public int IceHits { get; private set; }
        public bool OnIce => iceTime > 0f;
        public FlightRoute Route => FlightRoute.At(Sector);
        public bool LastSector => Sector == FlightRoute.Count - 1;
        public bool ReachedDock => Position >= Route.FinishDistance;
        public bool Delivered => Phase == FlightPhase.Complete && ReachedDock && GatesCleared >= RequiredGates;
        public bool HasNextGate => NextGate < GateCount;
        public float NextDistance => (HasNextGate ? Route.GateZ(NextGate) : Route.FinishDistance) - Position;
        public GateResult Result(int index) => results[index];

        public void Start()
        {
            Reset();
            Phase = FlightPhase.Flying;
        }

        public void Primary()
        {
            switch (Phase)
            {
                case FlightPhase.Paused:
                    SetPaused(false);
                    break;
                case FlightPhase.Complete when Delivered && !LastSector:
                    Sector++;
                    Reset();
                    Phase = FlightPhase.Ready;
                    break;
                case FlightPhase.Complete when Delivered:
                    Sector = 0;
                    Reset();
                    Phase = FlightPhase.Ready;
                    break;
                case FlightPhase.Ready:
                case FlightPhase.Complete:
                    Start();
                    break;
            }
        }

        private void Reset()
        {
            Array.Clear(results, 0, results.Length);
            Position = Side = Speed = Pitch = Roll = iceTime = 0f;
            Lane = GatesCleared = NextGate = NextIce = IceHits = 0;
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
            float remaining = Math.Min(deltaTime, TimeLeft);
            while (Phase == FlightPhase.Flying && remaining > 0f)
            {
                float step = Math.Min(remaining, 0.05f);
                Advance(step, throttle);
                remaining -= step;
            }
        }

        private void Advance(float dt, int throttle)
        {
            float previousPosition = Position;
            float previousSide = Side;
            float previousSpeed = Speed;
            iceTime = Math.Max(0f, iceTime - dt);
            float targetSpeed = OnIce ? 8f : CruiseSpeed + (throttle > 0 ? 8f : throttle < 0 ? -5f : 0f);
            Speed = MoveTowards(Speed, targetSpeed, (targetSpeed < Speed ? 11f : 8f) * dt);
            Side = MoveTowards(Side, Lane * LaneWidth, 6.5f * dt);
            float travel = (previousSpeed + Speed) * 0.5f * dt;
            Position = Math.Min(Route.FinishDistance, Position + travel);
            float usedTime = ReachedDock ? (Route.FinishDistance - previousPosition) / travel * dt : dt;
            TimeLeft = Math.Max(0f, TimeLeft - usedTime);

            while (NextGate < GateCount && Route.GateZ(NextGate) <= Position)
            {
                float fraction = (Route.GateZ(NextGate) - previousPosition) / travel;
                float crossingSide = previousSide + (Side - previousSide) * fraction;
                bool cleared = Math.Abs(crossingSide - Route.GateX(NextGate)) <= Route.GateTolerance;
                results[NextGate++] = cleared ? GateResult.Cleared : GateResult.Missed;
                if (cleared)
                    GatesCleared++;
            }

            while (NextIce < Route.IceCount && Route.GetIce(NextIce).Position <= Position)
            {
                FlightRoute.IcePatch patch = Route.GetIce(NextIce++);
                float fraction = (patch.Position - previousPosition) / travel;
                float crossingSide = previousSide + (Side - previousSide) * fraction;
                if (Math.Abs(crossingSide - patch.Lane * LaneWidth) <= IceTolerance)
                {
                    iceTime = IceSlowdown;
                    IceHits++;
                }
            }

            float acceleration = (Speed - previousSpeed) / dt;
            float sideSpeed = (Side - previousSide) / dt;
            Pitch = MoveTowards(Pitch, Math.Max(-9f, Math.Min(9f, -acceleration)), 40f * dt);
            Roll = MoveTowards(Roll, Math.Max(-12f, Math.Min(12f, -sideSpeed * 1.8f)), 48f * dt);

            if (ReachedDock || TimeLeft <= 0f)
            {
                Phase = FlightPhase.Complete;
                Speed = 0f;
                Pitch = Roll = 0f;
            }
        }

        private static float MoveTowards(float value, float target, float maxDelta)
        {
            return value + Math.Sign(target - value) * Math.Min(Math.Abs(target - value), maxDelta);
        }
    }
}
