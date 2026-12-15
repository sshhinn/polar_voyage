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
        [SerializeField] private bool invertChairPitch = false;
        [SerializeField] private bool invertChairRoll = false;
        [SerializeField, Range(0f, 1f)] private float chairStrength = 0.75f;

        private const float EyeHeight = 1.25f;
        private readonly FlightModel flight = new FlightModel();
        private readonly CabinMotion motion = new CabinMotion();
        private readonly TwoHandYoke yoke = new TwoHandYoke();
        private readonly TactSuitLink vest = new TactSuitLink();
        private readonly FuturiftEmulatorLink emulator = new FuturiftEmulatorLink();
        private readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        private Transform cockpit;
        private Transform shell;
        private Transform eyeRig;
        private TrackView view;
        private CabinConsole console;
        private FlightAudio flightAudio;
        private InputDevice leftHand;
        private InputDevice rightHand;
        private double nextSignal;
        private int stickDirection;
        private bool xrStartHeld;
        private bool xrPauseHeld;
        private bool xrShieldHeld;
        private bool xrTriggerHeld;
        private bool vestEnabled = true;
        private bool muted;
        private bool xrActive;
        private bool xrCalibrated;
        private bool hasXrPose;
        private Vector3 seatedOrigin;
        private Quaternion seatedYaw = Quaternion.identity;
        private string linkNote = "ВЫКЛ";
        private float keyboardWheel;
        private bool finishImpact;
        private float gateNoticeUntil;

        private void Awake()
        {
            cockpit = new GameObject("Seated capsule").transform;
            cockpit.SetParent(transform, false);
            shell = Child(cockpit, "Cabin shell");
            eyeRig = Child(cockpit, "Seated tracking space");
            pilotCamera.transform.SetParent(eyeRig, false);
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
            console = new CabinConsole(shell);
            flightAudio = new FlightAudio(cockpit.gameObject);
            gameObject.AddComponent<SeatedXr>();
            view.RefreshGates(flight);
            view.RefreshEncounters(flight);
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private void OnEnable()
        {
            Application.onBeforeRender += ApplyHeadPose;
            if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
                vest.Open();
        }

        private void Update()
        {
            UpdateXrState();
            int previousFeedback = flight.FeedbackVersion;
            int previousImpact = flight.ImpactVersion;
            float previousBoost = flight.BoostTime;
            FlightPhase previousPhase = flight.Phase;
            ReadControls(out int throttle, out float steerVisual, out float throttleVisual);
            int previousGate = flight.NextGate;
            float previousTime = flight.TimeLeft;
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
                flightAudio.Encounter(flight.Feedback, flight.ImpactStrength, flight.ImpactSide);
            bool collision = previousImpact != flight.ImpactVersion;
            if (collision)
            {
                motion.Impact(flight.ImpactStrength, flight.ImpactSide);
                console.Impact();
                Feedback(flight.ImpactStrength, flight.ImpactSide, false);
            }
            else if (flight.BoostTime > 0f && previousBoost <= 0f)
            {
                Feedback(0.35f, 0f, true);
            }

            bool flying = flight.Phase == FlightPhase.Flying;
            if (previousPhase == FlightPhase.Flying && flight.Phase == FlightPhase.Complete)
            {
                finishImpact = collision;
                if (!collision)
                    StopMotion();
                flightAudio.Complete(flight.Delivered);
            }
            else if (flying && previousTime > 10f && flight.TimeLeft <= 10f)
            {
                flightAudio.Warning();
            }

            motion.Tick(Time.unscaledDeltaTime, flying, flight.Elapsed, flight.Speed, flight.Acceleration,
                flight.LateralSpeed, throttle > 0 || flight.BoostTime > 0f && throttle >= 0, flight.OnIce);
            AnimateCabin();
            SendScheduledMotion();
            console.Update(flight, motion, steerVisual, throttleVisual, xrActive && yoke.LeftGrip,
                xrActive && yoke.RightGrip, xrActive, linkNote,
                vest.Connected ? "СВЯЗЬ" : vestEnabled ? "—" : "ВЫКЛ", Time.unscaledTime < gateNoticeUntil);
        }

        private void AnimateCabin()
        {
            Vector3 pivot = Vector3.up * 1.06f;
            Quaternion angle = Quaternion.Euler(motion.Pitch, 0f, motion.Roll);
            Vector3 shake = Vector3.up * motion.Shake;
            shell.SetLocalPositionAndRotation(pivot - angle * pivot + shake, angle);
            // Preserve tracked head rotation, and limit artificial horizon motion with a headset.
            float gain = xrActive ? (emulator.Enabled ? 0.28f : 0.42f) : 1f;
            Quaternion eyeAngle = Quaternion.Euler(motion.Pitch * gain, 0f, motion.Roll * gain);
            eyeRig.SetLocalPositionAndRotation(pivot - eyeAngle * pivot + shake * gain, eyeAngle);
        }

        private void Feedback(float strength, float side, bool boost)
        {
            float duration = boost ? 0.19f : 0.14f + strength * 0.1f;
            TwoHandYoke.Pulse(leftHand, strength * (1f - 0.35f * Mathf.Max(0f, side)), duration);
            TwoHandYoke.Pulse(rightHand, strength * (1f + 0.35f * Mathf.Min(0f, side)), duration);
            if (vestEnabled)
                vest.Pulse(strength, side, boost);
        }

        private void ReadControls(out int throttle, out float steerVisual, out float throttleVisual)
        {
            leftHand = xrActive ? InputDevices.GetDeviceAtXRNode(XRNode.LeftHand) : default;
            rightHand = xrActive ? InputDevices.GetDeviceAtXRNode(XRNode.RightHand) : default;
            yoke.Update(leftHand, rightHand, seatedYaw);
            bool primary = Pressed(rightHand, CommonUsages.primaryButton) || Pressed(leftHand, CommonUsages.primaryButton);
            bool trigger = Pressed(rightHand, CommonUsages.triggerButton);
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
            bool toggleVest;
            bool pointerClick;
            Vector2 pointerPosition;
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
            toggleVest = keyboard?.f8Key.wasPressedThisFrame == true;
            Mouse mouse = Mouse.current;
            pointerClick = mouse?.leftButton.wasPressedThisFrame == true;
            pointerPosition = mouse?.position.ReadValue() ?? new Vector2(-1, -1);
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
            toggleVest = Input.GetKeyDown(KeyCode.F8);
            pointerClick = Input.GetMouseButtonDown(0);
            pointerPosition = Input.mousePosition;
            left = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            right = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            accelerate = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.JoystickButton5);
            brake = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.JoystickButton4);
            gamepadSteer = Input.GetAxisRaw("Steer");
