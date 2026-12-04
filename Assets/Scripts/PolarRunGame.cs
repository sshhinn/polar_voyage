using System.Net.Sockets;
using UnityEngine;
using UnityEngine.XR;

namespace PolarRun
{
    public sealed class PolarRunGame : MonoBehaviour
    {
        [SerializeField] private Camera pilotCamera;
        [SerializeField] private Color cueColor = new Color32(112, 222, 244, 255);
        [SerializeField, Range(10, 60)] private int emulatorUpdatesPerSecond = 20;
        [SerializeField, Range(1024, 65535)] private int emulatorPort = 6065;

        private readonly FlightModel flight = new FlightModel();
        private readonly FuturiftEmulatorLink emulator = new FuturiftEmulatorLink();
        private readonly Color backdrop = new Color32(5, 14, 24, 232);
        private Transform cockpit;
        private TrackView view;
        private TextMesh panel;
        private float nextSignal;
        private int stickDirection;
        private string linkNote = "LOCAL PREVIEW";
        private GUIStyle heading;
        private GUIStyle body;
        private bool headTracked;
        private const float EyeHeight = 1.25f;

        private void Awake()
        {
            cockpit = new GameObject("Seated capsule").transform;
            cockpit.SetParent(transform, false);
            pilotCamera.transform.SetParent(cockpit, false);
            pilotCamera.transform.localPosition = Vector3.up * EyeHeight;
            pilotCamera.transform.localRotation = Quaternion.identity;
            pilotCamera.nearClipPlane = 0.06f;
            pilotCamera.farClipPlane = 105f;

            RenderSettings.ambientLight = new Color32(127, 161, 184, 255);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color32(12, 36, 53, 255);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 98f;

            view = new TrackView(transform, cueColor);
            view.BuildCockpit(cockpit);
            panel = MakeCockpitPanel();
            view.RefreshGates(flight);
        }

        private void Update()
        {
            ReadControls();
            if (Input.GetKeyDown(KeyCode.F9))
                ToggleEmulator();

            int throttle = Held(KeyCode.W, KeyCode.UpArrow) || Input.GetKey(KeyCode.JoystickButton5) ? 1 :
                Held(KeyCode.S, KeyCode.DownArrow) || Input.GetKey(KeyCode.JoystickButton4) ? -1 : 0;
            flight.Tick(Time.deltaTime, throttle);
            cockpit.localPosition = new Vector3(flight.Side, 0, flight.Position);
            view.RefreshGates(flight);

            if (emulator.Enabled && Time.unscaledTime >= nextSignal)
            {
                nextSignal = Time.unscaledTime + 1f / emulatorUpdatesPerSecond;
                SendMotion(flight.Pitch, flight.Roll);
            }
        }

