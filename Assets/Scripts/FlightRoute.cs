using System;

namespace PolarRun
{
    public enum RouteTheme { Station, Rift, Airlock }

    public sealed class FlightRoute
    {
        public readonly struct IcePatch
        {
            public readonly float Position;
            public readonly int Lane;

            public IcePatch(float position, int lane)
            {
                Position = position;
                Lane = lane;
            }
        }

        private static readonly FlightRoute[] Routes =
        {
            new FlightRoute("Станция К-17", "Объезжайте завалы. Голубые полосы дают форсаж.", 496f,
                new[] { 0, -1, 1, 0, 1, -1, 0, 1 }, Array.Empty<IcePatch>(), new[]
                {
                    Block(26, 0), Cell(70, 1), Boost(91, -1), Block(129, -1), Sled(181, 0, 1, 1.8f),
                    Cell(238, -1), Bulkhead(259, 1, 0.6f), Block(299, 0), Boost(329, -1),
                    Sled(361, -1, 0, 0.9f), Block(469, 1)
                }),
            new FlightRoute("Ледяной разлом", "Пар бьёт рывками. Смотрите на индикатор над клапаном.", 511f,
                new[] { -1, 1, 0, -1, 1, 0, -1, 1 },
                new[] { new IcePatch(74f, -1), new IcePatch(134f, 1), new IcePatch(250f, -1), new IcePatch(368f, 0), new IcePatch(472f, 1) }, new[]
                {
                    Block(25, 0), Cell(69, 0), Vent(127, 0, 3.2f), Sled(185, 0, -1, 2.4f),
                    Bulkhead(219, 0, 1.4f), Block(247, 0), Boost(272, 1), Cell(299, -1), Vent(308, 1, 1.8f),
                    Sled(359, -1, 0, 0.6f),
                    Cell(415, 0), Vent(465, 1, 2.5f), Block(486, -1)
                }, theme: RouteTheme.Rift),
            new FlightRoute("Выходной шлюз", "У заслонок ждите зелёного сигнала или меняйте полосу.", 558f,
                new[] { 1, -1, 1, -1, 0, 1, -1, 0 },
                new[] { new IcePatch(74f, 1), new IcePatch(144f, -1), new IcePatch(193f, 1), new IcePatch(277f, -1),
                    new IcePatch(333f, 0), new IcePatch(401f, 1), new IcePatch(474f, -1), new IcePatch(529f, 0) }, new[]
                {
                    Vent(23, 1, 2.6f), Cell(68, 0), Sled(80, 0, 1, 1.1f),
                    Block(138, 0), Bulkhead(164, -1, 3.2f), Vent(195, -1, 0.9f), Boost(221, -1),
                    Cell(259, 1), Sled(264, -1, 0, 2.7f),
                    Block(323, 1), Vent(341, -1, 1.7f), Sled(389, 1, 0, 1.6f),
                    Bulkhead(440, -1, 1.7f), Block(468, 0), Cell(474, 1), Vent(518, 0, 3f), Block(539, 1)
                }, gateSpacing: 63f, gateTolerance: 1.18f, theme: RouteTheme.Airlock)
        };

        private static TrackEncounter Block(float z, int lane) => new TrackEncounter(EncounterKind.IceBlock, z, lane);
        private static TrackEncounter Sled(float z, int from, int to, float offset) => new TrackEncounter(EncounterKind.CargoSled, z, from, to, offset);
        private static TrackEncounter Vent(float z, int lane, float offset) => new TrackEncounter(EncounterKind.SteamVent, z, lane, offset: offset);
        private static TrackEncounter Bulkhead(float z, int lane, float offset) => new TrackEncounter(EncounterKind.Bulkhead, z, lane, offset: offset);
        private static TrackEncounter Boost(float z, int lane) => new TrackEncounter(EncounterKind.BoostStrip, z, lane);
        private static TrackEncounter Cell(float z, int lane) => new TrackEncounter(EncounterKind.EnergyCell, z, lane);

        private readonly int[] lanes;
        private readonly IcePatch[] patches;
        private readonly TrackEncounter[] encounters;
        private readonly float gateSpacing;

        public readonly string Name;
        public readonly string Briefing;
        public readonly float FinishDistance;
        public readonly RouteTheme Theme;
        public readonly float GateTolerance;

        private FlightRoute(string name, string briefing, float finishDistance, int[] lanes, IcePatch[] patches,
            TrackEncounter[] encounters, float gateSpacing = 57f, float gateTolerance = 1.36f, RouteTheme theme = RouteTheme.Station)
        {
            Name = name;
            Theme = theme;
            Briefing = briefing;
            FinishDistance = finishDistance;
            this.lanes = lanes;
            this.patches = patches;
            this.encounters = encounters;
            this.gateSpacing = gateSpacing;
            GateTolerance = gateTolerance;
        }

        public static int Count => Routes.Length;
        public static FlightRoute At(int index) => Routes[index];
        public int EncounterCount => encounters.Length;
        public TrackEncounter Encounter(int index) => encounters[index];
        public int IceCount => patches.Length;
        public IcePatch GetIce(int index) => patches[index];
        public float GateZ(int index) => 44f + gateSpacing * index;
        public int GateLane(int index) => lanes[index];
        public float GateX(int index) => GateLane(index) * FlightModel.LaneWidth;
    }
}
