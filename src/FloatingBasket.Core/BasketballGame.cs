namespace FloatingBasket.Core;

public enum BallState { Ready, Aiming, Flying, Scored, Settled }
public enum PlayMode { FreePlay, ShotClock24 }
public enum GravityPreset { Low, Normal, High }

public sealed class BasketballGame
{
    private readonly ScoreController _scoreController = new();
    private readonly NetSimulation _net = new();
    private Vec2 _previousPosition;
    private double _stillTime;
    private bool _clockActive;
    private bool _expiredShotPending;
    private double _angularVelocityDegrees;
    private int _pendingShotPoints = 2;
    private Vec2[] _aimPreviewPoints = [];

    public double Width { get; private set; }
    public double Height { get; private set; }
    public Vec2 BallPosition { get; private set; }
    public Vec2 BallVelocity { get; private set; }
    public Vec2 AimOrigin { get; private set; }
    public Vec2 HoopCenter { get; private set; }
    public BallState State { get; private set; } = BallState.Ready;
    public int Score { get; private set; }
    public int Attempts { get; private set; }
    public IReadOnlyList<Vec2> NetPoints => _net.Points;
    public PlayMode Mode { get; private set; }
    public double ShotClockRemaining { get; private set; } = 24;
    public double ViolationFlash { get; private set; }
    public double LaunchSensitivity { get; private set; } = 1;
    public GravityPreset Gravity { get; private set; } = GravityPreset.Normal;
    public double BallRotationDegrees { get; private set; }
    public int PendingShotPoints => _pendingShotPoints;
    public IReadOnlyList<Vec2> AimPreviewPoints => _aimPreviewPoints;

    public BasketballGame(double width, double height) => Resize(width, height);

    public void Resize(double width, double height)
    {
        Width = Math.Max(width, 400);
        Height = Math.Max(height, 300);
        HoopCenter = new Vec2(Width - 95, Height * 0.35);
        ResetBall();
    }

    public bool IsPointOnBall(Vec2 point) => (point - BallPosition).Length <= GameTuning.BallRadius + 10;
    public bool IsPointOnHoop(Vec2 point) => Math.Abs(point.X - HoopCenter.X) < 95 && Math.Abs(point.Y - HoopCenter.Y) < 95;

    public bool BeginAim(Vec2 point)
    {
        if (!IsPointOnBall(point)) return false;
        AimOrigin = BallPosition;
        BallVelocity = Vec2.Zero;
        State = BallState.Aiming;
        _scoreController.Reset();
        _aimPreviewPoints = [];
        if (Mode == PlayMode.ShotClock24) _clockActive = true;
        return true;
    }

    public void UpdateAim(Vec2 pointer)
    {
        if (State != BallState.Aiming) return;
        BallPosition = AimOrigin;
        _aimPreviewPoints = ShotController.PreviewTrajectory(
            AimOrigin,
            pointer,
            LaunchSensitivity,
            CurrentGravityAcceleration);
    }

    public bool ReleaseAim(Vec2 pointer)
    {
        if (State != BallState.Aiming) return false;
        BallVelocity = ShotController.LaunchVelocity(AimOrigin, pointer, LaunchSensitivity);
        if (BallVelocity == Vec2.Zero)
        {
            BallPosition = AimOrigin;
            State = BallState.Ready;
            _aimPreviewPoints = [];
            return false;
        }
        Attempts++;
        _pendingShotPoints = ScoreValueForRelease(AimOrigin.X);
        _angularVelocityDegrees = -BallVelocity.X / Math.Max(GameTuning.BallRadius, 1) * 20;
        State = BallState.Flying;
        _aimPreviewPoints = [];
        return true;
    }

    public void MoveHoop(double y) => HoopCenter = HoopCenter with
    {
        Y = Math.Clamp(y, 120, Height - 180)
    };

    public void SetMode(PlayMode mode)
    {
        Mode = mode;
        Restart();
    }

    public void ApplyGameplaySettings(double launchSensitivity, GravityPreset gravity)
    {
        LaunchSensitivity = Math.Clamp(launchSensitivity, 0.5, 1.5);
        Gravity = Enum.IsDefined(gravity) ? gravity : GravityPreset.Normal;
    }

    public int ScoreValueForRelease(double releaseX)
    {
        if (Mode == PlayMode.ShotClock24) return 1;
        var threePointDistance = HoopCenter.X * (23.75 / 47.0);
        return HoopCenter.X - releaseX >= threePointDistance ? 3 : 2;
    }

    public double ThreePointLineX => HoopCenter.X - HoopCenter.X * (23.75 / 47.0);
    public double CurrentGravityAcceleration => GameTuning.Gravity * (Gravity switch
    {
        GravityPreset.Low => 0.765,
        GravityPreset.High => 1.216,
        _ => 1
    });

