using System.Collections.Generic;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;
#endif

namespace PolarRun
{
    public sealed class PolarRunGame : MonoBehaviour
    {
        [SerializeField] private Camera pilotCamera;
        [SerializeField] private Color cueColor = new Color32(112, 222, 244, 255);
        [SerializeField, Range(10, 60)] private int emulatorUpdatesPerSecond = 30;
        [SerializeField, Range(1024, 65535)] private int emulatorPort = 6065;

        private const float EyeHeight = 1.25f;
        private readonly FlightModel flight = new FlightModel();
        private readonly FuturiftEmulatorLink emulator = new FuturiftEmulatorLink();
        private readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        private Transform cockpit;
        private TrackView view;
        private FlightAudio flightAudio;
        private FlightHud hud;
        private Transform panel;
        private TextMesh visorHeading;
        private TextMesh visorNotice;
        private TextMesh visorTelemetry;
        private double nextSignal;
        private int stickDirection;
        private bool xrStartHeld;
        private bool xrPauseHeld;
        private bool xrShieldHeld;
        private bool muted;
        private bool xrActive;
        private bool xrCalibrated;
        private bool hasXrPose;
        private Vector3 seatedOrigin;
        private Quaternion seatedYaw = Quaternion.identity;
        private string linkNote = "ВЫКЛ";
        private float gateNoticeUntil;

        private void Awake()
        {
            cockpit = new GameObject("Seated capsule").transform;
            cockpit.SetParent(transform, false);
            pilotCamera.transform.SetParent(cockpit, false);
            pilotCamera.transform.localPosition = Vector3.up * EyeHeight;
            pilotCamera.transform.localRotation = Quaternion.identity;
            pilotCamera.nearClipPlane = 0.06f;
            pilotCamera.farClipPlane = 130f;
            pilotCamera.fieldOfView = 64f;
            pilotCamera.backgroundColor = new Color32(21, 53, 78, 255);
            QualitySettings.antiAliasing = 4;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = pilotCamera.backgroundColor;
            RenderSettings.fogStartDistance = 13f;
            RenderSettings.fogEndDistance = 120f;

            view = new TrackView(transform, cueColor, flight.Route);
            view.BuildCockpit(cockpit);
            panel = MakeCockpitPanel();
            flightAudio = new FlightAudio(cockpit.gameObject);
            hud = new FlightHud(cueColor);
            gameObject.AddComponent<SeatedXr>();
            view.RefreshGates(flight);
            view.RefreshEncounters(flight);
        }

        private void OnEnable() => Application.onBeforeRender += ApplyHeadPose;

        private void Update()
        {
            UpdateXrState();
            int previousFeedback = flight.FeedbackVersion;
            ReadControls(out int throttle);
            int previousGate = flight.NextGate;
            float previousTime = flight.TimeLeft;
            FlightPhase previousPhase = flight.Phase;
            flight.Tick(Time.unscaledDeltaTime, throttle);
            cockpit.localPosition = new Vector3(flight.Side, 0f, flight.Position);
            view.RefreshGates(flight);
            view.RefreshEncounters(flight);
            flightAudio.Update(flight, muted);

            if (previousGate != flight.NextGate)
            {
                gateNoticeUntil = Time.unscaledTime + 1.25f;
                flightAudio.Gate(flight.Result(flight.NextGate - 1) == GateResult.Cleared);
            }
            if (previousFeedback != flight.FeedbackVersion)
                flightAudio.Encounter(flight.Feedback);
            if (previousPhase == FlightPhase.Flying && flight.Phase == FlightPhase.Complete)
            {
                NeutralMotion();
                flightAudio.Complete(flight.Delivered);
            }
            else if (flight.Phase == FlightPhase.Flying && previousTime > 10f && flight.TimeLeft <= 10f)
            {
                flightAudio.Warning();
            }

            SendScheduledMotion();
            if (xrActive)
                UpdateCockpitPanel();
        }