        private void LateUpdate()
        {
            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            headTracked = head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion orientation);
            if (headTracked)
            {
                // Seated origin. Add the headset's local translation to the pilot's eye point.
                head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 offset);
                pilotCamera.transform.localPosition = Vector3.up * EyeHeight + offset;
                pilotCamera.transform.localRotation = orientation;
            }
            else
            {
                pilotCamera.transform.localPosition = Vector3.up * EyeHeight;
                pilotCamera.transform.localRotation = Quaternion.identity;
            }
            panel.gameObject.SetActive(headTracked);
            if (headTracked)
                panel.text = PhaseTitle() + "\n" + StatusLine() + "\n" + ActionLine();
        }

        private void ReadControls()
        {
            bool start = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0);
            if (Input.GetKeyDown(KeyCode.R) || start && (flight.Phase == FlightPhase.Ready || flight.Phase == FlightPhase.Complete))
                flight.Start();

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7))
                flight.SetPaused(flight.Phase != FlightPhase.Paused);
            if (flight.Phase == FlightPhase.Paused && start)
                flight.SetPaused(false);

            float stick = Input.GetAxisRaw("Steer");
            int direction = stick < -0.5f ? -1 : stick > 0.5f ? 1 : 0;
            bool left = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            bool right = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            if (left || direction == -1 && stickDirection != -1)
                flight.ChangeLane(-1);
            else if (right || direction == 1 && stickDirection != 1)
                flight.ChangeLane(1);
            stickDirection = direction;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                flight.SetPaused(true);
        }

        private void OnDisable()
        {
            if (emulator.Enabled)
                SendMotion(0f, 0f);
            emulator.Dispose();
            linkNote = "LOCAL PREVIEW";
        }

        private void OnDestroy()
        {
            view?.Release();
        }

        private void ToggleEmulator()
        {
            if (emulator.Enabled)
            {
                SendMotion(0f, 0f);
                emulator.Dispose();
                linkNote = "LOCAL PREVIEW";
                return;
            }
            try
            {
                emulator.Open(emulatorPort);
                nextSignal = 0f;
                linkNote = "UDP LOOPBACK " + emulatorPort;
            }
            catch (SocketException error)
            {
                ReportNetworkError(error);
            }
        }

        private void SendMotion(float pitch, float roll)
        {
            try
            {
                emulator.Send(pitch, roll);
            }
            catch (SocketException error)
            {
                ReportNetworkError(error);
            }
        }

        private void ReportNetworkError(SocketException error)
        {
            emulator.Dispose();
            linkNote = "UDP ERROR / LOCAL PREVIEW";
            Debug.LogWarning("FutuRift emulator UDP: " + error.Message, this);
        }

        private TextMesh MakeCockpitPanel()
        {
            var instrument = new GameObject("Cabin flight display");
            instrument.transform.SetParent(cockpit, false);
            instrument.transform.localPosition = new Vector3(0, 0.76f, 1.67f);
            TextMesh display = instrument.AddComponent<TextMesh>();
            display.fontSize = 48;
            display.characterSize = 0.033f;
            display.anchor = TextAnchor.MiddleCenter;
            display.alignment = TextAlignment.Center;
            display.color = new Color32(148, 243, 255, 255);
            instrument.SetActive(false);
            return display;
        }

        private static bool Held(KeyCode first, KeyCode second)
        {
            return Input.GetKey(first) || Input.GetKey(second);
        }

        private string PhaseTitle()
        {
            switch (flight.Phase)
            {
                case FlightPhase.Ready: return "POLAR RUN  /  DELIVERY 01";
                case FlightPhase.Paused: return "FLIGHT PAUSED";
                case FlightPhase.Complete: return flight.Delivered ? "CARGO DELIVERED" : "DELIVERY INCOMPLETE";
                default: return "POLAR RUN  /  IN TRANSIT";
            }
        }

        private string StatusLine()
        {
            return string.Format("GATES {0}/{1}    {2:00}s    {3:00} m/s",
                flight.GatesCleared, FlightModel.GateCount, Mathf.CeilToInt(flight.TimeLeft), flight.Speed);
        }

        private string ActionLine()
        {
            switch (flight.Phase)
            {
                case FlightPhase.Ready: return "SPACE / A TO LAUNCH";
                case FlightPhase.Paused: return "SPACE / A TO RESUME";
                case FlightPhase.Complete: return "SPACE / A TO RETRY";
                default:
                    if (flight.NextGate >= FlightModel.GateCount)
                        return "NEXT: DELIVERY DOCK";
                    float lane = FlightModel.GateX(flight.NextGate);
                    string direction = lane < 0 ? "LEFT" : lane > 0 ? "RIGHT" : "CENTER";
                    return string.Format("NEXT: {0} / {1:0} m", direction,
                        Mathf.Max(0f, FlightModel.GateZ(flight.NextGate) - flight.Position));
            }
        }

        private void OnGUI()
        {
            if (headTracked)
                return;

            if (heading == null)
            {
                heading = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
                heading.normal.textColor = new Color32(221, 248, 254, 255);
                body = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                body.normal.textColor = new Color32(153, 215, 226, 255);
            }

            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            Card(new Rect(24, 24, 344, 110));
            GUI.Label(new Rect(39, 32, 325, 34), PhaseTitle(), heading);
            GUI.Label(new Rect(40, 69, 320, 23), StatusLine(), body);
            GUI.Label(new Rect(40, 94, 320, 23), ActionLine(), body);

            Card(new Rect(width - 266, 24, 242, 102));
            GUI.Label(new Rect(width - 250, 32, 215, 23), "FUTURIFT V2  /  " + linkNote, body);
            AxisBar(width - 250, 57, "PITCH X", flight.Pitch, 21f);
            AxisBar(width - 250, 87, "ROLL Z", flight.Roll, 18f);

            Card(new Rect(24, height - 62, 522, 38));
            GUI.Label(new Rect(40, height - 54, 500, 24),
                "A/D  STEER     W/S  SPEED     ESC  PAUSE     R  RESTART     F9  UDP", body);
            GUI.matrix = previous;
        }

        private void AxisBar(float x, float y, string name, float value, float max)
        {
            GUI.Label(new Rect(x, y, 85, 22), name, body);
            Fill(new Rect(x + 76, y + 9, 78, 4), new Color32(55, 93, 113, 255));
            Fill(new Rect(x + 114, y + 5, 2, 12), Color.white);
            float length = Mathf.Abs(value) / max * 39f;
            Fill(new Rect(x + 115 + (value < 0f ? -length : 0f), y + 8, length, 6), cueColor);
            GUI.Label(new Rect(x + 161, y, 55, 22), value.ToString("+0.0;-0.0;0.0") + "°", body);
        }

        private void Card(Rect area)
        {
            Fill(area, backdrop);
            Fill(new Rect(area.x, area.y, area.width, 2), cueColor);
        }

        private static void Fill(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
