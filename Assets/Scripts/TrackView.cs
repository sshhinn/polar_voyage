using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PolarRun
{
    public sealed class TrackView
    {
        private sealed class EncounterView
        {
            public readonly Transform Root;
            public readonly Transform Effect;
            public readonly Renderer Lamp;

            public EncounterView(Transform root, Transform effect = null, Renderer lamp = null)
            {
                Root = root;
                Effect = effect;
                Lamp = lamp;
            }
        }

        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Renderer[][] gateSignals = new Renderer[FlightModel.GateCount][];
        private readonly Transform parent;
        private Transform track;
        private FlightRoute route;
        private EncounterView[] encounterViews;
        private readonly Shader shader;
        private readonly Texture2D iceMap;
        private readonly Texture2D metalMap;
        private readonly Mesh crystalMesh;
        private readonly Mesh sledMesh;
        private readonly Material crystal;
        private readonly Material grate;
        private readonly Material frame;
        private readonly Material steel;
        private readonly Material frost;
        private readonly Material paleIce;
        private readonly Material road;
        private readonly Material dash;
        private readonly Material cyan;
        private readonly Material amber;
        private readonly Material iceHazard;
        private readonly Material iceHazardEdge;
        private readonly Material brightGate;
        private readonly Material clearedGate;
        private readonly Material missedGate;
        private readonly Material idleGate;
        private readonly Material hazardRed;
        private readonly Material steamLight;
        private int displayedNextGate = -1;

        public TrackView(Transform parent, Color cueColor, FlightRoute initialRoute)
        {
            this.parent = parent;
            shader = Resources.Load<Shader>("PolarSurface");
            iceMap = Resources.Load<Texture2D>("SurfaceTextures/GlacialIce");
            metalMap = Resources.Load<Texture2D>("SurfaceTextures/Gunmetal");
            crystalMesh = LoadModelMesh("IceCrystal");
            sledMesh = LoadModelMesh("SledChassis");
            frame = Coat(19, 30, 43);
            steel = Coat(80, 107, 125);
            grate = Coat(59, 85, 101);
            frost = Coat(22, 72, 111, ice: 1f);
            crystal = Coat(55, 188, 219, 0.26f, ice: 1f);
            paleIce = Coat(42, 116, 153, ice: 1f);
            road = Coat(39, 62, 78);
            road.SetFloat("_Deck", 1f);
            dash = Coat(106, 156, 169, 0.35f);
            cyan = Coat(51, 208, 221, 1.15f);
            amber = Coat(255, 180, 77, 1.17f);
            iceHazard = Coat(112, 73, 173, 0.62f, 1f);
            iceHazardEdge = Coat(223, 157, 255, 1.25f);
            brightGate = Coat(cueColor, 1.22f);
            clearedGate = Coat(67, 241, 150, 1.1f);
            missedGate = Coat(249, 94, 100, 1.1f);
            idleGate = Coat(68, 109, 127, 0.65f);
            hazardRed = Coat(255, 73, 50, 1.2f);
            steamLight = new Material(Resources.Load<Shader>("PolarSteam"));
            materials.Add(steamLight);

            SetRoute(initialRoute);
        }

        private static Mesh LoadModelMesh(string name) =>
            Resources.Load<GameObject>("Models/" + name)?.GetComponentInChildren<MeshFilter>(true)?.sharedMesh;

        public void SetRoute(FlightRoute target)
        {
            if (route == target)
                return;
            if (track != null)
            {
                track.gameObject.SetActive(false);
                Object.Destroy(track.gameObject);
                foreach (Mesh mesh in meshes)
                    Object.Destroy(mesh);
                meshes.Clear();
            }
            route = target;
            ApplyTheme(target.Theme);
            displayedNextGate = -1;
            track = Group(parent, route.Name, Vector3.zero);
            BuildTunnel();
            BuildLaunch();
            for (int index = 0; index < FlightModel.GateCount; index++)
                AddGate(index);
            for (int i = 0; i < route.IceCount; i++)
                AddIcePatch(route.GetIce(i));
            encounterViews = new EncounterView[route.EncounterCount];
            for (int i = 0; i < encounterViews.Length; i++)
                encounterViews[i] = AddEncounter(route.Encounter(i));
            BuildFinish();
        }

        private void ApplyTheme(RouteTheme theme)
        {
            if (theme == RouteTheme.Airlock)
            {
                frost.color = new Color32(23, 52, 83, 255);
                paleIce.color = new Color32(40, 80, 110, 255);
                road.color = new Color32(61, 58, 60, 255);
                road.SetColor("_GuideGlow", new Color(0.26f, 0.11f, 0.025f));
            }
            else if (theme == RouteTheme.Rift)
            {
                frost.color = new Color32(31, 75, 118, 255);
                paleIce.color = new Color32(57, 134, 168, 255);
                road.color = new Color32(37, 56, 76, 255);
                road.SetColor("_GuideGlow", new Color(0.047f, 0.15f, 0.24f));
            }
            else
            {
                frost.color = new Color32(22, 72, 111, 255);
                paleIce.color = new Color32(42, 116, 153, 255);
                road.color = new Color32(39, 62, 78, 255);
                road.SetColor("_GuideGlow", new Color(0.02f, 0.18f, 0.21f));
            }
        }

        public void RefreshGates(FlightModel flight)
        {
            if (displayedNextGate == flight.NextGate)
                return;

            for (int i = 0; i < gateSignals.Length; i++)
            {
                Material signal;
                switch (flight.Result(i))
                {
                    case GateResult.Cleared: signal = clearedGate; break;
                    case GateResult.Missed: signal = missedGate; break;
                    default: signal = i == flight.NextGate ? brightGate : idleGate; break;
                }
                foreach (Renderer renderer in gateSignals[i])
                    renderer.sharedMaterial = signal;
            }
            displayedNextGate = flight.NextGate;
        }

        public void RefreshEncounters(FlightModel flight)
        {
            float elapsed = flight.Elapsed;
            steamLight.SetFloat("_Elapsed", elapsed);
            for (int i = 0; i < encounterViews.Length; i++)
            {
                TrackEncounter encounter = route.Encounter(i);
                EncounterView view = encounterViews[i];
                switch (encounter.Kind)
                {
                    case EncounterKind.CargoSled:
                        view.Root.localPosition = new Vector3(encounter.Side(elapsed), 0f, encounter.Position);
                        break;
                    case EncounterKind.SteamVent:
                        bool active = encounter.Active(elapsed);
                        view.Effect.gameObject.SetActive(active);
                        view.Effect.localScale = new Vector3(1f, 0.95f + 0.13f * Mathf.Sin(elapsed * 11f), 1f);
                        view.Lamp.sharedMaterial = active ? hazardRed : encounter.Warning(elapsed) ? amber : clearedGate;
                        break;
                    case EncounterKind.Bulkhead:
                        view.Effect.localPosition = Vector3.up * encounter.Clearance(elapsed);
                        view.Lamp.sharedMaterial = encounter.Active(elapsed) ? hazardRed : encounter.Warning(elapsed) ? amber : clearedGate;
                        break;
                    case EncounterKind.BoostStrip:
                        view.Lamp.sharedMaterial = (int)(elapsed * 5f) % 4 == 0 ? cyan : brightGate;
                        break;
                    case EncounterKind.EnergyCell:
                        view.Root.gameObject.SetActive(!flight.WasCollected(i));
                        view.Effect.localRotation = Quaternion.Euler(0f, elapsed * 70f, 0f);
                        view.Effect.localPosition = new Vector3(0f, 0.9f + 0.14f * Mathf.Sin(elapsed * 3.2f), 0f);
                        break;
                }
            }
        }

        public void Release()
        {
            foreach (Material material in materials)
                Object.Destroy(material);
            foreach (Mesh mesh in meshes)
                Object.Destroy(mesh);
        }

        private void BuildTunnel()
        {
            float length = route.FinishDistance + 50f;
            float midpoint = length * 0.5f - 18f;
            Box(track, "Service deck", new Vector3(0, -0.32f, midpoint), new Vector3(12.95f, 0.62f, length), road);
            Box(track, "Ceiling behind ice", new Vector3(0, 7.6f, midpoint), new Vector3(18f, 0.7f, length), frost);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(track, "Shoulder", new Vector3(side * 5.51f, 0.01f, midpoint), new Vector3(1.0f, 0.14f, length), steel);
                Box(track, "Continuous guide light", new Vector3(side * 4.98f, 0.09f, midpoint), new Vector3(0.046f, 0.028f, length), cyan);
                Box(track, "Drain", new Vector3(side * 5.53f, 0.094f, midpoint), new Vector3(0.24f, 0.03f, length), frame);
                Pipe(track, "Insulated service main", new Vector3(side * 5.78f, 0.97f, -15f),
                    new Vector3(side * 5.78f, 0.97f, length - 16f), 0.115f, steel);
                Pipe(track, "Secondary service main", new Vector3(side * 5.87f, 0.66f, -15f),
                    new Vector3(side * 5.87f, 0.66f, length - 16f), 0.075f, grate);
            }

            for (int segment = 0; segment * 16f < length; segment++)
            {
                float z = 16f * segment - 12f;
                Transform section = Group(track, "Tunnel section " + segment, new Vector3(0, 0, z));
                BuildIce(section, segment);
                bool station = segment < 3 || z > route.FinishDistance - 28f;
                BuildServiceDetails(section, segment, station);
                if (segment % 2 == 0 || station)
                    BuildSupport(section, station || route.Theme == RouteTheme.Airlock ? amber : cyan);
                Box(section, "Deck seam", new Vector3(0, -0.002f, 5.4f), new Vector3(9.84f, 0.018f, 0.07f), frame);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int marker = 0; marker < 2; marker++)
                    {
                        Box(section, "Lane divider", new Vector3(side * FlightModel.LaneWidth / 2f, 0.01f, marker * 8f),
                            new Vector3(0.064f, 0.024f, 2.9f), dash);
                        Box(section, "Edge reflector", new Vector3(side * 4.68f, 0.013f, marker * 8f + 1.8f),
                            new Vector3(0.23f, 0.027f, 0.48f), station ? amber : idleGate);
                    }
                }
            }
        }

        private void BuildSupport(Transform section, Material lamp)
        {
            var rib = new Vector3[21];
            var inset = new Vector3[rib.Length];
            for (int i = 0; i < rib.Length; i++)
            {
                float angle = Mathf.PI * i / (rib.Length - 1);
                float horizontal = Mathf.Cos(angle);
                float vertical = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(angle)), 0.79f);
                rib[i] = new Vector3(5.67f * horizontal, 0.33f + 5.84f * vertical, 0.07f);
                inset[i] = new Vector3(5.59f * horizontal, 0.33f + 5.79f * vertical, -0.216f);
            }
            AddMesh(section, "Трубчатая арка", Vector3.zero, SweptMesh.Tube(rib, 0.31f, 12), steel);
            AddMesh(section, "Подсветка арки", Vector3.zero, SweptMesh.Tube(inset, 0.035f), lamp);
            for (int side = -1; side <= 1; side += 2)
            {
                Rounded(section, "Съёмный фланец", new Vector3(side * 5.43f, 0.46f, -0.075f),
                    new Vector2(0.82f, 0.83f), 0.84f, 0.25f, frame);
                for (int cap = 0; cap < 3; cap++)
                    Rounded(section, "Фиксатор арки", new Vector3(side * 5.43f, 0.30f + 0.15f * cap, -0.52f),
                        new Vector2(0.11f, 0.11f), 0.045f, 0.050f, steel);
                Rounded(section, "Линза габарита", new Vector3(side * 2.24f, 5.56f, -0.23f),
                    new Vector2(0.42f, 0.13f), 0.076f, 0.061f, lamp);
            }
        }

        private void BuildServiceDetails(Transform section, int segment, bool station)
        {
            Material light = station || route.Theme == RouteTheme.Airlock ? amber : cyan;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.79f;
                Box(section, "Conduit bracket", new Vector3(x, 0.63f, 4.5f), new Vector3(0.42f, 0.72f, 0.32f), frame);
                Box(section, "Conduit collar", new Vector3(x, 0.97f, 4.5f), new Vector3(0.44f, 0.33f, 0.26f), steel);
                Box(section, "Edge tread", new Vector3(side * 5.62f, 0.098f, 1.5f), new Vector3(0.78f, 0.027f, 3.7f), grate);
                for (int slat = 0; slat < 5; slat++)
                {
                    Box(section, "Drain slot", new Vector3(side * 5.62f, 0.116f, 0.25f + slat * 0.55f),
                        new Vector3(0.55f, 0.012f, 0.085f), frame);
                }
                if (segment % 4 == 1 || station)
                {
                    BuildEquipment(section, side, light);
                }
                else if (route.Theme == RouteTheme.Rift && segment % 2 == 0)
                {
                    BuildCrystalCluster(section, side, segment);
                }
            }
        }

        private void BuildEquipment(Transform section, int side, Material light)
        {
            var cabinet = Group(section, "Switchgear cabinet", new Vector3(side * 6.28f, 0f, 5.8f));
            Box(cabinet, "Cabinet base", new Vector3(0f, 0.17f, 0f), new Vector3(1.34f, 0.34f, 1.52f), frame);
            Box(cabinet, "Enclosure", new Vector3(0.12f * side, 1.07f, 0.11f), new Vector3(1.18f, 1.57f, 1.31f), steel);
            Box(cabinet, "Recessed face", new Vector3(0.12f * side, 1.03f, -0.56f), new Vector3(1.0f, 1.32f, 0.09f), frame);
            Box(cabinet, "Display", new Vector3(0.12f * side, 1.44f, -0.62f), new Vector3(0.77f, 0.23f, 0.045f), light);
            for (int slat = 0; slat < 4; slat++)
                Box(cabinet, "Vent louver", new Vector3(0.12f * side, 0.62f + slat * 0.105f, -0.63f), new Vector3(0.77f, 0.033f, 0.04f), steel);
            Pipe(cabinet, "Collector feed", new Vector3(0f, 1.83f, 0.24f), new Vector3(0f, 2.47f, 0.24f), 0.105f, steel);
            Pipe(cabinet, "Collector return", new Vector3(0f, 2.47f, 0.24f), new Vector3(side * 1.02f, 2.47f, 0.24f), 0.105f, steel);
        }

        private void BuildCrystalCluster(Transform section, int side, int segment)
        {
            Transform cluster = Group(section, "Россыпь ледяных кристаллов", new Vector3(side * 6.55f, -0.05f, 7.7f));
            for (int shard = 0; shard < 5; shard++)
            {
                float height = 0.72f + 0.32f * ((segment * 3 + shard * 7) % 7);
                Transform shape = Group(cluster, "Кристалл", new Vector3(side * (0.28f * shard - 0.43f), 0.17f, 0.39f * (shard - 2)));
                shape.localRotation = Quaternion.Euler(8f * (shard - 2), 30f * shard, side * (19f - shard * 7f));
                shape.localScale = new Vector3(0.7f + shard * 0.055f, height, 0.8f);
                shape.gameObject.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
                Configure(shape.gameObject.AddComponent<MeshRenderer>(), shard % 2 == 0 ? crystal : paleIce);
            }
        }

        private void BuildArrival(Transform dock, Material signal)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.57f;
                Pipe(dock, "Airlock piston", new Vector3(x, 0.48f, 1.04f), new Vector3(x, 4.44f, 1.04f), 0.21f, steel);
                for (int i = 0; i < 3; i++)
                    Box(dock, "Interlock status", new Vector3(side * (4.38f + i * 0.34f), 3.42f, 11.75f), new Vector3(0.20f, 0.17f, 0.06f), signal);
                Box(dock, "Outer door track", new Vector3(side * 1.31f, 2.44f, 11.80f), new Vector3(0.14f, 4.78f, 0.09f), frame);
                Box(dock, "Shielded actuator", new Vector3(side * 3.15f, 3.2f, 11.73f), new Vector3(1.08f, 0.28f, 0.12f), frame);
            }
            for (int slat = 0; slat < 4; slat++)
                Box(dock, "Pressure door reinforcement", new Vector3(0f, 0.64f + slat * 1.18f, 11.83f), new Vector3(8.65f, 0.13f, 0.085f), frame);
        }

        private void BuildIce(Transform section, int segment)
        {
            // Every section shares its end ring with the adjoining section.
            const int points = 7;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int slice = 0; slice < 2; slice++)
            {
                for (int i = 0; i < points - 1; i++)
                {
                    int ring = segment * 2 + slice;
                    AddTriangle(IcePoint(ring, i), IcePoint(ring + 1, i), IcePoint(ring, i + 1));
                    AddTriangle(IcePoint(ring, i + 1), IcePoint(ring + 1, i), IcePoint(ring + 1, i + 1));
                }
            }
            var mesh = new Mesh { name = "Faceted ice section " + segment };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            meshes.Add(mesh);
            Transform shell = Group(section, "Ice shell", Vector3.zero);
            shell.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            Configure(shell.gameObject.AddComponent<MeshRenderer>(), segment % 4 == 2 ? paleIce : frost);

            void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
            }

            Vector3 IcePoint(int ring, int i)
            {
                float curve = (i - 3) * Mathf.PI / 6f;
                float detail = Mathf.Sin(ring * 4.791f + i * 7.51f);
                float x = Mathf.Sin(curve) * (8.5f + detail * 0.53f);
                float y = Mathf.Cos(curve) * (7.12f + detail * 0.57f) - 0.55f;
                return new Vector3(x, y, (ring - segment * 2) * 8f + 0.8f * Mathf.Cos(ring * 3.31f + i));
            }
        }

        private void BuildLaunch()
        {
            Box(track, "Launch deck", new Vector3(0, 0.015f, -1.7f), new Vector3(9.4f, 0.052f, 6.8f), frame);
            for (int i = -10; i <= 10; i++)
            {
                Box(track, "Launch hazard marking", new Vector3(i * 0.43f, 0.046f, 2.2f), new Vector3(0.23f, 0.015f, 0.57f),
                    amber, Quaternion.Euler(0, 31f, 0));
            }
            Box(track, "Launch header", new Vector3(0, 4.63f, 15.4f), new Vector3(5.52f, 0.9f, 0.23f), frame);
            Label(track, route.Name.ToUpperInvariant(), new Vector3(0, 4.67f, 15.27f), 0.052f, new Color32(178, 232, 241, 255));
        }

        private void AddGate(int index)
        {
            Transform gate = Group(track, "Scanner gate " + (index + 1), new Vector3(route.GateX(index), 0, route.GateZ(index)));
            float edge = route.GateTolerance + 0.17f;
            for (int side = -1; side <= 1; side += 2)
            {
                Box(gate, "Scanner side electronics", new Vector3(side * (edge + 0.15f), 1.09f, 0.13f),
                    new Vector3(0.37f, 1.03f, 0.59f), frame);
                Box(gate, "Scanner foot marker", new Vector3(side * (edge + 0.11f), 0.28f, -0.35f),
                    new Vector3(0.17f, 0.13f, 0.08f), amber);
                Box(gate, "Gate foundation", new Vector3(side * edge, 0.15f, 0), new Vector3(0.49f, 0.3f, 0.82f), frame);
                Box(gate, "Scanner column", new Vector3(side * edge, 1.42f, 0), new Vector3(0.31f, 2.84f, 0.43f), steel);
            }
            Box(gate, "Scanner header", new Vector3(0, 3.02f, 0), new Vector3(edge * 2 + 0.35f, 0.43f, 0.47f), frame);
            Label(gate, "ВОРОТА " + (index + 1).ToString("00"), new Vector3(0, 3.10f, -0.25f), 0.028f,
                new Color32(201, 237, 237, 255));
            gateSignals[index] = new[]
            {
                Box(gate, "L signal", new Vector3(-edge, 1.48f, -0.23f), new Vector3(0.13f, 2.59f, 0.038f), idleGate),
                Box(gate, "R signal", new Vector3(edge, 1.48f, -0.23f), new Vector3(0.13f, 2.59f, 0.038f), idleGate),
                Box(gate, "Header signal", new Vector3(0, 2.89f, -0.25f), new Vector3(2.82f, 0.065f, 0.048f), idleGate),
                Box(gate, "Threshold", new Vector3(0, 0.031f, 0), new Vector3(route.GateTolerance * 2, 0.044f, 0.24f), idleGate),
                Box(gate, "Approach centerline", new Vector3(0, 0.024f, -4.6f), new Vector3(0.11f, 0.022f, 3.6f), idleGate)
            };
        }

        private void AddIcePatch(FlightRoute.IcePatch patch)
        {
            Transform ice = Group(track, "Наледь", new Vector3(patch.Lane * FlightModel.LaneWidth, 0, patch.Position));
            Box(ice, "Пятно наледи", new Vector3(0, 0.032f, 0), new Vector3(2.42f, 0.045f, 4.4f), iceHazard);
            for (int side = -1; side <= 1; side += 2)
                Box(ice, "Край наледи", new Vector3(1.2f * side, 0.058f, 0), new Vector3(0.055f, 0.027f, 4.4f), iceHazardEdge);
            for (int bar = -1; bar <= 1; bar++)
                Box(ice, "Предупреждающая полоса", new Vector3(0, 0.061f, bar * 1.15f),
                    new Vector3(2.36f, 0.020f, 0.095f), iceHazardEdge, Quaternion.Euler(0, 11f, 0));
        }

        private EncounterView AddEncounter(TrackEncounter encounter)
        {
            Transform root = Group(track, encounter.Kind.ToString(), new Vector3(encounter.Side(0f), 0f, encounter.Position));
            switch (encounter.Kind)
            {
                case EncounterKind.Bulkhead:
                    return AddBulkhead(root);
                case EncounterKind.BoostStrip:
                    return AddBoostStrip(root);
                case EncounterKind.IceBlock:
                    for (int shard = 0; shard < 5; shard++)
                    {
                        float x = (shard - 2) * 0.41f;
                        Transform ice = Group(root, "Колотый лёд", new Vector3(x, 0.04f, shard % 2 * 0.28f));
                        ice.localScale = new Vector3(1.35f, 1.66f - 0.34f * Mathf.Abs(x), 1.62f);
                        ice.localRotation = Quaternion.Euler(7f - 3f * shard, 59f * shard, 17f * x);
                        ice.gameObject.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
                        Configure(ice.gameObject.AddComponent<MeshRenderer>(), shard % 2 == 0 ? paleIce : frost);
                    }
                    Box(root, "Warning rail", new Vector3(0f, 0.16f, -0.93f), new Vector3(2.64f, 0.13f, 0.19f), amber);
                    Label(root, "ЗАВАЛ", new Vector3(0f, 1.61f, -0.64f), 0.049f, new Color32(255, 216, 152, 255));
                    return new EncounterView(root);
                case EncounterKind.CargoSled:
                    Box(track, "Sled rail", new Vector3(0f, 0.022f, encounter.Position), new Vector3(9.4f, 0.034f, 0.19f), amber);
                    Transform chassis = Group(root, "Sled chassis", new Vector3(0f, 0.39f, 0f));
                    chassis.gameObject.AddComponent<MeshFilter>().sharedMesh = sledMesh;
                    Configure(chassis.gameObject.AddComponent<MeshRenderer>(), steel);
                    for (int runner = -1; runner <= 1; runner += 2)
                    {
                        Box(chassis, "Suspension runner", new Vector3(runner * 1.06f, -0.19f, 0f), new Vector3(0.31f, 0.24f, 1.59f), frame);
                        Box(chassis, "Clearance light", new Vector3(runner * 0.71f, -0.05f, -0.84f), new Vector3(0.34f, 0.10f, 0.06f), cyan);
                        Box(root, "Container latch", new Vector3(runner * 1.08f, 1.02f, -0.58f), new Vector3(0.15f, 0.40f, 0.07f), grate);
                    }
                    Box(root, "Cargo container", new Vector3(0f, 0.88f, 0.11f), new Vector3(2.36f, 0.94f, 1.3f), steel);
                    for (int x = -1; x <= 1; x++)
                        Box(root, "Hazard stripe", new Vector3(x * 0.82f, 0.72f, -0.56f), new Vector3(0.26f, 0.42f, 0.08f), amber,
                            Quaternion.Euler(0f, 0f, 22f));
                    Box(root, "Beacon", new Vector3(0f, 1.47f, 0.12f), new Vector3(0.38f, 0.19f, 0.34f), hazardRed);
                    Label(root, "ТЕЛЕЖКА", new Vector3(0f, 1.77f, -0.53f), 0.048f, new Color32(255, 216, 152, 255));
                    return new EncounterView(root);
                case EncounterKind.SteamVent:
                    Box(root, "Vent grate", new Vector3(0f, 0.055f, 0f), new Vector3(2.65f, 0.09f, 1.5f), frame);
                    for (int x = -2; x <= 2; x++)
                        Box(root, "Grate slat", new Vector3(x * 0.47f, 0.104f, 0f), new Vector3(0.13f, 0.026f, 1.33f), steel);
                    Box(root, "Vent signal support", new Vector3(1.2f, 1.01f, -0.65f), new Vector3(0.14f, 2.0f, 0.13f), steel);
                    Renderer lamp = Box(root, "Vent signal", new Vector3(1.2f, 2.05f, -0.65f), new Vector3(0.32f, 0.31f, 0.25f), clearedGate);
                    Transform steam = Group(root, "Steam", Vector3.zero);
                    for (int veil = 0; veil < 3; veil++)
                        SteamVeil(steam, veil);
                    Label(root, "ПАР", new Vector3(0.78f, 2.48f, -0.69f), 0.049f, new Color32(255, 216, 152, 255));
                    return new EncounterView(root, steam, lamp);
                default:
                    Transform cell = Group(root, "Energy cell", new Vector3(0f, 0.91f, 0f));
                    Box(cell, "Cell body", Vector3.zero, new Vector3(0.78f, 0.78f, 0.78f), clearedGate, Quaternion.Euler(21f, 27f, 45f));
                    Box(cell, "Cell casing", Vector3.zero, new Vector3(0.93f, 0.24f, 0.93f), steel, Quaternion.Euler(21f, 27f, 45f));
                    Box(root, "Pickup marker", new Vector3(0f, 0.032f, 0f), new Vector3(1.68f, 0.037f, 1.68f), clearedGate,
                        Quaternion.Euler(0f, 45f, 0f));
                    Label(root, "ЗАРЯД", new Vector3(0f, 1.62f, -0.29f), 0.042f, new Color32(149, 255, 197, 255));
                    return new EncounterView(root, cell);
            }
        }

        private EncounterView AddBulkhead(Transform root)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.47f;
                Pipe(root, "Гидроцилиндр заслонки", new Vector3(x, 0.11f, 0.16f),
                    new Vector3(x, 3.32f, 0.16f), 0.112f, steel);
                Pipe(root, "Гильза гидроцилиндра", new Vector3(x, 0.11f, 0.16f),
                    new Vector3(x, 1.68f, 0.16f), 0.157f, frame);
            }
            Box(root, "Направляющая заслонки", new Vector3(0, 3.22f, 0.12f), new Vector3(3.21f, 0.24f, 0.31f), steel);
            Renderer lamp = Box(root, "Сигнал шлюза", new Vector3(0, 3.24f, -0.07f), new Vector3(0.43f, 0.13f, 0.1f), hazardRed);
            Transform blade = Group(root, "Подвижная створка", Vector3.zero);
            Renderer body = Rounded(blade, "Литая створка", new Vector3(0, 0.42f, 0.0f),
                new Vector2(2.84f, 0.84f), 0.32f, 0.18f, steel);
            for (int slat = -3; slat <= 3; slat++)
                Box(body.transform, "Ребро створки", new Vector3(slat * 0.34f, 0, -0.159f),
                    new Vector3(0.075f, 0.56f, 0.036f), frame, Quaternion.Euler(0, 0, -24f));
            Rounded(blade, "Кромка створки", new Vector3(0, 0.066f, -0.169f),
                new Vector2(2.54f, 0.07f), 0.03f, 0.033f, amber);
            Label(root, "ЗАСЛОНКА", new Vector3(0, 3.55f, -0.14f), 0.055f, new Color32(255, 219, 151, 255));
            return new EncounterView(root, blade, lamp);
        }

        private EncounterView AddBoostStrip(Transform root)
        {
            Transform deck = Group(root, "Индукционная полоса", new Vector3(0, 0.016f, -2.05f));
            deck.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Rounded(deck, "Кожух полосы", Vector3.zero, new Vector2(2.74f, 4.65f), 0.045f, 0.32f, frame);
            Renderer lamp = null;
            for (int arrow = 0; arrow < 5; arrow++)
            {
                float z = -0.44f - arrow * 0.78f;
                Box(root, "Левый маркер форсажа", new Vector3(-0.37f, 0.052f, z),
                    new Vector3(0.86f, 0.028f, 0.13f), cyan, Quaternion.Euler(0, -30f, 0));
                lamp = Box(root, "Правый маркер форсажа", new Vector3(0.37f, 0.052f, z),
                    new Vector3(0.86f, 0.028f, 0.13f), cyan, Quaternion.Euler(0, 30f, 0));
            }
            Label(root, "ФОРСАЖ", new Vector3(0, 1.40f, 0.16f), 0.051f, new Color32(122, 245, 237, 255));
            return new EncounterView(root, lamp: lamp);
        }

        private Renderer Rounded(Transform parent, string name, Vector3 position, Vector2 size, float depth,
            float radius, Material material) =>
            AddMesh(parent, name, position, SweptMesh.Plate(size, depth, radius, Mathf.Min(depth * 0.3f, radius * 0.4f)), material);

        private Renderer AddMesh(Transform parent, string name, Vector3 position, Mesh mesh, Material material)
        {
            Transform part = Group(parent, name, position);
            meshes.Add(mesh);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            Configure(renderer, material);
            return renderer;
        }

        private void BuildFinish()
        {
            Transform dock = Group(track, "Sample unloading airlock", new Vector3(0, 0, route.FinishDistance));
            Box(dock, "Amber unloading line", new Vector3(0, 0.026f, 0f), new Vector3(11.57f, 0.046f, 0.65f), amber);
            Box(dock, "Dock floor", new Vector3(0, 0f, 5f), new Vector3(11.3f, 0.05f, 8.7f), steel);
            Box(dock, "Airlock lintel", new Vector3(0, 4.46f, 0f), new Vector3(11.85f, 0.93f, 0.94f), frame);
            Box(dock, "Amber header", new Vector3(0, 4.04f, -0.49f), new Vector3(11.3f, 0.085f, 0.065f), amber);
            Box(dock, "Inner pressure door", new Vector3(0, 2.8f, 12.5f), new Vector3(12.5f, 5.6f, 1.1f), frame);
            Box(dock, "Door inset", new Vector3(0, 2.45f, 11.91f), new Vector3(8.7f, 4.9f, 0.18f), steel);
            BuildArrival(dock, amber);
            Label(dock, "ВЫГРУЗКА ОБРАЗЦА", new Vector3(0, 4.47f, -0.5f), 0.082f, new Color32(255, 225, 176, 255));
            Label(dock, "К-17", new Vector3(0, 2.94f, 11.79f), 0.19f, new Color32(133, 188, 201, 255));
            for (int side = -1; side <= 1; side += 2)
            {
                Box(dock, "Dock jamb", new Vector3(side * 5.72f, 2.12f, 0), new Vector3(0.43f, 4.25f, 0.93f), frame);
                Box(dock, "Dock marker", new Vector3(side * 5.66f, 2.30f, -0.5f), new Vector3(0.18f, 3.31f, 0.07f), amber);
                Box(dock, "Pressure door lamp", new Vector3(side * 3.98f, 2.3f, 11.77f), new Vector3(0.19f, 3.46f, 0.08f), amber);
            }
        }

        private Material Coat(byte r, byte g, byte b, float emission = 0f, float ice = 0f) =>
            Coat(new Color32(r, g, b, 255), emission, ice);

        private Material Coat(Color color, float emission, float ice = 0f)
        {
            var material = new Material(shader) { color = color, enableInstancing = true };
            material.SetFloat("_Emission", emission);
            material.SetFloat("_Ice", ice);
            material.SetTexture("_IceMap", iceMap);
            material.SetTexture("_MetalMap", metalMap);
            materials.Add(material);
            return material;
        }

        private static void Configure(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        private static Renderer Box(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            Quaternion? rotation = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.transform.localRotation = rotation ?? Quaternion.identity;
            Renderer renderer = box.GetComponent<Renderer>();
            Configure(renderer, material);
            return renderer;
        }

        private void SteamVeil(Transform parent, int veil)
        {
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(plane.GetComponent<Collider>());
            plane.name = "Steam veil";
            plane.transform.SetParent(parent, false);
            plane.transform.localPosition = new Vector3(0f, 1.34f, 0f);
            plane.transform.localRotation = Quaternion.Euler(0f, veil * 60f, 0f);
            plane.transform.localScale = new Vector3(2.55f, 2.66f, 1f);
            Configure(plane.GetComponent<Renderer>(), steamLight);
        }

        private static void Pipe(Transform parent, string name, Vector3 start, Vector3 end, float radius, Material material)
        {
            GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(pipe.GetComponent<Collider>());
            pipe.name = name;
            pipe.transform.SetParent(parent, false);
            pipe.transform.localPosition = (start + end) * 0.5f;
            pipe.transform.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
            pipe.transform.localScale = new Vector3(radius * 2f, (end - start).magnitude * 0.5f, radius * 2f);
            Configure(pipe.GetComponent<Renderer>(), material);
        }

        private static void Label(Transform parent, string text, Vector3 position, float size, Color color)
        {
            TextMesh label = Group(parent, text, position).gameObject.AddComponent<TextMesh>();
            label.font = Resources.Load<Font>("Fonts/PT_Sans-Web-Bold");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.text = text;
            label.fontSize = 64;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
        }
    }
}
