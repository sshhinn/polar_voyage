using System;

namespace PolarRun
{
    public enum EncounterKind { IceBlock, CargoSled, SteamVent, EnergyCell }
    public enum FlightFeedback { None, Ice, Impact, ShieldActivated, ShieldBlocked, CellCollected }

    public readonly struct TrackEncounter
    {
        public const float SteamCycle = 4f;
        private const float SteamDuration = 1.7f;
        private const float SteamWarning = 0.75f;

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

        public bool Active(float elapsed) => Kind != EncounterKind.SteamVent || SteamPhase(elapsed) < SteamDuration;

        public bool Warning(float elapsed) => Kind == EncounterKind.SteamVent && SteamPhase(elapsed) >= SteamCycle - SteamWarning;

        public float SecondsToSteam(float elapsed) => SteamCycle - SteamPhase(elapsed);

        private float SteamPhase(float elapsed) => (elapsed + offset) % SteamCycle;

        public bool Intersects(float elapsed, float capsuleSide) =>
            Active(elapsed) && Math.Abs(Side(elapsed) - capsuleSide) <= (Kind == EncounterKind.EnergyCell ? 1f : 1.35f);
    }
}
