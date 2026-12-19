using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PolarRun
{
    internal enum CabinAction { None, Start, Shield, Pause, Recenter, Previous, Next, Depart, Hangar, Sound, Chair, Power, Vest, TestVest, Retry, Exit }

    internal sealed partial class CabinConsole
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
        private readonly Transform yoke, steeringColumn;
        private readonly Transform meterNeedle;
        private readonly Transform pointer;
        private readonly Transform pointerTip;
        private readonly TextMesh heading, notice, speed, timer, status, controls;
        private readonly Renderer warningStrip;
        private Key hovered;
        private float roll;
        private float pull;
        private float flashTime;
        private CabinAction pending;
        private float confirmTime, testTime;
        public string VestPreview { get; set; } = string.Empty;
        private bool sending;
        private bool playerOnline;

        public void CancelConfirmation()
        {
            confirmTime = 0f;
            pending = CabinAction.None;
        }

        // Two separate trigger presses prevent accidentally arming the motion platform.
        private CabinAction Confirm(CabinAction action)
        {
            if ((action == CabinAction.Chair && !sending || action == CabinAction.Exit) &&
                (pending != action || confirmTime <= 0f))
            {
                pending = action;
                confirmTime = 4f;
                return CabinAction.None;
            }
            CancelConfirmation();
            if (action == CabinAction.TestVest)
            {
                if (testTime > 0) return CabinAction.None;
                testTime = 1.5f;
                if (!playerOnline) return CabinAction.None;
            }
            return action;
        }

        public CabinConsole(Transform cockpit, Transform world)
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
            BuildHangar(world, Material(surface, gunmetal, new Color32(143, 166, 255, 255), 1.17f));
            BuildShell(cockpit);
            Transform display = Group(cockpit, "Компьютер К-17", new Vector3(0, 0.91f, 1.52f));
            Plate(display, "Корпус компьютера", Vector3.zero, 1.52f, 0.38f, 0.15f, 0.11f, shell);
            Plate(display, "Рамка компьютера", new Vector3(0, 0, -0.074f), 1.45f, 0.324f, 0.034f, 0.077f, trim);
            Plate(display, "Стекло приборов", new Vector3(0, 0, -0.093f), 1.39f, 0.278f, 0.022f, 0.061f, dark);
            heading = Label(display, "Навигация", new Vector3(0, 0.080f, -0.11f), 0.0086f);
            notice = Label(display, "Сообщение", new Vector3(0, 0.015f, -0.11f), 0.0058f);
            warningStrip = Plate(display, "Сигнал столкновения", new Vector3(0, -0.151f, -0.112f), 0.45f, 0.008f, 0.01f, 0.0039f, off);
            for (int i = 0; i < gateLights.Length; i++)
                gateLights[i] = Plate(display, "Ворота " + (i + 1), new Vector3((i - 3.5f) * 0.065f, -0.042f, -0.109f),
                    0.048f, 0.022f, 0.014f, 0.008f, off);
            for (int i = 0; i < laneLights.Length; i++)
                laneLights[i] = Plate(display, "Полоса " + (i + 1), new Vector3(0.52f + (i - 1) * 0.055f, -0.042f, -0.111f),
                    0.035f, 0.026f, 0.019f, 0.009f, off);
            for (int i = 0; i < hullLights.Length; i++)
                hullLights[i] = Plate(display, "Корпус " + (i + 1), new Vector3(-0.54f + (i - 1) * 0.049f, -0.042f, -0.111f),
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
            AddKey(cockpit, CabinAction.Recenter, "ЦЕНТР", 1.02f, 0.715f, off);

            AddKey(cockpit, CabinAction.Chair, "КРЕСЛО", -0.49f, 2.055f, off, 1.54f);
            AddKey(cockpit, CabinAction.Power, "СИЛА", -0.795f, 2.055f, off, 1.54f);
            AddKey(cockpit, CabinAction.Vest, "ЖИЛЕТ", 0.49f, 2.055f, off, 1.54f);
            AddKey(cockpit, CabinAction.TestVest, "ТЕСТ", 0.795f, 2.055f, off, 1.54f);
            AddKey(cockpit, CabinAction.Retry, "ПОВТОР", -1.02f, 0.715f, off);
            AddKey(cockpit, CabinAction.Exit, "ВЫХОД", 0, 0.798f, off, 1.09f);
            AddKey(cockpit, CabinAction.Sound, "ЗВУК", -1.02f, 0.715f, off);
            AddKey(cockpit, CabinAction.Previous, "ВЛЕВО", -0.61f, 0.73f, teal);
            AddKey(cockpit, CabinAction.Next, "ВПРАВО", 0.61f, 0.73f, teal);
            AddKey(cockpit, CabinAction.Depart, "ЗАПУСК", 0f, 0.798f, amber, 1.09f);
            AddKey(cockpit, CabinAction.Hangar, "АНГАР", 0.67f, 0.76f, amber);

            controls = Label(display, "Управление", new Vector3(0, -0.079f, -0.110f), 0.0047f);
            status = Label(display, "Кресло и щит", new Vector3(0, -0.118f, -0.111f), 0.0043f, mono);

            steeringColumn = Group(cockpit, "Колонка штурвала", new Vector3(0, 0.682f, 0.96f));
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
            Transform badge = Group(cockpit, "Название капсулы", new Vector3(0, 2.14f, 1.66f));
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

        private void AddKey(Transform parent, CabinAction action, string title, float x, float y, Material idle, float depth = 1.30f)
        {
            Transform root = Group(parent, title, new Vector3(x, y, depth));
            root.localRotation = Quaternion.Euler(y > 1.25f ? -22f : 18f, x * 27f, 0);
            Plate(root, "Гнездо клавиши", Vector3.zero, 0.27f, 0.133f, 0.122f, 0.053f, shell);
            Plate(root, "Обод клавиши", new Vector3(0, 0, -0.058f), 0.244f, 0.110f, 0.043f, 0.049f, trim);
            Transform cap = Group(root, "Ход клавиши", new Vector3(0, 0, -0.090f));
            Renderer surface = Plate(cap, "Колпачок", Vector3.zero, 0.221f, 0.092f, 0.043f, 0.042f, idle);
            Plate(cap, "Табличка", new Vector3(0, 0, -0.022f), 0.177f, 0.054f, 0.011f, 0.023f, dark);
            TextMesh label = Label(cap, "Надпись", new Vector3(0, 0, -0.030f), 0.0055f);
            label.text = title;
            root.gameObject.SetActive(action == CabinAction.Previous || action == CabinAction.Next ||
                action == CabinAction.Depart || action == CabinAction.Sound || action == CabinAction.Recenter);
            keys.Add(new Key { Action = action, Root = root, Cap = cap, Surface = surface, Label = label, Idle = idle });
        }

        public CabinAction Point(Ray ray, bool click, bool visible)
        {
            hovered = null;
            float closest = 2.8f;
            foreach (Key key in keys)
            {
                if (!key.Root.gameObject.activeSelf)
                    continue;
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
            return Confirm(hovered.Action);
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

        public void Update(FlightModel flight, float steer, float throttle,
            bool leftGrip, bool rightGrip, bool vr, bool muted, string chair, float strength, bool chairOn, bool vestOn, bool connected, bool showGateNotice)
        {
            RefreshHangar(flight);
            bool menu = flight.Phase == FlightPhase.Ready;
            bool canReturn = flight.Phase == FlightPhase.Paused || flight.Phase == FlightPhase.Complete;
            float dt = Time.unscaledDeltaTime;
            sending = chairOn;
            playerOnline = connected;
            confirmTime = Mathf.Max(0, confirmTime - dt);
            testTime = Mathf.Max(0, testTime - dt);
            if (confirmTime == 0 || flight.Launching || flight.Phase == FlightPhase.Flying)
                CancelConfirmation();
            string vest = connected ? "СВЯЗЬ" : vestOn ? "ПОИСК" : "ВЫКЛ";
            steeringColumn.localPosition = new Vector3(0, menu || canReturn ? 0.555f : 0.682f, 0.96f);
            roll = Mathf.Lerp(roll, -steer * 31f, 1f - Mathf.Exp(-dt * 17f));
            pull = Mathf.Lerp(pull, throttle * 12f, 1f - Mathf.Exp(-dt * 14f));
            yoke.SetLocalPositionAndRotation(new Vector3(0, 0.075f, throttle * 0.033f), Quaternion.Euler(pull, 0, roll));
            gripLights[0].sharedMaterial = leftGrip ? green : off;
            gripLights[1].sharedMaterial = rightGrip ? green : off;
            flashTime = Mathf.Max(0, flashTime - dt);
            warningStrip.sharedMaterial = flashTime > 0 ? red : flight.ShieldTime > 0 ? green : off;

            VisorReadout data = FlightText.Visor(flight, showGateNotice);
            if (pending == CabinAction.Chair)
                data = new VisorReadout("ВКЛЮЧИТЬ КРЕСЛО?", "Для подтверждения нажмите КРЕСЛО ещё раз", true);
            else if (pending == CabinAction.Exit)
                data = new VisorReadout("ЗАВЕРШИТЬ ИГРУ?", "Для подтверждения нажмите ВЫХОД ещё раз", true);
            else if (testTime > 0f && (menu || canReturn))
                data = new VisorReadout("ТЕСТ ЖИЛЕТА", connected ? VestPreview :
                    vestOn ? "Нет связи с bHaptics Player" : "Нажмите ЖИЛЕТ для подключения", !connected);
            Set(heading, data.Heading);
            Set(notice, data.Message);
            notice.characterSize = 0.0058f * Mathf.Min(1f, 49f / Mathf.Max(1f, data.Message.Length));
            notice.color = data.Caution ? new Color32(255, 190, 105, 255) : new Color32(119, 236, 220, 255);
            Set(speed, flight.Speed.ToString("00"));
            Set(timer, Mathf.CeilToInt(flight.TimeLeft).ToString("00"));
            timer.color = flight.TimeLeft <= 10f ? new Color32(255, 139, 94, 255) : Color.white;
            meterNeedle.localRotation = Quaternion.Euler(0, 0, 110f - Mathf.Clamp01(flight.Speed / FlightModel.BoostSpeed) * 220f);
            string hint = vr ? "ДВА ХВАТА · ТЯГА ВПЕРЁД · ЛЕВЫЙ КУРОК ЩИТ" : "A/D ПОЛОСА · W/S ТЯГА · E ЩИТ";
            string summary = menu ? (vr ? "СТИК  ВЫБОР · КУРОК  КНОПКИ · A  СТАРТ" : "A / D   ВЫБОР     ·     ПРОБЕЛ   СТАРТ") :
                flight.Phase == FlightPhase.Paused ? (vr ? "A  ПРОДОЛЖИТЬ · КУРОК  КНОПКИ" :
                    "ПРОБЕЛ   ПРОДОЛЖИТЬ     ·     H   АНГАР") :
                flight.Phase == FlightPhase.Complete ? $"ВОРОТА {flight.GatesCleared}/8 · КОРПУС {flight.Hull}/3 · {flight.Elapsed:0.0} С" : hint;
            if (hovered != null && (menu || canReturn) && pending == CabinAction.None && testTime <= 0)
                summary = hovered.Action switch
                {
                    CabinAction.Power => "СИЛА НАКЛОНА КРЕСЛА · 25 / 50 / 75 %",
                    CabinAction.Chair => chairOn ? "ОТКЛЮЧИТЬ КРЕСЛО" : "КРЕСЛО · ПОДТВЕРДИТЕ ДВОЙНЫМ НАЖАТИЕМ",
                    CabinAction.TestVest => "СЛЕДУЮЩИЙ ИЗ СЕМИ ЭФФЕКТОВ",
                    CabinAction.Vest => vestOn ? "ОТКЛЮЧИТЬ ЖИЛЕТ" : "ПОДКЛЮЧИТЬ ЖИЛЕТ",
                    _ => summary
                };
            Set(controls, summary);
            Set(status, menu ? $"6/8 ВОРОТ · 45 С · КРЕСЛО {chair} · ЖИЛЕТ {vest}" :
                $"{FlightText.ShieldStatus(flight)} · КРЕСЛО {chair} {flight.Pitch:+0;-0;0}° · ЖИЛЕТ {vest}");
            for (int i = 0; i < gateLights.Length; i++)
                gateLights[i].sharedMaterial = menu ? (i < 6 ? teal : off) : flight.Result(i) == GateResult.Cleared ? green :
                    flight.Result(i) == GateResult.Missed ? red : flight.NextGate == i ? teal : off;
            for (int i = 0; i < hullLights.Length; i++)
                hullLights[i].sharedMaterial = menu ? (i < flight.CompletedCount ? green : i == flight.CompletedCount ? amber : red) :
                    i < flight.Hull ? green : red;
            int targetLane = flight.HasNextGate ? flight.Route.GateLane(flight.NextGate) + 1 : -1;
            for (int i = 0; i < laneLights.Length; i++)
                laneLights[i].sharedMaterial = menu ? (i == flight.Sector ? amber : off) : i == targetLane ? teal : i == flight.Lane + 1 ? trim : off;

            foreach (Key key in keys)
            {
                bool visible = key.Action switch
                {
                    CabinAction.Previous or CabinAction.Next or CabinAction.Depart or CabinAction.Sound => menu,
                    CabinAction.Chair or CabinAction.Power or CabinAction.Vest or CabinAction.TestVest =>
                        (menu && !flight.Launching) || canReturn,
                    CabinAction.Exit or CabinAction.Hangar => canReturn,
                    CabinAction.Retry => flight.Phase == FlightPhase.Paused,

                    CabinAction.Recenter => true,
                    CabinAction.Shield => !menu && !canReturn,
                    CabinAction.Pause => flight.Phase == FlightPhase.Flying,
                    _ => !menu
                };
                if (key.Root.gameObject.activeSelf != visible)
                    key.Root.gameObject.SetActive(visible);
                if (!visible)
                {
                    key.Pressed = 0f;
                    continue;
                }
                key.Pressed = Mathf.Max(0, key.Pressed - dt);
                key.Cap.localPosition = new Vector3(0, 0, key.Pressed > 0f ? -0.068f : -0.090f);
                key.Surface.sharedMaterial = key == hovered ? green :
                    key.Action == CabinAction.Shield && flight.ShieldTime > 0f ? green : key.Idle;
                if (key.Action == CabinAction.Chair)
                    key.Surface.sharedMaterial = pending == CabinAction.Chair ? amber : key == hovered ? teal : chairOn ? green : off;
                if (key.Action == CabinAction.Exit && pending == CabinAction.Exit)
                    key.Surface.sharedMaterial = red;
                if (key.Action == CabinAction.Power)
                    Set(key.Label, $"{Mathf.RoundToInt(strength * 100f)} %");
                if (key.Action == CabinAction.Vest)
                    key.Surface.sharedMaterial = key == hovered ? teal : connected ? green : vestOn ? amber : off;
                if (key.Action == CabinAction.TestVest && testTime > 0)
                    key.Surface.sharedMaterial = connected ? green : red;
                if (key.Action == CabinAction.Sound)
                {
                    Set(key.Label, muted ? "ТИХО" : "ЗВУК");
                    if (!muted && key != hovered) key.Surface.sharedMaterial = trim;
                }
                if (key.Action == CabinAction.Depart)
                {
                    key.Label.characterSize = flight.Locked ? 0.0043f : 0.0055f;
                    Set(key.Label, flight.Locked ? "ЗАКРЫТО" : flight.Launching ? "ПУСК" : "СТАРТ");
                    if (flight.Locked) key.Surface.sharedMaterial = red;
                }
                if ((key.Action == CabinAction.Previous && flight.Sector == 0) ||
                    (key.Action == CabinAction.Next && flight.LastSector))
                    key.Surface.sharedMaterial = off;
                if (key.Action == CabinAction.Start)
                    Set(key.Label, flight.Phase == FlightPhase.Complete ? (flight.Delivered ? "ДАЛЕЕ" : "ПОВТОР") :
                        flight.Phase == FlightPhase.Paused ? "ДАЛЕЕ" : muted ? "ТИХО" : "ЗВУК");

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
            label.fontSize = size > 0.07f ? 168 : 84;
            label.characterSize = size > 0.07f ? size * 0.5f : size;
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
