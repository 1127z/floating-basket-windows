namespace FloatingBasket.Core;

public static class ShotController
{
    public const int PreviewPointCount = 15;

    public static Vec2 ClampAimVector(Vec2 origin, Vec2 pointer)
    {
        var aim = pointer - origin;
        return aim.Length > GameTuning.MaximumDrag
            ? aim.Normalized * GameTuning.MaximumDrag
            : aim;
    }

    public static Vec2 LaunchVelocity(Vec2 origin, Vec2 pointer, double sensitivity = 1)
    {
        var aim = ClampAimVector(origin, pointer);
        if (aim.Length < GameTuning.MinimumDrag)
            return Vec2.Zero;

        sensitivity = Math.Clamp(sensitivity, 0.5, 1.5);
        var power = Math.Clamp(
            (aim.Length - GameTuning.MinimumDrag) /
            (GameTuning.MaximumDrag - GameTuning.MinimumDrag),
            0,
            1);
        var speed = GameTuning.MinimumLaunchSpeed +
                    (GameTuning.MaximumLaunchSpeed - GameTuning.MinimumLaunchSpeed) * power;
        speed = Math.Min(speed * sensitivity, GameTuning.MaximumLaunchSpeed * 1.25);
        return aim.Normalized * speed;
    }

    public static Vec2[] PreviewTrajectory(
        Vec2 origin,
        Vec2 pointer,
        double sensitivity,
        double gravity)
    {
        var velocity = LaunchVelocity(origin, pointer, sensitivity);
        if (velocity == Vec2.Zero) return [];

        var result = new Vec2[PreviewPointCount];
        var position = origin;
        const int stepsPerPoint = 6;
        for (var point = 0; point < result.Length; point++)
        {
            for (var step = 0; step < stepsPerPoint; step++)
            {
                velocity += new Vec2(0, gravity) * GameTuning.FixedStep;
                velocity *= Math.Max(0, 1 - GameTuning.LinearDamping * GameTuning.FixedStep);
                position += velocity * GameTuning.FixedStep;
            }
            result[point] = position;
        }
        return result;
    }
}
