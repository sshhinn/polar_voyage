using System.Collections.Generic;
using UnityEngine;

namespace PolarRun
{
    public sealed class TrackView
    {
        private readonly List<Material> materials = new List<Material>();
        private readonly Renderer[][] gateSignals = new Renderer[FlightModel.GateCount][];
        private readonly GateResult[] displayedResults = new GateResult[FlightModel.GateCount];
        private readonly Shader shader;
        private readonly Transform track;
        private readonly Material darkMetal;
        private readonly Material frost;
        private readonly Material litGate;
        private readonly Material passedGate;
        private readonly Material missedGate;
        private readonly Material standbyGate;
        private int displayedNextGate = -2;

        public TrackView(Transform parent, Color gateColor)
        {
            track = new GameObject("Ice mine course").transform;
            track.SetParent(parent, false);
            shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            darkMetal = Coating(new Color32(14, 30, 45, 255));
            frost = Coating(new Color32(28, 68, 90, 255));
            litGate = Coating(gateColor, 1.1f);
            passedGate = Coating(new Color32(70, 247, 145, 255), 0.8f);
            missedGate = Coating(new Color32(252, 85, 89, 255), 0.8f);
            standbyGate = Coating(new Color32(46, 123, 153, 255), 0.3f);

            BuildTunnel();
            for (int index = 0; index < FlightModel.GateCount; index++)
                AddGate(index);
            BuildFinish();
        }

        public void BuildCockpit(Transform cockpit)
        {
            Material trim = Coating(new Color32(36, 70, 84, 255));
            Material amber = Coating(new Color32(255, 186, 85, 255), 0.7f);
            Box(cockpit, "Instrument console", new Vector3(0, 0.32f, 1.34f), new Vector3(2.1f, 0.23f, 0.66f), darkMetal);
            Box(cockpit, "Console trim", new Vector3(0, 0.45f, 1.57f), new Vector3(1.94f, 0.035f, 0.055f), trim);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(cockpit, "Canopy bar", new Vector3(side * 1.14f, 0.83f, 1.42f),
                    new Vector3(0.09f, 0.97f, 0.16f), darkMetal)
                    .transform.localRotation = Quaternion.Euler(0, 0, -side * 12f);
                Box(cockpit, "Console status lamp", new Vector3(side * 0.89f, 0.46f, 1.45f),
                    new Vector3(0.23f, 0.028f, 0.10f), amber);
            }
        }

        public void RefreshGates(FlightModel flight)
        {
            for (int index = 0; index < FlightModel.GateCount; index++)
            {
                GateResult result = flight.Result(index);
                if (result == displayedResults[index] && index != flight.NextGate && index != displayedNextGate)
                    continue;

                Material material = result == GateResult.Cleared ? passedGate :
                    result == GateResult.Missed ? missedGate :
                    index == flight.NextGate ? litGate : standbyGate;
                foreach (Renderer signal in gateSignals[index])
                    signal.sharedMaterial = material;
                displayedResults[index] = result;
            }
            displayedNextGate = flight.NextGate;
        }

        public void Release()
        {
            foreach (Material material in materials)
                Object.Destroy(material);
        }

        private void BuildTunnel()
        {
            const float length = 575f;
            Box(track, "Sublevel road", new Vector3(0, -0.22f, 266), new Vector3(13, 0.42f, length), darkMetal);
            Box(track, "Ice ceiling", new Vector3(0, 7.5f, 265), new Vector3(16, 0.8f, length), frost);
            Material strip = Coating(new Color32(46, 217, 232, 255), 0.85f);
            Material lane = Coating(new Color32(100, 191, 203, 255), 0.25f);

            for (int side = -1; side <= 1; side += 2)
            {
                Box(track, "Tunnel wall", new Vector3(side * 7.26f, 3, 265), new Vector3(1.6f, 8, length), frost);
                Box(track, "Guide rail", new Vector3(side * 5.68f, 0.09f, 265), new Vector3(0.12f, 0.08f, length), strip);

                for (int z = -4; z < 540; z += 12)
                {
                    Box(track, "Lane dash", new Vector3(side * FlightModel.LaneWidth / 2f, 0.015f, z),
                        new Vector3(0.06f, 0.024f, 3.6f), lane);
                }
            }

            for (int segment = 0; segment < 28; segment++)
            {
                float z = segment * 20f + 9f;
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject rib = Box(track, "Steel rib", new Vector3(side * 5.82f, 3.3f, z),
                        new Vector3(0.26f, 7f, 0.4f), darkMetal);
                    rib.transform.localRotation = Quaternion.Euler(0, 0, side * 9f);
                    Box(track, "Rib lamp", new Vector3(side * 5.46f, 2.7f, z - 0.23f),
                        new Vector3(0.085f, 1.1f, 0.07f), strip);
                    float height = 2.1f + ((segment * 7 + side * 2 + 25) % 5) * 0.6f;
                    GameObject rock = Box(track, "Ice face", new Vector3(side * 6.32f, height / 2f, z + 5.7f),
                        new Vector3(2.6f, height, 9.2f), frost);
                    rock.transform.localRotation = Quaternion.Euler(0, segment * 39 % 70, side * (16f + segment % 4 * 7f));
                }
                Box(track, "Ceiling crossbeam", new Vector3(0, 6.7f, z),
                    new Vector3(12.2f, 0.30f, 0.45f), darkMetal);
            }
        }

        private void AddGate(int index)
        {
            var gate = new GameObject("Gate " + (index + 1)).transform;
            gate.SetParent(track, false);
            gate.localPosition = new Vector3(FlightModel.GateX(index), 0, FlightModel.GateZ(index));
            Box(gate, "Gate upright L", new Vector3(-1.46f, 1.43f, 0), new Vector3(0.23f, 2.86f, 0.28f), darkMetal);
            Box(gate, "Gate upright R", new Vector3(1.46f, 1.43f, 0), new Vector3(0.23f, 2.86f, 0.28f), darkMetal);
            Box(gate, "Gate crossbar", new Vector3(0, 3.04f, 0), new Vector3(3.12f, 0.31f, 0.3f), darkMetal);
            gateSignals[index] = new[]
            {
                Box(gate, "Left signal", new Vector3(-1.41f, 1.48f, -0.16f), new Vector3(0.082f, 2.68f, 0.08f), standbyGate).GetComponent<Renderer>(),
                Box(gate, "Right signal", new Vector3(1.41f, 1.48f, -0.16f), new Vector3(0.082f, 2.68f, 0.08f), standbyGate).GetComponent<Renderer>(),
                Box(gate, "Overhead signal", new Vector3(0, 3.01f, -0.17f), new Vector3(2.86f, 0.11f, 0.08f), standbyGate).GetComponent<Renderer>(),
                Box(gate, "Entry strip", new Vector3(0, 0.028f, -1.1f), new Vector3(2.74f, 0.045f, 0.2f), standbyGate).GetComponent<Renderer>()
            };
        }

        private void BuildFinish()
        {
            Material amber = Coating(new Color32(255, 187, 82, 255), 0.9f);
            Box(track, "Delivery line", new Vector3(0, 0.024f, FlightModel.FinishDistance),
                new Vector3(11.2f, 0.04f, 0.5f), amber);
            Box(track, "Dock header", new Vector3(0, 4.2f, FlightModel.FinishDistance + 0.2f),
                new Vector3(11.4f, 0.25f, 0.35f), amber);
        }

        private Material Coating(Color color, float emission = 0f)
        {
            var material = new Material(shader) { color = color };
            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            materials.Add(material);
            return material;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }
    }
}
