using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PolarRun
{
    internal enum CabinAction { None, Start, Shield, Pause, Recenter }

    internal sealed class CabinConsole
    {
        private sealed class Key
        {
            public CabinAction Action;
            public Transform Root;
            public Transform Cap;
            public Renderer Surface;
            public TextMesh Label;
            public Material Idle;
            public float Pressed;
        }

        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Key> keys = new List<Key>();
        private readonly Renderer[] gateLights = new Renderer[FlightModel.GateCount];
        private readonly Renderer[] hullLights = new Renderer[FlightModel.MaxHull];
        private readonly Renderer[] gripLights = new Renderer[2];
        private readonly Renderer[] laneLights = new Renderer[3];
        private readonly Font font = Resources.Load<Font>("Fonts/PT_Sans-Web-Bold");
        private readonly Font mono = Resources.Load<Font>("Fonts/IBMPlexMono-SemiBold");
        private readonly Material shell, trim, dark, rubber, teal, amber, green, red, off;
        private readonly Material textMaterial, monoMaterial;
        private readonly Transform yoke;
        private readonly Transform meterNeedle;
        private readonly Transform pointer;
        private readonly Transform pointerTip;
        private readonly TextMesh heading, notice, speed, timer, status, controls;
        private readonly Renderer warningStrip;
        private Key hovered;
        private float roll;
        private float pull;
        private float flashTime;

        public CabinConsole(Transform cockpit)
        {
            var surface = Resources.Load<Shader>("PolarSurface");
            var gunmetal = Resources.Load<Texture2D>("SurfaceTextures/Gunmetal");
            shell = Material(surface, gunmetal, new Color32(33, 54, 68, 255));
            trim = Material(surface, gunmetal, new Color32(106, 151, 165, 255), 0.28f);
            dark = Material(surface, gunmetal, new Color32(8, 24, 34, 255));
            rubber = Material(surface, gunmetal, new Color32(21, 33, 37, 255));
            teal = Material(surface, gunmetal, new Color32(60, 242, 226, 255), 1.18f);
            amber = Material(surface, gunmetal, new Color32(255, 190, 84, 255), 1.16f);
            green = Material(surface, gunmetal, new Color32(115, 245, 169, 255), 1.12f);
            red = Material(surface, gunmetal, new Color32(255, 86, 74, 255), 1.20f);
            off = Material(surface, gunmetal, new Color32(38, 72, 81, 255), 0.53f);

            Shader fontShader = Resources.Load<Shader>("PolarCabinText");
            textMaterial = new Material(fontShader);
            monoMaterial = new Material(fontShader);
            materials.Add(textMaterial);
            materials.Add(monoMaterial);
            textMaterial.mainTexture = font.material.mainTexture;
            monoMaterial.mainTexture = mono.material.mainTexture;
            Font.textureRebuilt += OnFontRebuilt;
            BuildShell(cockpit);
            Transform display = Group(cockpit, "Компьютер К-17", new Vector3(0, 0.91f, 1.52f));
            Plate(display, "Корпус компьютера", Vector3.zero, 1.52f, 0.38f, 0.15f, 0.11f, shell);
            Plate(display, "Рамка компьютера", new Vector3(0, 0, -0.074f), 1.45f, 0.324f, 0.034f, 0.077f, trim);
            Plate(display, "Стекло приборов", new Vector3(0, 0, -0.093f), 1.39f, 0.278f, 0.022f, 0.061f, dark);
            heading = Label(display, "Навигация", new Vector3(0, 0.080f, -0.11f), 0.0086f);
            notice = Label(display, "Сообщение", new Vector3(0, 0.015f, -0.11f), 0.0058f);
            warningStrip = Plate(display, "Сигнал столкновения", new Vector3(0, -0.112f, -0.105f), 0.45f, 0.008f, 0.01f, 0.0039f, off);
            for (int i = 0; i < gateLights.Length; i++)
                gateLights[i] = Plate(display, "Ворота " + (i + 1), new Vector3((i - 3.5f) * 0.065f, -0.064f, -0.109f),
                    0.048f, 0.022f, 0.014f, 0.008f, off);
            for (int i = 0; i < laneLights.Length; i++)
                laneLights[i] = Plate(display, "Полоса " + (i + 1), new Vector3(0.52f + (i - 1) * 0.055f, -0.066f, -0.111f),
                    0.035f, 0.026f, 0.019f, 0.009f, off);
            for (int i = 0; i < hullLights.Length; i++)
                hullLights[i] = Plate(display, "Корпус " + (i + 1), new Vector3(-0.54f + (i - 1) * 0.049f, -0.066f, -0.111f),
                    0.029f, 0.026f, 0.019f, 0.009f, green);

            Transform dial = Gauge(cockpit, "Спидометр", new Vector3(-0.94f, 0.96f, 1.58f));
            speed = Label(dial, "Скорость", new Vector3(0, -0.046f, -0.079f), 0.0105f, mono);
            Label(dial, "м/с", new Vector3(0, -0.111f, -0.079f), 0.0045f, mono).text = "М/С";
            meterNeedle = Group(dial, "Стрелка", new Vector3(0, -0.004f, -0.082f));
            Plate(meterNeedle, "Стрелка тахометра", new Vector3(0, 0.043f, 0), 0.011f, 0.083f, 0.008f, 0.0053f, teal);
            Transform clock = Gauge(cockpit, "Таймер шлюза", new Vector3(0.94f, 0.96f, 1.58f));
            timer = Label(clock, "Время", new Vector3(0, 0.003f, -0.079f), 0.014f, mono);
            Label(clock, "Шлюз", new Vector3(0, -0.08f, -0.079f), 0.0044f).text = "ШЛЮЗ";

            AddKey(cockpit, CabinAction.Start, "СТАРТ", -0.67f, 0.76f, teal);
            AddKey(cockpit, CabinAction.Shield, "ЩИТ", 0.67f, 0.76f, teal);
            AddKey(cockpit, CabinAction.Pause, "ПАУЗА", -1.02f, 0.76f, amber);
            AddKey(cockpit, CabinAction.Recenter, "ЦЕНТР", 1.02f, 0.76f, off);

            Transform readout = Group(cockpit, "Подсказка пилоту", new Vector3(0, 0.669f, 1.48f));
            Plate(readout, "Плашка состояния", Vector3.zero, 1.04f, 0.095f, 0.035f, 0.041f, dark);
            controls = Label(readout, "Управление", new Vector3(0, 0.018f, -0.02f), 0.0042f);
            status = Label(readout, "Кресло и щит", new Vector3(0, -0.021f, -0.02f), 0.0037f, mono);

            Transform steeringColumn = Group(cockpit, "Колонка штурвала", new Vector3(0, 0.682f, 0.96f));
            Plate(steeringColumn, "Шарнир", new Vector3(0, 0, 0.18f), 0.26f, 0.22f, 0.36f, 0.09f, trim);
            yoke = Group(steeringColumn, "Двуручный штурвал", new Vector3(0, 0.075f, 0));
            BuildYoke(yoke);

            pointer = Group(cockpit, "Луч взаимодействия", Vector3.zero);
            Plate(pointer, "Луч", new Vector3(0, 0, 0.5f), 0.005f, 0.005f, 1f, 0.0024f, teal);
            pointerTip = Group(cockpit, "Метка кнопки", Vector3.zero);
            Plate(pointerTip, "Кольцо цели", Vector3.zero, 0.030f, 0.030f, 0.009f, 0.014f, teal);
            HidePointer();
        }

        private void BuildShell(Transform cockpit)
        {
            Transform deck = Group(cockpit, "Обтекаемая приборная панель", new Vector3(0, 0.52f, 1.304f));
            deck.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            Plate(deck, "Кожух приборов", Vector3.zero, 2.71f, 0.40f, 0.61f, 0.191f, shell);
            Plate(deck, "Окантовка панели", new Vector3(0, 0.027f, -0.267f), 2.65f, 0.28f, 0.108f, 0.133f, trim);
            Plate(deck, "Амортизирующая накладка", new Vector3(0, 0.024f, -0.325f), 2.59f, 0.195f, 0.098f, 0.094f, dark);

            Vector3[] arch = {
                new Vector3(-1.32f, 0.48f, 1.23f), new Vector3(-1.37f, 0.96f, 1.29f),
                new Vector3(-1.37f, 1.46f, 1.51f), new Vector3(-1.24f, 1.9f, 1.67f),
                new Vector3(-1.02f, 2.16f, 1.72f), new Vector3(-0.58f, 2.29f, 1.73f),
                new Vector3(0f, 2.32f, 1.74f), new Vector3(0.58f, 2.29f, 1.73f),
                new Vector3(1.02f, 2.16f, 1.72f), new Vector3(1.24f, 1.9f, 1.67f),
                new Vector3(1.37f, 1.46f, 1.51f), new Vector3(1.37f, 0.96f, 1.29f),
                new Vector3(1.32f, 0.48f, 1.23f)
            };
            Tube(cockpit, "Свод капсулы", arch, 0.106f, shell);
            var trimPath = new Vector3[arch.Length];
            for (int i = 0; i < arch.Length; i++)
                trimPath[i] = new Vector3(arch[i].x * 0.985f, arch[i].y - 0.023f, arch[i].z - 0.083f);
            Tube(cockpit, "Подсвеченный уплотнитель", trimPath, 0.017f, teal);
            Transform badge = Group(cockpit, "Название капсулы", new Vector3(0, 2.255f, 1.66f));
            Plate(badge, "Верхняя панель", Vector3.zero, 0.72f, 0.10f, 0.09f, 0.043f, dark);
            Label(badge, "Маркировка", new Vector3(0, 0, -0.048f), 0.0058f).text = "ПОЛЯРНЫЙ РЕЙС";

            for (int side = -1; side <= 1; side += 2)
            {
                Transform pod = Group(cockpit, "Бортовой кожух", new Vector3(side * 1.20f, 0.53f, 0.91f));
                pod.localRotation = Quaternion.Euler(-12f, side * 21f, side * 12f);
                Plate(pod, "Литая панель", Vector3.zero, 0.40f, 0.27f, 0.58f, 0.127f, shell);
                Plate(pod, "Рамка воздуховода", new Vector3(0, 0.035f, -0.275f), 0.32f, 0.145f, 0.074f, 0.069f, trim);
                for (int i = 0; i < 5; i++)
                    Plate(pod, "Пластина дефлектора", new Vector3((i - 2) * 0.047f, 0.036f, -0.313f), 0.016f, 0.087f, 0.013f, 0.0077f, dark);
                for (int i = 0; i < 3; i++)
                    Plate(cockpit, "Винт фланца", new Vector3(side * (1.07f + 0.058f * i), 0.478f, 1.035f),
                        0.033f, 0.033f, 0.027f, 0.014f, trim);
            }
        }

        private void BuildYoke(Transform root)
        {
            Plate(root, "Ступица", Vector3.zero, 0.245f, 0.139f, 0.111f, 0.061f, shell);
            Plate(root, "Крышка ступицы", new Vector3(0, 0, -0.05f), 0.20f, 0.098f, 0.032f, 0.042f, trim);
            Label(root, "Маркировка штурвала", new Vector3(0, 0, -0.069f), 0.0053f).text = "К-17";
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3[] arm = {
                    new Vector3(side * 0.06f, 0, 0.025f), new Vector3(side * 0.15f, -0.026f, 0.008f),
                    new Vector3(side * 0.24f, -0.046f, -0.018f), new Vector3(side * 0.30f, -0.023f, -0.049f),
                    new Vector3(side * 0.322f, 0.044f, -0.072f), new Vector3(side * 0.317f, 0.105f, -0.071f)
                };
                Tube(root, "Рог штурвала", arm, 0.029f, trim);
                var grip = new[] { arm[3], arm[4], arm[5] + new Vector3(0, 0.020f, 0.005f) };
                Tube(root, "Прорезиненная рукоять", grip, 0.046f, rubber);
                for (int ridge = 0; ridge < 4; ridge++)
                    Plate(root, "Насечка хвата", new Vector3(side * 0.319f, 0.007f + ridge * 0.021f, -0.112f),
                        0.054f, 0.010f, 0.012f, 0.0048f, shell);
                int index = side < 0 ? 0 : 1;
                gripLights[index] = Plate(root, "Датчик хвата", new Vector3(side * 0.316f, 0.109f, -0.096f),
                    0.055f, 0.030f, 0.032f, 0.014f, off);
            }
        }

        private Transform Gauge(Transform parent, string name, Vector3 position)
        {
            Transform dial = Group(parent, name, position);
            Plate(dial, "Круглый литой корпус", Vector3.zero, 0.360f, 0.36f, 0.12f, 0.171f, shell);
            Plate(dial, "Обод прибора", new Vector3(0, 0, -0.057f), 0.338f, 0.338f, 0.033f, 0.160f, trim);
            Plate(dial, "Циферблат", new Vector3(0, 0, -0.072f), 0.300f, 0.300f, 0.012f, 0.146f, dark);
            for (int tick = 0; tick <= 12; tick++)
            {
                float angle = (-125 + 250f * tick / 12f) * Mathf.Deg2Rad;
                Renderer mark = Plate(dial, "Риска", new Vector3(Mathf.Sin(angle) * 0.116f, Mathf.Cos(angle) * 0.116f, -0.083f),
                    0.008f, tick % 3 == 0 ? 0.026f : 0.014f, 0.006f, 0.0035f, tick >= 10 ? amber : teal);
                mark.transform.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
            }
            return dial;
        }

        private void AddKey(Transform parent, CabinAction action, string title, float x, float y, Material idle)
        {
            Transform root = Group(parent, title, new Vector3(x, y, 1.30f));
            root.localRotation = Quaternion.Euler(-11f, -x * 15f, 0);
            Plate(root, "Гнездо клавиши", Vector3.zero, 0.27f, 0.133f, 0.122f, 0.053f, shell);
            Plate(root, "Обод клавиши", new Vector3(0, 0, -0.058f), 0.244f, 0.110f, 0.043f, 0.049f, trim);
            Transform cap = Group(root, "Ход клавиши", new Vector3(0, 0, -0.090f));
            Renderer surface = Plate(cap, "Колпачок", Vector3.zero, 0.221f, 0.092f, 0.043f, 0.042f, idle);
            Plate(cap, "Табличка", new Vector3(0, 0, -0.022f), 0.177f, 0.054f, 0.011f, 0.023f, dark);
            TextMesh label = Label(cap, "Надпись", new Vector3(0, 0, -0.030f), 0.0055f);
            label.text = title;
            keys.Add(new Key { Action = action, Root = root, Cap = cap, Surface = surface, Label = label, Idle = idle });
        }

        public CabinAction Point(Ray ray, bool click, bool visible)
        {
            hovered = null;
            float closest = 2.8f;
            foreach (Key key in keys)
            {
                Transform frame = key.Root;
                var local = new Ray(frame.InverseTransformPoint(ray.origin), frame.InverseTransformDirection(ray.direction));
                var bounds = new Bounds(new Vector3(0, 0, -0.089f), new Vector3(0.25f, 0.115f, 0.08f));
                if (!bounds.IntersectRay(local, out float distance) || distance >= closest)
                    continue;
                hovered = key;
                closest = distance;
            }
            pointer.gameObject.SetActive(visible);
            pointerTip.gameObject.SetActive(visible && hovered != null);
            if (visible)
            {
                pointer.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction));
                pointer.localScale = new Vector3(1f, 1f, hovered == null ? 0.50f : closest);
                pointerTip.SetPositionAndRotation(ray.GetPoint(closest - 0.006f), pointer.rotation);
            }
            if (!click || hovered == null)
                return CabinAction.None;
            hovered.Pressed = 0.16f;
            return hovered.Action;
        }

        public void HidePointer()
        {
            hovered = null;
            pointer.gameObject.SetActive(false);
            pointerTip.gameObject.SetActive(false);
        }

        public void Press(CabinAction action)
        {
            foreach (Key key in keys)
                if (key.Action == action)
                    key.Pressed = 0.16f;
        }

        public void Impact() => flashTime = 0.32f;

        public void Update(FlightModel flight, CabinMotion motion, float steer, float throttle,
            bool leftGrip, bool rightGrip, bool vr, string chair, string vest, bool showGateNotice)
        {
            float dt = Time.unscaledDeltaTime;
            roll = Mathf.Lerp(roll, -steer * 31f, 1f - Mathf.Exp(-dt * 17f));
            pull = Mathf.Lerp(pull, throttle * 12f, 1f - Mathf.Exp(-dt * 14f));
            yoke.SetLocalPositionAndRotation(new Vector3(0, 0.075f, throttle * 0.033f), Quaternion.Euler(pull, 0, roll));
            gripLights[0].sharedMaterial = leftGrip ? green : off;
            gripLights[1].sharedMaterial = rightGrip ? green : off;
            flashTime = Mathf.Max(0, flashTime - dt);
            warningStrip.sharedMaterial = flashTime > 0 ? red : flight.ShieldTime > 0 ? green : off;

            VisorReadout data = FlightText.Visor(flight, showGateNotice);
            Set(heading, data.Heading);
            Set(notice, data.Message);
            notice.characterSize = 0.0058f * Mathf.Min(1f, 49f / Mathf.Max(1f, data.Message.Length));
            notice.color = data.Caution ? new Color32(255, 190, 105, 255) : new Color32(119, 236, 220, 255);
            Set(speed, flight.Speed.ToString("00"));
            Set(timer, Mathf.CeilToInt(flight.TimeLeft).ToString("00"));
            timer.color = flight.TimeLeft <= 10f ? new Color32(255, 139, 94, 255) : Color.white;
            meterNeedle.localRotation = Quaternion.Euler(0, 0, 110f - Mathf.Clamp01(flight.Speed / FlightModel.BoostSpeed) * 220f);
            string hint = vr ? "ХВАТ ОБЕИМИ РУКАМИ · ПОВОРОТ / ТОЛЧОК" : "A/D ПОЛОСА · W/S ТЯГА · E ЩИТ";
            string summary = flight.Phase == FlightPhase.Ready ? "МИНИМУМ 6/8 ВОРОТ · ФИНИШ У ЯНТАРНОЙ ЛИНИИ" :
                flight.Phase == FlightPhase.Complete ? $"ВОРОТА {flight.GatesCleared}/8 · КОРПУС {flight.Hull}/3 · {flight.Elapsed:0.0} С" : hint;
            Set(controls, summary);
            Set(status, $"{FlightText.ShieldStatus(flight)} · {chair} {motion.Pitch:+0;-0;0}° · ЖИЛЕТ {vest}");
            for (int i = 0; i < gateLights.Length; i++)
                gateLights[i].sharedMaterial = flight.Result(i) == GateResult.Cleared ? green :
                    flight.Result(i) == GateResult.Missed ? red : flight.NextGate == i ? teal : off;
            for (int i = 0; i < hullLights.Length; i++)
                hullLights[i].sharedMaterial = i < flight.Hull ? green : red;
            int targetLane = flight.HasNextGate ? flight.Route.GateLane(flight.NextGate) + 1 : -1;
            for (int i = 0; i < laneLights.Length; i++)
                laneLights[i].sharedMaterial = i == targetLane ? teal : i == flight.Lane + 1 ? trim : off;

            foreach (Key key in keys)
            {
                key.Pressed = Mathf.Max(0, key.Pressed - dt);
                key.Cap.localPosition = new Vector3(0, 0, key.Pressed > 0f ? -0.068f : -0.090f);
                key.Surface.sharedMaterial = key == hovered ? green :
                    key.Action == CabinAction.Shield && flight.ShieldTime > 0f ? green : key.Idle;
                if (key.Action == CabinAction.Start)
                    Set(key.Label, flight.Phase == FlightPhase.Complete ? flight.Delivered ? "ДАЛЕЕ" : "ПОВТОР" : "СТАРТ");
                if (key.Action == CabinAction.Pause)
                    Set(key.Label, flight.Phase == FlightPhase.Paused ? "ДАЛЕЕ" : "ПАУЗА");
            }
        }

        public void Release()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            foreach (Mesh mesh in meshes)
                Object.Destroy(mesh);
            foreach (Material material in materials)
                Object.Destroy(material);
        }

        private void OnFontRebuilt(Font changed)
        {
            if (changed == font)
                textMaterial.mainTexture = font.material.mainTexture;
            else if (changed == mono)
                monoMaterial.mainTexture = mono.material.mainTexture;
        }

        private Material Material(Shader shader, Texture2D texture, Color color, float emission = 0)
        {
            var material = new Material(shader) { color = color };
            material.SetFloat("_Cabin", 1);
            material.SetFloat("_Emission", emission);
            material.SetTexture("_MetalMap", texture);
            materials.Add(material);
            return material;
        }

        private Renderer Plate(Transform parent, string name, Vector3 pos, float w, float h, float depth, float radius, Material material) =>
            Mount(parent, name, pos, SweptMesh.Plate(new Vector2(w, h), depth, radius, Mathf.Min(depth * 0.36f, radius * 0.54f)), material);

        private void Tube(Transform parent, string name, Vector3[] path, float radius, Material material) =>
            Mount(parent, name, Vector3.zero, SweptMesh.Tube(path, radius), material);

        private Renderer Mount(Transform parent, string name, Vector3 pos, Mesh mesh, Material material)
        {
            meshes.Add(mesh);
            Transform item = Group(parent, name, pos);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private TextMesh Label(Transform parent, string name, Vector3 pos, float size, Font face = null)
        {
            Transform item = Group(parent, name, pos);
            TextMesh label = item.gameObject.AddComponent<TextMesh>();
            label.font = face == null ? font : face;
            item.GetComponent<MeshRenderer>().sharedMaterial = face == mono ? monoMaterial : textMaterial;
            label.fontSize = 84;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color32(225, 251, 250, 255);
            return label;
        }

        private static void Set(TextMesh label, string value)
        {
            if (label.text != value)
                label.text = value;
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            Transform item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }
    }
}
