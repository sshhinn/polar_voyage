using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PolarRun
{
    public sealed class TrackView
    {
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Renderer[][] gateSignals = new Renderer[FlightModel.GateCount][];
        private readonly Transform parent;
        private Transform track;
        private FlightRoute route;
        private readonly Shader shader;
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
        private int displayedNextGate = -1;

        public TrackView(Transform parent, Color cueColor, FlightRoute initialRoute)
        {
            this.parent = parent;
            shader = Resources.Load<Shader>("PolarSurface");
            frame = Coat(24, 40, 56);
            steel = Coat(63, 87, 100);
            frost = Coat(27, 88, 130, ice: 1f);
            paleIce = Coat(42, 116, 153, ice: 1f);
            road = Coat(30, 53, 65);
            dash = Coat(106, 156, 169, 0.35f);
            cyan = Coat(51, 208, 221, 1.15f);
            amber = Coat(255, 180, 77, 1.17f);
            iceHazard = Coat(112, 73, 173, 0.62f, 1f);
            iceHazardEdge = Coat(223, 157, 255, 1.25f);
            brightGate = Coat(cueColor, 1.22f);
            clearedGate = Coat(67, 241, 150, 1.1f);
            missedGate = Coat(249, 94, 100, 1.1f);
            idleGate = Coat(68, 109, 127, 0.65f);

            SetRoute(initialRoute);
        }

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
            displayedNextGate = -1;
            track = Group(parent, route.Name, Vector3.zero);
            BuildTunnel();
            BuildLaunch();
            for (int index = 0; index < FlightModel.GateCount; index++)
                AddGate(index);
            for (int i = 0; i < route.IceCount; i++)
                AddIcePatch(route.GetIce(i));
            BuildFinish();
        }

        public void BuildCockpit(Transform cockpit)
        {
            Material interior = Coat(12, 21, 33);
            Material console = Coat(30, 48, 62);
            Box(cockpit, "Dashboard", new Vector3(0, 0.46f, 1.13f), new Vector3(2.78f, 0.25f, 0.78f), interior);
            Box(cockpit, "Dashboard bezel", new Vector3(0, 0.595f, 1.35f), new Vector3(2.70f, 0.055f, 0.36f), console);
            Box(cockpit, "Dashboard light", new Vector3(0, 0.621f, 1.52f), new Vector3(2.34f, 0.013f, 0.015f), cyan);
            Box(cockpit, "Canopy header", new Vector3(0, 2.26f, 1.45f), new Vector3(3.05f, 0.20f, 0.39f), interior);
            Box(cockpit, "Header trim", new Vector3(0, 2.14f, 1.32f), new Vector3(2.85f, 0.055f, 0.19f), console);
            for (int side = -1; side <= 1; side += 2)
            {
                Beam(cockpit, "Canopy upright", new Vector3(side * 1.43f, 0.45f, 1.22f),
                    new Vector3(side * 1.28f, 2.26f, 1.46f), 0.16f, 0.23f, interior);
                Beam(cockpit, "Canopy inner edge", new Vector3(side * 1.35f, 0.65f, 1.14f),
                    new Vector3(side * 1.21f, 2.08f, 1.34f), 0.023f, 0.023f, console);
                Box(cockpit, "Side housing", new Vector3(side * 1.17f, 0.60f, 1.05f), new Vector3(0.52f, 0.14f, 0.45f), console);
                for (int lamp = 0; lamp < 5; lamp++)
                    Box(cockpit, "Cabin status LED", new Vector3(side * (0.95f + lamp * 0.07f), 0.677f, 1.13f),
                        new Vector3(0.027f, 0.012f, 0.11f), lamp < 3 ? cyan : amber);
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
            }

            for (int segment = 0; segment * 16f < length; segment++)
            {
                float z = 16f * segment - 12f;
                Transform section = Group(track, "Tunnel section " + segment, new Vector3(0, 0, z));
                BuildIce(section, segment);
                bool station = segment < 3 || z > route.FinishDistance - 28f;
                if (segment % 2 == 0 || station)
                    BuildSupport(section, station ? amber : cyan);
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
            for (int side = -1; side <= 1; side += 2)
            {
                Box(section, "Support plinth", new Vector3(side * 5.53f, 0.45f, 0f), new Vector3(0.82f, 0.9f, 1.08f), frame);
                Beam(section, "Rib leg", new Vector3(side * 5.72f, 0.35f, 0), new Vector3(side * 5.55f, 4.3f, 0),
                    0.34f, 0.57f, steel);
                Beam(section, "Rib shoulder", new Vector3(side * 5.55f, 4.3f, 0), new Vector3(side * 3.42f, 6.03f, 0),
                    0.38f, 0.57f, steel);
                Box(section, "Light housing", new Vector3(side * 5.37f, 2.54f, -0.055f), new Vector3(0.25f, 1.61f, 0.46f), frame);
                Box(section, "Rib light", new Vector3(side * 5.36f, 2.54f, -0.299f), new Vector3(0.077f, 1.3f, 0.032f), lamp);
            }
            Box(section, "Rib crown", new Vector3(0, 6.03f, 0), new Vector3(6.99f, 0.37f, 0.58f), frame);
            Box(section, "Overhead strip", new Vector3(0, 5.80f, 0), new Vector3(2.55f, 0.058f, 0.17f), lamp);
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

        private void BuildFinish()
        {
            Transform dock = Group(track, "Sample unloading airlock", new Vector3(0, 0, route.FinishDistance));
            Box(dock, "Amber unloading line", new Vector3(0, 0.026f, 0f), new Vector3(11.57f, 0.046f, 0.65f), amber);
            Box(dock, "Dock floor", new Vector3(0, 0f, 5f), new Vector3(11.3f, 0.05f, 8.7f), steel);
            Box(dock, "Airlock lintel", new Vector3(0, 4.46f, 0f), new Vector3(11.85f, 0.93f, 0.94f), frame);
            Box(dock, "Amber header", new Vector3(0, 4.04f, -0.49f), new Vector3(11.3f, 0.085f, 0.065f), amber);
            Box(dock, "Inner pressure door", new Vector3(0, 2.8f, 12.5f), new Vector3(12.5f, 5.6f, 1.1f), frame);
            Box(dock, "Door inset", new Vector3(0, 2.45f, 11.91f), new Vector3(8.7f, 4.9f, 0.18f), steel);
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

        private static void Beam(Transform parent, string name, Vector3 from, Vector3 to, float width, float depth, Material material)
        {
            Vector3 direction = to - from;
            Box(parent, name, (from + to) * 0.5f, new Vector3(width, direction.magnitude, depth), material,
                Quaternion.FromToRotation(Vector3.up, direction));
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