    public void Step(double dt)
    {
        StepClock(dt);
        if (State is not (BallState.Flying or BallState.Scored))
        {
            _net.Step(dt, new Vec2(10_000, 10_000), GameTuning.BallRadius, Vec2.Zero);
            return;
        }

        _previousPosition = BallPosition;
        BallVelocity += new Vec2(0, CurrentGravityAcceleration) * dt;
        BallVelocity *= Math.Max(0, 1 - GameTuning.LinearDamping * dt);
        BallPosition += BallVelocity * dt;
        _angularVelocityDegrees *= Math.Max(0, 1 - 0.10 * dt);
        BallRotationDegrees = (BallRotationDegrees + _angularVelocityDegrees * dt) % 360;

        ResolveFloorAndWalls();
        ResolveBackboard();
        ResolveRimPost(HoopCenter + new Vec2(-GameTuning.RimPostOffset, 0));
        ResolveRimPost(HoopCenter + new Vec2(GameTuning.RimPostOffset, 0));
        var localBall = BallPosition - HoopCenter;
        if (localBall.Y > -GameTuning.BallRadius && localBall.Y < 100 + GameTuning.BallRadius && Math.Abs(localBall.X) < 90)
            BallVelocity += _net.Step(dt, localBall, GameTuning.BallRadius, BallVelocity);
        else
            _net.Step(dt, new Vec2(10_000, 10_000), GameTuning.BallRadius, BallVelocity);
        DetectScoreCrossings();

        if (BallVelocity.Length < 24 && BallPosition.Y >= Height - GameTuning.BallRadius - 1)
            _stillTime += dt;
        else
            _stillTime = 0;

        if (_stillTime >= 0.65)
        {
            BallVelocity = Vec2.Zero;
            State = BallState.Settled;
        }

        if (_expiredShotPending && State == BallState.Settled)
            Restart();

        if (BallPosition.Y > Height + 200 || BallPosition.X < -200 || BallPosition.X > Width + 200)
            ResetBall();
    }

    public void Restart()
    {
        Score = 0;
        Attempts = 0;
        ShotClockRemaining = 24;
        ViolationFlash = 0;
        _clockActive = false;
        _expiredShotPending = false;
        ResetBall();
    }

    private void DetectScoreCrossings()
    {
        if (_scoreController.EvaluatePassage(
            _previousPosition,
            BallPosition,
            HoopCenter,
            GameTuning.SensorHalfWidth))
        {
            Score += _pendingShotPoints;
            State = BallState.Scored;
            if (Mode == PlayMode.ShotClock24)
            {
                ShotClockRemaining = 24;
                _clockActive = true;
                _expiredShotPending = false;
            }
        }
    }

    private void StepClock(double dt)
    {
        ViolationFlash = Math.Max(0, ViolationFlash - dt * 1.8);
        if (Mode != PlayMode.ShotClock24 || !_clockActive || ShotClockRemaining <= 0) return;
        ShotClockRemaining = Math.Max(0, ShotClockRemaining - dt);
        if (ShotClockRemaining > 0) return;

        ViolationFlash = 1;
        _clockActive = false;
        if (State is BallState.Flying or BallState.Scored)
            _expiredShotPending = true;
        else
            ResetAfterViolation();
    }

    private void ResetAfterViolation()
    {
        Score = 0;
        Attempts = 0;
        ShotClockRemaining = 24;
        _clockActive = false;
        _expiredShotPending = false;
        ResetBall();
    }

    private void ResolveFloorAndWalls()
    {
        var radius = GameTuning.BallRadius;
        if (BallPosition.Y + radius > Height)
        {
            BallPosition = BallPosition with { Y = Height - radius };
            if (BallVelocity.Y > 0) BallVelocity = BallVelocity with { Y = -BallVelocity.Y * GameTuning.Restitution };
        }
        if (BallPosition.X - radius < 0)
        {
            BallPosition = BallPosition with { X = radius };
            if (BallVelocity.X < 0) BallVelocity = BallVelocity with { X = -BallVelocity.X * GameTuning.Restitution };
        }
        if (BallPosition.X + radius > Width)
        {
            BallPosition = BallPosition with { X = Width - radius };
            if (BallVelocity.X > 0) BallVelocity = BallVelocity with { X = -BallVelocity.X * GameTuning.Restitution };
        }
    }

    private void ResolveBackboard()
    {
        var left = HoopCenter.X + 62;
        var top = HoopCenter.Y - 80;
        var bottom = HoopCenter.Y + 55;
        var radius = GameTuning.BallRadius;
        if (BallPosition.Y + radius < top || BallPosition.Y - radius > bottom) return;
        if (_previousPosition.X + radius <= left && BallPosition.X + radius > left)
        {
            BallPosition = BallPosition with { X = left - radius };
            BallVelocity = BallVelocity with { X = -Math.Abs(BallVelocity.X) * 0.62 };
        }
    }

    private void ResolveRimPost(Vec2 post)
    {
        var delta = BallPosition - post;
        var minimum = GameTuning.BallRadius + GameTuning.RimPostRadius;
        if (delta.Length <= 0 || delta.Length >= minimum) return;
        var normal = delta.Normalized;
        BallPosition = post + normal * minimum;
        var normalSpeed = Vec2.Dot(BallVelocity, normal);
        if (normalSpeed < 0)
            BallVelocity -= normal * ((1 + 0.68) * normalSpeed);
    }

    private Vec2 ClampBall(Vec2 point) => new(
        Math.Clamp(point.X, GameTuning.BallRadius, Width - GameTuning.BallRadius),
        Math.Clamp(point.Y, GameTuning.BallRadius, Height - GameTuning.BallRadius));

    private void ResetBall()
    {
        BallPosition = new Vec2(Math.Max(90, Width * 0.25), Height - GameTuning.BallRadius - 6);
        BallVelocity = Vec2.Zero;
        BallRotationDegrees = 0;
        _angularVelocityDegrees = 0;
        _pendingShotPoints = 2;
        _aimPreviewPoints = [];
        State = BallState.Ready;
        _stillTime = 0;
        _net.Reset();
        _scoreController.Reset();
    }
}
