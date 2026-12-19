using System;
using System.Net.Sockets;
using Godot;

namespace PolarRun;

public partial class Pilot : Node3D
{
    private const string SaveFile = "user://progress.cfg";
    private const float EyeHeight = 1.25f;
    private const int Port = 6065;
    private const double SendPeriod = 1.0 / 30.0;
    private float chairStrength = 0.25f;
    private static readonly Color Cue = Color.Color8(65, 243, 219);
    internal readonly FlightModel Flight = new();
    internal string LinkStatus { get; private set; } = "ВЫКЛ";
    private readonly FuturiftEmulatorLink link = new();
    private readonly TactSuitLink vest = new();
    private readonly TwoHandYoke yoke = new();
    private Node3D capsule;
    private Node3D shell;
    private Node3D eyeRig;
    private Camera3D desktopCamera;
    private TrackView track;
    private CabinConsole console;
    private FlightSound sound;
    private OpenXRInterface xr;
    private XRController3D leftHand;
    private XRController3D rightHand;
    private XRController3D rightAim;
    private bool headTracked;
    private bool vr;
    private bool startHeld;
    private bool pauseHeld;
    private bool shieldHeld;
    private bool triggerHeld;
    private bool sessionFocused;
    private bool terminalImpact;
    private bool vestEnabled;
    private bool muted;
    private int vestPreview;
    private double clock;
    private double noticeUntil;
    private double nextPacket;
    private int stickDirection;
    private float keySteer;