        private void ReadControls(out int throttle)
        {
            InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            InputDevice rightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool primary = Pressed(rightHand, CommonUsages.primaryButton) || Pressed(leftHand, CommonUsages.primaryButton) ||
                Pressed(rightHand, CommonUsages.triggerButton);
            bool secondary = Pressed(rightHand, CommonUsages.secondaryButton) || Pressed(leftHand, CommonUsages.secondaryButton) ||
                Pressed(leftHand, CommonUsages.menuButton);
            bool xrShield = Pressed(leftHand, CommonUsages.triggerButton);
            bool shield = xrShield && !xrShieldHeld;
            bool start = primary && !xrStartHeld;
            bool pause = secondary && !xrPauseHeld;
            bool restart;
            bool mute;
            bool recenter;
            bool link;
            bool left;
            bool right;
            bool accelerate;
            bool brake;
            float gamepadSteer;
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            start |= keyboard?.spaceKey.wasPressedThisFrame == true || gamepad?.buttonSouth.wasPressedThisFrame == true;
            pause |= keyboard?.escapeKey.wasPressedThisFrame == true || gamepad?.startButton.wasPressedThisFrame == true;
            shield |= keyboard?.eKey.wasPressedThisFrame == true || gamepad?.buttonWest.wasPressedThisFrame == true;
            restart = keyboard?.rKey.wasPressedThisFrame == true;
            mute = keyboard?.mKey.wasPressedThisFrame == true;
            recenter = keyboard?.cKey.wasPressedThisFrame == true;
            link = keyboard?.f9Key.wasPressedThisFrame == true;
            left = keyboard?.aKey.wasPressedThisFrame == true || keyboard?.leftArrowKey.wasPressedThisFrame == true || gamepad?.dpad.left.wasPressedThisFrame == true;
            right = keyboard?.dKey.wasPressedThisFrame == true || keyboard?.rightArrowKey.wasPressedThisFrame == true || gamepad?.dpad.right.wasPressedThisFrame == true;
            accelerate = keyboard?.wKey.isPressed == true || keyboard?.upArrowKey.isPressed == true || gamepad?.rightShoulder.isPressed == true;
            brake = keyboard?.sKey.isPressed == true || keyboard?.downArrowKey.isPressed == true || gamepad?.leftShoulder.isPressed == true;
            gamepadSteer = gamepad?.leftStick.x.ReadValue() ?? 0f;
#else
            start |= Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0);
            pause |= Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7);
            shield |= Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton2);
            restart = Input.GetKeyDown(KeyCode.R);
            mute = Input.GetKeyDown(KeyCode.M);
            recenter = Input.GetKeyDown(KeyCode.C);
            link = Input.GetKeyDown(KeyCode.F9);
            left = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            right = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            accelerate = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.JoystickButton5);
            brake = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.JoystickButton4);
            gamepadSteer = Input.GetAxisRaw("Steer");