#endif
            bool triggerDown = trigger && !xrTriggerHeld;
            xrTriggerHeld = trigger;
            CabinAction action = ReadPointer(pointerPosition, pointerClick, triggerDown);
            if (xrActive && !yoke.Held && triggerDown && action == CabinAction.None)
                start |= flight.Phase != FlightPhase.Flying;
            start |= action == CabinAction.Start;
            pause |= action == CabinAction.Pause;
            shield |= action == CabinAction.Shield;
            recenter |= action == CabinAction.Recenter;
            xrStartHeld = primary;
            xrPauseHeld = secondary;
            xrShieldHeld = xrShield;

            if (start)
            {
                console.Press(CabinAction.Start);
                PrimaryAction();
            }
            if (pause)
            {
                console.Press(CabinAction.Pause);
                SetPaused(flight.Phase != FlightPhase.Paused);
            }
            if (restart)
            {
                StopMotion();
                StartRun();
            }
            if (shield)
            {
                console.Press(CabinAction.Shield);
                flight.ActivateShield();
            }
            if (mute)
                muted = !muted;
            if (recenter)
            {
                console.Press(CabinAction.Recenter);
                xrCalibrated = false;
                yoke.Reset();
            }
            if (toggleVest)
            {
                vestEnabled = !vestEnabled;
                if (vestEnabled && (Application.platform == RuntimePlatform.WindowsPlayer ||
                    Application.platform == RuntimePlatform.WindowsEditor))
                    vest.Open();
                else
                    vest.Dispose();
            }
            if (link)
                ToggleEmulator();

            leftHand.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 steerAxis);
            rightHand.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 speedAxis);
            float steer = yoke.Held ? yoke.Steer : Mathf.Abs(steerAxis.x) > 0.1f ? steerAxis.x : gamepadSteer;
            int direction = Mathf.Abs(steer) > 0.55f ? (int)Mathf.Sign(steer) : 0;
            if (left)
                flight.ChangeLane(-1);
            else if (right)
                flight.ChangeLane(1);
            else if (direction != 0 && direction != stickDirection)
                flight.ChangeLane(direction);
            if (Mathf.Abs(steer) < 0.32f || direction != 0)
                stickDirection = direction;

            float pull = yoke.Held ? yoke.Throttle : speedAxis.y;
            accelerate |= pull > 0.55f;
            brake |= pull < -0.55f;
            throttle = brake ? -1 : accelerate ? 1 : 0;
            if (left || right)
                keyboardWheel = left ? -1f : 1f;
            else
                keyboardWheel = Mathf.MoveTowards(keyboardWheel, 0f, Time.unscaledDeltaTime * 5f);
            steerVisual = Mathf.Abs(keyboardWheel) > Mathf.Abs(steer) ? keyboardWheel : steer;
            throttleVisual = yoke.Held ? pull : throttle;
        }

        private CabinAction ReadPointer(Vector2 screenPosition, bool click, bool triggerDown)
        {
            if (!xrActive)
                return console.Point(pilotCamera.ScreenPointToRay(screenPosition), click, false);
            if (xrCalibrated && !yoke.Held && TwoHandYoke.Tracked(rightHand) &&
                rightHand.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) &&
                rightHand.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion orientation))
            {
                Vector3 origin = eyeRig.TransformPoint(Vector3.up * EyeHeight + seatedYaw * (position - seatedOrigin));
                Vector3 direction = eyeRig.TransformDirection(seatedYaw * (orientation * Vector3.forward));
                return console.Point(new Ray(origin, direction), triggerDown, true);
            }
            console.HidePointer();
            return CabinAction.None;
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
                motion.CancelImpact();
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
            if (paused)
            {
                motion.CancelImpact();
                yoke.Reset();
                if (previous == FlightPhase.Flying || motion.Settling)
                    StopMotion();
            }
        }

        private void UpdateXrState()
        {
            bool active = XRSettings.isDeviceActive;
            if (active == xrActive)
                return;

            xrActive = active;
            xrCalibrated = hasXrPose = false;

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
            vest.Dispose();
            linkNote = "ВЫКЛ";
        }

        private void OnDestroy()
        {
            flightAudio?.Release();
            view?.Release();
            console?.Release();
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

        private void StopMotion()
        {
            finishImpact = false;
            vest.CancelPending();
            motion.CancelImpact();
            NeutralMotion();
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
            bool enabled = (flight.Phase == FlightPhase.Flying || flight.Phase == FlightPhase.Complete && finishImpact && motion.Settling) &&
                (!xrActive || hasXrPose);
            SendMotion(enabled ? motion.Pitch * chairStrength * (invertChairPitch ? -1f : 1f) : 0f,
                enabled ? motion.Roll * chairStrength * (invertChairRoll ? -1f : 1f) : 0f);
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

    }
}