    public override void _Ready()
    {
        var haze = Color.Color8(21, 53, 78);
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = haze,
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogLightColor = haze,
                FogDensity = 0.96f,
                FogDepthBegin = 13f,
                FogDepthEnd = 120f
            }
        });
        var save = new ConfigFile();
        if (save.Load(SaveFile) == Error.Ok)
            Flight.LoadProgress(save.GetValue("campaign", "completed", 0).AsInt32());
        track = new TrackView(this, Cue, Flight.Route);
        capsule = AddRoot(this, "Seated capsule");
        shell = AddRoot(capsule, "Cabin shell");
        eyeRig = AddRoot(capsule, "Seated tracking space");
        console = new CabinConsole(shell, this);
        track.RefreshGates(Flight);
        track.RefreshEncounters(Flight);
        desktopCamera = new Camera3D { Position = new Vector3(0, EyeHeight, 0), Fov = 64f, Near = 0.06f, Far = 130f };
        eyeRig.AddChild(desktopCamera);
        desktopCamera.MakeCurrent();
        sound = new FlightSound(this);
        GetWindow().FocusExited += OnWindowFocusLost;
        Flight.EncounterFeedback += OnVestEncounter;
        Flight.GateCleared += OnVestGate;
        SetupXr();
        if (OS.GetName() == "Windows")
        {
            vest.Open();
            vestEnabled = true;
        }
    }

    private static Node3D AddRoot(Node3D parent, string name)
    {
        var node = new Node3D { Name = name };
        parent.AddChild(node);
        return node;
    }

    private void SetupXr()
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--flat") >= 0 || DisplayServer.GetName() == "headless")
            return;
        xr = XRServer.FindInterface("OpenXR") as OpenXRInterface;
        if (xr == null || !xr.IsInitialized() && !xr.Initialize())
        {
            const string error = "Не удалось запустить OpenXR. Подключите шлем, запустите его программу на ПК и выберите активную среду OpenXR.";
            GD.PushWarning(error);
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--vr") >= 0)
            {
                OS.Alert(error, "Полярный рейс");
                GetTree().Quit(1);
            }
            return;
        }

        var origin = new XROrigin3D { Position = new Vector3(0, EyeHeight, 0) };
        eyeRig.AddChild(origin);
        var headsetCamera = new XRCamera3D { Near = 0.06f, Far = 130f };
        origin.AddChild(headsetCamera);
        headsetCamera.MakeCurrent();
        leftHand = new XRController3D { Tracker = "left_hand", Pose = "grip" };
        rightHand = new XRController3D { Tracker = "right_hand", Pose = "grip" };
        rightAim = new XRController3D { Tracker = "right_hand", Pose = "aim" };
        origin.AddChild(leftHand);
        origin.AddChild(rightHand);
        origin.AddChild(rightAim);
        xr.InterfaceIsPrimary = true;
        GetViewport().UseXR = true;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        vr = true;
    }

    private void UpdateXrInput()
    {
        if (!vr)
            return;
        var state = xr.GetSessionState();
        bool focused = state == OpenXRInterface.SessionState.Focused;
        var headPose = (XRServer.GetTracker("head") as XRPositionalTracker)?.GetPose("default");
        bool validHead = focused && headPose?.HasTrackingData == true &&
            xr.GetTrackingStatus() != XRInterface.TrackingStatus.NotTracking;
        bool validHands = leftHand.GetHasTrackingData() || rightHand.GetHasTrackingData() || rightAim.GetHasTrackingData();
        bool ready = validHead && validHands;
        if (ready && !headTracked)
        {
            if (Flight.Phase == FlightPhase.Ready)
                Recenter();
            // Require a new press when returning from the system menu or restoring tracking.
            triggerHeld = Trigger(rightHand);
            shieldHeld = Trigger(leftHand);
            startHeld = rightHand.IsButtonPressed("ax_button") || leftHand.IsButtonPressed("ax_button");
            pauseHeld = rightHand.IsButtonPressed("by_button") || leftHand.IsButtonPressed("menu_button");
        }
        else if (!ready)
        {
            if (headTracked || Flight.Launching || Flight.Phase == FlightPhase.Flying || terminalImpact)
                Pause(true);
            console.HidePointer();
        }
        sessionFocused = focused;
        headTracked = ready;
    }

    private void Recenter()
    {
        yoke.Read(null, null);
        if (vr)
            XRServer.CenterOnHmd(XRServer.RotationMode.ResetButKeepTilt, false);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        clock += delta;
        var pads = Input.GetConnectedJoypads();
        int pad = pads.Count == 0 ? -1 : pads[0];
        UpdateXrInput();
        bool tracked = vr && sessionFocused && headTracked;
        yoke.Read(tracked ? leftHand : null, tracked ? rightHand : null);
        if (tracked)
            ReadXrButtons();
        else if (!vr)
            ReadDesktopPointer(false);

        float stick = tracked ? leftHand.GetVector2("primary").X : 0f;
        if (yoke.Held)
            stick = yoke.Steer;
        else if (Mathf.Abs(stick) < 0.1f && pad >= 0)
            stick = Input.GetJoyAxis(pad, JoyAxis.LeftX);
        int direction = Mathf.Abs(stick) > 0.55f ? Math.Sign(stick) : 0;
        if (direction != 0 && direction != stickDirection)
            ChangeLane(direction);
        if (Mathf.Abs(stick) < 0.32f || direction != 0)
            stickDirection = direction;

        float push = yoke.Held ? yoke.Throttle : tracked ? rightHand.GetVector2("primary").Y : 0f;
        bool accelerate = Held(Key.W, Key.Up) || pad >= 0 && Input.IsJoyButtonPressed(pad, JoyButton.RightShoulder) || push > 0.55f;
        bool brake = Held(Key.S, Key.Down) || pad >= 0 && Input.IsJoyButtonPressed(pad, JoyButton.LeftShoulder) || push < -0.55f;
        int throttle = brake ? -1 : accelerate ? 1 : 0;
        keySteer = Mathf.MoveToward(keySteer, 0f, dt * 5f);
        AdvanceFlight(dt, throttle);
        float steer = Mathf.Abs(keySteer) > Mathf.Abs(stick) ? keySteer : stick;
        console.Update(Flight, steer, yoke.Held ? push : throttle, yoke.LeftGrip, yoke.RightGrip, vr, muted, LinkStatus, chairStrength,
            link.Enabled, vestEnabled, vest.Connected, clock < noticeUntil, dt);
        if (link.Enabled && clock >= nextPacket)
        {
            nextPacket += (Math.Floor((clock - nextPacket) / SendPeriod) + 1) * SendPeriod;
            bool moving = (!vr || tracked) && (Flight.Phase == FlightPhase.Flying ||
                Flight.Phase == FlightPhase.Complete && terminalImpact && Flight.Motion.Settling);
            Send(moving ? Flight.Pitch * chairStrength : 0f, moving ? Flight.Roll * chairStrength : 0f);
        }
    }

    private void ReadXrButtons()
    {
        bool trigger = Trigger(rightHand);
        bool clicked = trigger && !triggerHeld;
        triggerHeld = trigger;
        CabinAction action = CabinAction.None;
        XRController3D pointer = rightAim.GetHasTrackingData() ? rightAim : rightHand;
        if (!yoke.Held && pointer.GetHasTrackingData())
            action = console.Point(pointer.GlobalPosition, -pointer.GlobalBasis.Z.Normalized(), clicked, true);
        else
            console.HidePointer();
        if (action != CabinAction.None)
            Perform(action == CabinAction.Start && Flight.Phase == FlightPhase.Flying ? CabinAction.Sound : action);
        if (clicked && action != CabinAction.None)
            rightHand.TriggerHapticPulse("haptic", 0, 0.14f, 0.035, 0);

        bool primary = rightHand.IsButtonPressed("ax_button") || leftHand.IsButtonPressed("ax_button");
        bool secondary = rightHand.IsButtonPressed("by_button") || leftHand.IsButtonPressed("menu_button");
        bool shield = Trigger(leftHand);
        if (primary && !startHeld && !clicked)
            Perform(CabinAction.Start);
        if (secondary && !pauseHeld && action != CabinAction.Pause)
            Perform(CabinAction.Pause);
        if (shield && !shieldHeld && action != CabinAction.Shield)
            Perform(CabinAction.Shield);
        startHeld = primary;
        pauseHeld = secondary;
        shieldHeld = shield;
    }

    private static bool Trigger(XRController3D hand) => hand.IsButtonPressed("select_button") || hand.IsButtonPressed("trigger_click") || hand.GetFloat("trigger") >= 0.65f;

    private void ReadDesktopPointer(bool click)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        Vector2 cursor = GetViewport().GetMousePosition();
        CabinAction action = console.Point(desktopCamera.ProjectRayOrigin(cursor), desktopCamera.ProjectRayNormal(cursor), click, false);
        if (action != CabinAction.None)
            Perform(action == CabinAction.Start && Flight.Phase == FlightPhase.Flying ? CabinAction.Sound : action);
    }

    private void AdvanceFlight(float delta, int throttle)
    {
        int previousGate = Flight.NextGate;
        int previousFeedback = Flight.FeedbackVersion;
        int previousImpact = Flight.ImpactVersion;
        float previousBoost = Flight.BoostTime;
        float previousTime = Flight.TimeLeft;
        FlightPhase phase = Flight.Phase;
        Flight.Tick(delta, throttle);
        capsule.Position = new Vector3(Flight.Side, 0, -Flight.Position);
        if (Flight.Phase != FlightPhase.Ready || Flight.Launching)
        {
            track.RefreshGates(Flight);
            track.RefreshEncounters(Flight);
        }
        if (previousGate != Flight.NextGate)
        {
            noticeUntil = clock + 1.25;
            sound.Gate(Flight.Result(Flight.NextGate - 1) == GateResult.Cleared);
        }
        if (previousFeedback != Flight.FeedbackVersion)
            sound.Encounter(Flight.Feedback);

        bool collision = previousImpact != Flight.ImpactVersion;
        if (collision)
        {
            Flight.Motion.Impact(Flight.ImpactStrength, Flight.ImpactSide);
            console.Impact();
            Feedback(Flight.ImpactStrength, Flight.ImpactSide, false);
        }
        else if (Flight.BoostTime > 0f && previousBoost <= 0f)
        {
            Feedback(0.35f, 0f, true);
        }

        bool flying = Flight.Phase == FlightPhase.Flying;
        if (phase == FlightPhase.Flying && Flight.Phase == FlightPhase.Complete)
        {
            terminalImpact = collision;
            if (!collision)
                HoldNeutral();
            sound.Complete(Flight.Delivered);
            if (Flight.Delivered)
            {
                var save = new ConfigFile();
                save.SetValue("campaign", "completed", Flight.CompletedCount);
                if (save.Save(SaveFile) != Error.Ok)
                    GD.PushWarning("Не удалось сохранить прогресс");
            }
        }
        else if (flying && previousTime > 10f && Flight.TimeLeft <= 10f)
        {
            sound.Warning();
        }

        Flight.Motion.Tick(delta, flying, Flight.Elapsed, Flight.Speed, Flight.Acceleration, Flight.LateralSpeed,
            throttle > 0 || Flight.BoostTime > 0f && throttle >= 0, Flight.OnIce);
        Vector3 pivot = Vector3.Up * 1.06f;
        PoseCabin(shell, pivot, 1f);
        PoseCabin(eyeRig, pivot, vr ? (link.Enabled ? 0f : 0.22f) : 1f);
        sound.Update(Flight, muted, delta);
    }

    private void OnVestEncounter(FlightFeedback feedback)
    {
        if (vestEnabled) vest.PlayEncounter(feedback, Flight.ImpactStrength, Flight.ImpactSide);
    }

    private void OnVestGate()
    {
        if (vestEnabled) vest.PlayGate();
    }

    private void Feedback(float strength, float side, bool boost)
    {
        if (vr && sessionFocused)
        {
            double duration = boost ? 0.19 : 0.14 + strength * 0.1;
            leftHand.TriggerHapticPulse("haptic", 0, strength * (1f - 0.35f * Mathf.Max(0f, side)), duration, 0);
            rightHand.TriggerHapticPulse("haptic", 0, strength * (1f + 0.35f * Mathf.Min(0f, side)), duration, 0);
        }

    }

    private void PoseCabin(Node3D node, Vector3 pivot, float gain)
    {
        Quaternion angle = Quaternion.FromEuler(new Vector3(Mathf.DegToRad(-Flight.Pitch * gain), 0,
            Mathf.DegToRad(Flight.Roll * gain)));
        node.Quaternion = angle;
        node.Position = pivot - angle * pivot + Vector3.Up * (Flight.Motion.Shake * gain);
    }

    public override void _Input(InputEvent input)
    {
        if (console == null)
            return;
        if (!vr && input is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
            ReadDesktopPointer(true);
        if (input is InputEventKey key && key.Pressed && !key.Echo)
        {
            Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            switch (code)
            {
                case Key.Space: Perform(CabinAction.Start); break;
                case Key.Escape: Perform(CabinAction.Pause); break;
                case Key.A:
                case Key.Left: ChangeLane(-1); break;
                case Key.D:
                case Key.Right: ChangeLane(1); break;
                case Key.E: Perform(CabinAction.Shield); break;
                case Key.F8: ToggleVest(); break;
                case Key.F9: ToggleLink(); break;
                case Key.C: Perform(CabinAction.Recenter); break;
                case Key.M: muted = !muted; break;
                case Key.H: Perform(CabinAction.Hangar); break;
                case Key.R:
                    if (Flight.Phase != FlightPhase.Ready) { HoldNeutral(); StartRun(); }
                    break;
            }
        }
        if (input is InputEventJoypadButton pad && pad.Pressed)
        {
            switch (pad.ButtonIndex)
            {
                case JoyButton.A: Perform(CabinAction.Start); break;
                case JoyButton.Y: Perform(CabinAction.Hangar); break;
                case JoyButton.X: Perform(CabinAction.Shield); break;
                case JoyButton.Start: Perform(CabinAction.Pause); break;
                case JoyButton.DpadLeft: ChangeLane(-1); break;
                case JoyButton.DpadRight: ChangeLane(1); break;
            }
        }
    }

    private void ChangeLane(int direction)
    {
        if (Flight.Phase == FlightPhase.Ready)
        {
            int previous = Flight.Sector;
            Flight.SelectDoor(direction);
            console.Press(direction < 0 ? CabinAction.Previous : CabinAction.Next);
            if (previous != Flight.Sector)
                sound.Gate(!Flight.Locked);
        }
        else
            Flight.ChangeLane(direction);
        keySteer = direction;
    }

    private void Perform(CabinAction action)
    {
        console.Press(action);
        switch (action)
        {
            case CabinAction.Sound: muted = !muted; break;
            case CabinAction.Chair: ToggleLink(); break;
            case CabinAction.Vest: ToggleVest(); break;
            case CabinAction.Power:
                chairStrength = chairStrength >= 0.75f ? 0.25f : chairStrength + 0.25f;
                break;
            case CabinAction.TestVest:
                if (vestEnabled)
                {
                    console.VestPreview = vest.Preview(vestPreview);
                    vestPreview = (vestPreview + 1) % TactSuitLink.EffectCount;
                }
                break;
            case CabinAction.Exit: HoldNeutral(); GetTree().Quit(); break;
            case CabinAction.Retry: HoldNeutral(); StartRun(); break;
            case CabinAction.Previous: ChangeLane(-1); break;
            case CabinAction.Next: ChangeLane(1); break;
            case CabinAction.Hangar:
                if (Flight.Phase == FlightPhase.Paused || Flight.Phase == FlightPhase.Complete)
                {
                    HoldNeutral();
                    Flight.ShowHangar();
                }
                break;
            case CabinAction.Depart:
            case CabinAction.Start: Primary(); break;
            case CabinAction.Pause: Pause(Flight.Phase != FlightPhase.Paused); break;
            case CabinAction.Shield: Flight.ActivateShield(); break;
            case CabinAction.Recenter: Recenter(); break;
        }
    }

    private void Primary()
    {
        if (vr && (!sessionFocused || !headTracked))
            return;
        if (Flight.Phase == FlightPhase.Ready)
        {
            console.Press(CabinAction.Depart);
            if (Flight.Locked)
                sound.Warning();
            else if (!Flight.Launching)
            {
                track.SetRoute(Flight.Route);
                Flight.RequestLaunch();
                noticeUntil = 0;
                sound.Launch();
            }
            return;
        }
        FlightPhase previous = Flight.Phase;
        Flight.Primary();
        if (previous != FlightPhase.Flying && Flight.Phase == FlightPhase.Flying && previous != FlightPhase.Paused)
        {
            noticeUntil = 0;
            sound.Launch();
        }
    }

    private void StartRun()
    {
        if (vr && (!sessionFocused || !headTracked))
            return;
        Flight.Start();
        noticeUntil = 0;
        sound.Launch();
    }

    private void Pause(bool paused)
    {
        if (!paused && vr && (!sessionFocused || !headTracked))
            return;
        FlightPhase previous = Flight.Phase;
        if (paused) console.CancelConfirmation();
        Flight.SetPaused(paused);
        if (paused && (previous == FlightPhase.Flying || Flight.Motion.Settling))
            HoldNeutral();
    }

    private void OnWindowFocusLost()
    {
        if (!vr)
            Pause(true);
    }

    private void ToggleVest()
    {
        if (OS.GetName() != "Windows")
            return;
        vestEnabled = !vestEnabled;
        if (vestEnabled)
            vest.Open();
        else
            vest.Dispose();
    }

    private void ToggleLink()
    {
        console.CancelConfirmation();
        if (link.Enabled)
        {
            HoldNeutral();
            link.Dispose();
            LinkStatus = "ВЫКЛ";
            return;
        }
        Pause(true);
        try
        {
            link.Open(Port);
            LinkStatus = "UDP " + Port;
            HoldNeutral();
        }
        catch (SocketException error)
        {
            NetworkError(error);
        }
    }

    private void HoldNeutral()
    {
        terminalImpact = false;
        vest.CancelPending();
        Flight.Motion.CancelImpact();
        if (!link.Enabled)
            return;
        Send(0, 0);
        nextPacket = clock + SendPeriod;
    }

    private void Send(float pitch, float roll)
    {
        try { link.Send(pitch, roll); }
        catch (SocketException error) { NetworkError(error); }
    }

    private void NetworkError(SocketException error)
    {
        link.Dispose();
        LinkStatus = "ОШИБКА UDP";
        GD.PushWarning("FutuRift UDP: " + error.Message);
    }

    private static bool Held(Key first, Key second) => Input.IsPhysicalKeyPressed(first) || Input.IsPhysicalKeyPressed(second);

    public override void _ExitTree()
    {
        HoldNeutral();
        link.Dispose();
        vest.Dispose();
    }
}
