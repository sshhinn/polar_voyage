using System;

namespace PolarRun
{
    public enum EncounterKind { IceBlock, CargoSled, SteamVent, EnergyCell, Bulkhead, BoostStrip }
    public enum FlightFeedback { None, Ice, Impact, ShieldActivated, ShieldBlocked, CellCollected, Boost }

    public readonly struct TrackEncounter
    {
        public const float SteamCycle = 4f;
        private const float SteamDuration = 1.7f;
        private const float SteamWarning = 0.75f;
        private const float BulkheadCycle = 5.2f;
        private const float BulkheadClosed = 2.45f;
        private const float BulkheadTravel = 0.55f;

        public readonly EncounterKind Kind;
        public readonly float Position;
        public readonly int Lane;
        private readonly int endLane;
        private readonly float offset;

        public TrackEncounter(EncounterKind kind, float position, int lane, int endLane = 0, float offset = 0f)
        {
            Kind = kind;
            Position = position;
            Lane = lane;
            this.endLane = endLane;
            this.offset = offset;
        }

        public float Side(float elapsed)
        {
            if (Kind != EncounterKind.CargoSled)
                return Lane * FlightModel.LaneWidth;
            float travel = (1f - (float)Math.Cos((elapsed + offset) * Math.PI / 2.8)) * 0.5f;
            return (Lane + (endLane - Lane) * travel) * FlightModel.LaneWidth;
        }

        public bool Active(float elapsed) => Kind switch
        {
            EncounterKind.SteamVent => SteamPhase(elapsed) < SteamDuration,
            EncounterKind.Bulkhead => Clearance(elapsed) < 1.47f,
            _ => true
        };

        public bool Warning(float elapsed) => Kind switch
        {
            EncounterKind.SteamVent => SteamPhase(elapsed) >= SteamCycle - SteamWarning,
            EncounterKind.Bulkhead => BulkheadPhase(elapsed) >= BulkheadCycle - 1f,
            _ => false
        };

        // This is the lower edge of the moving blade, in metres above the deck.
        public float Clearance(float elapsed)
        {
            float phase = BulkheadPhase(elapsed);
            float opening = Math.Max(0f, Math.Min(1f, (phase - BulkheadClosed) / BulkheadTravel));
            float closing = Math.Max(0f, Math.Min(1f, (BulkheadCycle - phase) / BulkheadTravel));
            float progress = Math.Min(opening, closing);
            return 0.16f + 2.44f * progress * progress * (3f - 2f * progress);
        }

        private float BulkheadPhase(float elapsed) => (elapsed + offset) % BulkheadCycle;

        public float SecondsToSteam(float elapsed) => SteamCycle - SteamPhase(elapsed);

        private float SteamPhase(float elapsed) => (elapsed + offset) % SteamCycle;

        public bool Intersects(float elapsed, float capsuleSide) =>
            Active(elapsed) && Math.Abs(Side(elapsed) - capsuleSide) <= (Kind == EncounterKind.EnergyCell ? 1f : 1.35f);
    }
}
