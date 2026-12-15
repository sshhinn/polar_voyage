using System;

namespace PolarRun
{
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
            new FlightRoute("Станция К-17", "Проверьте сканеры и пройдите учебный сектор.", 496f,
                new[] { 0, -1, 1, 0, 1, -1, 0, 1 }, Array.Empty<IcePatch>()),
            new FlightRoute("Ледяной разлом", "Фиолетовая наледь сбрасывает скорость. Объезжайте её.", 511f,
                new[] { -1, 1, 0, -1, 1, 0, -1, 1 },
                new[] { new IcePatch(74f, -1), new IcePatch(134f, 1), new IcePatch(250f, -1), new IcePatch(368f, 0), new IcePatch(472f, 1) }),
            new FlightRoute("Выходной шлюз", "Путь до шлюза длиннее. Разгоняйтесь на чистых полосах.", 558f,
                new[] { 1, -1, 1, -1, 0, 1, -1, 0 },
                new[] { new IcePatch(74f, 1), new IcePatch(144f, -1), new IcePatch(193f, 1), new IcePatch(277f, -1),
                    new IcePatch(333f, 0), new IcePatch(401f, 1), new IcePatch(474f, -1), new IcePatch(529f, 0) }, 63f, 1.18f)
        };

        private readonly int[] lanes;
        private readonly IcePatch[] patches;
        private readonly float gateSpacing;

        public readonly string Name;
        public readonly string Briefing;
        public readonly float FinishDistance;
        public readonly float GateTolerance;

        private FlightRoute(string name, string briefing, float finishDistance, int[] lanes, IcePatch[] patches,
            float gateSpacing = 57f, float gateTolerance = 1.36f)
        {
            Name = name;
            Briefing = briefing;
            FinishDistance = finishDistance;
            this.lanes = lanes;
            this.patches = patches;
            this.gateSpacing = gateSpacing;
            GateTolerance = gateTolerance;
        }

        public static int Count => Routes.Length;
        public static FlightRoute At(int index) => Routes[index];
        public int IceCount => patches.Length;
        public IcePatch GetIce(int index) => patches[index];
        public float GateZ(int index) => 44f + gateSpacing * index;
        public int GateLane(int index) => lanes[index];
        public float GateX(int index) => GateLane(index) * FlightModel.LaneWidth;
    }
}
