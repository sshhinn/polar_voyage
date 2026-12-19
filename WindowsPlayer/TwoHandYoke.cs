using Godot;

namespace PolarRun;

internal sealed class TwoHandYoke
{
    private float neutralAngle;
    private float neutralDepth;

    public bool LeftGrip { get; private set; }
    public bool RightGrip { get; private set; }
    public bool Held { get; private set; }
    public float Steer { get; private set; }
    public float Throttle { get; private set; }

    public void Read(XRController3D left, XRController3D right)
    {
        LeftGrip = Pressed(left);
        RightGrip = Pressed(right);
        if (!LeftGrip || !RightGrip)
        {
            Held = false;
            Steer = Throttle = 0f;
            return;
        }
        Vector3 span = right.Position - left.Position;
        if (span.LengthSquared() < 0.035f)
        {
            Held = false;
            Steer = Throttle = 0f;
            return;
        }
        float angle = Mathf.RadToDeg(Mathf.Atan2(-span.Y, Mathf.Abs(span.X)));
        float depth = -(left.Position.Z + right.Position.Z) / 2f;
        if (!Held)
        {
            Held = true;
            neutralAngle = angle;
            neutralDepth = depth;
        }
        Steer = Mathf.Clamp(Mathf.Wrap(angle - neutralAngle, -180f, 180f) / 32f, -1f, 1f);
        Throttle = Mathf.Clamp((depth - neutralDepth) / 0.14f, -1f, 1f);
    }

    private static bool Pressed(XRController3D control) =>
        control != null && control.GetHasTrackingData() &&
        (control.IsButtonPressed("grip_click") || control.GetFloat("grip") >= 0.65f);
}