#endif
            xrStartHeld = primary;
            xrPauseHeld = secondary;
            xrShieldHeld = xrShield;

            if (start)
                PrimaryAction();
            if (pause)
                SetPaused(flight.Phase != FlightPhase.Paused);
            if (restart)
            {
                NeutralMotion();
                StartRun();
            }
            if (shield)
                flight.ActivateShield();
            if (mute)
                muted = !muted;
            if (recenter)
                xrCalibrated = false;
            if (link)
                ToggleEmulator();

            leftHand.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 steerAxis);
            rightHand.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 speedAxis);
            float steer = Mathf.Abs(steerAxis.x) > 0.1f ? steerAxis.x : gamepadSteer;
            int direction = Mathf.Abs(steer) > 0.55f ? (int)Mathf.Sign(steer) : 0;
            if (left)
                flight.ChangeLane(-1);
            else if (right)
                flight.ChangeLane(1);
            else if (direction != 0 && direction != stickDirection)
                flight.ChangeLane(direction);
            if (Mathf.Abs(steer) < 0.32f || direction != 0)
                stickDirection = direction;

            accelerate |= speedAxis.y > 0.55f;
            brake |= speedAxis.y < -0.55f;
            throttle = brake ? -1 : accelerate ? 1 : 0;
        }

        private static bool Pressed(InputDevice device, InputFeatureUsage<bool> control) =>
            device.TryGetFeatureValue(control, out bool value) && value;

        private void PrimaryAction()
        {
            FlightPhase previous = flight.Phase;
            flight.Primary();
            view.SetRoute(flight.Route);
            if (previous != FlightPhase.Flying && flight.Phase == FlightPhase.Flying && previous != FlightPhase.Paused)
            {
                gateNoticeUntil = 0f;
                flightAudio.Launch();
            }
        }

        private void StartRun()
        {
            flight.Start();
            gateNoticeUntil = 0f;
            flightAudio.Launch();
        }

        private void SetPaused(bool paused)
        {
            FlightPhase previous = flight.Phase;
            flight.SetPaused(paused);
            if (previous == FlightPhase.Flying && flight.Phase == FlightPhase.Paused)
                NeutralMotion();
        }

        private void UpdateXrState()
        {
            bool active = XRSettings.isDeviceActive;
            if (active == xrActive)
                return;

            xrActive = active;
            xrCalibrated = hasXrPose = false;
            panel.gameObject.SetActive(active);
            if (active)
            {
                SubsystemManager.GetSubsystems(inputs);
                foreach (XRInputSubsystem input in inputs)
                    input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
            }
            else
            {
                SetPaused(true);
                pilotCamera.transform.localPosition = Vector3.up * EyeHeight;
                pilotCamera.transform.localRotation = Quaternion.identity;
            }
        }

        private void ApplyHeadPose()
        {
            if (!xrActive)
                return;

            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            bool tracked = head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion orientation) &&
                (!head.TryGetFeatureValue(CommonUsages.isTracked, out bool isTracked) || isTracked);
            if (!tracked)
            {
                if (hasXrPose)
                    SetPaused(true);
                hasXrPose = false;
                return;
            }

            hasXrPose = true;
            head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position);
            if (!xrCalibrated)
            {
                seatedOrigin = position;
                seatedYaw = Quaternion.Inverse(Quaternion.Euler(0, orientation.eulerAngles.y, 0));
                xrCalibrated = true;
            }
            pilotCamera.transform.localPosition = Vector3.up * EyeHeight + seatedYaw * (position - seatedOrigin);
            pilotCamera.transform.localRotation = seatedYaw * orientation;
        }

        private void OnApplicationFocus(bool focused)
        {
            // In OpenXR the mirror can lose desktop focus while the session is still active.
            if (!focused && !xrActive)
                SetPaused(true);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                SetPaused(true);
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= ApplyHeadPose;
            SetPaused(true);
            NeutralMotion();
            emulator.Dispose();
            linkNote = "ВЫКЛ";
        }

        private void OnDestroy()
        {
            flightAudio?.Release();
            view?.Release();
            hud?.Release();
        }

        private void ToggleEmulator()
        {
            if (emulator.Enabled)
            {
                NeutralMotion();
                emulator.Dispose();
                linkNote = "ВЫКЛ";
                return;
            }
            if (flight.Phase == FlightPhase.Flying)
                SetPaused(true);

            try
            {
                emulator.Open(emulatorPort);
                linkNote = "UDP " + emulatorPort;
                NeutralMotion();
            }
            catch (SocketException error)
            {
                ReportNetworkError(error);
            }
        }

        private void NeutralMotion()
        {
            if (!emulator.Enabled)
                return;
            SendMotion(0f, 0f);
            nextSignal = Time.unscaledTimeAsDouble + 1.0 / emulatorUpdatesPerSecond;
        }

        private void SendScheduledMotion()
        {
            double now = Time.unscaledTimeAsDouble;
            if (!emulator.Enabled || now < nextSignal)
                return;
            double period = 1.0 / emulatorUpdatesPerSecond;
            nextSignal += (System.Math.Floor((now - nextSignal) / period) + 1) * period;
            bool flying = flight.Phase == FlightPhase.Flying;
            SendMotion(flying ? flight.Pitch : 0f, flying ? flight.Roll : 0f);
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
            linkNote = "ОШИБКА UDP";
            Debug.LogWarning("FutuRift UDP: " + error.Message, this);
        }

        private Transform MakeCockpitPanel()
        {
            var instrument = new GameObject("Stereoscopic flight display");
            instrument.transform.SetParent(cockpit, false);
            instrument.transform.localPosition = new Vector3(0, 0.83f, 1.63f);
            view.BuildVisorFrame(instrument.transform);
            Font bold = Resources.Load<Font>("Fonts/PT_Sans-Web-Bold");
            Font digits = Resources.Load<Font>("Fonts/IBMPlexMono-SemiBold");
            visorHeading = AddVisorText(instrument.transform, "Heading", bold, 0.092f, 0.015f, new Color32(226, 249, 253, 255));
            visorNotice = AddVisorText(instrument.transform, "Advisory", bold, 0.012f, 0.0105f, cueColor);
            visorTelemetry = AddVisorText(instrument.transform, "Telemetry", digits, -0.103f, 0.008f, new Color32(166, 213, 227, 255));
            instrument.SetActive(false);
            return instrument.transform;
        }

        private static TextMesh AddVisorText(Transform root, string name, Font font, float y, float scale, Color color)
        {
            var text = new GameObject(name);
            text.transform.SetParent(root, false);
            text.transform.localPosition = new Vector3(0f, y, -0.012f);
            TextMesh label = text.AddComponent<TextMesh>();
            label.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            label.fontSize = 84;
            label.characterSize = scale;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            return label;
        }

        private void UpdateCockpitPanel()
        {
            VisorReadout data = FlightText.Visor(flight, Time.unscaledTime < gateNoticeUntil);
            if (visorHeading.text != data.Heading)
                visorHeading.text = data.Heading;
            if (visorNotice.text != data.Message)
                visorNotice.text = data.Message;
            if (visorTelemetry.text != data.Telemetry)
                visorTelemetry.text = data.Telemetry;
            visorNotice.color = data.Caution ? new Color32(255, 190, 96, 255) : cueColor;
        }

        private void OnGUI()
        {
            if (!xrActive && hud != null && hud.Draw(flight, linkNote, muted, Time.unscaledTime < gateNoticeUntil))
                PrimaryAction();
        }
    }
}
