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
        public const int MaxHull = 3;
        public const int MaxCharges = 2;
        public const float ShieldDuration = 3f;
        public const float MaxSpeed = 23f;
        public const float BoostSpeed = 27f;
        private const float CruiseSpeed = 15f;
        private const float IceSlowdown = 2.2f;
        private const float IceTolerance = 1.2f;
        private const float ImpactSlowdown = 1.6f;
        private const float NoticeDuration = 1.35f;

        private readonly GateResult[] results = new GateResult[GateCount];
        private bool[] collected = new bool[FlightRoute.At(0).EncounterCount];
        private float iceTime;
        private float impactUntil;
        private float boostUntil;
        private float shieldUntil;
        private float feedbackUntil;
        private FlightFeedback feedback;
        internal event Action<FlightFeedback> EncounterFeedback;
        internal event Action GateCleared;

        public FlightPhase Phase { get; private set; }
        public float Position { get; private set; }
        public float Side { get; private set; }
        public float Speed { get; private set; }
        public float TimeLeft { get; private set; } = TimeLimit;
        public float Acceleration { get; private set; }
        public float LateralSpeed { get; private set; }
        public CabinMotion Motion { get; } = new CabinMotion();
        public float Pitch => Motion.Pitch;
        public float Roll => Motion.Roll;
        public float ImpactStrength { get; private set; }
        public float ImpactSide { get; private set; }
        public int ImpactVersion { get; private set; }
        public float BoostTime => Math.Max(0f, boostUntil - Elapsed);
        public int Lane { get; private set; }
        public int GatesCleared { get; private set; }
        public int NextGate { get; private set; }
        public int Sector { get; private set; }
        public int CompletedCount { get; private set; }
        public bool Locked => Sector > CompletedCount;
        public float DoorPosition { get; private set; }
        public float DoorOpening { get; private set; }
        public bool Launching { get; private set; }
        private float slideTime, slideFrom;
        public int NextIce { get; private set; }
        public int IceHits { get; private set; }
        public int NextEncounter { get; private set; }
        public int Hull { get; private set; } = MaxHull;
        public int Charges { get; private set; } = 1;
        public int CellsCollected { get; private set; }
        public int BlockedHits { get; private set; }
        public float Elapsed => TimeLimit - TimeLeft;
        public float ShieldTime => Math.Max(0f, shieldUntil - Elapsed);
        public FlightFeedback Feedback => Elapsed < feedbackUntil ? feedback : FlightFeedback.None;
        public int FeedbackVersion { get; private set; }
        public bool WasCollected(int index) => collected[index];
        public bool OnIce => iceTime > 0f;
        public FlightRoute Route => FlightRoute.At(Sector);
        public bool LastSector => Sector == FlightRoute.Count - 1;
        public bool ReachedDock => Position >= Route.FinishDistance;
        public bool Delivered => Phase == FlightPhase.Complete && ReachedDock && Hull > 0 && GatesCleared >= RequiredGates;
        public bool HasNextGate => NextGate < GateCount;
        public float NextDistance => (HasNextGate ? Route.GateZ(NextGate) : Route.FinishDistance) - Position;
        public GateResult Result(int index) => results[index];

        public void LoadProgress(int completed)
        {
            if (Phase != FlightPhase.Ready || Launching)
                return;
            CompletedCount = completed >= 0 && completed <= FlightRoute.Count ? completed : 0;
            Sector = Math.Min(CompletedCount, FlightRoute.Count - 1);
            Reset();
        }

        public void SelectDoor(int direction)
        {
            if (Phase != FlightPhase.Ready || Launching)
                return;
            int target = Math.Max(0, Math.Min(FlightRoute.Count - 1, Sector + Math.Sign(direction)));
            if (target == Sector)
                return;
            float from = DoorPosition;
            Sector = target;
            Reset();
            DoorPosition = slideFrom = from;
            slideTime = 0f;
        }

        public void ShowHangar()
        {
            if (Phase != FlightPhase.Paused && Phase != FlightPhase.Complete)
                return;
            Reset();
            Phase = FlightPhase.Ready;
        }

        public void RequestLaunch()
        {
            if (Phase == FlightPhase.Ready && !Locked)
                Launching = true;
        }

        public void Start()
        {
            if (Locked)
                return;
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
            Launching = false;
            DoorOpening = 0f;
            slideTime = 1f;
            DoorPosition = slideFrom = Sector;
            Array.Clear(results, 0, results.Length);
            if (collected.Length == Route.EncounterCount)
                Array.Clear(collected, 0, collected.Length);
            else
                collected = new bool[Route.EncounterCount];
            Hull = MaxHull;
            Charges = 1;
            NextEncounter = CellsCollected = BlockedHits = 0;
            impactUntil = boostUntil = shieldUntil = feedbackUntil = 0f;
            ImpactStrength = ImpactSide = 0f;
            Position = Side = Speed = Acceleration = LateralSpeed = iceTime = 0f;
            Motion.Reset();
            Lane = GatesCleared = NextGate = NextIce = IceHits = 0;
            TimeLeft = TimeLimit;
        }

        public void ActivateShield()
        {
            if (Phase != FlightPhase.Flying || Charges == 0 || ShieldTime > 0f)
                return;
            Charges--;
            shieldUntil = Elapsed + ShieldDuration;
            Signal(FlightFeedback.ShieldActivated, Elapsed);
        }

        public void SetPaused(bool paused)
        {
            if (paused && Launching)
            {
                Launching = false;
                DoorOpening = 0f;
            }
            if (Phase == FlightPhase.Flying && paused)
            {
                Phase = FlightPhase.Paused;
                Acceleration = LateralSpeed = 0f;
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
            // The countdown and motion stay idle until the selected doors fully retract.
            if (Phase == FlightPhase.Ready)
            {
                float dt = Math.Max(0f, Math.Min(deltaTime, 0.1f));
                if (slideTime < 1f)
                {
                    slideTime = Math.Min(1f, slideTime + dt / 0.44f);
                    float t = slideTime;
                    DoorPosition = slideFrom + (Sector - slideFrom) * t * t * (3f - 2f * t);
                }
                else if (Launching)
                {
                    DoorOpening = Math.Min(1f, DoorOpening + dt / 0.85f);
                    if (DoorOpening >= 1f)
                        Start();
                }
                return;
            }
            float duration = Math.Min(deltaTime, TimeLeft);
            float startSpeed = Speed;
            float startSide = Side;
            double remaining = duration;
            while (Phase == FlightPhase.Flying && remaining > 0d)
            {
                float step = (float)Math.Min(remaining, 0.05d);
                Advance(step, throttle);
                remaining -= step;
            }

            if (Phase == FlightPhase.Flying && duration > 0f)
            {
                Acceleration = (Speed - startSpeed) / duration;
                LateralSpeed = (Side - startSide) / duration;
            }
        }

        private void Advance(float dt, int throttle)
        {
            float previousElapsed = Elapsed;
            float previousPosition = Position;
            float previousSide = Side;
            float previousSpeed = Speed;
            iceTime = Math.Max(0f, iceTime - dt);
            bool boosting = BoostTime > 0f && throttle >= 0;
            float targetSpeed = OnIce || previousElapsed < impactUntil ? 8f :
                throttle < 0 ? 10f : boosting ? BoostSpeed : throttle > 0 ? MaxSpeed : CruiseSpeed;
            Speed = MoveTowards(Speed, targetSpeed, (targetSpeed < Speed ? 11f : boosting ? 13f : 8f) * dt);
            Side = MoveTowards(Side, Lane * LaneWidth, 6.5f * dt);
            float travel = (previousSpeed + Speed) * 0.5f * dt;
            float end = Math.Min(Route.FinishDistance, Position + travel);
            // Evaluate lateral position, obstacle phase and shield at their actual crossing time.
            end = ResolveEncounters(previousPosition, previousSide, previousElapsed, end, travel, dt);
            Position = end;
            float usedTime = travel > 0f && (ReachedDock || Hull == 0) ? (Position - previousPosition) / travel * dt : dt;
            TimeLeft = Math.Max(0f, TimeLeft - usedTime);

            while (NextGate < GateCount && Route.GateZ(NextGate) <= Position)
            {
                float fraction = (Route.GateZ(NextGate) - previousPosition) / travel;
                float crossingSide = previousSide + (Side - previousSide) * fraction;
                bool cleared = Math.Abs(crossingSide - Route.GateX(NextGate)) <= Route.GateTolerance;
                results[NextGate++] = cleared ? GateResult.Cleared : GateResult.Missed;
                if (cleared)
                {
                    GatesCleared++;
                    GateCleared?.Invoke();
                }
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
                    if (Feedback != FlightFeedback.Impact && Feedback != FlightFeedback.ShieldBlocked)
                        Signal(FlightFeedback.Ice, Elapsed);
                    else
                        EncounterFeedback?.Invoke(FlightFeedback.Ice);
                }
            }

            if (Hull == 0 || ReachedDock || TimeLeft <= 0f)
            {
                Phase = FlightPhase.Complete;
                if (Delivered)
                    CompletedCount = Math.Max(CompletedCount, Sector + 1);
                Speed = 0f;
                Acceleration = LateralSpeed = 0f;
            }
        }

        private float ResolveEncounters(float previousPosition, float previousSide, float previousElapsed,
            float end, float travel, float dt)
        {
            while (NextEncounter < Route.EncounterCount && Route.Encounter(NextEncounter).Position <= end)
            {
                int index = NextEncounter++;
                TrackEncounter encounter = Route.Encounter(index);
                float fraction = (encounter.Position - previousPosition) / travel;
                float crossingTime = previousElapsed + dt * fraction;
                float crossingSide = previousSide + (Side - previousSide) * fraction;
                if (!encounter.Intersects(crossingTime, crossingSide))
                    continue;
                if (encounter.Kind == EncounterKind.EnergyCell)
                {
                    collected[index] = true;
                    CellsCollected++;
                    Charges = Math.Min(MaxCharges, Charges + 1);
                    Signal(FlightFeedback.CellCollected, crossingTime);
                }
                else if (encounter.Kind == EncounterKind.BoostStrip)
                {
                    boostUntil = crossingTime + 2.8f;
                    Signal(FlightFeedback.Boost, crossingTime);
                }
                else if (crossingTime < shieldUntil)
                {
                    BlockedHits++;
                    RegisterImpact(crossingSide, encounter.Side(crossingTime), 0.27f);
                    Signal(FlightFeedback.ShieldBlocked, crossingTime);
                }
                else
                {
                    Hull--;
                    float intensity = Math.Min(1f, 0.37f + Speed / 35f);
                    if (encounter.Kind == EncounterKind.SteamVent)
                        intensity *= 0.6f;
                    RegisterImpact(crossingSide, encounter.Side(crossingTime), intensity);
                    Speed *= 0.77f;
                    impactUntil = crossingTime + ImpactSlowdown;
                    Signal(FlightFeedback.Impact, crossingTime);
                    if (Hull == 0)
                    {
                        Side = crossingSide;
                        return encounter.Position;
                    }
                }
            }
            return end;
        }

        private void RegisterImpact(float capsuleSide, float obstacleSide, float intensity)
        {
            ImpactSide = Math.Max(-1f, Math.Min(1f, (obstacleSide - capsuleSide) / 0.9f));
            ImpactStrength = intensity;
            ImpactVersion++;
        }

        private void Signal(FlightFeedback item, float elapsed)
        {
            feedback = item;
            feedbackUntil = elapsed + NoticeDuration;
            FeedbackVersion++;
            EncounterFeedback?.Invoke(item);
        }

        private static float MoveTowards(float value, float target, float maxDelta)
        {
            return value + Math.Sign(target - value) * Math.Min(Math.Abs(target - value), maxDelta);
        }
    }
}
