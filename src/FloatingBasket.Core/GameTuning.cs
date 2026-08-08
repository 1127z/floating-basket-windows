namespace FloatingBasket.Core;

public static class GameTuning
{
    public const double BallDiameter = 50.6;
    public const double BallRadius = BallDiameter / 2;
    public const double Gravity = 980;
    public const double Restitution = 0.74;
    public const double LinearDamping = 0.22;
    public const double MinimumDrag = 18;
    public const double MaximumDrag = 240;
    public const double MinimumLaunchSpeed = 420;
    public const double MaximumLaunchSpeed = 1_850;
    public const double RimPostRadius = 5.5;
    public const double RimPostOffset = 54;
    public const double SensorHalfWidth = 41;
    public const double FixedStep = 1.0 / 120.0;
}
